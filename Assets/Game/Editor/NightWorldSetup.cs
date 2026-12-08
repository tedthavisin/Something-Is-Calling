using System.Collections.Generic;
using System.Linq;
using LookoutTower;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static SomethingIsCalling.EditorTools.SetupUtil;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// The changes that make the tower match Ruth's calls: the wood by the door (D01), missing planks in the catwalk, one in the east
    /// catwalk with the top of the stairs below it (D06), the trapdoor's electric bolt (D03, rule five), the flashlight's
    /// battery (D09), the comfort of the stove and lamps, and the thing on the stairs. Called by <see cref="NightSetup"/>.
    /// </summary>
    static class NightWorldSetup
    {
        const string TowerPrefab = "Assets/LookoutTower/Prefabs/LookoutTower.prefab";
        const string GeneratedDir = "Assets/Game/Generated/Catwalk";

        // Tower coordinates (the tower stands at the origin, unrotated). The cab floor and catwalk are at 30.5.
        const float Floor = 30.5f;
        // D01: against the south wall, east of the door (the door swings across x -0.43..0.43)
        static readonly Vector3 PilePos = new Vector3(1.6f, Floor, -3.15f);
        // D06: one plank missing from the east catwalk (x 3.65..4.65), in line with the top of the stairs
        const float GapZ = -1.3f, GapWidth = 0.26f;
        // Every missing plank, the stairs one first. Each is given as if on the east catwalk (a strip across it at z), and
        // turned about the tower's centre by yaw to its own side: 180 west, -90 north, 90 south. All sit between the
        // railing posts (at 0.92, 1.84 and 2.76 either side of each side's middle) and away from the door.
        static readonly (float yaw, float z)[] Gaps =
        {
            (0f, GapZ),       // east, over the top of the stairs
            (180f, GapZ),     // west, z 1.3: the other side
            (-90f, -2.27f),   // north, x 2.27: one whole plank (north and south the planks run across the catwalk)
            (90f, -2.33f),    // south, x -2.33 (the door is at x 0)
            (0f, 2.3f),       // east, z 2.3
        };
        const float DeckBottom = 30.4f, DeckTop = 30.515f, CatwalkInner = 3.64f;

        // The stairs (Tower_Stairs) are a switchback in the tower's core: landings every 1.4 m, alternately at the south
        // end (z -1.72..-0.86) and the north end (z 0.86..1.72); flights up to a south landing climb the east lane
        // (x -0.28), flights up to a north landing the west lane (x -1.24). The top landing is the south one at 28.05,
        // at the foot of the ship's ladder under the trapdoor.
        const float TopLanding = 28.05f, LandingStep = 1.4f, LaneEast = -0.28f, LaneWest = -1.24f, LandingEdge = 0.86f;
        const int Landings = 20;

        public static void SetUpTower()
        {
            var root = PrefabUtility.LoadPrefabContents(TowerPrefab);
            try
            {
                var all = root.GetComponentsInChildren<Transform>(true);
                var pile = all.FirstOrDefault(t => t.name == "Prop_Firewood");
                if (pile != null) pile.SetPositionAndRotation(root.transform.TransformPoint(PilePos), root.transform.rotation);
                CutPlankGap(root);
                PlankStubs(root);
                PrefabUtility.SaveAsPrefabAsset(root, TowerPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------------ kneeling at the missing plank
        /// <summary>
        /// The stairs only show through the missing plank from low down (eyes about 0.7 m up): a <see cref="KneelSpot"/>
        /// there lets a crouch (C, or a stick click in VR) go that low, with a hint until the player first crouches.
        /// </summary>
        public static void SetUpKneelSpot(Transform root, Transform tower, Material textMaterial)
        {
            var spot = Child(root, "Kneel Spot (Missing Plank)");
            spot.SetPositionAndRotation(tower.TransformPoint(new Vector3((CatwalkInner + 4.55f) * 0.5f, Floor, GapZ)), tower.rotation);
            var kneel = Get<KneelSpot>(spot.gameObject);
            kneel.eyeHeight = 0.7f;
            kneel.radius = 1.3f;
            var hint = Label(spot, "Hint", textMaterial, 0.0035f, new Color(0.95f, 0.85f, 0.6f));
            hint.text = kneel.vrHint;
            hint.gameObject.SetActive(false);
            kneel.hint = hint;
            EditorUtility.SetDirty(kneel);
        }

        // ------------------------------------------------------------------ the missing plank
        // The deck is part of the one Cab_Shell mesh, and the tower's collision is a separate mesh on "Colliders": both get
        // the same strip cut out of the east catwalk.
        static void CutPlankGap(GameObject root)
        {
            var shell = root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == "Cab_Shell");
            if (shell == null) Debug.LogWarning("[Night] No Cab_Shell: no plank gap.");
            else
            {
                var cut = CutGap(shell.sharedMesh, shell.transform, root.transform, "Cab_Shell_PlankGap", true);
                foreach (var c in root.GetComponentsInChildren<MeshCollider>(true).Where(c => c.sharedMesh == shell.sharedMesh))
                    c.sharedMesh = cut;
                shell.sharedMesh = cut;
            }
            foreach (var c in root.GetComponentsInChildren<MeshCollider>(true).Where(c => c.sharedMesh != null && c.name == "Colliders"))
                c.sharedMesh = CutGap(c.sharedMesh, c.transform, root.transform, c.sharedMesh.name.Replace("_PlankGap", "") + "_PlankGap", false);
            SplitDeckColliders(root);
        }

        /// <summary>
        /// What's left of each missing plank: a broken stub still nailed down at each end of the gap, at the cab wall and at
        /// the catwalk's edge. The long sides of the gap are the neighbouring planks' edges, which the cut already closes.
        /// </summary>
        static void PlankStubs(GameObject root)
        {
            AssetDatabase.ImportAsset(NightModelPath, ImportAssetOptions.ForceSynchronousImport);
            var group = Child(root.transform, "Missing Plank Stubs");
            group.localPosition = Vector3.zero;
            group.localRotation = Quaternion.identity;
            for (int i = group.childCount - 1; i >= 0; i--) Object.DestroyImmediate(group.GetChild(i).gameObject);
            for (int i = 0; i < Gaps.Length; i++)
            {
                var gap = Child(group, $"Gap {i + 1}");
                gap.localPosition = Vector3.zero;
                gap.localRotation = Quaternion.Euler(0f, Gaps[i].yaw, 0f);
                // pivots at the nailed end, mid-thickness (the stubs are 4 cm thick, flush with the deck top)
                NightPart(gap, "Stub Wall", "PlankStub_A", new Vector3(CatwalkInner + 0.01f, Floor - 0.02f, Gaps[i].z));
                var outer = NightPart(gap, "Stub Edge", "PlankStub_B", new Vector3(4.65f, Floor - 0.02f, Gaps[i].z));
                outer.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
        }

        /// <summary>
        /// <paramref name="source"/> with the plank strips (<see cref="Gaps"/>) cut out of the catwalk deck, saved in the
        /// Generated folder. A strip already cut is left as it is, so a new one can be added to a cut mesh.
        /// <paramref name="caps"/>: close the cut plank ends.
        /// </summary>
        static Mesh CutGap(Mesh source, Transform meshT, Transform root, string name, bool caps)
        {
            string path = $"{GeneratedDir}/{name}.asset";
            var towerToLocal = meshT.worldToLocalMatrix * root.localToWorldMatrix;
            var mesh = Object.Instantiate(source);
            mesh.name = name;
            int cut = 0;
            foreach (var gap in Gaps)
            {
                // in this gap's frame the gap is on the east catwalk: "tower space" for the cutter below
                var toLocal = towerToLocal * Matrix4x4.Rotate(Quaternion.Euler(0f, gap.yaw, 0f));
                var toTower = toLocal.inverse;
                var cutter = new MeshCutter(mesh);
                float g0 = gap.z - GapWidth / 2, g1 = gap.z + GapWidth / 2;
                var westOfDeck = new Plane(Vector3.left, CatwalkInner);           // x <= inner
                var onDeck = new Plane(Vector3.right, -CatwalkInner);             // x >= inner
                var south = new Plane(Vector3.back, g0);                          // z <= g0
                var north = new Plane(Vector3.forward, -g1);                      // z >= g1
                const float e = 0.002f;     // a triangle that only touches the strip's edge (an earlier cut) stays
                int removed = 0;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var tris = mesh.GetTriangles(s);
                    var keep = new List<int>();
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        var tri = new[] { tris[i], tris[i + 1], tris[i + 2] };
                        var p = tri.Select(v => toTower.MultiplyPoint3x4(cutter.Pos[v])).ToArray();
                        // the deck slab: anything between its underside and its top that reaches into the strip
                        bool deck = p.All(v => v.y >= DeckBottom - 0.02f && v.y <= DeckTop)
                                    && p.Max(v => v.x) > CatwalkInner + e && p.Max(v => v.z) > g0 + e && p.Min(v => v.z) < g1 - e;
                        if (!deck)
                        {
                            keep.AddRange(tri);
                            continue;
                        }
                        removed++;
                        keep.AddRange(cutter.Clip(tri, toLocal, westOfDeck));
                        foreach (var part in Triangles(cutter.Clip(tri, toLocal, onDeck)))
                        {
                            keep.AddRange(cutter.Clip(part, toLocal, south));
                            keep.AddRange(cutter.Clip(part, toLocal, north));
                        }
                    }
                    cutter.Sub[s] = keep;
                }
                if (removed == 0) continue;     // already cut
                if (caps)
                {
                    // the cut ends of the planks
                    int deckSub = Enumerable.Range(0, mesh.subMeshCount).OrderByDescending(s => cutter.Sub[s].Count).First();
                    foreach (float z in new[] { g0, g1 })
                    {
                        var n = z < gap.z ? Vector3.forward : Vector3.back;
                        cutter.Quad(deckSub, toLocal,
                            new Vector3(CatwalkInner + 0.01f, DeckBottom, z), new Vector3(4.65f, DeckBottom, z),
                            new Vector3(4.65f, Floor, z), new Vector3(CatwalkInner + 0.01f, Floor, z), n);
                    }
                }
                cutter.Apply();
                cut++;
                Debug.Log($"[Night] Catwalk plank gap cut in {source.name}: {removed} deck triangles split (yaw {gap.yaw}, z {gap.z:0.00}).");
            }
            if (cut == 0)
            {
                Object.DestroyImmediate(mesh);
                if (AssetDatabase.GetAssetPath(source) == path) Debug.Log($"[Night] {name} already cut.");
                else Debug.LogWarning($"[Night] Found no catwalk deck to cut in {source.name}.");
                return source;
            }
            Folder("Assets/Game/Generated");
            Folder(GeneratedDir);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); existing.MarkModified(); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static IEnumerable<int[]> Triangles(List<int> indices)
        {
            for (int i = 0; i + 2 < indices.Count; i += 3) yield return new[] { indices[i], indices[i + 1], indices[i + 2] };
        }

        /// <summary>The deck's box collider gets the same gap, so a beam (or a look) can go down through it.</summary>
        static void SplitDeckColliders(GameObject root)
        {
            var at = root.transform.TransformPoint(new Vector3(4.15f, Floor - 0.05f, GapZ));
            foreach (var box in root.GetComponentsInChildren<BoxCollider>(true).ToList())
            {
                if (!box.bounds.Contains(at) || box.bounds.size.z < 2f) continue;
                var t = box.transform;
                // only an unrotated box along z can be split this way
                if (Quaternion.Angle(t.rotation, root.transform.rotation) > 0.5f) continue;
                var b = box.bounds;
                float g0 = GapZ - GapWidth / 2, g1 = GapZ + GapWidth / 2;
                var south = new Bounds(); south.SetMinMax(b.min, new Vector3(b.max.x, b.max.y, root.transform.TransformPoint(0, 0, g0).z));
                var north = new Bounds(); north.SetMinMax(new Vector3(b.min.x, b.min.y, root.transform.TransformPoint(0, 0, g1).z), b.max);
                box.center = t.InverseTransformPoint(south.center);
                box.size = Vector3.Scale(south.size, new Vector3(1f / t.lossyScale.x, 1f / t.lossyScale.y, 1f / t.lossyScale.z));
                var other = box.gameObject.AddComponent<BoxCollider>();
                other.center = t.InverseTransformPoint(north.center);
                other.size = Vector3.Scale(north.size, new Vector3(1f / t.lossyScale.x, 1f / t.lossyScale.y, 1f / t.lossyScale.z));
                other.sharedMaterial = box.sharedMaterial;
                Debug.Log($"[Night] Split the deck collider on {box.name} at the gap.");
            }
        }

        // ------------------------------------------------------------------ scene
        public static void SetUpScene(Scene scene, Transform root, NightDirector director, EchoPool pool, Material textMaterial)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var tower = all.First(t => t.name == "LookoutTower");
            var cab = all.First(t => t.name == "CabCentre");
            var trapdoorT = all.First(t => t.name == "Trapdoor" && t.GetComponent<HingedOpenable>() != null);
            var trapdoor = trapdoorT.GetComponent<HingedOpenable>();

            root.gameObject.AddComponent<Comfort>();
            var pile = all.FirstOrDefault(t => t.name == "Prop_Firewood");
            if (pile != null) pile.SetPositionAndRotation(tower.TransformPoint(PilePos), tower.rotation);

            // the bolt: a plate in the floor at the trapdoor's east edge
            var boltRoot = Child(root, "Trapdoor Bolt");
            boltRoot.SetPositionAndRotation(tower.TransformPoint(new Vector3(-0.74f, Floor + 0.012f, -0.55f)), tower.rotation);
            // models from NightParts.fbx (build_night.py): the bolt is shot towards the trapdoor (-X) when locked
            NightPart(boltRoot, "Base", "TrapdoorBoltBase", Vector3.zero);
            var bolt = NightPart(boltRoot, "Bolt", "TrapdoorBoltPin", new Vector3(-0.05f, 0.012f, 0f));
            var light = NightPart(boltRoot, "Lamp", "TrapdoorBoltLamp", new Vector3(0.031f, 0.016f, 0.055f), false);
            var boltBox = boltRoot.gameObject.AddComponent<BoxCollider>();
            boltBox.center = new Vector3(0f, 0.03f, 0f);
            boltBox.size = new Vector3(0.2f, 0.08f, 0.22f);
            var lockC = boltRoot.gameObject.AddComponent<TrapdoorLock>();
            lockC.trapdoor = trapdoor;
            lockC.bolt = bolt;
            lockC.boltTravel = 0.04f;
            lockC.lockSound = SoundCue.Of(Clip("ratchet_slow"), 0f, 0.15f, 0.6f, 0.7f);
            lockC.unlockSound = SoundCue.Of(Clip("ratchet_slow"), 0f, 0.15f, 0.6f, 1.1f);
            lockC.deadSound = SoundCue.Of(Clip("ratchet_slow"), 0f, 0.05f, 0.3f, 0.5f);
            var lamp = Get<PoweredLight>(light.gameObject);
            lamp.glowRenderers = new[] { light.GetComponent<Renderer>() };
            lamp.glowMaterial = ProjectMaterial("M_BulbGlow");
            // red while locked, green while unlocked: a bigger lens than the model's, and a soft pool of its colour on
            // the floor so it reads across the dark cab (a real point light there loses out to the per-object light limit)
            light.localScale = Vector3.one * 1.6f;
            var oldLight = light.Find("Lamp Light");
            if (oldLight != null) Object.DestroyImmediate(oldLight.gameObject);
            var lampPool = Child(boltRoot, "Lamp Floor Glow");
            lampPool.localPosition = new Vector3(light.localPosition.x, 0.004f - 0.012f, light.localPosition.z);
            lampPool.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lampPool.localScale = Vector3.one * 0.45f;    // a small lamp's spill: ~20 cm out from the bolt
            Get<MeshFilter>(lampPool.gameObject).sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var poolR = Get<MeshRenderer>(lampPool.gameObject);
            poolR.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/M_LockLampPool.mat");
            poolR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            poolR.receiveShadows = false;
            lockC.floorGlow = poolR;
            lockC.lamp = lamp;
            lockC.rattleSound = SoundCue.Of(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Trapdoor/trapdoor_rattle.wav"),
                                            0f, 0f, 0.9f, 1f, 0.04f);

            // the flashlight's battery
            var flashlight = all.Select(t => t.GetComponent<Flashlight>()).FirstOrDefault(f => f != null);
            if (flashlight != null)
            {
                ToolBeltSetup.SetUpFlashlightBeam(flashlight);     // brighter, with a beam you can see
                var battery = Get<FlashlightBattery>(flashlight.gameObject);
                battery.charger = all.Select(t => t.GetComponent<FlashlightCharger>()).FirstOrDefault(c => c != null);
                EditorUtility.SetDirty(battery);
                // LEDs on the flashlight showing the charge
                var meter = Get<FlashlightBatteryMeter>(flashlight.gameObject);
                meter.ledOn = AssetDatabase.LoadAssetAtPath<Material>("Assets/Flashlight/M_ChargerLedOn.mat");
                meter.ledOff = AssetDatabase.LoadAssetAtPath<Material>("Assets/Flashlight/M_ChargerLedOff.mat");
                meter.ledLow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Flashlight/M_BatteryLedLow.mat");
                EditorUtility.SetDirty(meter);
            }

            SetUpBinoculars(all, root);
            SetUpPhoto(all, root, tower, textMaterial);
            SetUpKneelSpot(root, tower, textMaterial);

            // the Echo: the one skinwalker (the forest atmosphere's prowler), which also comes up the stairs
            var walker = all.Select(t => t.GetComponent<SkinwalkerController>()).FirstOrDefault(w => w != null);
            if (walker == null) { Debug.LogWarning("[Night] No skinwalker in the scene: no Echo."); return; }
            var path = Child(root, "Stalker Path");
            for (int i = path.childCount - 1; i >= 0; i--) Object.DestroyImmediate(path.GetChild(i).gameObject);
            var points = StairPath().Select((p, i) =>
            {
                var w = Child(path, $"Step {i:00}");
                w.position = tower.TransformPoint(p);
                return w;
            }).ToArray();
            var inside = Child(root, "Stalker Inside");
            inside.SetPositionAndRotation(tower.TransformPoint(new Vector3(-1.25f, Floor, 0.75f)), tower.rotation);

            var stalker = Get<EchoStairs>(walker.gameObject);
            stalker.walker = walker;
            stalker.path = points;
            stalker.inside = inside;
            stalker.trapdoorLock = lockC;
            stalker.trapdoor = trapdoor;
            stalker.flashlight = flashlight;
            stalker.cabCentre = cab;
            // the stair core (x -1.92..0.40, z -2.02..1.92), from the ground to just under the cab floor
            stalker.seeThrough = new Bounds(tower.TransformPoint(new Vector3(-0.76f, (Floor - 0.25f) / 2f, -0.05f)),
                                            new Vector3(2.52f, Floor - 0.25f, 4.14f));
            stalker.climbFrom = 0;    // it runs in from the forest and climbs every flight
            stalker.knock = SoundCue.Of(Clip("door_close"), 0f, 0.25f, 0.9f, 0.7f, 0.1f);
            stalker.knockGap = new Vector2(1.6f, 2.4f);     // each knock clip is a group of knocks, ~1 s
            stalker.bangGap = new Vector2(1.5f, 2.6f);
            stalker.footstep = SoundCue.Of(Clip("creak_floor"), 0f, 0.35f, 0.5f, 0.9f, 0.15f);
            walker.transform.position = points[0].position;
            EditorUtility.SetDirty(stalker);

            // its noises: the gallop and breathing on the stairs, claws on the legs, knocks under the trapdoor
            var sounds = Get<SkinwalkerSounds>(walker.gameObject);
            SetUpSkinwalkerSounds(sounds, walker);
            stalker.sounds = sounds;

            // a player who stays out on the catwalk too long: it climbs a leg and comes for them
            var catwalk = Get<EchoCatwalk>(walker.gameObject);
            catwalk.walker = walker;
            catwalk.sounds = sounds;
            catwalk.tower = tower;
            catwalk.cabDoor = tower.GetComponentsInChildren<HingedOpenable>(true).FirstOrDefault(h => h.name == "Door");
            EditorUtility.SetDirty(catwalk);

            // one brain for the body: the prowl (tuned in the scene, kept as it is) and the stairs are its behaviours
            var echo = Get<Echo>(walker.gameObject);
            echo.director = director;
            echo.pool = pool;
            echo.prowl = walker.GetComponent<EchoProwl>();
            echo.stairs = stalker;
            echo.catwalk = catwalk;
            echo.sounds = sounds;
            var aim = Child(walker.transform, "Echo Aim");
            aim.localPosition = Vector3.up * 1.4f;
            aim.localRotation = Quaternion.identity;
            echo.aim = aim;
            var shine = walker.GetComponent<EchoEyeshine>();
            if (shine != null) { shine.echo = echo; EditorUtility.SetDirty(shine); }
            if (echo.prowl == null) Debug.LogWarning("[Night] The skinwalker has no EchoProwl: it waits out of sight between visits.");
            EditorUtility.SetDirty(echo);

            // now and then, a cry for help from deep in the trees (Tools/MonsterAudio/build_lure_audio.py)
            var cries = Get<EchoLureCries>(walker.gameObject);
            cries.director = director;
            cries.echo = echo;
            cries.towerCentre = new Vector3(tower.position.x, 0f, tower.position.z);
            cries.cries = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Monster/Skinwalker/Audio/Lure" })
                .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(c => c != null).OrderBy(c => c.name).ToArray();
            if (cries.cries.Length == 0) Debug.LogWarning("[Night] No lure cries in Monster/Skinwalker/Audio/Lure.");
            EditorUtility.SetDirty(cries);
        }

        /// <summary>The skinwalker's generated noises (Tools/MonsterAudio/generate_skinwalker_audio.py).</summary>
        public static void SetUpSkinwalkerSounds(SkinwalkerSounds sounds, SkinwalkerController walker)
        {
            const string dir = "Assets/Monster/Skinwalker/Audio/";
            AudioClip A(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>(dir + n + ".wav");
            sounds.steps = new[] { A("sw_step_1"), A("sw_step_2"), A("sw_step_3"), A("sw_step_4") };
            sounds.claws = new[] { A("sw_claw_1"), A("sw_claw_2"), A("sw_claw_3") };
            sounds.breathLoop = A("sw_breath_loop");
            sounds.shriek = A("sw_shriek");
            sounds.bangs = new[] { A("sw_knock_1"), A("sw_knock_2"), A("sw_knock_3") };
            sounds.scratch = A("sw_scratch");
            sounds.bite = A("sw_bite");
            sounds.frameCreak = A("sw_frame_groan");
            sounds.frameHits = new[] { A("sw_frame_1"), A("sw_frame_2"), A("sw_frame_3") };
            sounds.woodCreak = Clip("creak_floor");
            sounds.thuds = new[] { A("sw_thud_1"), A("sw_thud_2"), A("sw_thud_3") };
            sounds.legBooms = new[] { A("sw_leg_boom_1"), A("sw_leg_boom_2"), A("sw_leg_boom_3") };
            var idle = walker.GetComponentInChildren<SkinwalkerIdle>();
            if (idle != null && idle.head != null) sounds.breathAnchor = idle.head;
            EditorUtility.SetDirty(sounds);
        }

        /// <summary>Bottom to top, in tower coordinates: each flight's foot and head, then the foot of the ladder.</summary>
        static List<Vector3> StairPath()
        {
            var list = new List<Vector3>();
            for (int k = Landings - 1; k >= 0; k--)
            {
                float upper = TopLanding - k * LandingStep;
                bool upperSouth = k % 2 == 0;
                float lane = upperSouth ? LaneEast : LaneWest;
                float zFrom = upperSouth ? LandingEdge : -LandingEdge;
                list.Add(new Vector3(lane, upper - LandingStep, zFrom + Mathf.Sign(zFrom) * 0.35f));   // on the landing below
                list.Add(new Vector3(lane, upper, -zFrom - Mathf.Sign(zFrom) * 0.35f));                // on the landing above
            }
            list.Add(new Vector3(LaneWest, TopLanding, -1.0f));   // under the hatch
            return list;
        }

        // ------------------------------------------------------------------ D08: binoculars and the daylight photo
        const string PhotoPath = "Assets/Game/Generated/ValleyPhoto.png";
        const int PhotoTileW = 512, PhotoTileH = 384;

        /// <summary>Where the binoculars lie, tower space: the front left of the east desk (top at Floor + 0.76),
        /// left of the chair and well away from the lantern, so their prompt isn't lost in its light.</summary>
        static readonly Vector3 BinocularsOnDesk = new Vector3(3.0f, Floor + 0.76f, 0.19f);
        /// <summary>The binoculars model's barrels point out through the objectives at this yaw, in its own space.</summary>
        public const float BinocularsBarrelYaw = -65f;

        static void SetUpBinoculars(List<Transform> all, Transform root)
        {
            var t = all.FirstOrDefault(x => x.name == "Prop_Binoculars");
            if (t == null) { Debug.LogWarning("[Night] No Prop_Binoculars: no binoculars."); return; }
            var go = t.gameObject;
            // forest-atmosphere's scene hid this prop for binoculars of its own, which were merged away: it's the one pair
            if (!go.activeSelf) { go.SetActive(true); Debug.Log("[Night] Prop_Binoculars was hidden: shown again."); }
            if (go.GetComponentInChildren<Collider>() == null)
            {
                var renderers = go.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    var b = renderers[0].bounds;
                    foreach (var r in renderers) b.Encapsulate(r.bounds);
                    var box = go.AddComponent<BoxCollider>();
                    box.center = t.InverseTransformPoint(b.center);
                    var s = t.InverseTransformVector(b.size);
                    box.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)) + Vector3.one * 0.02f;
                }
            }
            // on the front edge of the desk under the east windows, within easy reach of whoever stands at it, lying
            // with the eyepieces towards them (the model's barrels run at -65 degrees, so turned 155 they point east)
            var tower = all.First(x => x.name == "LookoutTower");
            t.SetPositionAndRotation(tower.TransformPoint(BinocularsOnDesk), tower.rotation * Quaternion.Euler(0f, 155f, 0f));
            var body = Get<Rigidbody>(go);
            body.isKinematic = true;
            body.useGravity = false;
            var rest = Child(root, "Binoculars Rest");
            rest.SetPositionAndRotation(t.position, t.rotation);
            var bino = Get<Binoculars>(go);
            bino.rest = rest;
            bino.lensMaterial = MakeMaterial("M_BinocularLens", "SomethingIsCalling/BinocularLens", null);
            bino.raise = SoundCue.Of(Clip("paper_handling"), 0f, 0.2f, 0.25f, 1.4f);
            bino.holdPosition = new Vector3(0.12f, -0.16f, 0.32f);
            bino.holdRotation = new Vector3(0f, -BinocularsBarrelYaw, 0f);    // desktop: barrels pointing ahead
            bino.eyeDistance = 0.18f;
            bino.letGoDistance = 0.26f;
            bino.lensResolution = 1440;
            bino.viewDistance = 20f;
            bino.textMaterial = AssetDatabase.LoadAssetAtPath<Material>(SetupUtil.MaterialDir + "/M_WorldText.mat");
            EditorUtility.SetDirty(bino);
        }

        /// <summary>
        /// The photo of the valley by day (I08), pinned to the map board: the four sides as seen from the catwalk,
        /// rendered here under a borrowed sun with the anomalies hidden.
        /// </summary>
        static void SetUpPhoto(List<Transform> all, Transform root, Transform tower, Material textMaterial)
        {
            var board = all.FirstOrDefault(x => x.name == "Prop_MapBoard");
            if (board == null) { Debug.LogWarning("[Night] No Prop_MapBoard: no photo."); return; }
            var tex = RenderValley(all, tower);
            // unlit, a little dimmed: readable in the dark cab without a lamp next to it
            var mat = MakeMaterial("M_ValleyPhoto", "Universal Render Pipeline/Unlit", null);
            mat.shader = Shader.Find("Universal Render Pipeline/Unlit");
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mat.SetColor("_BaseColor", new Color(0.55f, 0.55f, 0.55f));
            EditorUtility.SetDirty(mat);

            var renderers = board.GetComponentsInChildren<Renderer>();
            var b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(board.position + Vector3.up * 1f, new Vector3(0.9f, 0.6f, 0.05f));
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            var photo = Child(root, "Valley Photo");
            // the board hangs on the south wall, facing north into the cab
            float w = Mathf.Min(b.size.x * 0.86f, b.size.y * 0.86f * PhotoTileW / PhotoTileH);
            float h = w * PhotoTileH / PhotoTileW;
            photo.SetPositionAndRotation(new Vector3(b.center.x, b.center.y, b.max.z + 0.004f), tower.rotation * Quaternion.Euler(0f, 180f, 0f));
            // the print model is 1 wide and 0.75 tall (the picture's shape), with a paper border, pins and a curl
            var quad = NightPart(photo, "Print", "PhotoPrint", Vector3.zero);
            quad.localScale = Vector3.one * w;
            // which side each quarter shows
            string[] names = { "N", "E", "S", "W" };
            for (int i = 0; i < 4; i++)
            {
                var label = Label(photo, "Label " + names[i], textMaterial, 0.004f, new Color(1f, 0.95f, 0.75f));
                label.text = names[i];
                label.transform.localPosition = new Vector3(i % 2 == 0 ? -0.5f * w + 0.03f : 0.03f, i < 2 ? 0.5f * h - 0.03f : -0.03f, -0.002f);
                label.transform.localRotation = Quaternion.identity;
            }
            var caption = Label(photo, "Caption", textMaterial, 0.0035f, new Color(0.9f, 0.9f, 0.85f));
            caption.text = "THE VALLEY BY DAY";
            caption.transform.localPosition = new Vector3(0f, -0.5f * h - 0.025f, -0.002f);
            caption.transform.localRotation = Quaternion.identity;
        }

        /// <summary>Renders north, east, south and west from the catwalk by daylight into a 2x2 picture, saved as a PNG.</summary>
        static Texture2D RenderValley(List<Transform> all, Transform tower)
        {
            var cab = all.First(t => t.name == "CabCentre");
            var hidden = all.Where(t => t.GetComponent<SightingTarget>() != null || t.GetComponent<SkinwalkerController>() != null)
                            .Select(t => t.gameObject).Where(g => g.activeSelf).ToList();
            var suns = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).ToList();
            var sunState = suns.Select(l => (l.intensity, l.color, l.transform.rotation, l.shadows)).ToList();
            var ambientMode = RenderSettings.ambientMode;
            var ambientLight = RenderSettings.ambientLight;
            bool fog = RenderSettings.fog;
            var go = new GameObject("Photo Camera");
            var rt = new RenderTexture(PhotoTileW, PhotoTileH, 24);
            var tex = new Texture2D(PhotoTileW * 2, PhotoTileH * 2, TextureFormat.RGB24, false);
            try
            {
                foreach (var g in hidden) g.SetActive(false);
                foreach (var l in suns)
                {
                    l.intensity = 1.4f;
                    l.color = new Color(1f, 0.96f, 0.88f);
                    l.transform.rotation = Quaternion.Euler(48f, 35f, 0f);
                    l.shadows = LightShadows.Soft;
                }
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.62f, 0.66f, 0.72f);
                RenderSettings.fog = false;
                DynamicGI.UpdateEnvironment();

                var cam = go.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.62f, 0.74f, 0.88f);
                cam.aspect = (float)PhotoTileW / PhotoTileH;
                cam.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(45f * Mathf.Deg2Rad) / cam.aspect) * Mathf.Rad2Deg;   // 90 degrees across
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 3000f;
                cam.targetTexture = rt;
                // the first render can catch shaders and textures still loading: render each side twice, keep the second
                for (int pass = 0; pass < 8; pass++)
                {
                    int i = pass / 2;
                    float yaw = i * 90f;
                    var dir = tower.rotation * Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    var pos = cab.position + dir * 4.75f;
                    pos.y = tower.TransformPoint(new Vector3(0f, Floor + 1.65f, 0f)).y;
                    go.transform.SetPositionAndRotation(pos, tower.rotation * Quaternion.Euler(11f, yaw, 0f));
                    cam.Render();
                    if (pass % 2 == 0) continue;
                    RenderTexture.active = rt;
                    // N top left, E top right, S bottom left, W bottom right (texture rows start at the bottom)
                    tex.ReadPixels(new Rect(0, 0, PhotoTileW, PhotoTileH), i % 2 * PhotoTileW, i < 2 ? PhotoTileH : 0);
                    RenderTexture.active = null;
                }
                tex.Apply();
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(go);
                rt.Release();
                Object.DestroyImmediate(rt);
                foreach (var g in hidden) g.SetActive(true);
                for (int i = 0; i < suns.Count; i++)
                {
                    suns[i].intensity = sunState[i].intensity;
                    suns[i].color = sunState[i].color;
                    suns[i].transform.rotation = sunState[i].rotation;
                    suns[i].shadows = sunState[i].shadows;
                }
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientLight = ambientLight;
                RenderSettings.fog = fog;
                DynamicGI.UpdateEnvironment();
            }
            Folder("Assets/Game/Generated");
            System.IO.File.WriteAllBytes(PhotoPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(PhotoPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(PhotoPath);
        }

        // ------------------------------------------------------------------ mesh clipping
        /// <summary>Clips triangles of a mesh against planes, keeping every vertex channel by interpolation.</summary>
        class MeshCutter
        {
            readonly Mesh _mesh;
            public readonly List<Vector3> Pos = new List<Vector3>();
            readonly List<Vector3> _nrm = new List<Vector3>();
            readonly List<Vector4> _tan = new List<Vector4>();
            readonly List<Color> _col = new List<Color>();
            readonly List<Vector4>[] _uv = new List<Vector4>[4];
            public readonly List<int>[] Sub;

            public MeshCutter(Mesh mesh)
            {
                _mesh = mesh;
                mesh.GetVertices(Pos);
                mesh.GetNormals(_nrm);
                mesh.GetTangents(_tan);
                mesh.GetColors(_col);
                for (int c = 0; c < 4; c++) { _uv[c] = new List<Vector4>(); mesh.GetUVs(c, _uv[c]); }
                Sub = new List<int>[mesh.subMeshCount];
            }

            int Lerp(int a, int b, float t)
            {
                Pos.Add(Vector3.Lerp(Pos[a], Pos[b], t));
                if (_nrm.Count > 0) _nrm.Add(Vector3.Lerp(_nrm[a], _nrm[b], t).normalized);
                if (_tan.Count > 0) _tan.Add(Vector4.Lerp(_tan[a], _tan[b], t));
                if (_col.Count > 0) _col.Add(Color.Lerp(_col[a], _col[b], t));
                foreach (var uv in _uv) if (uv.Count > 0) uv.Add(Vector4.Lerp(uv[a], uv[b], t));
                return Pos.Count - 1;
            }

            /// <summary>The part of the triangle on the plane's positive side, as triangles. The plane is in tower space.</summary>
            public List<int> Clip(int[] tri, Matrix4x4 toLocal, Plane towerPlane)
            {
                var toTower = toLocal.inverse;
                var poly = tri.ToList();
                var output = new List<int>();
                for (int i = 0; i < poly.Count; i++)
                {
                    int a = poly[i], b = poly[(i + 1) % poly.Count];
                    float da = towerPlane.GetDistanceToPoint(toTower.MultiplyPoint3x4(Pos[a]));
                    float db = towerPlane.GetDistanceToPoint(toTower.MultiplyPoint3x4(Pos[b]));
                    if (da >= 0f) output.Add(a);
                    if (da >= 0f != db >= 0f) output.Add(Lerp(a, b, da / (da - db)));
                }
                var result = new List<int>();
                for (int i = 1; i + 1 < output.Count; i++) { result.Add(output[0]); result.Add(output[i]); result.Add(output[i + 1]); }
                return result;
            }

            /// <summary>A quad given in tower space, facing <paramref name="normal"/>.</summary>
            public void Quad(int sub, Matrix4x4 toLocal, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int start = Pos.Count;
                var n = toLocal.MultiplyVector(normal).normalized;
                var corners = new[] { a, b, c, d };
                for (int i = 0; i < 4; i++)
                {
                    Pos.Add(toLocal.MultiplyPoint3x4(corners[i]));
                    if (_nrm.Count > 0) _nrm.Add(n);
                    if (_tan.Count > 0) _tan.Add(new Vector4(1f, 0f, 0f, 1f));
                    if (_col.Count > 0) _col.Add(Color.white);
                    foreach (var uv in _uv) if (uv.Count > 0) uv.Add(new Vector4(corners[i].x, corners[i].y, 0f, 0f));
                }
                // wind so the face points along the normal
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
                var idx = flip ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 };
                foreach (int i in idx) Sub[sub].Add(start + i);
            }

            public void Apply()
            {
                _mesh.indexFormat = Pos.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : _mesh.indexFormat;
                _mesh.SetVertices(Pos);
                if (_nrm.Count > 0) _mesh.SetNormals(_nrm);
                if (_tan.Count > 0) _mesh.SetTangents(_tan);
                if (_col.Count > 0) _mesh.SetColors(_col);
                for (int c = 0; c < 4; c++) if (_uv[c].Count > 0) _mesh.SetUVs(c, _uv[c]);
                for (int s = 0; s < Sub.Length; s++) _mesh.SetTriangles(Sub[s], s);
                _mesh.RecalculateBounds();
            }
        }
    }
}
