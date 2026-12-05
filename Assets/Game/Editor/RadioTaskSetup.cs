using System.Collections.Generic;
using System.Linq;
using LookoutTower;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Builds the radio task into Prop_Radio and the open forest scene. Safe to run again: the prefab parts are found and
    /// updated, the scene's "RadioTask" object is rebuilt (edits made inside it are replaced), and existing call and
    /// material assets are kept.
    /// </summary>
    public static class RadioTaskSetup
    {
        public const string ScenePath = "Assets/LookoutTower/Scenes/LookoutTower_ForestClearing.unity";
        const string RadioPrefab = "Assets/LookoutTower/Prefabs/Props/Prop_Radio.prefab";
        const string ChairPrefab = "Assets/LookoutTower/Prefabs/Props/Prop_Chair.prefab";
        const string ModelPath = "Assets/Game/Models/RadioParts.fbx";
        const string CallDir = "Assets/Game/Calls";
        const string MaterialDir = "Assets/Game/Materials";
        const string RootName = "RadioTask";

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
            var textMaterial = MakeMaterial("M_WorldText", "SomethingIsCalling/WorldText", null);
            SetUpRadioPrefab(textMaterial);
            FitChairColliders();
            var calls = MakeCalls();
            var scene = SceneManager.GetActiveScene().path == ScenePath
                ? SceneManager.GetActiveScene() : EditorSceneManager.OpenScene(ScenePath);
            SetUpScene(scene, calls, textMaterial);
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
                UseModel(body, "RadioBase");
                var bodyBounds = body.GetComponent<MeshFilter>().sharedMesh.bounds;
                var box = Get<BoxCollider>(root);
                box.center = bodyBounds.center;
                box.size = bodyBounds.size;

                var mic = Child(root.transform, "Handset");
                mic.localPosition = Cradle;
                mic.localRotation = Quaternion.Euler(0f, BaseYaw, 0f);
                UseModel(mic.gameObject, "RadioHandset");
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
                handset.ring = SoundCue.Of(Clip("alarm_clock_ring"), 0f, 1.2f, 0.7f);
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

        static void UseModel(GameObject target, string meshName)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var filter = source.GetComponentsInChildren<MeshFilter>(true).First(f => f.sharedMesh.name == meshName);
            Get<MeshFilter>(target).sharedMesh = filter.sharedMesh;
            Get<MeshRenderer>(target).sharedMaterials =
                filter.GetComponent<MeshRenderer>().sharedMaterials.Select(m => LookoutMaterial(m.name)).ToArray();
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

        // ------------------------------------------------------------------ calls
        static List<RadioCall> MakeCalls()
        {
            Folder(CallDir);
            return new List<RadioCall>
            {
                Call("Call_01_Smoke_NE", "smoke_ne", CompassBearing.NorthEast, Observation.Smoke, false,
                    "Tower Seven, this is Base. A camper reports smoke north-east of you. Take a look and log it. Over."),
                Call("Call_02_Echo_S", "echo_s", CompassBearing.South, Observation.Figure, true,
                    "Tower... Eleven. It is Base. Look south. Look at me south. Over. Over."),
                Call("Call_03_Figure_W", "figure_w", CompassBearing.West, Observation.Figure, false,
                    "Tower Seven, Base. We have a hiker overdue. Check west of you and log what you see. Over."),
            };
        }

        static RadioCall Call(string name, string target, CompassBearing bearing, Observation answer, bool echo, string caption)
        {
            string path = $"{CallDir}/{name}.asset";
            var call = AssetDatabase.LoadAssetAtPath<RadioCall>(path);
            if (call != null) return call;
            call = ScriptableObject.CreateInstance<RadioCall>();
            call.id = name;
            call.targetId = target;
            call.bearing = bearing;
            call.correctObservation = answer;
            call.isEcho = echo;
            call.caption = caption;
            AssetDatabase.CreateAsset(call, path);
            return call;
        }

        // ------------------------------------------------------------------ scene
        static void SetUpScene(Scene scene, List<RadioCall> calls, Material textMaterial)
        {
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName)) Object.DestroyImmediate(old);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var cab = all.First(t => t.name == "CabCentre");
            var logbook = all.First(t => t.name == "Prop_Logbook");
            var controller = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RadioController>(true)).First();
            float floor = cab.root.position.y + 30.5f;

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            var scheduler = root.AddComponent<RadioCallScheduler>();
            scheduler.radio = controller;
            scheduler.calls = calls.Select((c, i) => new RadioCallScheduler.Entry { call = c, delay = i == 0 ? 15f : 30f }).ToList();
            root.AddComponent<InsanityDebugLog>();
            var haptics = root.AddComponent<RadioHaptics>();
            haptics.radio = controller;

            var labels = Child(root.transform, "Compass Labels").gameObject.AddComponent<CompassLabels>();
            labels.cabCentre = cab;
            labels.floorHeight = floor;
            labels.textMaterial = textMaterial;

            var detector = root.AddComponent<SightingDetector>();
            detector.radio = controller;
            detector.cabCentre = cab;
            detector.floorHeight = floor;
            var targets = Child(root.transform, "Targets");
            detector.targets = new List<SightingTarget>
            {
                Target(targets, cab, floor, "smoke_ne", 45f, BuildSmoke),
                Target(targets, cab, floor, "figure_w", 270f, BuildFigure),
                Target(targets, cab, floor, "echo_s", 180f, BuildEcho),
                Target(targets, cab, floor, "flare_se", 135f, BuildFlare),
                Target(targets, cab, floor, "campfire_nw", 315f, BuildCampfire),
            };

            BuildButtons(root.transform, logbook, controller, haptics, textMaterial);
        }

        static void BuildButtons(Transform root, Transform logbook, RadioController controller, RadioHaptics haptics,
                                 Material textMaterial)
        {
            var panel = Child(root, "Logbook Buttons");
            // the logbook mesh lies turned 12 degrees on the desk
            panel.SetPositionAndRotation(logbook.position, logbook.rotation * Quaternion.Euler(0f, -12f, 0f));
            var entries = (LogbookEntry[])System.Enum.GetValues(typeof(LogbookEntry));
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                var button = Child(panel, "Button " + entry);
                button.localPosition = new Vector3(0.092f - i * 0.046f, 0.03f, 0f);   // top of the page first
                var box = button.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.01f, 0f);
                box.size = new Vector3(0.04f, 0.022f, 0.22f);

                var cap = Child(button, "Cap");
                cap.localPosition = new Vector3(0f, 0.006f, 0f);
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(cube.GetComponent<Collider>());
                cube.transform.SetParent(cap, false);
                cube.transform.localScale = new Vector3(0.038f, 0.012f, 0.22f);
                cube.GetComponent<MeshRenderer>().sharedMaterial =
                    LookoutMaterial(entry == LogbookEntry.ReportFalse ? "M_RedPaint" : "M_PlasticBlack");

                var text = Label(cap, "Text", textMaterial, 0.0026f, new Color(0.95f, 0.9f, 0.75f));
                text.transform.localPosition = new Vector3(0f, 0.0068f, 0f);
                text.transform.localRotation = Quaternion.Euler(90f, 90f, 0f);
                text.text = entry == LogbookEntry.ReportFalse ? "FALSE CALL" : entry.ToString().ToUpperInvariant();

                var choice = button.gameObject.AddComponent<LogbookChoice>();
                choice.radio = controller;
                choice.entry = entry;
                choice.cap = cap;
                choice.haptics = haptics;
                choice.accepted = SoundCue.Of(Clip("paper_handling"), 0f, 0.8f, 0.7f);
                choice.ignored = SoundCue.Of(Clip("ratchet_slow"), 0f, 0.1f, 0.35f, 0.6f);
            }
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

        /// <summary>Tries spots around the bearing and keeps the one the catwalk sees past the trees most easily.</summary>
        static Vector3 FindClearSpot(Vector3 cab, float floor, float bearing, float aimHeight, string id)
        {
            var trees = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false))
                .Where(r => IsTree(r.transform) && !r.name.Contains("LOD1") && !r.name.Contains("LOD2")).ToList();
            var temporary = new Dictionary<MeshRenderer, MeshCollider>();
            Vector3 best = Vector3.zero;
            int bestScore = -1, total = 0;
            try
            {
                foreach (float offset in new[] { 0f, 5f, -5f, 10f, -10f, 15f, -15f })
                // farther first: closer than about 36 m, the catwalk deck hides the target from inside the cab
                foreach (float distance in new[] { 40f, 38f, 36f, 33f, 29f })
                {
                    var spot = cab + Quaternion.Euler(0f, bearing + offset, 0f) * Vector3.forward * distance;
                    var terrain = Terrain.activeTerrain;
                    spot.y = terrain != null ? terrain.SampleHeight(spot) + terrain.transform.position.y : 0f;
                    var aim = spot + Vector3.up * aimHeight;
                    int score = 0;
                    total = 0;
                    // eyes along the catwalk rail on that side of the tower
                    var forward = Quaternion.Euler(0f, Mathf.Round(bearing / 90f) * 90f, 0f) * Vector3.forward;
                    var side = Vector3.Cross(Vector3.up, forward);
                    foreach (float along in new[] { -3f, -1.5f, 0f, 1.5f, 3f })
                    {
                        var eye = cab + forward * 4.5f + side * along;
                        eye.y = floor + 1.6f;
                        foreach (var point in new[] { aim, aim + Vector3.up * 0.5f, aim - Vector3.up * 0.5f })
                        {
                            total++;
                            if (!Blocked(eye, point, trees, temporary)) score++;
                        }
                    }
                    if (score > bestScore) { bestScore = score; best = spot; }
                    if (score == total) goto done;
                }
                done:;
            }
            finally
            {
                foreach (var collider in temporary.Values) Object.DestroyImmediate(collider);
            }
            Debug.Log($"[Radio] Target {id} at {best}: {bestScore}/{total} sight lines clear of trees.");
            return best;
        }

        static bool IsTree(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name.StartsWith("Tree_")) return true;
            return false;
        }

        static bool Blocked(Vector3 from, Vector3 to, List<MeshRenderer> trees, Dictionary<MeshRenderer, MeshCollider> temporary)
        {
            var ray = new Ray(from, (to - from).normalized);
            float length = Vector3.Distance(from, to);
            foreach (var tree in trees)
            {
                if (!tree.bounds.IntersectRay(ray, out float d) || d > length) continue;
                if (!temporary.TryGetValue(tree, out var collider))
                {
                    var filter = tree.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) continue;
                    collider = tree.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = filter.sharedMesh;
                    temporary.Add(tree, collider);
                    Physics.SyncTransforms();
                }
                if (collider.Raycast(ray, out _, length)) return true;
            }
            return false;
        }

        static float BuildSmoke(Transform v)
        {
            var mat = Anomaly("M_Anomaly_Smoke", new Color(0.30f, 0.32f, 0.34f), 0.15f);
            // a leaning column of uneven puffs, so it doesn't read as a solid shape
            var random = new System.Random(7);
            float Jitter(float range) => ((float)random.NextDouble() - 0.5f) * 2f * range;
            for (int i = 0; i < 26; i++)
            {
                float t = i / 25f;
                float spread = 0.25f + t * 1.1f;
                var size = new Vector3(1f, 0.75f, 1f) * (Mathf.Lerp(0.45f, 1.35f, t) * (1f + Jitter(0.3f)));
                Shape(v, PrimitiveType.Sphere, new Vector3(t * t * 1.8f + Jitter(spread), 0.4f + t * 6.5f + Jitter(0.3f), Jitter(spread)), size, mat);
            }
            return 3.5f;
        }

        static float BuildFlare(Transform v)
        {
            var red = Anomaly("M_Anomaly_Flare", new Color(3f, 0.18f, 0.1f), 0.5f);
            Shape(v, PrimitiveType.Sphere, new Vector3(0f, 0.35f, 0f), Vector3.one * 0.6f, red);
            for (int i = 0; i < 4; i++)
                Shape(v, PrimitiveType.Sphere, new Vector3(Mathf.Sin(i * 2.4f) * 0.3f, 0.9f + i * 0.45f, 0f),
                    Vector3.one * (0.28f - i * 0.05f), red);
            return 0.8f;
        }

        static float BuildCampfire(Transform v)
        {
            var orange = Anomaly("M_Anomaly_Fire", new Color(2.4f, 0.8f, 0.1f), 0.7f);
            var yellow = Anomaly("M_Anomaly_FireCore", new Color(2.8f, 2f, 0.5f), 0.5f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.2566f;
                Shape(v, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * 0.45f, 0.4f, Mathf.Sin(a) * 0.45f),
                    new Vector3(0.45f, 0.9f, 0.45f), orange);
            }
            Shape(v, PrimitiveType.Sphere, new Vector3(0f, 0.65f, 0f), new Vector3(0.55f, 1.4f, 0.55f), yellow);
            return 0.7f;
        }

        static float BuildFigure(Transform v)
        {
            var pale = Anomaly("M_Anomaly_Figure", new Color(0.55f, 0.6f, 0.55f), 0f);
            Shape(v, PrimitiveType.Capsule, new Vector3(0f, 1.15f, 0f), new Vector3(0.6f, 0.55f, 0.4f), pale);
            Shape(v, PrimitiveType.Sphere, new Vector3(0f, 1.9f, 0f), Vector3.one * 0.38f, pale);
            foreach (float x in new[] { -0.15f, 0.15f })
                Shape(v, PrimitiveType.Capsule, new Vector3(x, 0.35f, 0f), new Vector3(0.2f, 0.4f, 0.2f), pale);
            foreach (float x in new[] { -0.42f, 0.42f })
                Shape(v, PrimitiveType.Capsule, new Vector3(x, 1.15f, 0f), new Vector3(0.16f, 0.45f, 0.16f), pale);
            return 1.3f;
        }

        // The Echo: a figure that is wrong. Too tall, arms to the ground, a head tipped over, two white eyes.
        static float BuildEcho(Transform v)
        {
            var body = Anomaly("M_Anomaly_Echo", new Color(0.22f, 0.12f, 0.34f), 0.4f);
            var eyes = Anomaly("M_Anomaly_EchoEyes", new Color(4f, 4f, 4f), 0.8f);
            Shape(v, PrimitiveType.Capsule, new Vector3(0f, 2.2f, 0f), new Vector3(0.45f, 1.1f, 0.3f), body);
            Shape(v, PrimitiveType.Sphere, new Vector3(0.22f, 3.55f, 0f), new Vector3(0.55f, 0.75f, 0.5f), body);
            foreach (float x in new[] { -0.12f, 0.12f })
                Shape(v, PrimitiveType.Capsule, new Vector3(x, 0.65f, 0f), new Vector3(0.14f, 0.7f, 0.14f), body);
            foreach (float x in new[] { -0.55f, 0.55f })
                Shape(v, PrimitiveType.Capsule, new Vector3(x, 1.7f, 0f), new Vector3(0.11f, 1.35f, 0.11f), body);
            foreach (float x in new[] { 0.12f, 0.34f })
                Shape(v, PrimitiveType.Sphere, new Vector3(x, 3.62f, 0.25f), Vector3.one * 0.1f, eyes);
            return 2.6f;
        }

        static void Shape(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ helpers
        static Transform Child(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null) return child;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static T Get<T>(GameObject go) where T : Component
            => go.TryGetComponent(out T c) ? c : go.AddComponent<T>();

        static TextMesh Label(Transform parent, string name, Material material, float size, Color color)
        {
            var go = Child(parent, name).gameObject;
            var text = Get<TextMesh>(go);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            text.fontSize = 64;
            text.characterSize = size;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            Get<MeshRenderer>(go).sharedMaterial = material;
            Get<WorldLabel>(go);
            return text;
        }

        static Material Anomaly(string name, Color color, float flicker)
            => MakeMaterial(name, "SomethingIsCalling/AnomalyUnlit", m =>
            {
                m.SetColor("_Color", color);
                m.SetFloat("_Flicker", flicker);
                m.enableInstancing = true;
            });

        static Material MakeMaterial(string name, string shader, System.Action<Material> configure)
        {
            Folder(MaterialDir);
            string path = $"{MaterialDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shader));
            configure?.Invoke(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        static Material LookoutMaterial(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/LookoutTower/Materials/{name}.mat");
            if (m == null) throw new System.InvalidOperationException($"Missing material {name}");
            return m;
        }

        static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/LookoutTower/Audio/{name}.ogg");
    }
}
