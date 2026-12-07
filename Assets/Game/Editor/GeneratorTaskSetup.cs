using System.Linq;
using LookoutTower;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static SomethingIsCalling.EditorTools.SetupUtil;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Builds the generator task: the Prop_Generator prefab (ice, starter cord, engine sound, power cable) standing in
    /// the SE corner of the catwalk, the mallet on its hook on the outside wall beside it, the electric lights (the desk lantern becomes a
    /// work lamp, plus a ceiling light and a floodlight on the railing), the radio's dials on the power, and the scene's
    /// "GeneratorTask" object (blackout insanity). Safe to run again.
    /// </summary>
    public static class GeneratorTaskSetup
    {
        const string TowerPrefab = "Assets/LookoutTower/Prefabs/LookoutTower.prefab";
        const string LanternPrefab = "Assets/LookoutTower/Prefabs/Props/Prop_Lantern.prefab";
        const string RadioPrefab = "Assets/LookoutTower/Prefabs/Props/Prop_Radio.prefab";
        const string ModelPath = "Assets/Game/Models/GeneratorParts.fbx";
        public const string GeneratorPrefabPath = "Assets/Game/Prefabs/Prop_Generator.prefab";
        const string RootName = "GeneratorTask";
        const int Chunks = 8;

        // From SourceArt/build_generator.py and the Escape Room's build_tower.py (tower coordinates, Unity axes).
        const float Floor = 30.5f;
        static readonly Vector3 GeneratorPos = new Vector3(4.245944f, Floor, -4.245944f);
        static readonly Quaternion GeneratorRot = Quaternion.Euler(0f, 135f, 0f);   // front faces the cab corner
        static readonly Vector3 PullRest = FromBlender(-0.12f, -0.165f, 0.15f);
        static readonly Vector3 Recoil = FromBlender(-0.12f, -0.13f, 0.15f);
        // on the outside of the cab's south wall, between the last window and the corner, about a metre from the generator
        static readonly Vector3 HookPos = new Vector3(3.3f, Floor + 0.82f, -3.69f);
        static readonly Quaternion HookRot = Quaternion.Euler(0f, 0f, 0f);   // sticking out of the wall onto the catwalk
        static readonly Vector3 CeilingLightPos = new Vector3(0.55f, Floor + 2.75f, -0.55f);
        static readonly Vector3 FloodPos = new Vector3(3.25f, Floor + 1.1f, -4.59f);     // on the south rail cap

        static Vector3 FromBlender(float x, float y, float z) => new Vector3(x, z, y);

        [MenuItem("Tools/Something Is Calling/Set Up Generator Task")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
            var bulb = MakeMaterial("M_BulbGlow", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(1f, 0.9f, 0.72f));
                m.SetColor("_EmissionColor", new Color(1f, 0.82f, 0.55f) * 3f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetFloat("_Smoothness", 0.6f);
            });
            MakeMaterial("M_GeneratorPaint", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.5f, 0.075f, 0.05f));
                m.SetFloat("_Smoothness", 0.45f);
            });
            MakeMaterial("M_Ice", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.78f, 0.88f, 0.97f, 0.6f));
                m.SetFloat("_Smoothness", 0.92f);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", 0f);                          // the crust is a single sheet: show both sides
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            });

            var generator = MakeGeneratorPrefab(bulb);
            SetUpLantern(bulb);
            SetUpRadio();
            SetUpTower(generator, bulb);

            var scene = SceneManager.GetActiveScene().path == RadioTaskSetup.ScenePath
                ? SceneManager.GetActiveScene() : EditorSceneManager.OpenScene(RadioTaskSetup.ScenePath);
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName)) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.AddComponent<Blackout>();
            if (!scene.GetRootGameObjects().Any(g => g.GetComponentInChildren<TaskInsanityFeed>(true) != null))
                root.AddComponent<TaskInsanityFeed>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Generator] Generator task set up.");
        }

        /// <summary>Copies a part's position, rotation and scale (relative to the model's root) from the model file.</summary>
        static void PlaceLike(Transform target, string meshName)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var source = model.GetComponentsInChildren<MeshFilter>(true).First(f => f.sharedMesh.name == meshName).transform;
            target.localPosition = model.transform.InverseTransformPoint(source.position);
            target.localRotation = Quaternion.Inverse(model.transform.rotation) * source.rotation;
            target.localScale = source.lossyScale;
        }

        static void Part(Transform t, string mesh, bool shadows = true)
        {
            UseModel(t.gameObject, ModelPath, mesh);
            if (!shadows) t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ generator
        static GameObject MakeGeneratorPrefab(Material bulb)
        {
            Folder("Assets/Game/Prefabs");
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(GeneratorPrefabPath);
            var go = existing != null ? PrefabUtility.LoadPrefabContents(GeneratorPrefabPath) : new GameObject("Prop_Generator");
            try
            {
                var root = go.transform;
                var solid = Get<BoxCollider>(go);
                solid.center = new Vector3(0f, 0.235f, 0f);
                solid.size = new Vector3(0.52f, 0.47f, 0.32f);

                var body = Child(root, "Body");
                body.localPosition = Vector3.zero;
                Part(body, "GeneratorBody");

                var iceT = Child(body, "Ice");
                iceT.localPosition = Vector3.zero;
                var zone = Get<BoxCollider>(iceT.gameObject);         // the VR mallet's hit zone
                zone.isTrigger = true;
                zone.center = new Vector3(0f, 0.25f, 0f);
                zone.size = new Vector3(0.64f, 0.58f, 0.44f);
                var chunks = new Transform[Chunks];
                for (int i = 0; i < Chunks; i++)
                {
                    var c = Child(iceT, $"IceChunk_{i}");
                    Part(c, $"IceChunk_{i}", false);
                    PlaceLike(c, $"IceChunk_{i}");
                    chunks[i] = c;
                }

                var cable = Child(root, "Power Cable");
                cable.localPosition = Vector3.zero;
                Part(cable, "PowerCable", false);

                var anchor = Child(root, "Starter Anchor");
                anchor.localPosition = Recoil;
                anchor.localRotation = Quaternion.LookRotation(Vector3.back);   // out of the front of the housing
                var handle = Child(root, "Pull Handle");
                handle.localPosition = PullRest;
                handle.localRotation = Quaternion.identity;
                Part(handle, "PullHandle");
                var grip = Get<BoxCollider>(handle.gameObject);
                grip.center = new Vector3(0f, 0f, 0.008f);
                grip.size = new Vector3(0.11f, 0.035f, 0.04f);
                var handleBody = Get<Rigidbody>(handle.gameObject);
                handleBody.isKinematic = true;
                handleBody.useGravity = false;
                var lineT = Child(root, "Starter Cord");
                var line = Get<LineRenderer>(lineT.gameObject);
                line.positionCount = 8;
                line.useWorldSpace = true;
                line.widthMultiplier = 0.005f;
                line.numCapVertices = 2;
                line.sharedMaterial = LookoutMaterial("M_PlasticBlack");
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var starter = Get<StarterCord>(handle.gameObject);
                starter.anchor = anchor;
                starter.cord = line;

                var engineT = Child(root, "Engine");
                engineT.localPosition = new Vector3(-0.12f, 0.2f, 0f);
                var source = Get<AudioSource>(engineT.gameObject);
                source.spatialBlend = 1f;
                source.minDistance = 2.5f;    // heard at full volume across most of the cab
                source.maxDistance = 30f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.dopplerLevel = 0f;
                source.playOnAwake = false;
                var engine = Get<EngineHum>(engineT.gameObject);

                var ice = Get<GeneratorIce>(iceT.gameObject);
                ice.chunks = chunks;

                var generator = Get<Generator>(go);
                generator.iceShell = ice;
                generator.starter = starter;
                generator.engine = engine;
                generator.shakeBody = body;
                generator.knockSound = SoundCue.Of(Clip("door_close"), 0f, 0.14f, 0.55f, 1.9f, 0.12f);
                generator.clearSound = SoundCue.Of(Clip("door_close"), 0f, 0.2f, 0.6f, 2.3f, 0.05f);
                generator.pullSound = SoundCue.Of(Clip("ratchet_slow"), 0f, 0.35f, 0.7f, 1.6f, 0.1f);
                generator.catchSound = default;
                ice.generator = generator;
                starter.generator = generator;

                var pilot = Get<PoweredLight>(go);                     // the panel's pilot lamp
                pilot.lamp = null;
                pilot.glowMaterial = bulb;
                pilot.glowRenderers = new Renderer[] { body.GetComponent<MeshRenderer>() };

                PrefabUtility.SaveAsPrefabAsset(go, GeneratorPrefabPath);
            }
            finally
            {
                if (existing != null) PrefabUtility.UnloadPrefabContents(go);
                else Object.DestroyImmediate(go);
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(GeneratorPrefabPath);
        }

        // ------------------------------------------------------------------ lights
        static Light PointLight(Transform t, float range, float intensity, Color color)
        {
            var light = Get<Light>(t.gameObject);
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            return light;
        }

        static void Powered(GameObject go, Light lamp, LanternFlicker flicker, float intensity, Material glow, params Renderer[] glowing)
        {
            var p = Get<PoweredLight>(go);
            p.lamp = lamp;
            p.flicker = flicker;
            p.intensity = intensity;
            p.glowMaterial = glow;
            p.glowRenderers = glowing;
        }

        /// <summary>The desk lantern becomes an electric work lamp.</summary>
        static void SetUpLantern(Material bulb)
        {
            var root = PrefabUtility.LoadPrefabContents(LanternPrefab);
            try
            {
                var mesh = root.transform.Find("Lantern");
                Part(mesh, "WorkLamp");
                var lightT = root.transform.Find("Flame Light") ?? root.transform.Find("Bulb Light");   // renamed on the first run
                lightT.name = "Bulb Light";
                lightT.localPosition = new Vector3(0f, 0.13f, 0f);
                var light = PointLight(lightT, 5f, 1.3f, new Color(1f, 0.88f, 0.7f));
                var flicker = Get<LanternFlicker>(root);
                flicker.lamp = light;
                flicker.baseIntensity = 1.3f;
                flicker.flicker = 0.02f;
                flicker.speed = 3f;
                Powered(root, light, flicker, 1.3f, bulb, mesh.GetComponent<MeshRenderer>());
                PrefabUtility.SaveAsPrefabAsset(root, LanternPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>The radio's dials go dark with the power.</summary>
        static void SetUpRadio()
        {
            var root = PrefabUtility.LoadPrefabContents(RadioPrefab);
            try
            {
                var dial = LookoutMaterial("M_DialGlow");
                var glowing = root.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterials.Contains(dial)).ToArray();
                Powered(root, null, null, 0f, dial, glowing);
                PrefabUtility.SaveAsPrefabAsset(root, RadioPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------------ tower
        static void SetUpTower(GameObject generatorPrefab, Material bulb)
        {
            var root = PrefabUtility.LoadPrefabContents(TowerPrefab);
            try
            {
                var all = root.GetComponentsInChildren<Transform>(true);
                var props = all.First(t => t.name == "Prop_Lantern").parent;

                // generator
                var gen = props.Find("Prop_Generator");
                if (gen == null)
                {
                    gen = ((GameObject)PrefabUtility.InstantiatePrefab(generatorPrefab, props)).transform;
                    gen.name = "Prop_Generator";
                }
                gen.SetLocalPositionAndRotation(GeneratorPos, GeneratorRot);

                // mallet and hook (the hook sticks out of the cab wall, beside the generator)
                var hook = Child(props, "Mallet Hook");
                hook.SetLocalPositionAndRotation(HookPos, HookRot);
                Part(hook, "MalletHook");
                var hookBox = Get<BoxCollider>(hook.gameObject);
                hookBox.center = new Vector3(0f, 0f, -0.03f);
                hookBox.size = new Vector3(0.13f, 0.09f, 0.07f);
                var rest = Child(hook, "Rest");
                rest.SetLocalPositionAndRotation(new Vector3(0f, 0.049f - 0.3f, -0.036f), Quaternion.identity);
                var malletT = Child(hook, "Mallet");
                malletT.SetLocalPositionAndRotation(rest.localPosition, Quaternion.identity);
                Part(malletT, "Mallet");
                var handleCol = Get<CapsuleCollider>(malletT.gameObject);
                handleCol.direction = 1;
                handleCol.center = new Vector3(0f, 0.09f, 0f);
                handleCol.height = 0.38f;
                handleCol.radius = 0.016f;
                var headT = Child(malletT, "Head");
                headT.localPosition = new Vector3(0f, 0.3f, 0f);
                var headCol = Get<CapsuleCollider>(headT.gameObject);
                headCol.direction = 0;
                headCol.center = Vector3.zero;
                headCol.height = 0.165f;
                headCol.radius = 0.043f;
                var body = Get<Rigidbody>(malletT.gameObject);
                body.mass = 1.2f;
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;   // kinematic almost always; the grab moves its transform
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var mallet = Get<IceMallet>(malletT.gameObject);
                mallet.hook = Get<MalletHook>(hook.gameObject);
                mallet.head = headT;
                mallet.holdPosition = new Vector3(0.2f, -0.3f, 0.5f);
                mallet.holdRotation = new Vector3(55f, -10f, 0f);
                var hookComp = mallet.hook;
                hookComp.mallet = mallet;
                hookComp.rest = rest;
                hookComp.takeSound = SoundCue.Of(Clip("door_close"), 0f, 0.12f, 0.3f, 1.7f, 0.1f);
                hookComp.hangSound = SoundCue.Of(Clip("door_close"), 0f, 0.15f, 0.35f, 1.5f, 0.1f);

                // ceiling light over the middle of the cab
                var ceiling = Child(props, "Ceiling Light");
                ceiling.SetLocalPositionAndRotation(CeilingLightPos, Quaternion.identity);
                Part(ceiling, "CeilingLight");
                var ceilingLightT = Child(ceiling, "Bulb Light");
                ceilingLightT.localPosition = new Vector3(0f, -0.49f, 0f);
                var ceilingLight = PointLight(ceilingLightT, 6.5f, 1.1f, new Color(1f, 0.86f, 0.66f));
                var ceilingFlicker = Get<LanternFlicker>(ceilingLightT.gameObject);
                ceilingFlicker.lamp = ceilingLight;
                ceilingFlicker.flicker = 0.015f;
                ceilingFlicker.speed = 3f;
                Powered(ceiling.gameObject, ceilingLight, ceilingFlicker, 1.1f, bulb, ceiling.GetComponent<MeshRenderer>());

                // floodlight on the south rail, aimed at the generator
                var flood = Child(props, "Floodlight");
                Vector3 toGen = GeneratorPos - FloodPos;
                toGen.y = 0f;
                flood.SetLocalPositionAndRotation(FloodPos, Quaternion.LookRotation(-toGen.normalized));   // lens (-Z) faces it
                Part(flood, "Floodlight");
                var spotT = Child(flood, "Flood Light");
                spotT.localPosition = new Vector3(0f, 0.14f, -0.09f);
                Vector3 spotWorld = flood.localPosition + flood.localRotation * spotT.localPosition;
                spotT.rotation = props.rotation * Quaternion.LookRotation(GeneratorPos + Vector3.up * 0.1f - spotWorld);
                var spot = Get<Light>(spotT.gameObject);
                spot.type = LightType.Spot;
                spot.spotAngle = 75f;
                spot.innerSpotAngle = 40f;
                spot.range = 6f;
                spot.intensity = 2.4f;
                spot.color = new Color(0.95f, 0.96f, 1f);
                spot.shadows = LightShadows.None;
                spot.renderMode = LightRenderMode.ForcePixel;
                spot.lightmapBakeType = LightmapBakeType.Realtime;
                Powered(flood.gameObject, spot, null, 2.4f, bulb, flood.GetComponent<MeshRenderer>());

                PrefabUtility.SaveAsPrefabAsset(root, TowerPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
