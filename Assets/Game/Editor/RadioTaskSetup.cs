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
        const float SpeakerFullVolumeWithin = 4.5f;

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
                    // Full volume anywhere in the cab (the far wall is about 4.5 m away), fading out down the stairs. With a
                    // 0.8 m logarithmic falloff Ruth was 14 dB down across the cab, too quiet on the Quest's speakers.
                    s.rolloffMode = AudioRolloffMode.Linear;
                    s.minDistance = SpeakerFullVolumeWithin;
                    s.maxDistance = 16f;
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
        /// <summary>A line saying how to answer, the time left, and three rows: built above the radio, then moved onto a monitor beside it (<see cref="PlaceOnMonitor"/>).</summary>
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
            // the header, timer and rows only show while replies are offered (on the monitor, under the captions)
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
            PlaceOnMonitor(panel);
        }

        const string MonitorCasePath = "Assets/Game/Radio/M_ReplyMonitorCase.mat";
        const string MonitorScreenPath = "Assets/Game/Radio/M_ReplyMonitorScreen.mat";
        /// <summary>The monitor's screen, in metres (width, height).</summary>
        static readonly Vector2 MonitorScreen = new Vector2(1.0f, 0.78f);
        /// <summary>How much bigger the replies are on the monitor than on the old panel above the radio.</summary>
        const float MonitorTextScale = 2.2f;
        /// <summary>Character size of the captions on the monitor: 40 characters fill a line.</summary>
        const float MonitorCaptionSize = 0.0082f;
        /// <summary>Most the monitor turns from square-on to the wall towards the room, in degrees (more and its end hits the wall).</summary>
        const float MonitorMaxTurn = 10f;

        /// <summary>
        /// Moves the replies onto a monitor standing on the radio table, beside the radio (past the clock), facing
        /// the room: the radio's captions across the top, the replies below. The table is lengthened that way to make
        /// room, and the old console above the radio goes. Safe to run again.
        /// </summary>
        internal static void PlaceOnMonitor(ReplyPanel panel)
        {
            var panelRoot = panel.transform;
            var root = panelRoot.parent;
            var radio = panel.radio != null ? panel.radio.transform : null;
            var table = GameObject.Find("Prop_RadioTable");
            if (radio == null || table == null)
            {
                Debug.LogWarning("[Radio] No radio or radio table; the replies stay above the radio.");
                return;
            }

            // the old console above the radio goes: its caption moves to the monitor
            foreach (var old in new[] { panelRoot.Find("Console"), root.Find("Caption Screen") })
                if (old != null) Object.DestroyImmediate(old.gameObject);

            // facing: the panel was read looking along its forward, from the room
            Vector3 readDir = Vector3.ProjectOnPlane(radio.rotation * Quaternion.Euler(0f, 90f, 0f) * Vector3.forward, Vector3.up).normalized;
            Vector3 roomSpot = radio.position - readDir * 3f;   // roughly the middle of the cab

            // lengthen the table past the clock (the end away from the flashlight charger), so the monitor fits
            var box = table.GetComponent<BoxCollider>();
            var tableT = table.transform;
            Vector3 side = -Vector3.Cross(Vector3.up, readDir).normalized;    // the reader's left: towards the clock
            const float extra = 1.05f;   // room for the monitor beside the radio
            float length = box != null ? box.size.z : 1.4f;
            float scale = (length + extra) / length;
            if (Mathf.Abs(tableT.localScale.z - scale) > 0.001f)
            {
                Vector3 axis = tableT.forward;   // the table's length runs along its z
                float grow = (scale - tableT.localScale.z) * length;
                tableT.localScale = new Vector3(tableT.localScale.x, tableT.localScale.y, scale);
                tableT.position += axis * (Mathf.Sign(Vector3.Dot(axis, side)) * grow * 0.5f);
            }
            Physics.SyncTransforms();   // the collider's bounds follow the new scale
            var top = table.GetComponent<Collider>().bounds;
            float topY = top.max.y;

            // the monitor: on its foot near the back of the table, in the new length, turned a little towards the room
            float alongEnd = Vector3.Dot(top.center - radio.position, side) + Vector3.Dot(top.extents, Abs(side));
            // (the screen may overhang the end of the table a little; the foot stands on it)
            Vector3 spot = radio.position + side * (alongEnd - MonitorScreen.x * 0.5f - 0.03f);
            spot += readDir * (Vector3.Dot(top.center - spot, readDir) + Vector3.Dot(top.extents, Abs(readDir)) - 0.17f);
            spot.y = topY;
            Vector3 face = Vector3.ProjectOnPlane(spot - roomSpot, Vector3.up);
            float turn = Mathf.Clamp(Vector3.SignedAngle(readDir, face, Vector3.up), -MonitorMaxTurn, MonitorMaxTurn);
            face = Quaternion.Euler(0f, turn, 0f) * readDir;
            float screenY = 0.12f + MonitorScreen.y * 0.5f + 0.03f;   // foot and neck, then the bezel
            panelRoot.SetPositionAndRotation(spot + Vector3.up * screenY, Quaternion.LookRotation(face));
            panelRoot.localScale = Vector3.one;

            BuildMonitor(panelRoot, screenY);

            float halfHeight = MonitorScreen.y * 0.5f;

            // the radio's captions across the top of the screen
            var handset = Object.FindAnyObjectByType<RadioHandset>(FindObjectsInactive.Include);
            var caption = handset != null ? handset.captionText : null;
            if (caption != null)
            {
                // a re-run of the radio setup makes a fresh caption on the radio: drop the one moved here last time
                var stale = panelRoot.Find(caption.name);
                if (stale != null && stale != caption.transform) Object.DestroyImmediate(stale.gameObject);
                var captionAt = new Vector3(-MonitorScreen.x * 0.5f + 0.04f, halfHeight - 0.03f, -0.014f);
                if (PrefabUtility.IsPartOfPrefabInstance(caption))
                {
                    // the caption belongs to the tower's prefab and can't leave it: put it in the same place on the
                    // screen without moving it out (moving it failed silently, which left the monitor's numbers on the
                    // radio: beside it, facing the wrong way)
                    var t = caption.transform;
                    t.SetPositionAndRotation(panelRoot.TransformPoint(captionAt), panelRoot.rotation);
                    var parentScale = t.parent != null ? t.parent.lossyScale : Vector3.one;
                    var want = panelRoot.lossyScale;
                    t.localScale = new Vector3(want.x / parentScale.x, want.y / parentScale.y, want.z / parentScale.z);
                }
                else
                {
                    caption.transform.SetParent(panelRoot, false);
                    caption.transform.localPosition = captionAt;
                    caption.transform.localRotation = Quaternion.identity;
                    caption.transform.localScale = Vector3.one;
                }
                caption.anchor = TextAnchor.UpperLeft;
                caption.alignment = TextAlignment.Left;
                caption.characterSize = MonitorCaptionSize;
                EditorUtility.SetDirty(caption);
            }

            // the header, timer and rows below them, filling the rest of the screen
            var body = panel.body.transform;
            body.localScale = Vector3.one * MonitorTextScale;
            body.localPosition = new Vector3(0f, -halfHeight + 0.02f + 0.022f * MonitorTextScale, -0.012f);
            body.localRotation = Quaternion.identity;
            EditorUtility.SetDirty(panel);
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>A plain monitor (case, dark screen, neck and foot) around the panel's origin, the screen's centre.</summary>
        static void BuildMonitor(Transform panelRoot, float screenY)
        {
            var monitorCase = LoadOrMakeMaterial(MonitorCasePath, "Universal Render Pipeline/Lit", new Color(0.09f, 0.09f, 0.08f), 0.35f);
            var screen = LoadOrMakeMaterial(MonitorScreenPath, "Universal Render Pipeline/Unlit", new Color(0.015f, 0.03f, 0.025f), 0f);

            var old = panelRoot.Find("Monitor");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var monitor = Child(panelRoot, "Monitor");
            const float depth = 0.05f, bezel = 0.03f;
            // the panel's forward points away from the reader, so the case sits behind the screen (+z)
            Block(monitor, "Case", monitorCase, new Vector3(0f, 0f, depth * 0.5f),
                new Vector3(MonitorScreen.x + bezel * 2f, MonitorScreen.y + bezel * 2f, depth), true);
            Block(monitor, "Screen", screen, new Vector3(0f, 0f, -0.001f), new Vector3(MonitorScreen.x, MonitorScreen.y, 0.002f), false);
            // a rule between the captions (top) and the replies
            Block(monitor, "Divider", monitorCase, new Vector3(0f, MonitorScreen.y * 0.5f - 0.235f, -0.003f), new Vector3(MonitorScreen.x - 0.08f, 0.004f, 0.002f), false);
            float neckHeight = screenY - MonitorScreen.y * 0.5f - bezel;
            Block(monitor, "Neck", monitorCase, new Vector3(0f, -screenY + neckHeight * 0.5f + 0.015f, depth + 0.02f), new Vector3(0.06f, neckHeight, 0.03f), false);
            Block(monitor, "Foot", monitorCase, new Vector3(0f, -screenY + 0.0075f, depth), new Vector3(0.3f, 0.015f, 0.2f), true);
        }

        static void Block(Transform parent, string name, Material material, Vector3 position, Vector3 size, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        static Material LoadOrMakeMaterial(string path, string shader, Color color, float smoothness)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find(shader));
            m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(m, path);
            return m;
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
        // sight lines from the railing that may be blocked (a post or a branch) for a spot to still count as easy to see
        const int RailSlack = 4;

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
                // farthest first: far off is flatter to look at (close in, a target is 40 degrees down, under the rail)
                foreach (float distance in new[] { 120f, 110f, 100f, 90f, 80f, 70f, 62f, 55f, 48f, 40f, 36f, 32f })
                foreach (float offset in offsets ?? new[] { 0f, 4f, -4f, 8f, -8f, 12f, -12f, 16f, -16f, 20f, -20f, 24f, -24f, 28f, -28f })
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
                    // the first (farthest) spot that's easy enough to see wins
                    if (rail >= Lines - RailSlack && window >= windowNeed) goto done;
                }
                done:;
            }
            finally
            {
                foreach (var collider in temporary.Values) Object.DestroyImmediate(collider);
            }
            bool fine = bestRail >= Lines - RailSlack && bestWindow >= windowNeed;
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
        static int StairsSpot(EchoStairs stalker, Vector3 cab, float floor, out Vector3 bestEye)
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

        /// <summary>
        /// What the Echo puts out where its fakes send the player to look (<see cref="EchoSightings"/>): one spot per side,
        /// about 30 degrees round from the real reports' spot so the two never stand together, and one on the highest stretch
        /// of the stairs that can be seen from the platform (see StairsSpot). Run after the stalker is set up (Set Up Night does).
        /// </summary>
        public static EchoSightings BuildEchoSightings(Scene scene, Echo body)
        {
            var stalker = body != null ? body.stairs : null;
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
            echo.body = body;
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

            // the monster itself, standing at the tree line: only once the player is far enough gone. It's the Echo's
            // one body, posed there when it's free (Echo.TryPose), drawn pale so it reads at fifty metres.
            if (body != null)
            {
                body.sightings = echo;
                body.paleMaterial = ProjectMaterial("M_Anomaly_Watcher");
                body.eyeMaterial = ProjectMaterial("M_Anomaly_Eyes");
                body.bloodMaterial = ProjectMaterial("M_Anomaly_Blood");
                EditorUtility.SetDirty(body);
                echo.signs.Add(BodySign(body, "watcher", EchoReaction.Turn, all, minInsanity: 40f, highWeight: 3f));
            }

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

            // on the stairs, through the gap: the monster again, the same body (not while it's climbing for real)
            if (body != null)
            {
                var sign = BodySign(body, "on_the_stairs", EchoReaction.Blink, new Side[0], stairs: true);
                if (sign.watcher != null && sign.watcher.eyeRenderer != null) sign.eyes = new[] { sign.watcher.eyeRenderer };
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

        /// <summary>A sign that is the Echo's own body: Echo poses it (no copy of the monster).</summary>
        static EchoSign BodySign(Echo body, string id, EchoReaction reaction, Side[] sides, bool stairs = false,
                                 float minInsanity = 0f, float highWeight = 1f) => new EchoSign
        {
            id = id, root = body.gameObject, aim = body.aim, reaction = reaction, sides = sides, stairs = stairs,
            minInsanity = minInsanity, highWeight = highWeight, body = true,
            watcher = body.GetComponentInChildren<SkinwalkerIdle>(),
        };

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
