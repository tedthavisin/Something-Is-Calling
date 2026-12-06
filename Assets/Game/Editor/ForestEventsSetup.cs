using System.Linq;
using LookoutTower;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Adds the forest's night events to the tower scene: a "ForestEvents" object with the <see cref="Snowfall"/>,
    /// the <see cref="DistantLights"/> and the <see cref="CabFrost"/> (frost on the cab glass, drawn by the window fog
    /// overlays the stove setup made). Safe to run again: "ForestEvents" is rebuilt. Run after Set Up Stove Task.
    /// </summary>
    public static class ForestEventsSetup
    {
        const string RootName = "ForestEvents";

        [MenuItem("Tools/Something Is Calling/Set Up Forest Events")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = SceneManager.GetActiveScene().path == RadioTaskSetup.ScenePath
                ? SceneManager.GetActiveScene() : EditorSceneManager.OpenScene(RadioTaskSetup.ScenePath);

            var clock = FindIn<NightClock>(scene);
            if (clock == null) throw new System.InvalidOperationException("The scene has no NightClock.");
            var stove = FindIn<WoodStove>(scene);
            if (stove == null) Debug.LogWarning("[Forest] No WoodStove: run Set Up Stove Task first, or the frost won't come.");

            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName)) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            // snow: its own child, since the particle system follows the player around
            var snowGo = new GameObject("Snowfall");
            snowGo.transform.SetParent(root.transform, false);
            var snow = snowGo.AddComponent<Snowfall>();
            snow.clock = clock;
            snow.ambience = FindIn<AmbienceDirector>(scene);
            snow.flakeMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Atmosphere/Materials/M_BreathPuff.mat");
            if (snow.flakeMaterial == null) Debug.LogWarning("[Forest] M_BreathPuff not found: give Snowfall a flake material.");

            var lights = root.AddComponent<DistantLights>();
            lights.clock = clock;
            lights.insanity = FindIn<InsanityMeter>(scene);
            lights.glowMaterial = SetupUtil.MakeMaterial("M_DistantGlow", "SomethingIsCalling/DistantGlow", null);

            var frost = root.AddComponent<CabFrost>();
            frost.stove = stove;
            frost.clock = clock;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Forest] Forest events set up. DistantLights has test items on its context menu.");
        }

        static T FindIn<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).FirstOrDefault();
    }
}
