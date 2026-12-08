using System.Linq;
using LookoutTower;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static SomethingIsCalling.EditorTools.RadioVrSetup;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// The cab's small things, and the parts of the night that hang off them:
    /// <list type="bullet">
    /// <item>Two sticky notes from Ruth: what to do when the power goes out (inside the door), and "check every side,
    /// put the light on it" (by the flashlight charger).</item>
    /// <item>A big wall thermometer by the door that follows the stove (<see cref="CabThermometer"/>).</item>
    /// <item>The flashlight goes back on its charger if it's thrown off the tower (<see cref="ReturnIfLost"/>).</item>
    /// <item>On "NightTask": the player's own lines (<see cref="PlayerThoughts"/>), the hallucinations past 80 insanity
    /// (<see cref="Hallucinations"/>) and the jumpscare that ends a lost night (<see cref="Jumpscare"/>).</item>
    /// </list>
    /// Run after Set Up Night (which runs the night part of this itself). Safe to run again.
    /// </summary>
    public static class CabExtrasSetup
    {
        const string ExtrasName = "Cab Extras";
        const string SkinwalkerPath = "Assets/Monster/Skinwalker/Skinwalker.prefab";
        const string ScreamPath = "Assets/Game/Audio/Jumpscare_Scream.wav";
        // the world-text shader draws vertex colour as-is in linear space, so this is the linear value of a dark blue ink
        static readonly Color Ink = new Color(0.012f, 0.012f, 0.035f);

        const string PowerNote =
            "IF THE POWER GOES OUT\n" +
            "1. Hammer's on the hook outside.\n" +
            "    Knock the ice off the generator.\n" +
            "2. Pull the cord till it catches.\n" +
            "3. LOCK THE TRAPDOOR AGAIN.\n" +
            "    The bolt lets go without power!\n" +
            "                                   - R.";

        const string PatrolNote =
            "CHECK EVERY SIDE\n" +
            "from the catwalk,\n" +
            "not just the stairs.\n" +
            "See something out there?\n" +
            "PUT THE LIGHT ON IT.\n" +
            "They hate the light.   - R.";

        const string RulesTitle = "TOWER FOUR\nNIGHT RULES";

        const string Rules =
            "1.  Ruth calls ON THE HOUR. Never in between.\n" +
            "2.  She opens \"Tower Four, Dispatch.\"\n" +
            "      Your sign first, then hers.\n" +
            "3.  She calls you \"Four\". Never \"kid\".\n" +
            "4.  Reports are looked at FROM THE CAB,\n" +
            "      with the binoculars. Nobody sends\n" +
            "      you out on the catwalk for one.\n" +
            "5.  If it sounds wrong, DON'T ANSWER.\n" +
            "      Don't even key up.\n" +
            "6.  Your own voice on the radio\n" +
            "      is NOT YOU.\n" +
            "7.  KEEP THE TRAPDOOR LOCKED.\n" +
            "      No power, no lock: restart the\n" +
            "      generator, then lock it again.\n" +
            "8.  Keep the stove fed. Cold glass fogs\n" +
            "      over and you're blind up here.\n" +
            "9.  Something on the stairs or catwalk?\n" +
            "      PUT THE LIGHT ON IT.\n" +
            "      (It only charges while the generator runs.)\n" +
            "10. Your relief comes at first light.\n" +
            "      Nobody else comes up this tower.";

        const string RulesFooter = "Cold Creek District Fire Lookout Program";

        [MenuItem("Tools/Something Is Calling/Set Up Cab Extras")]
        public static void Run()
        {
            var scene = SceneManager.GetActiveScene().path == RadioTaskSetup.ScenePath
                ? SceneManager.GetActiveScene() : EditorSceneManager.OpenScene(RadioTaskSetup.ScenePath);
            var textMaterial = AssetDatabase.LoadAssetAtPath<Material>(SetupUtil.MaterialDir + "/M_WorldText.mat");

            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == ExtrasName)) Object.DestroyImmediate(old);
            var extras = new GameObject(ExtrasName);
            SceneManager.MoveGameObjectToScene(extras, scene);
            foreach (var note in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                         .Where(t => t.name.StartsWith("Sticky Note")).ToList())
                Object.DestroyImmediate(note.gameObject);

            // the power note, inside the door (it swings with it)
            var door = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<HingedOpenable>(true))
                .FirstOrDefault(d => d.name == "Door");
            if (door != null)
            {
                var face = WallFace(new Vector3(0.12f, 31.85f, 0f), Vector3.back);
                var note = StickyNote("Sticky Note (Power)", PowerNote, face.point, face.normal, 0.2f, textMaterial);
                note.SetParent(door.transform, true);
            }
            else Debug.LogWarning("[Cab] No door for the power note.");

            // the patrol note, on the wall beside the flashlight charger
            var charger = Find<FlashlightCharger>(scene);
            if (charger != null)
            {
                var c = charger.transform.position;
                var face = WallFace(new Vector3(c.x + 1f, 31.12f, c.z + 0.42f), -charger.transform.forward);
                StickyNote("Sticky Note (Patrol)", PatrolNote, face.point, face.normal, 0.17f, textMaterial).SetParent(extras.transform, true);

                // the flashlight back on the charger when it's thrown off the tower
                var flashlight = Find<Flashlight>(scene);
                if (flashlight != null)
                {
                    var back = SetupUtil.Get<ReturnIfLost>(flashlight.gameObject);
                    back.socket = charger.socket;
                    back.home = charger.socket != null ? charger.socket.GetAttachTransform(null) : null;
                    EditorUtility.SetDirty(back);
                }
            }

            // the rules poster, taped to the inside of the window left of the door, at eye height
            Physics.SyncTransforms();
            var glass = Physics.RaycastAll(new Vector3(-1.4f, 31.95f, 0f), Vector3.back, 6f, ~0, QueryTriggerInteraction.Ignore)
                .OrderBy(h => h.distance).FirstOrDefault();
            var posterAt = glass.collider != null ? glass.point : new Vector3(-1.4f, 31.95f, -3.52f);
            posterAt.y = 32.15f;      // big: from just over the sill to near the top of the glass, between the posts
            var posterNormal = glass.collider != null ? glass.normal : Vector3.forward;
            Poster("Rules Poster", posterAt, posterNormal, 0.9f, 1.2f, textMaterial).SetParent(extras.transform, true);

            // the thermometer, on the strip of wall right of the door
            var stove = Find<WoodStove>(scene);
            var wall = WallFace(new Vector3(0.605f, 31.75f, 0f), Vector3.back);
            BuildThermometer(extras.transform, wall.point, wall.normal, stove, textMaterial);

            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "NightTask");
            var outcome = root != null ? root.GetComponent<NightOutcome>() : null;
            if (outcome != null) WireNight(scene, root, outcome, textMaterial);
            else Debug.LogWarning("[Cab] No NightTask: run Set Up Night first for the thoughts, hallucinations and jumpscare.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Cab] Cab extras set up.");
        }

        /// <summary>The night's extras on "NightTask" (Set Up Night calls this as it rebuilds it).</summary>
        public static void WireNight(Scene scene, GameObject root, NightOutcome outcome, Material textMaterial)
        {
            var director = root.GetComponent<NightDirector>();
            var night = director != null ? director.script : null;
            var skinwalker = AssetDatabase.LoadAssetAtPath<GameObject>(SkinwalkerPath);

            var thoughts = SetupUtil.Get<PlayerThoughts>(root);
            thoughts.director = director;
            thoughts.radio = Find<RadioController>(scene);
            thoughts.blackout = night != null ? night.blackoutThought : null;
            thoughts.patrol = night != null ? night.patrolThought : null;
            thoughts.ownVoiceReaction = night != null ? night.ownVoiceThought : null;
            thoughts.climbing = night != null ? night.climbingThought : null;
            thoughts.binocularsNudge = night != null ? night.binocularsThought : null;
            thoughts.binoculars = Find<Binoculars>(scene);
            thoughts.monster = Find<SkinwalkerSounds>(scene);
            thoughts.textMaterial = textMaterial;
            EditorUtility.SetDirty(thoughts);

            var visions = SetupUtil.Get<Hallucinations>(root);
            visions.director = director;
            visions.figurePrefab = skinwalker;
            visions.catwalkRadius = 4.45f;
            visions.trapdoor = outcome.trapdoor;
            visions.knock = outcome.knock;
            var echo = Find<Echo>(scene);
            visions.footstep = echo != null && echo.stairs != null ? echo.stairs.footstep : default;
            visions.paleMaterial = echo != null ? echo.paleMaterial : null;
            visions.eyeMaterial = echo != null ? echo.eyeMaterial : null;
            visions.bloodMaterial = echo != null ? echo.bloodMaterial : null;
            EditorUtility.SetDirty(visions);

            var taunts = SetupUtil.Get<EchoTaunts>(root);
            taunts.director = director;
            taunts.radio = Find<RadioController>(scene);
            taunts.pool = root.GetComponent<EchoPool>();
            taunts.visions = visions;
            taunts.stove = Find<WoodStove>(scene);
            taunts.stoveLine = night != null ? night.stoveTaunt : null;
            taunts.chain = night != null ? new System.Collections.Generic.List<RadioLine>(night.ignoredChain)
                                         : new System.Collections.Generic.List<RadioLine>();
            EditorUtility.SetDirty(taunts);

            var scare = SetupUtil.Get<Jumpscare>(root);
            scare.figurePrefab = skinwalker;
            scare.scream = AssetDatabase.LoadAssetAtPath<AudioClip>(ScreamPath);
            scare.fromDistance = 1.8f;
            scare.toDistance = 0.36f;     // the face fills the view, jaw and eyes both in it
            scare.jawOpen = 40f;
            scare.aimPitch = -30f;
            EditorUtility.SetDirty(scare);
            outcome.jumpscare = scare;
            EditorUtility.SetDirty(outcome);
        }

        /// <summary>Where a ray from the middle of the cab, at <paramref name="from"/>'s height, meets the wall.</summary>
        static RaycastHit WallFace(Vector3 from, Vector3 direction)
        {
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(from, direction, 8f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.name == "Colliders" || h.collider.GetComponentInParent<HingedOpenable>() != null)
                .OrderBy(h => h.distance).ToArray();
            if (hits.Length > 0) return hits[0];
            return new RaycastHit { point = from + direction * 3.52f, normal = -direction };
        }

        // ------------------------------------------------------------------ the rules poster

        /// <summary>A paper poster on the wall: a red title, the rules in dark ink, a small footer.</summary>
        static Transform Poster(string name, Vector3 onWall, Vector3 normal, float width, float height, Material textMaterial)
        {
            var paper = SetupUtil.MakeMaterial("M_Poster", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.94f, 0.91f, 0.82f));
                m.SetFloat("_Smoothness", 0.1f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.16f, 0.15f, 0.12f));   // reads in a dark cab
            });
            var edge = SetupUtil.MakeMaterial("M_PosterEdge", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.45f, 0.08f, 0.06f));
                m.SetFloat("_Smoothness", 0.1f);
            });

            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(onWall + normal * 0.004f, Quaternion.LookRotation(-normal, Vector3.up));

            Quad(root, "Border", edge, new Vector3(0f, 0f, 0.001f), new Vector2(width + 0.025f, height + 0.025f));
            Quad(root, "Paper", paper, Vector3.zero, new Vector2(width, height));

            // linear values: a dark red and the dark blue ink
            var red = new Color(0.25f, 0.012f, 0.008f);
            var title = Label(root, "Title", RulesTitle, TextAnchor.UpperCenter, TextAlignment.Center, red, textMaterial, FontStyle.Bold);
            title.transform.localPosition = new Vector3(0f, height * 0.5f - 0.03f, -0.002f);
            FitText(title, width * 0.66f, height * 0.09f);

            var rules = Label(root, "Rules", Rules, TextAnchor.UpperLeft, TextAlignment.Left, Ink, textMaterial, FontStyle.Normal);
            rules.transform.localPosition = new Vector3(-width * 0.44f, height * 0.5f - height * 0.215f, -0.002f);
            FitText(rules, width * 0.88f, height * 0.66f);

            var footer = Label(root, "Footer", RulesFooter, TextAnchor.LowerCenter, TextAlignment.Center, red, textMaterial, FontStyle.Italic);
            footer.transform.localPosition = new Vector3(0f, -height * 0.5f + 0.02f, -0.002f);
            FitText(footer, width * 0.75f, height * 0.03f);
            return root;
        }

        static void Quad(Transform parent, string name, Material material, Vector3 at, Vector2 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
        }

        static TextMesh Label(Transform parent, string name, string text, TextAnchor anchor, TextAlignment align, Color color,
                              Material textMaterial, FontStyle style)
        {
            var label = new GameObject(name).AddComponent<TextMesh>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 64;
            label.fontStyle = style;
            label.anchor = anchor;
            label.alignment = align;
            label.color = color;
            label.text = text;
            label.GetComponent<MeshRenderer>().sharedMaterial = textMaterial;
            label.gameObject.AddComponent<WorldLabel>();
            label.transform.SetParent(parent, false);
            return label;
        }

        // ------------------------------------------------------------------ sticky notes

        static Transform StickyNote(string name, string text, Vector3 onWall, Vector3 normal, float size, Material textMaterial)
        {
            var paper = SetupUtil.MakeMaterial("M_StickyNote", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.98f, 0.86f, 0.32f));
                m.SetFloat("_Smoothness", 0.12f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.2f, 0.17f, 0.05f));   // reads in a dark cab
            });
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = paper;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var note = go.transform;
            // a quad faces -Z: point that into the wall, with a slight tilt so it looks stuck on by hand
            note.SetPositionAndRotation(onWall + normal * 0.004f,
                Quaternion.LookRotation(-normal, Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(-3f, 3f)));
            note.localScale = new Vector3(size, size, 1f);

            var label = new GameObject("Text").AddComponent<TextMesh>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 64;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Left;
            label.color = Ink;
            label.text = text;
            label.GetComponent<MeshRenderer>().sharedMaterial = textMaterial;
            label.gameObject.AddComponent<WorldLabel>();
            label.transform.SetParent(note, false);
            label.transform.localPosition = new Vector3(0f, -0.06f, -0.002f);    // TextMesh centres a little high
            FitText(label, size * 0.88f, size * 0.86f);
            return note;
        }

        /// <summary>Sizes a TextMesh to fit inside <paramref name="width"/> by <paramref name="height"/> metres.</summary>
        static void FitText(TextMesh text, float width, float height)
        {
            var parentScale = text.transform.parent != null ? text.transform.parent.lossyScale : Vector3.one;
            text.transform.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f);
            text.characterSize = 0.01f;
            var r = text.GetComponent<MeshRenderer>();
            var size = LocalSize(text);
            float k = Mathf.Min(width / Mathf.Max(1e-4f, size.x), height / Mathf.Max(1e-4f, size.y));
            text.characterSize = 0.01f * k;
        }

        static Vector2 LocalSize(TextMesh text)
        {
            // the glyph mesh in the text's own space, at characterSize 0.01
            var font = text.font;
            font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
            var lines = text.text.Split('\n');
            float widest = 0f;
            foreach (var line in lines)
            {
                float w = 0f;
                foreach (var ch in line)
                    if (font.GetCharacterInfo(ch, out var info, text.fontSize, text.fontStyle)) w += info.advance;
                widest = Mathf.Max(widest, w);
            }
            // TextMesh units: a glyph pixel is characterSize * 0.1 world units at fontSize 64 (1/fontSize * fontSize/10)
            float unit = text.characterSize * 0.1f;
            float lineHeight = font.lineHeight > 0 ? font.lineHeight : text.fontSize * 1.15f;
            return new Vector2(widest * unit, lines.Length * lineHeight * text.lineSpacing * unit);
        }

        // ------------------------------------------------------------------ the thermometer

        static void BuildThermometer(Transform parent, Vector3 onWall, Vector3 normal, WoodStove stove, Material textMaterial)
        {
            var plateMat = SetupUtil.MakeMaterial("M_ThermometerPlate", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.93f, 0.91f, 0.86f));
                m.SetFloat("_Smoothness", 0.45f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.22f, 0.21f, 0.2f));   // enamel catches what light there is
            });
            var rimMat = SetupUtil.MakeMaterial("M_ThermometerRim", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.42f, 0.06f, 0.05f));
                m.SetFloat("_Smoothness", 0.5f);
            });
            var glassMat = SetupUtil.MakeMaterial("M_ThermometerGlass", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.86f, 0.9f, 0.93f));
                m.SetFloat("_Smoothness", 0.9f);
            });
            var liquidMat = SetupUtil.MakeMaterial("M_ThermometerLiquid", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.85f, 0.08f, 0.06f));
                m.SetFloat("_Smoothness", 0.6f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.5f, 0.05f, 0.04f));
            });
            var inkMat = SetupUtil.MakeMaterial("M_ThermometerInk", "Universal Render Pipeline/Lit", m =>
                m.SetColor("_BaseColor", new Color(0.1f, 0.1f, 0.12f)));

            var root = new GameObject("Cab Thermometer").transform;
            root.SetParent(parent, false);
            // local +Z into the wall (so the text reads from the cab), +X to the viewer's right, +Y up
            root.SetPositionAndRotation(onWall + normal * 0.002f, Quaternion.LookRotation(-normal, Vector3.up));

            const float W = 0.26f, H = 0.92f;
            Box(root, "Rim", rimMat, new Vector3(0f, 0f, -0.008f), new Vector3(W + 0.02f, H + 0.02f, 0.016f));
            Box(root, "Plate", plateMat, new Vector3(0f, 0f, -0.018f), new Vector3(W, H, 0.008f));

            // the scale: 0 to 80 °F between these heights
            const float bottom = -0.26f, top = 0.27f, z = -0.024f;
            Box(root, "Tube", glassMat, new Vector3(-0.03f, (bottom + top) * 0.5f + 0.01f, z), new Vector3(0.034f, top - bottom + 0.05f, 0.012f));
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "Bulb";
            Object.DestroyImmediate(bulb.GetComponent<Collider>());
            bulb.transform.SetParent(root, false);
            bulb.transform.localPosition = new Vector3(-0.03f, bottom - 0.035f, z);
            bulb.transform.localScale = Vector3.one * 0.07f;
            bulb.GetComponent<MeshRenderer>().sharedMaterial = liquidMat;

            var pivot = new GameObject("Column").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(-0.03f, bottom, z - 0.004f);
            var column = Box(pivot, "Liquid", liquidMat, new Vector3(0f, (top - bottom) * 0.5f, 0f), new Vector3(0.018f, top - bottom, 0.01f));
            column.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            for (int f = 0; f <= 80; f += 5)
            {
                float y = Mathf.Lerp(bottom, top, f / 80f);
                bool major = f % 10 == 0;
                Box(root, $"Tick {f}", inkMat, new Vector3(0.01f + (major ? 0.012f : 0.006f), y, -0.023f),
                    new Vector3(major ? 0.034f : 0.022f, 0.004f, 0.002f));
                if (!major) continue;
                var label = SetupUtil.Label(root, $"Mark {f}", textMaterial, 0.0042f, Ink);
                label.text = f.ToString();
                label.anchor = TextAnchor.MiddleLeft;
                label.transform.localPosition = new Vector3(0.05f, y, -0.0235f);
            }
            // freezing, in blue
            float freeze = Mathf.Lerp(bottom, top, 32f / 80f);
            var ice = SetupUtil.MakeMaterial("M_ThermometerFreeze", "Universal Render Pipeline/Lit", m =>
                m.SetColor("_BaseColor", new Color(0.2f, 0.45f, 0.9f)));
            Box(root, "Tick 32", ice, new Vector3(0.024f, freeze, -0.023f), new Vector3(0.05f, 0.005f, 0.002f));
            var freezeLabel = SetupUtil.Label(root, "Mark 32", textMaterial, 0.0028f, new Color(0.2f, 0.45f, 0.9f));
            freezeLabel.text = "32 FREEZE";
            freezeLabel.anchor = TextAnchor.MiddleLeft;
            freezeLabel.transform.localPosition = new Vector3(0.05f, freeze - 0.022f, -0.0235f);

            // the big number at the top, the word at the bottom
            var title = SetupUtil.Label(root, "Title", textMaterial, 0.0032f, Ink);
            title.text = "CAB TEMP";
            title.transform.localPosition = new Vector3(0f, 0.42f, -0.0235f);
            var readout = SetupUtil.Label(root, "Readout", textMaterial, 0.012f, Ink);
            readout.text = "68°F";
            readout.fontStyle = FontStyle.Bold;
            readout.transform.localPosition = new Vector3(0f, 0.355f, -0.0235f);
            var status = SetupUtil.Label(root, "Status", textMaterial, 0.0048f, Ink);
            status.text = "WARM";
            status.fontStyle = FontStyle.Bold;
            status.transform.localPosition = new Vector3(0f, -0.385f, -0.0235f);

            var thermometer = root.gameObject.AddComponent<CabThermometer>();
            thermometer.stove = stove;
            thermometer.column = pivot;
            thermometer.liquid = new[] { column.GetComponent<Renderer>(), bulb.GetComponent<Renderer>() };
            thermometer.readout = readout;
            thermometer.status = status;
            EditorUtility.SetDirty(thermometer);
        }

        static Transform Box(Transform parent, string name, Material material, Vector3 position, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }
    }
}
