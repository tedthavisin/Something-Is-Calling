using System.Collections.Generic;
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
    /// Builds the stove task: the stove's door, embers, light and firebox in Prop_WoodStove, a log prefab and the
    /// firewood pile, window fog on every pane of cab glass (and the windows no longer open), and the scene's "StoveTask"
    /// object. Safe to run again.
    /// </summary>
    public static class StoveTaskSetup
    {
        const string StovePrefab = "Assets/LookoutTower/Prefabs/Props/Prop_WoodStove.prefab";
        const string PilePrefab = "Assets/LookoutTower/Prefabs/Props/Prop_Firewood.prefab";
        const string TowerPrefab = "Assets/LookoutTower/Prefabs/LookoutTower.prefab";
        const string ModelPath = "Assets/Game/Models/StoveParts.fbx";
        public const string LogPrefabPath = "Assets/Game/Prefabs/FirewoodLog.prefab";
        const string FogMeshDir = "Assets/Game/Generated/WindowFog";
        const string RootName = "StoveTask";

        // From SourceArt/build_stove.py (Blender x, y, z up), relative to the stove's floor centre.
        static readonly Vector3 DoorHinge = FromBlender(-0.17f, -0.4325f, 0.375f);
        static readonly Vector3 FireboxMin = FromBlender(-0.228f, -0.408f, 0.172f);
        static readonly Vector3 FireboxMax = FromBlender(0.228f, 0.208f, 0.568f);

        static Vector3 FromBlender(float x, float y, float z) => new Vector3(x, z, y);

        [MenuItem("Tools/Something Is Calling/Set Up Stove Task")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
            var glow = MakeMaterial("M_StoveGlow", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(1f, 0.45f, 0.12f));
                m.SetColor("_EmissionColor", new Color(1f, 0.38f, 0.08f) * 4f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetFloat("_Smoothness", 0.3f);
            });
            var fog = MakeMaterial("M_WindowFog", "SomethingIsCalling/WindowFog", m => m.enableInstancing = true);
            fog.SetColor("_Color", new Color(0.55f, 0.6f, 0.68f));
            fog.SetFloat("_Brightness", 0.28f);
            fog.SetFloat("_MaxAlpha", 0.96f);
            EditorUtility.SetDirty(fog);
            SetUpStove(glow);
            var log = MakeLogPrefab();
            SetUpPile(log);
            SetUpWindows(fog);

            var scene = SceneManager.GetActiveScene().path == RadioTaskSetup.ScenePath
                ? SceneManager.GetActiveScene() : EditorSceneManager.OpenScene(RadioTaskSetup.ScenePath);
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName)) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            var cabFog = root.AddComponent<CabFog>();
            cabFog.stove = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WoodStove>(true)).First();
            // a stove script that no longer exists (forest-atmosphere's StoveFire, merged away): WoodStove does its job
            foreach (var t in cabFog.stove.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject) > 0)
                    Debug.Log($"[Stove] Removed a missing script from {t.name}.");
            if (!scene.GetRootGameObjects().Any(g => g.GetComponentInChildren<TaskInsanityFeed>(true) != null))
                root.AddComponent<TaskInsanityFeed>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Stove] Stove task set up.");
        }

        // ------------------------------------------------------------------ stove
        static void SetUpStove(Material glow)
        {
            var root = PrefabUtility.LoadPrefabContents(StovePrefab);
            try
            {
                var body = root.transform.Find("WoodStove").gameObject;
                UseModel(body, ModelPath, "StoveBody");

                var door = Child(root.transform, "Door");
                door.localPosition = DoorHinge;
                door.localRotation = Quaternion.identity;
                UseModel(door.gameObject, ModelPath, "StoveDoor");
                var hinge = Get<HingedOpenable>(door.gameObject);
                hinge.localAxis = Vector3.up;
                hinge.openAngle = 105f;          // swings out towards the room
                hinge.speed = 160f;
                hinge.displayName = "stove door";
                hinge.stopAtCharacters = false;
                hinge.openSound = SoundCue.Of(Clip("door_creak_open"), 0f, 0.7f, 0.45f, 1.6f, 0.05f);
                hinge.closeSound = default;
                hinge.closedSound = SoundCue.Of(Clip("door_close"), 0f, 0.4f, 0.6f, 1.5f, 0.05f);

                var embers = Child(root.transform, "Embers");
                UseModel(embers.gameObject, ModelPath, "StoveEmbers");
                embers.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var lightT = Child(root.transform, "Fire Light");
                lightT.localPosition = FromBlender(0f, -0.55f, 0.36f);   // just in front of the door, so it lights the room
                var light = Get<Light>(lightT.gameObject);
                light.type = LightType.Point;
                light.color = new Color(1f, 0.55f, 0.25f);
                light.range = 4.5f;
                light.intensity = 1.4f;
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
                light.lightmapBakeType = LightmapBakeType.Realtime;
                var flicker = Get<LanternFlicker>(lightT.gameObject);
                flicker.lamp = light;
                flicker.flicker = 0.18f;
                flicker.speed = 5f;

                var crackleT = Child(root.transform, "Crackle");
                crackleT.localPosition = FromBlender(0f, -0.1f, 0.36f);
                var crackle = Get<AudioSource>(crackleT.gameObject);
                crackle.clip = Clip("radio_interference");    // stand-in until a CC0 fire crackle is added
                crackle.loop = true;
                crackle.playOnAwake = true;
                crackle.pitch = 0.45f;
                crackle.spatialBlend = 1f;
                crackle.minDistance = 0.8f;
                crackle.maxDistance = 9f;
                crackle.dopplerLevel = 0f;

                var fireboxT = Child(root.transform, "Firebox");
                fireboxT.localPosition = Vector3.zero;
                var box = Get<BoxCollider>(fireboxT.gameObject);
                box.isTrigger = true;
                box.center = (FireboxMin + FireboxMax) * 0.5f;
                box.size = Abs(FireboxMax - FireboxMin);
                var eject = Child(fireboxT, "Eject");
                eject.localPosition = FromBlender(0.05f, -0.8f, 0.07f);
                eject.localRotation = Quaternion.Euler(0f, 20f, 0f);
                var firebox = Get<StoveFirebox>(fireboxT.gameObject);
                firebox.ejectPoint = eject;

                var stove = Get<WoodStove>(root);
                stove.door = hinge;
                stove.glowMaterial = glow;
                stove.glowRenderers = new Renderer[] { embers.GetComponent<MeshRenderer>(), door.GetComponent<MeshRenderer>() };
                stove.fireLight = light;
                stove.lightFlicker = flicker;
                stove.crackle = crackle;
                stove.feedSound = SoundCue.Of(Clip("door_close"), 0f, 0.35f, 0.7f, 0.7f, 0.08f);
                stove.refuseSound = SoundCue.Of(Clip("ratchet_slow"), 0f, 0.12f, 0.5f, 0.55f);
                firebox.stove = stove;

                PrefabUtility.SaveAsPrefabAsset(root, StovePrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // ------------------------------------------------------------------ logs
        static FirewoodLog MakeLogPrefab()
        {
            Folder("Assets/Game/Prefabs");
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(LogPrefabPath);
            var go = existing != null ? PrefabUtility.LoadPrefabContents(LogPrefabPath) : new GameObject("FirewoodLog");
            try
            {
                UseModel(go, ModelPath, "Log");
                var capsule = Get<CapsuleCollider>(go);
                capsule.direction = 0;          // along X
                capsule.radius = 0.06f;
                capsule.height = 0.42f;
                var body = Get<Rigidbody>(go);
                body.mass = 2f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var log = Get<FirewoodLog>(go);
                log.holdPosition = new Vector3(0.2f, -0.3f, 0.6f);
                log.holdRotation = new Vector3(10f, 65f, 0f);
                PrefabUtility.SaveAsPrefabAsset(go, LogPrefabPath);
            }
            finally
            {
                if (existing != null) PrefabUtility.UnloadPrefabContents(go);
                else Object.DestroyImmediate(go);
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(LogPrefabPath).GetComponent<FirewoodLog>();
        }

        static void SetUpPile(FirewoodLog log)
        {
            var root = PrefabUtility.LoadPrefabContents(PilePrefab);
            try
            {
                var spot = Child(root.transform, "Spare Log");
                spot.localPosition = new Vector3(0f, 0.39f, 0f);
                spot.localRotation = Quaternion.Euler(0f, -4f, 0f);
                var pile = Get<FirewoodPile>(root);
                pile.logPrefab = log;
                pile.spareSpot = spot;
                pile.takeSound = SoundCue.Of(Clip("door_close"), 0f, 0.3f, 0.35f, 1.25f, 0.1f);
                PrefabUtility.SaveAsPrefabAsset(root, PilePrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------------ windows
        static void SetUpWindows(Material fog)
        {
            Folder("Assets/Game/Generated");
            Folder(FogMeshDir);
            var root = PrefabUtility.LoadPrefabContents(TowerPrefab);
            try
            {
                var all = root.GetComponentsInChildren<Transform>(true);
                var cab = all.First(t => t.name == "CabCentre").position;
                int windows = 0, panes = 0;
                foreach (var t in all.Where(t => t.name.StartsWith("Window_") || t.name == "Door"))
                {
                    var renderer = t.GetComponent<MeshRenderer>();
                    var filter = t.GetComponent<MeshFilter>();
                    if (renderer == null || filter == null) continue;
                    int sub = System.Array.FindIndex(renderer.sharedMaterials, m => m != null && m.name == "M_Glass");
                    if (sub < 0) continue;
                    if (t.name != "Door")
                    {
                        // the cab windows stay shut: only the door opens
                        var hinge = t.GetComponent<HingedOpenable>();
                        if (hinge != null) Object.DestroyImmediate(hinge);
                        windows++;
                    }
                    var window = Get<CabWindow>(t.gameObject);
                    var overlay = Child(t, "Fog");
                    overlay.localPosition = Vector3.zero;
                    overlay.localRotation = Quaternion.identity;
                    overlay.localScale = Vector3.one;
                    var mesh = FogMesh(filter.sharedMesh, sub, t, cab, $"{FogMeshDir}/Fog_{t.name}.asset", ref panes);
                    Get<MeshFilter>(overlay.gameObject).sharedMesh = mesh;
                    var r = Get<MeshRenderer>(overlay.gameObject);
                    r.sharedMaterial = fog;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                    window.fogOverlay = r;
                }
                PrefabUtility.SaveAsPrefabAsset(root, TowerPrefab);
                Debug.Log($"[Stove] Window fog on {panes} panes; {windows} windows locked shut.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Copies one sub-mesh (the glass) of a window, nudged 3 mm into the cab, with UV1 running 0..1 across each pane.
        /// </summary>
        static Mesh FogMesh(Mesh source, int subMesh, Transform window, Vector3 cabWorld, string path, ref int panes)
        {
            var verts = source.vertices;
            var tris = source.GetTriangles(subMesh);
            // group triangles into panes: those sharing vertices (faces have their own vertices)
            var parent = new Dictionary<int, int>();
            int Find(int v) { while (parent[v] != v) v = parent[v] = parent[parent[v]]; return v; }
            foreach (int v in tris) parent[v] = v;
            for (int i = 0; i < tris.Length; i += 3)
            {
                parent[Find(tris[i + 1])] = Find(tris[i]);
                parent[Find(tris[i + 2])] = Find(tris[i]);
            }
            var map = new Dictionary<int, int>();
            var outVerts = new List<Vector3>();
            var outUv = new List<Vector2>();
            var outTris = new List<int>();
            foreach (var group in tris.Distinct().GroupBy(Find))
            {
                var ids = group.ToList();
                var tri = Enumerable.Range(0, tris.Length / 3).First(k => ids.Contains(tris[k * 3]));
                Vector3 a = verts[tris[tri * 3]], b = verts[tris[tri * 3 + 1]], c = verts[tris[tri * 3 + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                var centre = ids.Aggregate(Vector3.zero, (s, v) => s + verts[v]) / ids.Count;
                // into the cab
                Vector3 toCab = window.InverseTransformPoint(cabWorld) - centre;
                if (Vector3.Dot(normal, toCab) < 0f) normal = -normal;
                Vector3 up = window.InverseTransformDirection(Vector3.up);
                Vector3 right = Vector3.Cross(up, normal);
                if (right.sqrMagnitude < 1e-4f) right = Vector3.Cross(Vector3.forward, normal);
                right.Normalize();
                Vector3 pupil = Vector3.Cross(normal, right);
                float minX = ids.Min(v => Vector3.Dot(verts[v], right)), maxX = ids.Max(v => Vector3.Dot(verts[v], right));
                float minY = ids.Min(v => Vector3.Dot(verts[v], pupil)), maxY = ids.Max(v => Vector3.Dot(verts[v], pupil));
                foreach (int v in ids)
                {
                    map[v] = outVerts.Count;
                    outVerts.Add(verts[v] + normal * (0.003f / Mathf.Max(0.001f, window.lossyScale.x)));
                    outUv.Add(new Vector2((Vector3.Dot(verts[v], right) - minX) / Mathf.Max(1e-4f, maxX - minX),
                                          (Vector3.Dot(verts[v], pupil) - minY) / Mathf.Max(1e-4f, maxY - minY)));
                }
                panes++;
            }
            foreach (int v in tris) outTris.Add(map[v]);

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = mesh == null;
            if (create) mesh = new Mesh();
            mesh.Clear();
            mesh.name = System.IO.Path.GetFileNameWithoutExtension(path);
            mesh.SetVertices(outVerts);
            mesh.SetUVs(1, outUv);
            mesh.SetTriangles(outTris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
