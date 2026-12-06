using System.Collections.Generic;
using System.Linq;
using LookoutTower;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static SomethingIsCalling.EditorTools.SetupUtil;
using static SomethingIsCalling.EditorTools.RadioVrSetup;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Builds the radio into Prop_Radio and the open forest scene: the microphone, the reply panel above the radio, and
    /// the anomalies out in the valley that Ruth's reports put out. The calls themselves come from
    /// <see cref="NightSetup"/>. Safe to run again: the prefab parts are found and updated, the scene's "RadioTask"
    /// object is rebuilt (edits made inside it are replaced), and existing material assets are kept.
    /// </summary>
    public static class RadioTaskSetup
    {
        public const string ScenePath = "Assets/LookoutTower/Scenes/LookoutTower_ForestClearing.unity";
        const string RadioPrefab = "Assets/LookoutTower/Prefabs/Props/Prop_Radio.prefab";
        const string ChairPrefab = "Assets/LookoutTower/Prefabs/Props/Prop_Chair.prefab";
        const string ModelPath = "Assets/Game/Models/RadioParts.fbx";
        public const string RootName = "RadioTask";

        // Positions copied from SourceArt/build_radio.py, in Blender axes (x, y, z up) relative to the radio.
        const float BaseYaw = 4f;
        static readonly Vector3 Cradle = FromBlender(-0.045f, -0.208f, 0.11f);
        static readonly Vector3 CordJack = FromBlender(-0.134f, -0.052f, 0.04f);
        static readonly Vector3 SpeakerAt = FromBlender(-0.132f, 0.112f, 0.118f);

        static Vector3 FromBlender(float x, float y, float z) => Quaternion.Euler(0f, BaseYaw, 0f) * new Vector3(x, z, y);

        [MenuItem("Tools/Something Is Calling/Set Up Radio Task")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(NightModelPath, ImportAssetOptions.ForceSynchronousImport);
            var textMaterial = MakeMaterial("M_WorldText", "SomethingIsCalling/WorldText", null);
            SetUpRadioPrefab(textMaterial);
            FitChairColliders();
            var scene = SceneManager.GetActiveScene().path == ScenePath
                ? SceneManager.GetActiveScene() : EditorSceneManager.OpenScene(ScenePath);
            SetUpScene(scene, textMaterial);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Radio] Radio task set up.");
        }

        // ------------------------------------------------------------------ prefab
        static void SetUpRadioPrefab(Material textMaterial)
        {
            var root = PrefabUtility.LoadPrefabContents(RadioPrefab);
            try
            {
                var body = root.transform.Find("Radio").gameObject;
                UseModel(body, ModelPath, "RadioBase");
                var bodyBounds = body.GetComponent<MeshFilter>().sharedMesh.bounds;
                var box = Get<BoxCollider>(root);
                box.center = bodyBounds.center;
                box.size = bodyBounds.size;

                var mic = Child(root.transform, "Handset");
                mic.localPosition = Cradle;
                mic.localRotation = Quaternion.Euler(0f, BaseYaw, 0f);
                UseModel(mic.gameObject, ModelPath, "RadioHandset");
                var micBounds = mic.GetComponent<MeshFilter>().sharedMesh.bounds;
                var micBox = Get<BoxCollider>(mic.gameObject);
                micBox.center = micBounds.center;
                micBox.size = micBounds.size;

                var socket = Child(mic, "CordSocket");
                socket.localPosition = new Vector3(0f, -0.072f, 0f);
                var jack = Child(root.transform, "CordJack");
                jack.localPosition = CordJack;
                jack.localRotation = Quaternion.LookRotation(Quaternion.Euler(0f, BaseYaw, 0f) * Vector3.left);

                var cord = Get<LineRenderer>(Child(root.transform, "Cord").gameObject);
                cord.useWorldSpace = true;
                cord.positionCount = 20;
                cord.widthMultiplier = 0.008f;
                cord.numCapVertices = 2;
                cord.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                cord.sharedMaterial = LookoutMaterial("M_PlasticBlack");

                var speaker = Child(root.transform, "Speaker");
                speaker.localPosition = SpeakerAt;
                var sources = speaker.GetComponents<AudioSource>().ToList();
                while (sources.Count < 2) sources.Add(speaker.gameObject.AddComponent<AudioSource>());
                foreach (var s in sources)
                {
                    s.playOnAwake = false;
                    s.spatialBlend = 1f;
                    s.minDistance = 0.8f;
                    s.maxDistance = 14f;
                    s.dopplerLevel = 0f;
                }
                sources[0].loop = false;
                sources[0].volume = 1f;
                sources[1].loop = true;
                sources[1].volume = 0.12f;
                sources[1].clip = Clip("radio_interference");

                var caption = Label(root.transform, "Caption", textMaterial, 0.0034f, new Color(0.95f, 0.85f, 0.6f));
                caption.transform.localPosition = new Vector3(-0.05f, 0.4f, 0f);
                caption.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                caption.text = "";

                var controller = Get<RadioController>(root);
                var handset = Get<RadioHandset>(mic.gameObject);
                handset.radio = controller;
                handset.cordJack = jack;
                handset.cordSocket = socket;
                handset.cord = cord;
                handset.voiceSource = sources[0];
                handset.staticSource = sources[1];
                handset.captionText = caption;
                handset.keyUp = SoundCue.Of(Clip("ratchet_slow"), 0f, 0.05f, 0.35f, 1.8f);
                handset.lift = SoundCue.Of(Clip("ratchet_slow"), 0f, 0.12f, 0.5f, 1.3f);
                handset.putBack = SoundCue.Of(Clip("ratchet_slow"), 0f, 0.12f, 0.5f, 0.8f);
                Get<RadioCradle>(root).handset = handset;

                // draw the cord in its resting shape, so it looks right in edit mode too
                typeof(RadioHandset).GetMethod("DrawCord", System.Reflection.BindingFlags.Instance
                    | System.Reflection.BindingFlags.NonPublic).Invoke(handset, null);
                cord.useWorldSpace = true;

                PrefabUtility.SaveAsPrefabAsset(root, RadioPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // The desk chair came with one box up to the top of its back, which swallowed E on the logbook behind it.
        // Split it into the seat and the back.
        static void FitChairColliders()
        {
            var root = PrefabUtility.LoadPrefabContents(ChairPrefab);
            try
            {
                var boxes = root.GetComponents<BoxCollider>();
                if (boxes.Length != 1) return;      // already split, or changed by hand
                const float seatTop = 0.5f;
                Bounds? back = null;
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
                    foreach (var vertex in filter.sharedMesh.vertices)
                    {
                        var p = root.transform.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                        if (p.y <= seatTop + 0.05f) continue;
                        if (back == null) back = new Bounds(p, Vector3.zero);
                        else { var b = back.Value; b.Encapsulate(p); back = b; }
                    }
                if (back == null) return;
                var seat = boxes[0];
                float bottom = seat.center.y - seat.size.y * 0.5f;
                seat.center = new Vector3(seat.center.x, (bottom + seatTop) * 0.5f, seat.center.z);
                seat.size = new Vector3(seat.size.x, seatTop - bottom, seat.size.z);
                var upper = back.Value;
                upper.SetMinMax(new Vector3(upper.min.x, seatTop, upper.min.z), upper.max);
                var backBox = root.AddComponent<BoxCollider>();
                backBox.center = upper.center;
                backBox.size = upper.size;
                PrefabUtility.SaveAsPrefabAsset(root, ChairPrefab);
                Debug.Log($"[Radio] Chair back collider: centre {upper.center}, size {upper.size}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------------ scene
        static void SetUpScene(Scene scene, Material textMaterial)
        {
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName)) Object.DestroyImmediate(old);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var cab = all.First(t => t.name == "CabCentre");
            var controller = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RadioController>(true)).First();
            float floor = cab.root.position.y + 30.5f;

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            root.AddComponent<TaskInsanityFeed>();
            var haptics = root.AddComponent<RadioHaptics>();
            haptics.radio = controller;

            var labels = Child(root.transform, "Compass Labels").gameObject.AddComponent<CompassLabels>();
            labels.cabCentre = cab;
            labels.floorHeight = floor;
            labels.textMaterial = textMaterial;

            var sweep = root.AddComponent<SweepTask>();
            sweep.cabCentre = cab;
            var detector = root.AddComponent<SightingDetector>();
            detector.sweep = sweep;
            detector.cabCentre = cab;
            detector.floorHeight = floor;
            detector.wallCheckDistance = 14f;
            var targets = Child(root.transform, "Targets");
            // one on each side; Ruth's reports put them out one at a time
            sweep.targets = new List<SightingTarget>
            {
                Target(targets, cab, floor, "campfire_n", 0f, BuildCampfire),
                Target(targets, cab, floor, "smoke_e", 90f, BuildSmoke),
                Target(targets, cab, floor, "flare_s", 180f, BuildFlare),
                Target(targets, cab, floor, "figure_w", 270f, BuildFigure),
            };

            BuildReplyPanel(root.transform, controller, haptics, textMaterial);
        }

        // ------------------------------------------------------------------ reply panel
        /// <summary>Above the radio, facing the chair: a line saying how to answer, the time left, and three rows.</summary>
        static void BuildReplyPanel(Transform root, RadioController controller, RadioHaptics haptics, Material textMaterial)
        {
            var radio = controller.transform;
            var panelRoot = Child(root, "Reply Panel");
            // the radio's caption faces along its +X; the panel stands above it, facing the same way
            panelRoot.SetPositionAndRotation(radio.TransformPoint(new Vector3(-0.06f, 0.56f, 0f)),
                radio.rotation * Quaternion.Euler(0f, 90f, 0f));
            var panel = panelRoot.gameObject.AddComponent<ReplyPanel>();
            panel.radio = controller;
            panel.haptics = haptics;
            panel.picked = SoundCue.Of(Clip("ratchet_slow"), 0f, 0.06f, 0.4f, 1.5f);
            panel.refused = SoundCue.Of(Clip("ratchet_slow"), 0f, 0.1f, 0.35f, 0.6f);
            // the console stays up between calls; the header, timer and rows only show while replies are offered
            NightPart(panelRoot, "Console", "ReplyConsole", Vector3.zero);
            var body = Child(panelRoot, "Body");
            panel.body = body.gameObject;

            panel.header = Label(body, "Header", textMaterial, 0.0024f, new Color(0.95f, 0.85f, 0.6f));
            panel.header.transform.localPosition = new Vector3(0f, 0.19f, 0f);
            panel.header.text = "Lift the microphone to answer";

            panel.timerBar = NightPart(body, "Time Left", "ReplyTimerBar", new Vector3(0f, 0.165f, 0f), false);

            panel.rows = new ReplyButton[3];
            for (int i = 0; i < 3; i++)
            {
                var row = Child(body, "Reply " + (i + 1));
                row.localPosition = new Vector3(0f, 0.12f - i * 0.058f, 0f);
                var box = row.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0f, 0.004f);
                box.size = new Vector3(0.4f, 0.052f, 0.016f);

                var cap = Child(row, "Cap");
                NightPart(cap, "Key", "ReplyKey", new Vector3(0f, 0f, 0.004f));

                var text = Label(cap, "Text", textMaterial, 0.0021f, new Color(0.95f, 0.9f, 0.75f));
                text.anchor = TextAnchor.MiddleLeft;
                text.alignment = TextAlignment.Left;
                text.transform.localPosition = new Vector3(-0.19f, 0f, -0.001f);
                text.text = $"{i + 1}  ...";

                var button = row.gameObject.AddComponent<ReplyButton>();
                button.panel = panel;
                button.label = text;
                button.cap = cap;
                panel.rows[i] = button;
            }
            body.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ targets
        delegate float Builder(Transform visual);   // returns the height of the aim point

        static SightingTarget Target(Transform parent, Transform cab, float floor, string id, float bearing, Builder build)
        {
            var t = Child(parent, "Target " + id);
            var visual = Child(t, "Visual");
            float aimHeight = build(visual);
            var aim = Child(t, "Aim");
            aim.localPosition = new Vector3(0f, aimHeight, 0f);
            t.position = FindClearSpot(cab.position, floor, bearing, aimHeight, id);
            // face the tower
            var toTower = cab.position - t.position;
            toTower.y = 0f;
            t.rotation = Quaternion.LookRotation(toTower);
            var target = t.gameObject.AddComponent<SightingTarget>();
            target.id = id;
            target.aimPoint = aim;
            target.visual = visual.gameObject;
            visual.gameObject.SetActive(false);
            return target;
        }

        // Half the cab's width (SightingDetector.cabHalfWidth): hits on the tower further in than this are the cab's own
        // things standing on its floor (the stove, the table), which a player leans past.
        const float CabHalf = 3.7f;

        /// <summary>
        /// Tries spots around the bearing, farthest first, and keeps the one most easily seen through the binoculars:
        /// from the catwalk railing, and from inside the cab at the window. A sight line is blocked by the trees, by the
        /// tower as it's drawn (rails, posts, deck, sill: its meshes, not its solid collision) and by the ground.
        /// Spots nearer than <paramref name="avoidRadius"/> to any of <paramref name="avoid"/> are skipped.
        /// </summary>
        static Vector3 FindClearSpot(Vector3 cab, float floor, float bearing, float aimHeight, string id, float[] offsets = null,
            int windowNeed = 12, IList<Vector3> avoid = null, float avoidRadius = 12f)
        {
            var occluders = Occluders(cab);
            var temporary = new Dictionary<MeshRenderer, MeshCollider>();
            Vector3 best = Vector3.zero;
            int bestScore = -1, bestRail = 0, bestWindow = 0;
            const int Lines = 15;
            try
            {
                foreach (float distance in new[] { 70f, 62f, 55f, 48f, 40f, 36f, 32f })
                foreach (float offset in offsets ?? new[] { 0f, 5f, -5f, 10f, -10f, 15f, -15f, 20f, -20f })
                {
                    var spot = cab + Quaternion.Euler(0f, bearing + offset, 0f) * Vector3.forward * distance;
                    if (avoid != null && avoid.Any(a => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(spot.x, spot.z)) < avoidRadius)) continue;
                    var terrain = Terrain.activeTerrain;
                    spot.y = terrain != null ? terrain.SampleHeight(spot) + terrain.transform.position.y : 0f;
                    var aim = spot + Vector3.up * aimHeight;
                    // eyes along the catwalk rail on that side of the tower, and just inside the window
                    var forward = Quaternion.Euler(0f, Mathf.Round(bearing / 90f) * 90f, 0f) * Vector3.forward;
                    var side = Vector3.Cross(Vector3.up, forward);
                    int rail = 0, window = 0;
                    foreach (float along in new[] { -3f, -1.5f, 0f, 1.5f, 3f })
                    foreach (var point in new[] { aim, aim + Vector3.up * 0.5f, aim - Vector3.up * 0.5f })
                    {
                        var railEye = cab + forward * 4.5f + side * along;
                        railEye.y = floor + 1.6f;
                        if (!Blocked(railEye, point, occluders, temporary, cab, floor)) rail++;
                        var windowEye = cab + forward * (CabHalf - 0.4f) + side * along * 0.8f;
                        windowEye.y = floor + 1.6f;
                        if (!Blocked(windowEye, point, occluders, temporary, cab, floor)) window++;
                    }
                    int score = rail * 2 + window;
                    if (score > bestScore) { bestScore = score; best = spot; bestRail = rail; bestWindow = window; }
                    if (rail == Lines && window >= windowNeed) goto done;
                }
                done:;
            }
            finally
            {
                foreach (var collider in temporary.Values) Object.DestroyImmediate(collider);
            }
            bool fine = bestRail == Lines && bestWindow >= windowNeed;
            float down = Mathf.Atan2(floor + 1.6f - best.y, Vector2.Distance(new Vector2(cab.x, cab.z), new Vector2(best.x, best.z))) * Mathf.Rad2Deg;
            var message = $"[Radio] Target {id} at {best} ({Vector3.Distance(cab, best):0} m, {down:0} degrees down): " +
                          $"{bestRail}/{Lines} sight lines clear from the railing, {bestWindow}/{Lines} from the window." +
                          (fine ? "" : " Hard to see: move it by hand, or clear some trees.");
            if (fine) Debug.Log(message); else Debug.LogWarning(message);
            return best;
        }

        /// <summary>
        /// The highest stair waypoint someone on the platform can actually see (between the treads, past the deck), and
        /// from where. Tries eyes over the whole platform, standing and crouched, and prefers the catwalk to the cab.
        /// </summary>
        static int StairsSpot(StairStalker stalker, Vector3 cab, float floor, out Vector3 bestEye)
        {
            var occluders = Occluders(cab);
            var temporary = new Dictionary<MeshRenderer, MeshCollider>();
            var eyes = new List<Vector3>();
            for (float x = -4.8f; x <= 4.81f; x += 0.4f)
            for (float z = -4.8f; z <= 4.81f; z += 0.4f)
                foreach (float h in new[] { 1.6f, 0.7f })
                    eyes.Add(new Vector3(cab.x + x, floor + h, cab.z + z));
            // the catwalk first
            eyes = eyes.OrderByDescending(e => Mathf.Max(Mathf.Abs(e.x - cab.x), Mathf.Abs(e.z - cab.z)) > CabHalf).ToList();
            bestEye = cab + Vector3.up * 1.6f;
            try
            {
                int top = stalker.path.Length - 2;
                for (int i = top; i >= Mathf.Max(0, top - 10); i--)
                {
                    var p = stalker.path[i].position;
                    foreach (var eye in eyes)
                    {
                        if (Blocked(eye, p + Vector3.up * 1.2f, occluders, temporary, cab, floor)) continue;
                        if (Blocked(eye, p + Vector3.up * 0.6f, occluders, temporary, cab, floor)) continue;
                        bestEye = eye;
                        Debug.Log($"[Echo] Stairs sign on waypoint {i} of {stalker.path.Length} ({floor - p.y:0.0} m below the cab floor), " +
                                  $"seen from {eye - cab} (cab-relative).");
                        return i;
                    }
                }
            }
            finally
            {
                foreach (var collider in temporary.Values) Object.DestroyImmediate(collider);
            }
            Debug.LogWarning("[Echo] No stair waypoint can be seen from the platform; the stairs sign goes under the hatch.");
            return stalker.path.Length - 2;
        }

        /// <summary>What can hide a target: the trees, and the tower's own meshes (not the cab's glass or its fog).</summary>
        static List<MeshRenderer> Occluders(Vector3 cab)
        {
            var renderers = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false))
                .Where(r => !r.name.Contains("LOD1") && !r.name.Contains("LOD2"))
                .ToList();
            var tower = renderers.Where(r => !IsTree(r.transform)
                                             && r.GetComponentInParent<CabWindow>() == null
                                             && r.GetComponentInParent<SightingTarget>() == null
                                             && r.GetComponentInParent<EchoSightings>() == null
                                             && Vector2.Distance(new Vector2(r.bounds.center.x, r.bounds.center.z), new Vector2(cab.x, cab.z)) < 12f);
            return renderers.Where(r => IsTree(r.transform)).Concat(tower).ToList();
        }

        static bool IsTree(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name.StartsWith("Tree_")) return true;
            return false;
        }

        static bool Blocked(Vector3 from, Vector3 to, List<MeshRenderer> occluders, Dictionary<MeshRenderer, MeshCollider> temporary,
            Vector3 cab, float floor)
        {
            var dir = (to - from).normalized;
            float length = Vector3.Distance(from, to);
            var terrain = Terrain.activeTerrain;
            var ground = terrain != null ? terrain.GetComponent<TerrainCollider>() : null;
            if (ground != null && ground.Raycast(new Ray(from, dir), out _, length - 0.3f)) return true;
            foreach (var occluder in occluders)
            {
                if (occluder == null) continue;
                var ray = new Ray(from, dir);
                if (!occluder.bounds.IntersectRay(ray, out float d) || d > length) continue;
                if (!temporary.TryGetValue(occluder, out var collider))
                {
                    var filter = occluder.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) continue;
                    collider = occluder.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = filter.sharedMesh;
                    temporary.Add(occluder, collider);
                    Physics.SyncTransforms();
                }
                if (IsTree(occluder.transform))
                {
                    if (collider.Raycast(ray, out _, length)) return true;
                    continue;
                }
                // the tower: hits inside the cab (the stove, the table) don't count; step past them
                float left = length;
                for (int i = 0; i < 6 && collider.Raycast(ray, out var hit, left); i++)
                {
                    var p = hit.point - cab;
                    bool inCab = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < CabHalf - 0.3f && hit.point.y > floor + 0.1f;   // the floor itself counts
                    if (!inCab) return true;
                    left -= hit.distance + 0.01f;
                    ray = new Ray(hit.point + dir * 0.01f, dir);
                }
            }
            return false;
        }

        // The sweep's anomalies are models from NightParts.fbx, drawn unlit so they show up from the catwalk at night.
        // Each returns the height to aim at.
        static float BuildSmoke(Transform v)
        {
            SoftAnomaly("M_Anomaly_Smoke", new Color(0.36f, 0.38f, 0.40f, 0.55f), 1.6f, 0.15f);
            Anomaly("M_Anomaly_Char", new Color(0.03f, 0.028f, 0.025f), 0f);
            Model(v, "Smoke");
            return 3.5f;
        }

        static float BuildFlare(Transform v)
        {
            Anomaly("M_Anomaly_Flare", new Color(3f, 0.18f, 0.1f), 0.5f);
            Anomaly("M_Anomaly_FireCore", new Color(2.8f, 2f, 0.5f), 0.5f);
            SoftAnomaly("M_Anomaly_FlareSmoke", new Color(0.55f, 0.13f, 0.1f, 0.6f), 1.4f, 0.2f);
            Anomaly("M_Anomaly_Char", new Color(0.03f, 0.028f, 0.025f), 0f);
            Model(v, "Flare");
            return 0.6f;
        }

        static float BuildCampfire(Transform v)
        {
            Anomaly("M_Anomaly_Fire", new Color(2.4f, 0.8f, 0.1f), 0.7f);
            Anomaly("M_Anomaly_FireCore", new Color(2.8f, 2f, 0.5f), 0.5f);
            Anomaly("M_Anomaly_Char", new Color(0.03f, 0.028f, 0.025f), 0f);
            Anomaly("M_Anomaly_Tent", new Color(0.6f, 0.32f, 0.12f), 0.25f);
            Anomaly("M_Anomaly_Gear", new Color(0.3f, 0.28f, 0.2f), 0f);
            Model(v, "Campfire");
            return 0.7f;
        }

        static float BuildFigure(Transform v)
        {
            Anomaly("M_Anomaly_Figure", new Color(0.55f, 0.6f, 0.55f), 0f);
            Anomaly("M_Anomaly_Gear", new Color(0.3f, 0.28f, 0.2f), 0f);
            Anomaly("M_Anomaly_Char", new Color(0.03f, 0.028f, 0.025f), 0f);
            Anomaly("M_Anomaly_Tent", new Color(0.6f, 0.32f, 0.12f), 0.25f);
            Model(v, "Figure");     // faces +Z, which Target turns towards the tower
            return 1.3f;
        }

        // ------------------------------------------------------------------ the Echo's signs
        const string SkinwalkerPrefab = "Assets/Monster/Skinwalker/Skinwalker.prefab";

        /// <summary>
        /// What the Echo puts out where its fakes send the player to look (<see cref="EchoSightings"/>): one spot per side,
        /// about 30 degrees round from the real reports' spot so the two never stand together, and one on the highest stretch
        /// of the stairs that can be seen from the platform (see StairsSpot). Run after the stalker is set up (Set Up Night does).
        /// </summary>
        public static EchoSightings BuildEchoSightings(Scene scene, StairStalker stalker)
        {
            var sweep = Find<SweepTask>(scene);
            if (sweep == null) throw new System.InvalidOperationException("Run Set Up Radio Task first: there's no sweep.");
            var task = sweep.transform;
            var cab = sweep.cabCentre;
            var detector = task.GetComponent<SightingDetector>();
            float floor = detector != null ? detector.floorHeight : cab.position.y;
            var old = task.Find("Echo Signs");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = Child(task, "Echo Signs");
            var echo = Get<EchoSightings>(task.gameObject);
            echo.detector = detector;
            echo.stalker = stalker;
            if (stalker != null) echo.stairsSeeThrough = stalker.seeThrough;

            // where they stand
            var spots = Child(root, "Spots");
            var names = new[] { "North", "East", "South", "West" };
            echo.spots = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var s = Child(spots, names[i]);
                // round from the real report's spot, and never on top of it
                s.position = FindClearSpot(cab.position, floor, i * 90f + 30f, 1.0f, "echo " + names[i],
                                           new[] { 0f, 5f, 10f, -5f, 15f, 20f, -10f }, 9, sweep.targets.Select(t => t.transform.position).ToList());
                s.rotation = FacingTower(s.position, cab.position);
                echo.spots[i] = s;
            }
            var stairs = Child(spots, "Stairs");
            var lookout = Child(spots, "Stairs Lookout");
            if (stalker != null && stalker.path.Length >= 2)
            {
                int at = StairsSpot(stalker, cab.position, floor, out var eye);
                stairs.position = stalker.path[at].position;
                stairs.rotation = FacingTower(stairs.position, cab.position);
                lookout.position = eye;
                lookout.rotation = Quaternion.LookRotation(stairs.position + Vector3.up - eye);
            }
            echo.stairsSpot = stairs;
            echo.stairsLookout = lookout;

            Anomaly("M_Anomaly_Char", new Color(0.03f, 0.028f, 0.025f), 0f);
            Anomaly("M_Anomaly_Fire", new Color(2.4f, 0.8f, 0.1f), 0.7f);
            Anomaly("M_Anomaly_FireCore", new Color(2.8f, 2f, 0.5f), 0.5f);
            Anomaly("M_Anomaly_Figure", new Color(0.55f, 0.6f, 0.55f), 0f);
            Anomaly("M_Anomaly_Gear", new Color(0.3f, 0.28f, 0.2f), 0f);
            Anomaly("M_Anomaly_Tent", new Color(0.6f, 0.32f, 0.12f), 0.25f);
            Anomaly("M_Anomaly_Eyes", new Color(1.8f, 1.5f, 0.5f), 0.05f);
            Anomaly("M_Anomaly_Hide", new Color(0.22f, 0.16f, 0.12f), 0f);
            Anomaly("M_Anomaly_Bone", new Color(0.6f, 0.58f, 0.5f), 0f);
            Anomaly("M_Anomaly_Blood", new Color(0.18f, 0.02f, 0.02f), 0f);
            Anomaly("M_Anomaly_Cold", new Color(0.35f, 0.8f, 1.6f), 0.4f);
            Anomaly("M_Anomaly_Watcher", new Color(0.42f, 0.42f, 0.38f), 0f);

            var all = new[] { Side.North, Side.East, Side.South, Side.West };
            echo.signs = new List<EchoSign>();

            // the monster itself, standing at the tree line: only once the player is far enough gone
            var watcher = Skinwalker(root, "Watcher", true);
            if (watcher != null)
                echo.signs.Add(Sign(watcher, "watcher", EchoReaction.Turn, 1.6f, all, minInsanity: 40f, highWeight: 3f,
                                    idle: watcher.GetComponentInChildren<SkinwalkerIdle>()));

            var eyes = Child(root, "Eyes");
            NightPart(eyes, "Body", "Echo_Eyes", Vector3.zero, false);
            var glint = NightPart(eyes, "Glint", "Echo_EyesGlint", Vector3.zero, false);
            var eyeSign = Sign(eyes, "eyes", EchoReaction.Blink, 0.9f, all, stairs: true);
            eyeSign.eyes = new Renderer[] { glint.GetComponent<MeshRenderer>() };
            echo.signs.Add(eyeSign);

            echo.signs.Add(Sign(Part(root, "Carcass", "Echo_Carcass"), "carcass", EchoReaction.Gone, 0.5f, all));
            echo.signs.Add(Sign(Part(root, "Effigy", "Echo_Effigy"), "effigy", EchoReaction.Gone, 1.7f, all));
            // Walt went south and west
            echo.signs.Add(Sign(Part(root, "Walt's Things", "Echo_WaltsCamp"), "walts_things", EchoReaction.Gone, 0.2f,
                                new[] { Side.South, Side.West }));

            var fire = Part(root, "False Fire", "Echo_FalseFire");
            var head = NightPart(fire, "Head", "Echo_FalseFireHead", new Vector3(0.95f, 1.62f, 0.15f), false);
            var fireSign = Sign(fire, "false_fire", EchoReaction.Turn, 1.1f, all, minInsanity: 20f);
            fireSign.head = head;
            echo.signs.Add(fireSign);

            // on the stairs, through the gap: the monster again, never while the real one is climbing
            var onStairs = Skinwalker(root, "On The Stairs", false);
            if (onStairs != null)
            {
                var idle = onStairs.GetComponentInChildren<SkinwalkerIdle>();
                var sign = Sign(onStairs, "on_the_stairs", EchoReaction.Blink, 1.2f, new Side[0], stairs: true, idle: idle);
                if (idle != null && idle.eyeRenderer != null) sign.eyes = new[] { idle.eyeRenderer };
                echo.signs.Add(sign);
            }

            var director = Find<NightDirector>(scene);
            if (director != null)
            {
                director.echo = echo;
                EditorUtility.SetDirty(director);
            }
            EditorUtility.SetDirty(echo);
            Debug.Log($"[Echo] {echo.signs.Count} signs set up: {string.Join(", ", echo.signs.Select(s => s.id))}.");
            return echo;
        }

        static Quaternion FacingTower(Vector3 at, Vector3 cab)
        {
            var to = cab - at;
            to.y = 0f;
            return to.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(to) : Quaternion.identity;
        }

        static Transform Part(Transform parent, string name, string mesh)
        {
            var t = Child(parent, name);
            NightPart(t, "Model", mesh, Vector3.zero, false);
            return t;
        }

        static EchoSign Sign(Transform t, string id, EchoReaction reaction, float aimHeight, Side[] sides,
                             bool stairs = false, float minInsanity = 0f, float highWeight = 1f, SkinwalkerIdle idle = null)
        {
            var aim = Child(t, "Aim");
            aim.localPosition = new Vector3(0f, aimHeight, 0f);
            t.gameObject.SetActive(false);
            return new EchoSign
            {
                id = id, root = t.gameObject, aim = aim, reaction = reaction, sides = sides, stairs = stairs,
                minInsanity = minInsanity, highWeight = highWeight, watcher = idle,
            };
        }

        /// <summary>A still copy of the skinwalker: no colliders, standing idle. Far off, it's drawn unlit so it shows.</summary>
        static Transform Skinwalker(Transform parent, string name, bool unlit)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SkinwalkerPrefab);
            if (prefab == null)
            {
                Debug.LogWarning($"[Echo] No skinwalker prefab at {SkinwalkerPrefab}: no {name}.");
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(r);
            foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(a);
            // not the stalker: Set Up Night finds the real one by its controller
            foreach (var c in go.GetComponentsInChildren<SkinwalkerController>(true)) Object.DestroyImmediate(c);
            if (unlit)
            {
                var pale = ProjectMaterial("M_Anomaly_Watcher");
                var eye = ProjectMaterial("M_Anomaly_Eyes");
                var blood = ProjectMaterial("M_Anomaly_Blood");
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.sharedMaterials = r.sharedMaterials.Select(m =>
                        m == null ? pale : m.name.Contains("Eye") ? eye : m.name.Contains("Blood") || m.name.Contains("Mouth") ? blood : pale).ToArray();
                }
                foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
            }
            return go.transform;
        }

        static void Model(Transform visual, string mesh)
        {
            for (int i = visual.childCount - 1; i >= 0; i--) Object.DestroyImmediate(visual.GetChild(i).gameObject);
            NightPart(visual, mesh, mesh, Vector3.zero, false);
        }

        /// <summary>
        /// See-through glowing smoke (<c>SomethingIsCalling/AnomalySoft</c>), soft at each puff's edge. Unlike
        /// <see cref="Anomaly"/> it resets an existing material too, so the smoke made before this shader turns soft.
        /// </summary>
        static Material SoftAnomaly(string name, Color color, float edge, float flicker)
        {
            var m = MakeMaterial(name, "SomethingIsCalling/AnomalySoft", null);
            m.shader = Shader.Find("SomethingIsCalling/AnomalySoft");
            m.SetColor("_Color", color);
            m.SetFloat("_Edge", edge);
            m.SetFloat("_Flicker", flicker);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Anomaly(string name, Color color, float flicker)
            => MakeMaterial(name, "SomethingIsCalling/AnomalyUnlit", m =>
            {
                m.SetColor("_Color", color);
                m.SetFloat("_Flicker", flicker);
                m.enableInstancing = true;
            });
    }
}
