using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using LookoutTower;
using UnityEngine;
using UnityEngine.SceneManagement;
using static SomethingIsCalling.EditorTools.RadioVrSetup;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Puts the scripted night into the scene: imports <c>RadioScript.md</c> and builds the "NightTask" object with the
    /// <see cref="NightDirector"/> and the <see cref="EchoPool"/>, and fits the tower to Ruth's calls (see
    /// <see cref="NightWorldSetup"/>: the wood by the door, the missing plank, the trapdoor bolt, the flashlight
    /// battery, the stalker on the stairs). Run after Set Up Radio Task, Stove Task and Generator
    /// Task, and before Set Up VR. Safe to run again: "NightTask" is rebuilt.
    /// </summary>
    public static class NightSetup
    {
        const string RootName = "NightTask";

        [MenuItem("Tools/Something Is Calling/Set Up Night")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var night = RadioScriptImporter.Run();
            NightWorldSetup.SetUpTower();
            var scene = SceneManager.GetActiveScene().path == RadioTaskSetup.ScenePath
                ? SceneManager.GetActiveScene() : EditorSceneManager.OpenScene(RadioTaskSetup.ScenePath);

            var radio = Find<RadioController>(scene);
            var clock = Find<NightClock>(scene);
            if (radio == null) throw new System.InvalidOperationException("Run Set Up Radio Task first: there's no radio.");
            if (clock == null) throw new System.InvalidOperationException("The scene has no NightClock.");

            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName)) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            var director = root.AddComponent<NightDirector>();
            director.script = night;
            director.radio = radio;
            director.clock = clock;
            director.sweep = Find<SweepTask>(scene);
            director.generator = Find<Generator>(scene);
            var pool = root.AddComponent<EchoPool>();
            pool.director = director;
            pool.radio = radio;
            var textMaterial = AssetDatabase.LoadAssetAtPath<Material>(SetupUtil.MaterialDir + "/M_WorldText.mat");
            NightWorldSetup.SetUpScene(scene, root.transform, director, pool, textMaterial);
            // what the Echo puts out where its fakes send the player to look
            RadioTaskSetup.BuildEchoSightings(scene, Find<Echo>(scene));

            // how it ends: dawn, breakdown or caught, and the card with the restart
            var outcome = root.AddComponent<NightOutcome>();
            outcome.director = director;
            outcome.pool = pool;
            outcome.radio = radio;
            outcome.echo = Find<Echo>(scene);
            var trapdoor = Find<TrapdoorLock>(scene);
            outcome.trapdoor = trapdoor != null && trapdoor.trapdoor != null ? trapdoor.trapdoor.transform : null;
            outcome.knock = SoundCue.Of(SetupUtil.Clip("door_close"), 0f, 0.3f, 1f, 0.55f);
            outcome.staticClip = SetupUtil.Clip("radio_interference");
            outcome.curtainMaterial = SetupUtil.MakeMaterial("M_Curtain", "SomethingIsCalling/Curtain", null);
            outcome.textMaterial = textMaterial;

            // the title card the game opens on (time stands still until the player begins)
            var start = root.GetComponent<StartScreen>();
            if (start == null) start = root.AddComponent<StartScreen>();
            start.curtainMaterial = outcome.curtainMaterial;
            start.textMaterial = textMaterial;
            start.modeSwitch = Find<PlayerModeSwitch>(scene);

            // the player's own lines, the hallucinations and the jumpscare (Set Up Cab Extras does the rest)
            CabExtrasSetup.WireNight(scene, root, outcome, textMaterial);

            // the night starts after Ruth's briefing, not with the scene
            clock.runOnStart = false;
            EditorUtility.SetDirty(clock);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Night] Night set up.");
        }
    }
}
