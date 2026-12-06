using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Adds the moving sky to the tower scene: a "SkyCycle" object with the <see cref="SkyCycle"/>, following the
    /// <see cref="NightClock"/> and moving the scene's Moonlight, plus a "Sunlight" for dawn. Safe to run again:
    /// "SkyCycle" is rebuilt. Can run before or after Set Up Night.
    /// </summary>
    public static class SkyCycleSetup
    {
        const string RootName = "SkyCycle";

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

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Sky] Sky cycle set up. Try the Preview items on SkyCycle's context menu in play mode.");
        }

        static T FindIn<T>(Scene scene) where T : Component => FindAllIn<T>(scene).FirstOrDefault();

        static System.Collections.Generic.IEnumerable<T> FindAllIn<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));
    }
}
