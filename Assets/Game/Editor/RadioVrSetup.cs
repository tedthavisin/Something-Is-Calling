using System.Linq;
using LookoutTower;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Climbing;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Makes the radio task work with the scene's VR rig (<c>Player (VR Rig)</c>, the XR Interaction Toolkit starter
    /// rig): it stops the player walking through walls (<see cref="VrBodyGuard"/>), gives the teleport ray floors to land on, limits moving to teleport and snap turns, and the microphone, the firewood log, the ice mallet and the generator's starter handle become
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

            // keeps real-life walking from going through walls and railings
            if (mode.xrRig.GetComponent<VrBodyGuard>() == null) mode.xrRig.AddComponent<VrBodyGuard>();
            // wide enough not to drop through the missing plank (a 0.25 m gap; the starter rig's capsule is 0.2 m across)
            var body = mode.xrRig.GetComponent<CharacterController>();
            if (body != null && body.radius < 0.2f)
            {
                body.radius = 0.2f;
                EditorUtility.SetDirty(body);
            }
            // a stick click crouches (the stairs show through the missing plank only from low down)
            if (mode.xrRig.GetComponent<VREyeHeight>() != null && mode.xrRig.GetComponent<VrCrouch>() == null) mode.xrRig.AddComponent<VrCrouch>();
            // gloved hands instead of the controller models
            MakeHands(mode.xrRig);
            // moving is teleport and snap turn only; replies are picked by pointing from across the cab
            TeleportAndSnapTurnOnly(mode.xrRig);
            var worldText = AssetDatabase.LoadAssetAtPath<Material>(WorldTextPath);
            foreach (var bridge in mode.xrRig.GetComponentsInChildren<XRInteractBridge>(true))
            {
                bridge.reach = Mathf.Max(bridge.reach, 6f);
                // "Open door" beside what a controller points at
                bridge.promptMaterial = worldText;
                EditorUtility.SetDirty(bridge);
            }
            // the left menu button: snap-turn angle and a height reset
            var comfort = mode.xrRig.GetComponent<VrComfortMenu>();
            if (comfort == null) comfort = mode.xrRig.AddComponent<VrComfortMenu>();
            comfort.snapTurn = mode.xrRig.GetComponentInChildren<SnapTurnProvider>(true);
            comfort.eyes = mode.xrRig.GetComponent<VREyeHeight>();
            comfort.textMaterial = worldText;
            EditorUtility.SetDirty(comfort);

            // a far grab (pointing from across the cab) pulls the thing into the hand instead of holding it out at the
            // end of the ray
            foreach (var hand in mode.xrRig.GetComponentsInChildren<NearFarInteractor>(true))
            {
                hand.farAttachMode = InteractorFarAttachMode.Near;
                EditorUtility.SetDirty(hand);
            }

            // the microphone hangs on its cord: grabbed from afar it stays where it is rather than flying to the hand
            Tethered(MakeGrabbable(Find<RadioHandset>(scene)));
            MakeLogGrabbable();
            // generator task (if it's been set up): the ice mallet, and the starter handle, which follows the hand itself
            var mallet = Find<IceMallet>(scene);
            MakeGrabbable(mallet);
            ToolBeltSetup.SetUpMalletGrip(mallet);      // held upright by its handle
            // night: the binoculars (raised to the eyes to look through them)
            var binoculars = Find<Binoculars>(scene);
            MakeGrabbable(binoculars);
            ToolBeltSetup.SetUpBinocularGrip(binoculars);   // held level, eyepieces towards the player
            var starter = Find<StarterCord>(scene);
            if (starter != null) Tethered(MakeGrabbable(starter.gameObject, starter.GrabStarted, starter.GrabEnded, false, followHand: false));
            // the reply rows stand upright, facing the player: the finger pushes into them
            foreach (var row in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ReplyButton>(true)))
                MakePokeable(row.gameObject, row.Press, PokeAxis.Z);

            MakeTeleportFloors(scene);
            // a belt with a holster on each hip: the flashlight's and the mallet's
            ToolBeltSetup.SetUpToolBelt(mode.xrRig, Find<Flashlight>(scene), mallet);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Radio] VR set up.");
        }

        /// <summary>
        /// Teleport (stick forward, either hand) and snap turns (stick left or right) are the only ways to move: the
        /// starter rig's smooth movement, smooth turning, grab-to-move and jump are switched off. Walking in the room
        /// still works (<see cref="VrBodyGuard"/> keeps it out of walls).
        /// </summary>
        static void TeleportAndSnapTurnOnly(GameObject rig)
        {
            foreach (var hand in rig.GetComponentsInChildren<ControllerInputActionManager>(true))
            {
                var so = new SerializedObject(hand);
                so.FindProperty("m_SmoothMotionEnabled").boolValue = false;
                so.FindProperty("m_SmoothTurnEnabled").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var provider in rig.GetComponentsInChildren<LocomotionProvider>(true))
            {
                bool keep = provider is SnapTurnProvider || provider is TeleportationProvider
                            || provider is GravityProvider || provider is ClimbProvider;
                if (provider.enabled == keep) continue;
                provider.enabled = keep;
                EditorUtility.SetDirty(provider);
            }
        }

        const string WorldTextPath = "Assets/Game/Materials/M_WorldText.mat";
        const string GloveMaterialPath = "Assets/LookoutTower/Materials/M_WorkGlove.mat";
        const string HandModelPath = "Packages/com.meta.xr.sdk.core/Meshes/HandTracking/OpenXR{0}Hand.fbx";

        /// <summary>
        /// Puts a <see cref="VrHand"/> on each controller: a work-gloved hand (the Meta XR Core SDK's OpenXR hand
        /// model) that hides the controller model and carries the poke point on its index fingertip.
        /// </summary>
        static void MakeHands(GameObject rig)
        {
            var glove = AssetDatabase.LoadAssetAtPath<Material>(GloveMaterialPath);
            if (glove == null)
            {
                glove = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_WorkGlove" };
                glove.SetColor("_BaseColor", new Color(0.33f, 0.23f, 0.15f));   // worn tan leather
                glove.SetFloat("_Smoothness", 0.28f);
                AssetDatabase.CreateAsset(glove, GloveMaterialPath);
            }
            foreach (var side in new[] { "Left", "Right" })
            {
                var controller = rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == side + " Controller");
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(string.Format(HandModelPath, side));
                if (controller == null || model == null)
                {
                    Debug.LogWarning($"[Radio] No {side.ToLower()} controller or hand model; skipped its hand.");
                    continue;
                }
                var hand = controller.GetComponent<VrHand>();
                if (hand == null) hand = controller.gameObject.AddComponent<VrHand>();
                hand.handModel = model;
                hand.rightHand = side == "Right";
                hand.material = glove;
                hand.controllerVisual = controller.Cast<Transform>().FirstOrDefault(t => t.name == side + " Controller Visual")?.gameObject;
                hand.pokePoint = controller.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Poke Point");
                EditorUtility.SetDirty(hand);

                // The teleport arc starts from a stabilized copy of its target. The starter rig aims it with the poke point,
                // which the hand moves onto the index fingertip: the arc then follows the finger (off to the side, and
                // moving as the trigger curls it). Aim it with the controller itself.
                var origin = rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == side + " Controller Teleport Stabilized Origin");
                var stabilizer = origin != null ? origin.GetComponent<XRTransformStabilizer>() : null;
                if (stabilizer != null)
                {
                    stabilizer.targetTransform = controller;
                    EditorUtility.SetDirty(stabilizer);
                }
            }
        }

        const string TeleportFloorsName = "VR Teleport Floors";

        /// <summary>
        /// The rig's teleport rays (thumbstick forward) land on the tower's floors and the forest ground: its level,
        /// upward-facing surfaces only, so not on walls, and only where there's floor under the whole of the player's
        /// feet and room for their body (<see cref="StandableTeleportArea"/>), so not on the railing tops or the window
        /// sills. Props, doors and the trapdoor are separate colliders and aren't listed, so the ray stops at them
        /// without a target.
        /// </summary>
        static void MakeTeleportFloors(Scene scene)
        {
            var floors = scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Collider>(true))
                .Where(c => (c is MeshCollider && c.name == "Colliders")
                            || c is TerrainCollider)
                .ToList();
            if (floors.Count == 0) { Debug.LogWarning("[Radio] No tower or terrain colliders to teleport onto."); return; }

            var go = scene.GetRootGameObjects().FirstOrDefault(g => g.name == TeleportFloorsName);
            if (go == null)
            {
                go = new GameObject(TeleportFloorsName);
                SceneManager.MoveGameObjectToScene(go, scene);
            }
            // only where someone could stand: not the railing tops, the window sills or other narrow ledges
            var plain = go.GetComponent<TeleportationArea>();
            if (plain != null && !(plain is StandableTeleportArea)) Object.DestroyImmediate(plain);
            var area = go.GetComponent<StandableTeleportArea>();
            if (area == null) area = go.AddComponent<StandableTeleportArea>();
            area.colliders.Clear();
            area.colliders.AddRange(floors);
            area.interactionLayers = InteractionLayerMask.GetMask("Teleport");
            area.filterSelectionByHitNormal = true;
            area.upNormalToleranceDegrees = 30f;
            area.matchOrientation = MatchOrientation.WorldSpaceUp;
            EditorUtility.SetDirty(area);

            MakeRoofBlocker(scene);
        }

        const string RoofBlockerName = "VR Roof Blocker";

        /// <summary>
        /// The tower's collision mesh has no roof: a teleport arc thrown upward went through it and came down on the top
        /// of the cab walls, or on the ledges above the windows. A solid slab from just over the window tops to the roof's
        /// skin stops the arc there (it isn't a teleport floor, so the arc shows no target). It's 2.35 m over the floor,
        /// above anyone's head.
        /// </summary>
        static void MakeRoofBlocker(Scene scene)
        {
            var roof = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true))
                .FirstOrDefault(r => r.name == "Cab_Roof");
            var shell = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true))
                .FirstOrDefault(r => r.name == "Cab_Shell");
            if (roof == null || shell == null) { Debug.LogWarning("[Radio] No cab roof to block teleports on."); return; }

            var go = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RoofBlockerName);
            if (go == null)
            {
                go = new GameObject(RoofBlockerName);
                SceneManager.MoveGameObjectToScene(go, scene);
            }
            go.isStatic = true;
            go.layer = 0;
            // from just over the window tops (0.45 m under the top of the walls) to 0.3 m over the walls, as wide as the eaves
            var wallTop = shell.bounds.max.y;
            float bottom = wallTop - 0.5f, top = wallTop + 0.3f;
            var r = roof.bounds;
            go.transform.SetPositionAndRotation(new Vector3(r.center.x, (bottom + top) * 0.5f, r.center.z), Quaternion.identity);
            go.transform.localScale = Vector3.one;
            var box = go.GetComponent<BoxCollider>();
            if (box == null) box = go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(r.size.x, top - bottom, r.size.z);
            EditorUtility.SetDirty(go);
        }

        static XRGrabInteractable MakeGrabbable(HeldItem item)
            => item != null ? MakeGrabbable(item.gameObject, item.GrabStarted, item.GrabEnded, false) : null;

        /// <summary>On a cord or a pull rope: a far grab holds it where the ray met it instead of pulling it to the hand.</summary>
        static void Tethered(XRGrabInteractable grab)
        {
            if (grab == null) return;
            grab.farAttachMode = InteractableFarAttachMode.Far;
            EditorUtility.SetDirty(grab);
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
            grab.farAttachMode = InteractableFarAttachMode.DeferToInteractor;   // comes to the hand (see Run)
            grab.snapToColliderVolume = true;  // held by its nearest edge, not at arm's length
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
