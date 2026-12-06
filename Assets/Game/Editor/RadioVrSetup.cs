using System.Linq;
using LookoutTower;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Makes the radio task work with the scene's VR rig (<c>Player (VR Rig)</c>, the XR Interaction Toolkit starter
    /// rig): the microphone, the firewood log, the ice mallet and the generator's starter handle become
    /// <see cref="XRGrabInteractable"/>s and the logbook buttons and reply rows can be poked. Run after the other "Set Up ..." items (<b>Set Up Radio Task</b> rebuilds the buttons). Safe to run again.
    /// </summary>
    public static class RadioVrSetup
    {
        [MenuItem("Tools/Something Is Calling/Set Up VR")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = SceneManager.GetActiveScene().path == RadioTaskSetup.ScenePath
                ? SceneManager.GetActiveScene() : EditorSceneManager.OpenScene(RadioTaskSetup.ScenePath);

            var mode = Find<PlayerModeSwitch>(scene);
            if (mode == null || mode.xrRig == null)
                throw new System.InvalidOperationException("The scene has no VR rig on Player Mode.");

            MakeGrabbable(Find<RadioHandset>(scene));
            MakeLogGrabbable();
            // generator task (if it's been set up): the ice mallet, and the starter handle, which follows the hand itself
            MakeGrabbable(Find<IceMallet>(scene));
            // night: the binoculars (raised to the eyes to look through them)
            MakeGrabbable(Find<Binoculars>(scene));
            var starter = Find<StarterCord>(scene);
            if (starter != null) MakeGrabbable(starter.gameObject, starter.GrabStarted, starter.GrabEnded, false, followHand: false);
            // the reply rows stand upright, facing the player: the finger pushes into them
            foreach (var row in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ReplyButton>(true)))
                MakePokeable(row.gameObject, row.Press, PokeAxis.Z);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Radio] VR set up.");
        }

        static void MakeGrabbable(HeldItem item)
        {
            if (item != null) MakeGrabbable(item.gameObject, item.GrabStarted, item.GrabEnded, false);
        }

        /// <summary>The firewood log prefab gets the same grab.</summary>
        static void MakeLogGrabbable()
        {
            var root = PrefabUtility.LoadPrefabContents(StoveTaskSetup.LogPrefabPath);
            try
            {
                MakeGrabbable(root.GetComponent<FirewoodLog>());
                PrefabUtility.SaveAsPrefabAsset(root, StoveTaskSetup.LogPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Grip picks it up: an <see cref="XRGrabInteractable"/> that calls <paramref name="started"/> and
        /// <paramref name="ended"/>. Kinematic unless <paramref name="thrown"/> (then it's a physics object that can be
        /// thrown).
        /// </summary>
        internal static XRGrabInteractable MakeGrabbable(GameObject go, UnityAction started, UnityAction ended, bool thrown,
            bool followHand = true)
        {
            var body = go.GetComponent<Rigidbody>();
            if (body == null) body = go.AddComponent<Rigidbody>();
            if (!thrown)
            {
                body.useGravity = false;
                body.isKinematic = true;
            }
            var grab = go.GetComponent<XRGrabInteractable>();
            if (grab == null) grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = thrown ? XRBaseInteractable.MovementType.VelocityTracking : XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = thrown;
            grab.useDynamicAttach = true;      // held where the hand closed on it
            grab.trackPosition = followHand;
            grab.trackRotation = followHand;
            Wire(grab.selectEntered, started);
            Wire(grab.selectExited, ended);
            EditorUtility.SetDirty(grab);
            return grab;
        }

        /// <summary>Pushing it with a finger (or the controller's poke point) along <paramref name="axis"/> presses it.</summary>
        static void MakePokeable(GameObject go, UnityAction press, PokeAxis axis)
        {
            var simple = go.GetComponent<XRSimpleInteractable>();
            if (simple == null) simple = go.AddComponent<XRSimpleInteractable>();
            var filter = go.GetComponent<XRPokeFilter>();
            if (filter == null) filter = go.AddComponent<XRPokeFilter>();
            filter.pokeInteractable = simple;
            var poke = filter.pokeConfiguration.Value;
            poke.pokeDirection = axis;
            poke.enablePokeAngleThreshold = true;
            poke.pokeAngleThreshold = 60f;
            poke.interactionDepthOffset = 0f;
            Wire(simple.selectEntered, press);
            EditorUtility.SetDirty(filter);
            EditorUtility.SetDirty(simple);
        }

        /// <summary>Replaces the event's persistent listeners with one call (so running again adds nothing).</summary>
        static void Wire(UnityEventBase evt, UnityAction call)
        {
            for (int i = evt.GetPersistentEventCount() - 1; i >= 0; i--) UnityEventTools.RemovePersistentListener(evt, i);
            UnityEventTools.AddVoidPersistentListener(evt, call);
        }

        internal static T Find<T>(Scene scene) where T : Component
            => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).FirstOrDefault();
    }
}
