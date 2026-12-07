using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using LookoutTower;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Adds the moving sky to the tower scene: a "SkyCycle" object with the <see cref="SkyCycle"/>, following the
    /// <see cref="NightClock"/> and moving the scene's Moonlight, a "Sunlight" for dawn, the moon and sun you can see
    /// (quads with <c>Shaders/SkyDisc</c>), <see cref="MoonClouds"/>, <see cref="MoonOmens"/>, <see cref="Meteors"/> and
    /// the <see cref="DawnAmbience"/>. Safe to run again: "SkyCycle" is
    /// rebuilt. Can run before or after Set Up Night.
    /// </summary>
    public static class SkyCycleSetup
    {
        const string RootName = "SkyCycle";
        const string BirdFolder = "Assets/Game/Audio/Birds";

        [MenuItem("Tools/Something Is Calling/Set Up Sky Cycle")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = SceneManager.GetActiveScene().path == RadioTaskSetup.ScenePath
                ? SceneManager.GetActiveScene() : EditorSceneManager.OpenScene(RadioTaskSetup.ScenePath);

            var clock = FindIn<NightClock>(scene);
            if (clock == null) throw new System.InvalidOperationException("The scene has no NightClock.");
            var moon = RenderSettings.sun != null ? RenderSettings.sun
                : FindAllIn<Light>(scene).FirstOrDefault(l => l.type == LightType.Directional && l.name == "Moonlight");
            if (moon == null) throw new System.InvalidOperationException("The scene has no Moonlight (directional light).");

            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName)) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            var sunGo = new GameObject("Sunlight");
            sunGo.transform.SetParent(root.transform, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.62f, 0.38f);
            sun.intensity = 0f;
            sun.shadows = moon.shadows;
            sun.enabled = false; // SkyCycle turns it on at dawn

            var sky = root.AddComponent<SkyCycle>();
            sky.clock = clock;
            sky.moon = moon;
            sky.sun = sun;
            sky.insanity = FindIn<InsanityMeter>(scene);

            // the moon and sun you can see; SkyCycle places and tints them
            var moonMat = SetupUtil.MakeMaterial("M_MoonDisc", "SomethingIsCalling/SkyDisc", m =>
            {
                m.SetFloat("_Radius", 0.3f);
                m.SetFloat("_Glow", 0.15f);
                m.SetFloat("_GlowFalloff", 7f);
                m.SetFloat("_Mottle", 0.3f);
            });
            var sunMat = SetupUtil.MakeMaterial("M_SunDisc", "SomethingIsCalling/SkyDisc", m =>
            {
                m.SetFloat("_Radius", 0.25f);
                m.SetFloat("_Glow", 0.7f);
                m.SetFloat("_GlowFalloff", 2.6f);
                m.SetFloat("_Mottle", 0f);
            });
            sky.moonDisc = Disc(root.transform, "MoonDisc", moonMat, 24f);
            sky.dawnDome = DawnDome(root.transform, SetupUtil.MakeMaterial("M_DawnSky", "SomethingIsCalling/SkyDawn", null));
            sky.sunDisc = Disc(root.transform, "SunDisc", sunMat, 56f);

            // clouds over the moon, the moon going wrong, and the meteors (one of them the Echo's)
            var clouds = root.AddComponent<MoonClouds>();
            clouds.sky = sky;
            var omens = root.AddComponent<MoonOmens>();
            omens.sky = sky;
            omens.insanity = sky.insanity;
            var meteors = root.AddComponent<Meteors>();
            meteors.sky = sky;
            meteors.clouds = clouds;
            meteors.insanity = sky.insanity;
            meteors.streakMaterial = SetupUtil.MakeMaterial("M_MeteorStreak", "SomethingIsCalling/SkyStreak", null);
            meteors.glowMaterial = SetupUtil.MakeMaterial("M_FallenStar", "SomethingIsCalling/SkyDisc", m =>
            {
                m.SetFloat("_Radius", 0.12f);
                m.SetFloat("_Glow", 1.1f);
                m.SetFloat("_GlowFalloff", 2.2f);
                m.SetFloat("_Mottle", 0f);
            });

            var dawn = root.AddComponent<DawnAmbience>();
            dawn.sky = sky;
            dawn.ambience = FindIn<AmbienceDirector>(scene);
            dawn.birdCalls = AssetDatabase.FindAssets("t:AudioClip", new[] { BirdFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(c => c != null).OrderBy(c => c.name).ToArray();
            if (dawn.birdCalls.Length == 0) Debug.LogWarning("[Sky] No bird recordings in " + BirdFolder + ": the dawn will have no birds.");
            if (dawn.ambience == null) Debug.LogWarning("[Sky] No AmbienceDirector in the scene: the owl and wind won't change at dawn.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Sky] Sky cycle set up. Try the Preview items on SkyCycle's context menu in play mode.");
        }

        static Transform Disc(Transform parent, string name, Material material, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        static Renderer DawnDome(Transform parent, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "DawnDome";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false; // SkyCycle turns it on as the sky lightens
            return r;
        }

        static T FindIn<T>(Scene scene) where T : Component => FindAllIn<T>(scene).FirstOrDefault();

        static System.Collections.Generic.IEnumerable<T> FindAllIn<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));
    }
}
