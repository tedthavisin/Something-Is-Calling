using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Builds the skinwalker procedurally: a gaunt, too-tall figure with back-bent canine legs, a hunched spine
    /// with showing ribs, arms that reach past its knees, a ragged pelt down its back and a long canine skull
    /// with faintly glowing eyes. Output goes to Assets/Monster/Skinwalker (meshes, materials, prefab).
    /// Re-running rebuilds the meshes and prefab but keeps any changes you made to the materials.
    /// </summary>
    public static class SkinwalkerBuilder
    {
        const string Root = "Assets/Monster/Skinwalker";
        const string MeshPath = Root + "/Meshes/Skinwalker_Meshes.asset";
        const string PrefabPath = Root + "/Skinwalker.prefab";

        const int Skin = 0, Fur = 1, Bone = 2, Mouth = 3, Eye = 4, Blood = 5;

        [MenuItem("Tools/Something Is Calling/Build Skinwalker")]
        public static GameObject Build()
        {
            EnsureFolder(Root + "/Meshes");
            EnsureFolder(Root + "/Materials");

            var mats = new Material[6];
            mats[Skin] = Mat("M_Skinwalker_Skin", new Color(0.062f, 0.057f, 0.054f), 0.26f);
            mats[Fur] = Mat("M_Skinwalker_Pelt", new Color(0.026f, 0.023f, 0.021f), 0.12f);
            mats[Bone] = Mat("M_Skinwalker_Bone", new Color(0.11f, 0.095f, 0.07f), 0.35f);
            mats[Mouth] = Mat("M_Skinwalker_Mouth", new Color(0.11f, 0.018f, 0.016f), 0.75f);
            mats[Blood] = Mat("M_Skinwalker_Blood", new Color(0.13f, 0.012f, 0.01f), 0.8f);
            mats[Eye] = Mat("M_Skinwalker_Eye", new Color(0.02f, 0.016f, 0.01f), 0.9f, new Color(1f, 0.7f, 0.3f) * 1.3f);

            var rng = new System.Random(1337);

            // Pivots (root space, metres, feet at y=0, facing +Z).
            var pSpine = new Vector3(0f, 1.15f, -0.08f);
            var pArmL = new Vector3(-0.25f, 1.86f, 0.32f);
            var pArmR = new Vector3(0.25f, 1.86f, 0.32f);
            var pNeck = new Vector3(0f, 1.92f, 0.36f);
            var pHead = new Vector3(0f, 2.05f, 0.60f);
            var pJaw = new Vector3(0f, 2.02f, 0.70f);

            var body = new MeshBuilder(); // hips / pelvis
            var thighs = new[] { new MeshBuilder(), new MeshBuilder() };
            var shins = new[] { new MeshBuilder(), new MeshBuilder() };
            var feet = new[] { new MeshBuilder(), new MeshBuilder() };
            var webs = new MeshBuilder[2, WebCount];
            for (int w = 0; w < WebCount; w++) { webs[0, w] = new MeshBuilder(); webs[1, w] = new MeshBuilder(); }
            var spine = new MeshBuilder();
            var armL = new MeshBuilder();
            var armR = new MeshBuilder();
            var neck = new MeshBuilder();
            var head = new MeshBuilder();
            var jaw = new MeshBuilder();
            var eyes = new MeshBuilder();

            BuildLegs(body, thighs, shins, feet);
            Vector3[] spinePath = BuildTorso(spine, rng);
            BuildArm(armL, -1f, rng);
            BuildArm(armR, 1f, rng);
            Vector3[] neckPath = BuildNeck(neck, rng);
            BuildHead(head, jaw, eyes, rng);
            BuildMaw(head, jaw, webs, rng);
            BuildBlood(thighs, shins, spine, armL, armR, neck, head, jaw, rng);
            BuildPelt(spine, neck, head, armL, armR, spinePath, neckPath, rng);

            // Assemble the hierarchy.
            var meshes = new List<Mesh>();
            var root = new GameObject("Skinwalker");
            Transform tHips = Node("Hips", root.transform, PHips, Vector3.zero, body, mats, meshes);
            Transform tSpine = Node("Spine", tHips, pSpine, PHips, spine, mats, meshes);
            for (int l = 0; l < 2; l++)
            {
                string side = l == 0 ? "_L" : "_R";
                float sx = l == 0 ? -1f : 1f;
                Vector3 hip = Vector3.Scale(PHip, new Vector3(sx, 1f, 1f)), knee = Vector3.Scale(PKnee, new Vector3(sx, 1f, 1f)), hock = Vector3.Scale(PHock, new Vector3(sx, 1f, 1f));
                Transform tThigh = Node("Thigh" + side, tHips, hip, PHips, thighs[l], mats, meshes);
                Transform tShin = Node("Shin" + side, tThigh, knee, hip, shins[l], mats, meshes);
                Node("Foot" + side, tShin, hock, knee, feet[l], mats, meshes);
            }
            Transform tArmL = Node("Arm_L", tSpine, pArmL, pSpine, armL, mats, meshes);
            Transform tArmR = Node("Arm_R", tSpine, pArmR, pSpine, armR, mats, meshes);
            Transform tNeck = Node("Neck", tSpine, pNeck, pSpine, neck, mats, meshes);
            Transform tHead = Node("Head", tNeck, pHead, pNeck, head, mats, meshes);
            Transform tJaw = Node("Jaw", tHead, pJaw, pHead, jaw, mats, meshes);
            Transform tEyes = Node("Eyes", tHead, pHead, pHead, eyes, mats, meshes);
            var eyeRenderer = tEyes.GetComponent<MeshRenderer>();
            eyeRenderer.shadowCastingMode = ShadowCastingMode.Off;
            var webTransforms = new Transform[2 * WebCount];
            for (int l = 0; l < 2; l++)
                for (int w = 0; w < WebCount; w++)
                {
                    Vector3 hinge = WebHinge(l == 0 ? -1f : 1f);
                    webTransforms[l * WebCount + w] = Node($"Web{(l == 0 ? "_L" : "_R")}{w}", tHead, hinge, pHead, webs[l, w], mats, meshes);
                }


            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.1f, 0.12f);
            col.height = 2.2f;
            col.radius = 0.32f;

            var idle = root.AddComponent<SkinwalkerIdle>();
            idle.spine = tSpine; idle.neck = tNeck; idle.head = tHead; idle.jaw = tJaw;
            idle.armL = tArmL; idle.armR = tArmR;
            idle.eyeRenderer = eyeRenderer;
            idle.webs = webTransforms;
            idle.webFractions = WebFractions();

            var animator = root.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            animator.runtimeAnimatorController = SkinwalkerAnimationBuilder.Build(root.transform, Root + "/Animations");
            idle.animator = animator;
            root.AddComponent<SkinwalkerController>();

            // Save meshes into one asset, replacing the previous build.
            AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.CreateAsset(meshes[0], MeshPath);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], MeshPath);
            AssetDatabase.SaveAssets();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Skinwalker built: {PrefabPath} ({CountTris(meshes)} triangles)");
            return prefab;
        }

        // Joint pivots in root space (left side has x negated). Shared with SkinwalkerAnimationBuilder.
        public static readonly Vector3 PHips = new Vector3(0f, 1.12f, -0.08f);
        public static readonly Vector3 PHip = new Vector3(0.15f, 1.10f, -0.08f);
        public static readonly Vector3 PKnee = new Vector3(0.19f, 0.76f, 0.15f);
        public static readonly Vector3 PHock = new Vector3(0.18f, 0.36f, -0.15f);
        public static readonly Vector3 PBall = new Vector3(0.18f, 0.05f, 0.02f);

        // Cheek webbing: skin slats fanned between the jaws that spread as the mouth unhinges.
        public const int WebCount = 4;
        static Vector3 WebHinge(float s) => new Vector3(0.036f * s, 2.015f, 0.705f);
        public static float[] WebFractions()
        {
            var f = new float[2 * WebCount];
            for (int i = 0; i < f.Length; i++) f[i] = ((i % WebCount) + 1f) / (WebCount + 1f);
            return f;
        }

        // ---------------------------------------------------------------- anatomy

        static void BuildLegs(MeshBuilder m, MeshBuilder[] thighs, MeshBuilder[] shins, MeshBuilder[] feet)
        {
            // Pelvis and jutting hip bones.
            m.Ellipsoid(new Vector3(0f, 1.13f, -0.08f), new Vector3(0.135f, 0.1f, 0.105f), Quaternion.identity, Skin, 0.08f);
            for (int s = -1; s <= 1; s += 2)
            {
                MeshBuilder thigh = thighs[s < 0 ? 0 : 1], shin = shins[s < 0 ? 0 : 1], foot = feet[s < 0 ? 0 : 1];
                m.Ellipsoid(new Vector3(0.15f * s, 1.19f, -0.03f), new Vector3(0.035f, 0.025f, 0.05f), Quaternion.Euler(20f, 0f, 0f), Skin, 0.05f);

                // Digitigrade (back-bent) canine leg on a human-sized frame.
                var flip = new Vector3(s, 1f, 1f);
                var hip = Vector3.Scale(PHip, flip);
                var knee = Vector3.Scale(PKnee, flip);
                var hock = Vector3.Scale(PHock, flip);
                var ball = Vector3.Scale(PBall, flip);

                thigh.Tube(Lerp3(hip, knee, (hip + knee) * 0.5f + new Vector3(0.015f * s, 0f, 0.03f)), new[] { 0.095f, 0.07f, 0.05f }, 14, Skin, 0.12f);
                thigh.Ellipsoid(Vector3.Lerp(hip, knee, 0.4f) + new Vector3(0f, 0f, 0.035f), new Vector3(0.06f, 0.15f, 0.05f), Quaternion.FromToRotation(Vector3.up, hip - knee), Skin, 0.14f); // quad
                thigh.Ellipsoid(Vector3.Lerp(hip, knee, 0.35f) + new Vector3(0f, 0f, -0.04f), new Vector3(0.055f, 0.14f, 0.045f), Quaternion.FromToRotation(Vector3.up, hip - knee), Skin, 0.14f); // hamstring
                shin.Ellipsoid(Vector3.Lerp(knee, hock, 0.3f) + new Vector3(0f, 0f, 0.025f), new Vector3(0.042f, 0.11f, 0.045f), Quaternion.FromToRotation(Vector3.up, knee - hock), Skin, 0.14f); // calf
                shin.Tube(new[] { Vector3.Lerp(knee, hock, 0.35f) + new Vector3(0f, 0f, 0.05f), Vector3.Lerp(knee, hock, 0.75f) + new Vector3(0f, 0f, 0.02f), hock + new Vector3(0f, 0.015f, -0.035f) }, new[] { 0.012f, 0.01f, 0.009f }, 6, Skin, 0.1f); // tendon
                shin.Ellipsoid(knee, Vector3.one * 0.052f, Quaternion.identity, Skin, 0.1f);
                shin.Ellipsoid(knee + new Vector3(0f, 0.01f, 0.035f), new Vector3(0.03f, 0.035f, 0.025f), Quaternion.identity, Skin, 0.05f); // kneecap
                shin.Tube(Lerp3(knee, hock, (knee + hock) * 0.5f + new Vector3(0f, 0f, 0.025f)), new[] { 0.048f, 0.036f, 0.03f }, 12, Skin, 0.12f);
                foot.Ellipsoid(hock, Vector3.one * 0.036f, Quaternion.identity, Skin, 0.1f);
                foot.Ellipsoid(hock + new Vector3(0f, 0.02f, -0.03f), new Vector3(0.02f, 0.035f, 0.02f), Quaternion.identity, Skin, 0.05f); // heel spur
                foot.Tube(new[] { hock, (hock + ball) * 0.5f, ball }, new[] { 0.032f, 0.026f, 0.03f }, 10, Skin, 0.1f);
                foot.Ellipsoid(ball, new Vector3(0.045f, 0.03f, 0.05f), Quaternion.identity, Skin, 0.1f);

                // Long splayed toes with claws.
                for (int i = 0; i < 4; i++)
                {
                    float spread = (i - 1.5f) * 0.024f;
                    float len = i == 0 || i == 3 ? 0.10f : 0.13f;
                    var a = ball + new Vector3(spread * s, -0.01f, 0.02f);
                    var b = a + new Vector3(spread * 0.6f * s, 0.005f, len * 0.55f);
                    var c = b + new Vector3(spread * 0.3f * s, -0.035f, len * 0.45f);
                    foot.Tube(new[] { a, b, c }, new[] { 0.016f, 0.012f, 0.009f }, 8, Skin, 0.05f);
                    foot.Claw(c, (c - b).normalized + Vector3.down * 0.6f, 0.045f, 0.008f);
                }
            }
        }

        // Torso thickness along the spine, hips to shoulders: a starved, sunken waist under a narrow chest.
        static readonly float[] TorsoRadii = { 0.11f, 0.072f, 0.078f, 0.112f, 0.128f, 0.115f, 0.08f };

        static Vector3[] BuildTorso(MeshBuilder m, System.Random rng)
        {
            // Hunched spine curling forward into the shoulders.
            Vector3[] path =
            {
                new Vector3(0f, 1.12f, -0.10f), new Vector3(0f, 1.30f, -0.11f), new Vector3(0f, 1.46f, -0.08f),
                new Vector3(0f, 1.62f, 0.00f), new Vector3(0f, 1.76f, 0.12f), new Vector3(0f, 1.86f, 0.25f),
                new Vector3(0f, 1.92f, 0.37f),
            };
            // Sunken waist, wider chest.
            float[] radii = TorsoRadii;
            m.Tube(path, radii, 18, Skin, 0.1f, 1.15f, 1f);

            // Rib cage under the skin, then individual ribs pressing through.
            var cageC = new Vector3(0f, 1.64f, 0.06f);
            var cageR = new Vector3(0.142f, 0.185f, 0.112f);
            var cageRot = Quaternion.Euler(38f, 0f, 0f);
            m.Ellipsoid(cageC, cageR, cageRot, Skin, 0.06f);
            for (int i = 0; i < 7; i++)
            {
                float y = 0.15f - i * 0.05f;
                float grow = 1f - Mathf.Abs(i - 2f) * 0.045f;
                for (int s = -1; s <= 1; s += 2)
                {
                    var pts = new List<Vector3>();
                    for (int k = 0; k <= 8; k++)
                    {
                        float th = Mathf.Lerp(0.12f, 0.80f + i * 0.015f, k / 8f) * Mathf.PI;
                        var local = new Vector3(Mathf.Sin(th) * cageR.x * 1.03f * grow * s,
                                                y * 1.15f - 0.06f * (th / Mathf.PI),
                                                -Mathf.Cos(th) * cageR.z * 1.05f * grow);
                        pts.Add(cageC + cageRot * local);
                    }
                    m.Tube(pts, Fill(pts.Count, 0.013f, 0.008f), 6, Skin, 0.1f);
                }
            }

            // Sternum and a hollow, sucked-in belly.
            m.Tube(new[] { cageC + cageRot * new Vector3(0f, 0.12f, 0.15f), cageC + cageRot * new Vector3(0f, -0.15f, 0.14f) }, new[] { 0.018f, 0.012f }, 8, Skin, 0.1f);

            // Vertebrae ridge along the back.
            for (float u = 0.02f; u < 0.98f; u += 0.035f)
            {
                Vector3 p = Eval(path, u, out Vector3 tan);
                Vector3 back = new Vector3(0f, tan.z, -tan.y).normalized;
                float r = EvalF(radii, u);
                m.Ellipsoid(p + back * r * 0.97f, new Vector3(0.022f, 0.016f, 0.02f), Quaternion.LookRotation(back, tan), Skin, 0.1f);
            }

            // Shoulder blades poking up and back.
            for (int s = -1; s <= 1; s += 2)
            {
                m.Ellipsoid(new Vector3(0.105f * s, 1.83f, 0.18f), new Vector3(0.065f, 0.095f, 0.026f), Quaternion.Euler(-35f, 15f * s, 10f * s), Skin, 0.08f);
                // Wasted trapezius sloping from the neck into the shoulder.
                m.Ellipsoid(new Vector3(0.14f * s, 1.88f, 0.3f), new Vector3(0.115f, 0.04f, 0.065f), Quaternion.Euler(0f, 0f, -18f * s), Skin, 0.12f);
            }
            return path;
        }

        static void BuildArm(MeshBuilder m, float s, System.Random rng)
        {
            var shoulder = new Vector3(0.25f * s, 1.86f, 0.32f);
            var elbow = new Vector3(0.36f * s, 1.31f, 0.38f);
            var wrist = new Vector3(0.33f * s, 0.80f, 0.50f);

            m.Ellipsoid(shoulder + new Vector3(0.01f * s, -0.03f, 0f), new Vector3(0.068f, 0.09f, 0.07f), Quaternion.Euler(0f, 0f, 8f * s), Skin, 0.12f);
            // Stringy biceps / triceps and forearm sinew.
            m.Ellipsoid(Vector3.Lerp(shoulder, elbow, 0.45f) + new Vector3(0f, 0f, 0.022f), new Vector3(0.034f, 0.13f, 0.03f), Quaternion.FromToRotation(Vector3.up, shoulder - elbow), Skin, 0.12f);
            m.Ellipsoid(Vector3.Lerp(shoulder, elbow, 0.5f) + new Vector3(0.006f * s, 0f, -0.025f), new Vector3(0.032f, 0.15f, 0.03f), Quaternion.FromToRotation(Vector3.up, shoulder - elbow), Skin, 0.12f);
            m.Ellipsoid(Vector3.Lerp(elbow, wrist, 0.25f) + new Vector3(0.01f * s, 0f, 0.01f), new Vector3(0.03f, 0.11f, 0.028f), Quaternion.FromToRotation(Vector3.up, elbow - wrist), Skin, 0.12f);
            m.Tube(new[] { elbow + new Vector3(0f, -0.04f, 0.03f), Vector3.Lerp(elbow, wrist, 0.5f) + new Vector3(0f, 0f, 0.03f), wrist + new Vector3(0f, 0.02f, 0.02f) }, new[] { 0.009f, 0.008f, 0.005f }, 6, Skin, 0.1f);
            m.Tube(Lerp3(shoulder, elbow, (shoulder + elbow) * 0.5f + new Vector3(0.01f * s, 0f, -0.01f)), new[] { 0.058f, 0.042f, 0.036f }, 12, Skin, 0.12f);
            m.Ellipsoid(elbow, Vector3.one * 0.04f, Quaternion.identity, Skin, 0.1f);
            m.Ellipsoid(elbow + new Vector3(0.008f * s, 0.01f, -0.03f), new Vector3(0.022f, 0.03f, 0.022f), Quaternion.identity, Skin, 0.05f); // elbow point
            m.Tube(Lerp3(elbow, wrist, (elbow + wrist) * 0.5f + new Vector3(0f, 0f, 0.01f)), new[] { 0.038f, 0.032f, 0.024f }, 12, Skin, 0.12f);
            m.Ellipsoid(wrist, Vector3.one * 0.026f, Quaternion.identity, Skin, 0.08f);

            // Narrow, bony hand.
            var palm = wrist + new Vector3(0f, -0.07f, 0.01f);
            m.Ellipsoid(palm, new Vector3(0.022f, 0.065f, 0.04f), Quaternion.Euler(-8f, 0f, 0f), Skin, 0.08f);

            // Four fingers far too long, curling toward the body; claws at the ends.
            for (int i = 0; i < 4; i++)
            {
                float dz = (i - 1.5f) * 0.022f;
                float len = (i == 0 || i == 3) ? 0.36f : 0.45f;
                var a = palm + new Vector3(0f, -0.055f, dz);
                var b = a + new Vector3(0.004f * s, -len * 0.32f, dz * 0.3f + 0.01f);
                var c = b + new Vector3(-0.004f * s, -len * 0.28f, 0.018f);
                var d = c + new Vector3(-0.008f * s, -len * 0.2f, 0.035f);
                var e = d + new Vector3(-0.01f * s, -len * 0.12f, 0.04f);
                m.Tube(new[] { a, b, c, d, e }, new[] { 0.011f, 0.0095f, 0.0085f, 0.007f, 0.0055f }, 7, Skin, 0.08f);
                m.Ellipsoid(b, Vector3.one * 0.0115f, Quaternion.identity, Skin, 0f);
                m.Ellipsoid(c, Vector3.one * 0.01f, Quaternion.identity, Skin, 0f);
                m.Ellipsoid(d, Vector3.one * 0.0085f, Quaternion.identity, Skin, 0f);
                m.Claw(e, (e - d).normalized + new Vector3(-0.2f * s, 0f, 0.5f), 0.055f, 0.006f, Blood);
            }
            // Thumb.
            var t0 = palm + new Vector3(-0.015f * s, -0.01f, 0.04f);
            var t1 = t0 + new Vector3(-0.025f * s, -0.1f, 0.03f);
            var t2 = t1 + new Vector3(-0.015f * s, -0.09f, 0.015f);
            m.Tube(new[] { t0, t1, t2 }, new[] { 0.012f, 0.009f, 0.007f }, 7, Skin, 0.08f);
            m.Claw(t2, (t2 - t1).normalized, 0.045f, 0.006f, Blood);
        }

        static Vector3[] BuildNeck(MeshBuilder m, System.Random rng)
        {
            Vector3[] path = { new Vector3(0f, 1.88f, 0.33f), new Vector3(0f, 1.97f, 0.44f), new Vector3(0f, 2.03f, 0.56f), new Vector3(0f, 2.07f, 0.64f) };
            m.Tube(path, new[] { 0.085f, 0.055f, 0.05f, 0.06f }, 14, Skin, 0.1f, 1.15f, 1f);
            // Stringy tendons standing out down the front of the neck.
            for (int s = -1; s <= 1; s += 2)
                m.Tube(new[] { new Vector3(0.03f * s, 1.86f, 0.42f), new Vector3(0.04f * s, 1.95f, 0.50f), new Vector3(0.045f * s, 2.02f, 0.62f) }, new[] { 0.012f, 0.014f, 0.012f }, 6, Skin, 0.1f);
            // Throat ridge.
            m.Tube(new[] { new Vector3(0f, 1.93f, 0.48f), new Vector3(0f, 1.98f, 0.56f), new Vector3(0f, 2.0f, 0.64f) }, new[] { 0.016f, 0.02f, 0.012f }, 6, Skin, 0.1f);
            return path;
        }

        static void BuildHead(MeshBuilder h, MeshBuilder jaw, MeshBuilder eyes, System.Random rng)
        {
            // Long canine skull, skin pulled tight over bone.
            h.Ellipsoid(new Vector3(0f, 2.10f, 0.66f), new Vector3(0.095f, 0.095f, 0.12f), Quaternion.Euler(-8f, 0f, 0f), Skin, 0.28f);
            h.Ellipsoid(new Vector3(0f, 2.16f, 0.64f), new Vector3(0.02f, 0.04f, 0.09f), Quaternion.Euler(-10f, 0f, 0f), Skin, 0.05f); // sagittal crest
            h.Tube(new[] { new Vector3(0f, 2.10f, 0.72f), new Vector3(0f, 2.065f, 0.85f), new Vector3(0f, 2.02f, 0.99f) }, new[] { 0.06f, 0.042f, 0.022f }, 14, Skin, 0.3f, 0.85f, 0.85f);
            h.Ellipsoid(new Vector3(0f, 2.026f, 0.99f), new Vector3(0.016f, 0.009f, 0.012f), Quaternion.identity, Fur, 0.1f); // nose
            for (int s = -1; s <= 1; s += 2)
            {
                // Heavy brow overhanging deep eye sockets.
                h.Ellipsoid(new Vector3(0.045f * s, 2.13f, 0.755f), new Vector3(0.036f, 0.011f, 0.022f), Quaternion.Euler(0f, 0f, -12f * s), Skin, 0.4f);
                // Sunken socket (near-black) with the eye set deep inside.
                h.Ellipsoid(new Vector3(0.045f * s, 2.105f, 0.762f), new Vector3(0.024f, 0.015f, 0.016f), Quaternion.Euler(0f, 18f * s, 0f), Fur, 0f);
                eyes.Ellipsoid(new Vector3(0.047f * s, 2.104f, 0.783f), new Vector3(0.013f, 0.0075f, 0.009f), Quaternion.Euler(0f, 18f * s, 0f), Eye, 0f);
                // Gaunt cheekbones.
                h.Ellipsoid(new Vector3(0.058f * s, 2.07f, 0.735f), new Vector3(0.016f, 0.014f, 0.045f), Quaternion.Euler(0f, 12f * s, 0f), Skin, 0.08f);
                // Tall, ragged ears laid back.
                var e0 = new Vector3(0.065f * s, 2.16f, 0.62f);
                m_Ear(h, e0, s);
                // Upper teeth.
                for (int i = 0; i < 6; i++)
                {
                    float z = 0.80f + i * 0.03f;
                    float x = Mathf.Lerp(0.034f, 0.017f, i / 5f) * s;
                    float y = Mathf.Lerp(2.035f, 1.995f, i / 5f);
                    float len = i == 4 ? 0.03f : 0.014f + (float)rng.NextDouble() * 0.008f;
                    h.Claw(new Vector3(x, y, z), new Vector3(0f, -1f, 0.15f), len, 0.0042f, rng.NextDouble() < 0.4 ? Blood : Bone);
                }
            }
            // Dark mouth cavity so the open jaw shows black, not daylight.
            h.Ellipsoid(new Vector3(0f, 2.0f, 0.83f), new Vector3(0.03f, 0.022f, 0.12f), Quaternion.Euler(-12f, 0f, 0f), Mouth, 0f);

            // Lower jaw (separate so it can hang open).
            jaw.Tube(new[] { new Vector3(0f, 2.005f, 0.71f), new Vector3(0f, 1.975f, 0.84f), new Vector3(0f, 1.945f, 0.95f) }, new[] { 0.042f, 0.032f, 0.02f }, 12, Skin, 0.3f, 1f, 0.65f);
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 5; i++)
                {
                    float z = 0.80f + i * 0.032f;
                    float x = Mathf.Lerp(0.026f, 0.013f, i / 4f) * s;
                    float y = Mathf.Lerp(1.99f, 1.957f, i / 4f);
                    float len = i == 3 ? 0.024f : 0.012f + (float)rng.NextDouble() * 0.006f;
                    jaw.Claw(new Vector3(x, y, z), new Vector3(0f, 1f, 0.1f), len, 0.004f, rng.NextDouble() < 0.5 ? Blood : Bone);
                }
        }

        /// <summary>
        /// What you see when the jaw unhinges: a black gullet at the back of the mouth ringed with inward teeth,
        /// a tongue, and slats of cheek skin that fan out between the jaws.
        /// </summary>
        static void BuildMaw(MeshBuilder head, MeshBuilder jaw, MeshBuilder[,] webs, System.Random rng)
        {
            var throat = new Vector3(0f, 2.0f, 0.735f);
            head.Tube(new[] { throat + new Vector3(0f, 0f, 0.01f), throat + new Vector3(0f, -0.01f, -0.06f), throat + new Vector3(0f, -0.04f, -0.13f) },
                      new[] { 0.048f, 0.052f, 0.04f }, 10, Mouth, 0f);
            for (int ring = 0; ring < 2; ring++) // two rings of inward-hooked teeth down the throat
                for (int i = 0; i < 14; i++)
                {
                    float a = (i + ring * 0.5f) / 14f * Mathf.PI * 2f;
                    float rr = ring == 0 ? 0.047f : 0.04f;
                    var b = throat + new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr * 0.85f, 0.012f - ring * 0.025f);
                    head.Claw(b, (throat - b).normalized + Vector3.forward * 0.4f, ring == 0 ? 0.03f : 0.022f, 0.005f, rng.NextDouble() < 0.4 ? Blood : Bone);
                }
            jaw.Ellipsoid(new Vector3(0f, 1.99f, 0.83f), new Vector3(0.02f, 0.008f, 0.1f), Quaternion.Euler(-12f, 0f, 0f), Mouth, 0.2f);

            for (int l = 0; l < 2; l++)
            {
                float s = l == 0 ? -1f : 1f;
                Vector3 hinge = WebHinge(s);
                for (int w = 0; w < WebCount; w++)
                {
                    // A tapering slat of skin lying along the mouth line, built double-sided.
                    float len = 0.13f - w * 0.012f;
                    var end = hinge + new Vector3(0.002f * s, -0.035f, len);
                    float h0 = 0.016f, h1 = 0.006f;
                    webs[l, w].Quad(hinge + Vector3.up * h0, hinge - Vector3.up * h0, end - Vector3.up * h1, end + Vector3.up * h1, Mouth);
                }
            }
        }

        static void m_Ear(MeshBuilder h, Vector3 e0, int s)
        {
            var e1 = e0 + new Vector3(0.03f * s, 0.08f, -0.03f);
            var e2 = e0 + new Vector3(0.05f * s, 0.16f, -0.08f);
            h.Tube(new[] { e0, e1, e2 }, new[] { 0.035f, 0.022f, 0.002f }, 8, Skin, 0.15f, 1f, 0.35f, true, new Vector3(0f, 0f, 1f));
            // Torn tufts.
            h.Tube(new[] { e1, e1 + new Vector3(0.025f * s, 0.03f, -0.02f) }, new[] { 0.008f, 0.001f }, 5, Fur, 0f);
        }

        static void BuildPelt(MeshBuilder spine, MeshBuilder neck, MeshBuilder head, MeshBuilder armL, MeshBuilder armR,
                              Vector3[] spinePath, Vector3[] neckPath, System.Random rng)
        {
            float[] spineR = TorsoRadii;

            // A ragged mane of matted hair down the back, thickest over the shoulders.
            for (int i = 0; i < 170; i++)
            {
                float u = Mathf.Lerp(0.3f, 1f, Mathf.Sqrt((float)rng.NextDouble()));
                Vector3 c = Eval(spinePath, u, out Vector3 tan);
                Vector3 back = new Vector3(0f, tan.z, -tan.y).normalized;
                float phi = ((float)rng.NextDouble() * 2f - 1f) * 1.5f;
                Vector3 radial = (back * Mathf.Cos(phi) * 1f + Vector3.right * Mathf.Sin(phi) * 1.3f);
                Vector3 p = c + radial * EvalF(spineR, u) * 0.92f;
                Vector3 dir = (radial.normalized * 0.55f - tan * 0.55f + Vector3.down * 0.15f + RandDir(rng) * 0.35f).normalized;
                float len = Mathf.Lerp(0.06f, 0.22f, u) * Mathf.Lerp(0.6f, 1.2f, (float)rng.NextDouble());
                Strand(spine, p, dir, len, Mathf.Lerp(0.011f, 0.02f, (float)rng.NextDouble()), rng);
            }
            // Around the neck, everywhere but the throat.
            for (int i = 0; i < 60; i++)
            {
                float u = (float)rng.NextDouble();
                Vector3 c = Eval(neckPath, u, out Vector3 tan);
                Vector3 back = new Vector3(0f, tan.z, -tan.y).normalized;
                float phi = ((float)rng.NextDouble() * 2f - 1f) * 2.2f;
                Vector3 radial = back * Mathf.Cos(phi) + Vector3.right * Mathf.Sin(phi);
                Vector3 p = c + radial * 0.055f;
                Vector3 dir = (radial * 0.5f - tan * 0.6f + RandDir(rng) * 0.3f).normalized;
                Strand(neck, p, dir, Mathf.Lerp(0.08f, 0.2f, (float)rng.NextDouble()), 0.013f, rng);
            }
            // Back of the skull.
            for (int i = 0; i < 18; i++)
            {
                float a = ((float)rng.NextDouble() * 2f - 1f) * 1.4f;
                float b = (float)rng.NextDouble();
                var p = new Vector3(0f, 2.10f, 0.66f) + new Vector3(Mathf.Sin(a) * 0.085f, 0.06f + b * 0.03f, -Mathf.Cos(a) * 0.09f - b * 0.02f);
                Vector3 dir = (new Vector3(Mathf.Sin(a) * 0.4f, 0.2f, -1f) + RandDir(rng) * 0.3f).normalized;
                Strand(head, p, dir, Mathf.Lerp(0.06f, 0.15f, (float)rng.NextDouble()), 0.012f, rng);
            }
            // Patchy tufts on the shoulders and upper arms.
            for (int s = -1; s <= 1; s += 2)
            {
                var arm = s < 0 ? armL : armR;
                var sh = new Vector3(0.25f * s, 1.86f, 0.32f);
                var el = new Vector3(0.36f * s, 1.31f, 0.38f);
                for (int i = 0; i < 14; i++)
                {
                    float u = Mathf.Pow((float)rng.NextDouble(), 1.6f) * 0.7f;
                    Vector3 c = Vector3.Lerp(sh, el, u);
                    Vector3 radial = (new Vector3(s * 0.8f, 0.4f, -0.6f) + RandDir(rng) * 0.6f).normalized;
                    Vector3 p = c + radial * Mathf.Lerp(0.06f, 0.04f, u);
                    Vector3 dir = (radial * 0.4f + Vector3.down * 0.7f + RandDir(rng) * 0.3f).normalized;
                    Strand(arm, p, dir, Mathf.Lerp(0.06f, 0.15f, (float)rng.NextDouble()) * (1f - u * 0.6f), 0.012f, rng);
                }
            }
        }

        static void Strand(MeshBuilder m, Vector3 p, Vector3 dir, float len, float r, System.Random rng)
        {
            Vector3 bend = (dir + Vector3.down * 0.5f + RandDir(rng) * 0.2f).normalized;
            var a = p - dir * r * 1.5f;
            var b = p + dir * len * 0.5f;
            var c = b + bend * len * 0.5f;
            m.Tube(new[] { a, b, c }, new[] { r, r * 0.55f, 0.0008f }, 3, Fur, 0f, 1f, 0.6f, false);
        }

        // ---------------------------------------------------------------- blood

        /// <summary>
        /// Splatters blood onto the skin: thick around the mouth and down the throat and chest (it has been feeding),
        /// up the forearms, and flecked on the legs. Each splat is shot at the finished skin mesh so it sits on the surface.
        /// </summary>
        static void BuildBlood(MeshBuilder[] thighs, MeshBuilder[] shins, MeshBuilder spine, MeshBuilder armL, MeshBuilder armR,
                               MeshBuilder neck, MeshBuilder head, MeshBuilder jaw, System.Random rng)
        {
            // Muzzle and jaw: soaked.
            for (int i = 0; i < 10; i++)
            {
                float z = Mathf.Lerp(0.76f, 0.96f, (float)rng.NextDouble());
                float side = i % 2 == 0 ? 1f : -1f;
                float drop = (z - 0.8f) * 0.25f;
                // Sides of the lower jaw and chin, running down.
                Splatter(jaw, new Vector3(side * 0.25f, 1.94f - drop, z + Rand(rng, 0.03f)), new Vector3(0f, 1.97f - drop, z), 0.015f, 3, i % 2 == 0, rng);
                // Lips and the sides of the snout along the mouth line.
                float k = Mathf.InverseLerp(0.72f, 0.99f, z);
                float lip = Mathf.Lerp(2.10f, 2.02f, k) - 0.45f * Mathf.Lerp(0.06f, 0.022f, k) * 0.85f; // lower half of the snout
                Splatter(head, new Vector3(side * 0.25f, lip + Rand(rng, 0.01f), z), new Vector3(0f, lip, z), 0.013f, 3, i % 3 == 0, rng);
            }
            // Chin, from the front.
            Splatter(jaw, new Vector3(0f, 1.9f, 1.3f), new Vector3(0f, 1.945f, 0.9f), 0.008f, 3, true, rng);
            // Throat and chest: streaks running down from the mouth.
            for (int i = 0; i < 5; i++)
                Splatter(neck, new Vector3(Rand(rng, 0.08f), 1.95f + Rand(rng, 0.04f), 0.75f), new Vector3(Rand(rng, 0.02f), 1.95f + Rand(rng, 0.05f), 0.5f), 0.018f, 4, true, rng);
            for (int i = 0; i < 9; i++)
            {
                var target = new Vector3(Rand(rng, 0.08f), Mathf.Lerp(1.45f, 1.82f, (float)rng.NextDouble()), 0.1f);
                Splatter(spine, target + new Vector3(Rand(rng, 0.1f), 0.08f, 0.5f), target, Mathf.Lerp(0.016f, 0.03f, (float)rng.NextDouble()), 5, i < 6, rng);
            }
            // Forearms and hands, both sides.
            for (int s = -1; s <= 1; s += 2)
            {
                var arm = s < 0 ? armL : armR;
                var elbow = new Vector3(0.36f * s, 1.31f, 0.38f);
                var wrist = new Vector3(0.33f * s, 0.80f, 0.50f);
                for (int i = 0; i < 6; i++)
                {
                    var target = Vector3.Lerp(elbow, wrist, Mathf.Lerp(0.35f, 1.05f, (float)rng.NextDouble()));
                    var from = target + new Vector3(s * Rand01(rng) * 0.3f, Rand(rng, 0.05f), 0.3f);
                    Splatter(arm, from, target, Mathf.Lerp(0.012f, 0.022f, (float)rng.NextDouble()), 3, i % 2 == 0, rng);
                }
                // A few flecks on the thighs and shins.
                for (int i = 0; i < 4; i++)
                {
                    bool upper = i % 2 == 0;
                    var target = new Vector3(0.17f * s, upper ? Mathf.Lerp(0.82f, 1.0f, Rand01(rng)) : Mathf.Lerp(0.45f, 0.65f, Rand01(rng)), 0.05f);
                    Splatter(upper ? thighs[s < 0 ? 0 : 1] : shins[s < 0 ? 0 : 1], target + new Vector3(s * 0.1f, 0.05f, 0.4f), target, Mathf.Lerp(0.008f, 0.016f, Rand01(rng)), 3, false, rng);
                }
            }
        }

        static float Rand(System.Random rng, float range) => ((float)rng.NextDouble() * 2f - 1f) * range;
        static float Rand01(System.Random rng) => (float)rng.NextDouble();

        /// <summary>Shoots a splat from <paramref name="from"/> toward <paramref name="to"/>, with droplets around it and an optional drip.</summary>
        static void Splatter(MeshBuilder m, Vector3 from, Vector3 to, float size, int droplets, bool drip, System.Random rng)
        {
            Vector3 dir = (to - from).normalized;
            if (!m.Raycast(from, dir, out Vector3 hit, out Vector3 n)) return;
            m.Blob(hit + n * 0.002f, n, size, Blood, rng, 1.2f + Rand01(rng) * 0.8f);

            // Spray: droplets thrown out around the main splat.
            for (int i = 0; i < droplets; i++)
            {
                Vector3 jitter = Vector3.ProjectOnPlane(new Vector3(Rand(rng, 1f), Rand(rng, 1f), Rand(rng, 1f)), n).normalized * size * (1.4f + Rand01(rng) * 1.8f);
                if (m.Raycast(hit + jitter + n * 0.08f, -n, out Vector3 h2, out Vector3 n2))
                    m.Blob(h2 + n2 * 0.002f, n2, size * (0.15f + Rand01(rng) * 0.3f), Blood, rng, 1f);
            }

            if (!drip) return;
            // A run of blood trickling down the surface.
            var pts = new List<Vector3> { hit + n * 0.0025f };
            Vector3 p = hit, normal = n;
            float total = size * (2f + Rand01(rng) * 3f);
            for (int k = 1; k <= 4; k++)
            {
                Vector3 down = Vector3.ProjectOnPlane(Vector3.down, normal);
                if (down.sqrMagnitude < 1e-4f) break;
                Vector3 next = p + down.normalized * (total / 4f);
                if (!m.Raycast(next + normal * 0.05f, -normal, out Vector3 h3, out Vector3 n3)) break;
                p = h3; normal = n3;
                pts.Add(p + normal * 0.0025f);
            }
            if (pts.Count < 2) return;
            var radii = new float[pts.Count];
            for (int k = 0; k < radii.Length; k++) radii[k] = Mathf.Lerp(size * 0.35f, size * 0.12f, k / (float)(radii.Length - 1));
            radii[radii.Length - 1] = size * 0.2f; // bead at the end of the drip
            m.Tube(pts, radii, 4, Blood, 0f, 0.3f, 1f, true, n);
        }

        // ---------------------------------------------------------------- helpers

        static Transform Node(string name, Transform parent, Vector3 pivot, Vector3 parentPivot, MeshBuilder mb, Material[] mats, List<Mesh> meshes)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot - parentPivot;
            Mesh mesh = mb.ToMesh(pivot, "Skinwalker_" + name, out List<int> used);
            meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var list = new Material[used.Count];
            for (int i = 0; i < used.Count; i++) list[i] = mats[used[i]];
            mr.sharedMaterials = list;
            return go.transform;
        }

        static Material Mat(string name, Color baseColor, float smoothness, Color? emission = null)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                mat.SetColor("_BaseColor", baseColor);
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetFloat("_Metallic", 0f);
                if (emission.HasValue) mat.SetColor("_EmissionColor", emission.Value);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (emission.HasValue)
            {
                // URP re-validates keywords from the lightmap flags; with the flags left at None it drops _EMISSION.
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                mat.EnableKeyword("_EMISSION");
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
            }
            return mat;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }

        static int CountTris(List<Mesh> meshes)
        {
            int n = 0;
            foreach (var m in meshes) for (int i = 0; i < m.subMeshCount; i++) n += (int)m.GetIndexCount(i) / 3;
            return n;
        }

        static Vector3[] Lerp3(Vector3 a, Vector3 b, Vector3 mid) => new[] { a, mid, b };

        static float[] Fill(int n, float a, float b)
        {
            var r = new float[n];
            for (int i = 0; i < n; i++) r[i] = Mathf.Lerp(a, b, n == 1 ? 0f : i / (float)(n - 1));
            return r;
        }

        static Vector3 RandDir(System.Random rng) =>
            new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);

        static Vector3 Eval(Vector3[] path, float u, out Vector3 tangent)
        {
            float f = Mathf.Clamp01(u) * (path.Length - 1);
            int i = Mathf.Min((int)f, path.Length - 2);
            tangent = (path[i + 1] - path[i]).normalized;
            return Vector3.Lerp(path[i], path[i + 1], f - i);
        }

        static float EvalF(float[] v, float u)
        {
            float f = Mathf.Clamp01(u) * (v.Length - 1);
            int i = Mathf.Min((int)f, v.Length - 2);
            return Mathf.Lerp(v[i], v[i + 1], f - i);
        }

        // ---------------------------------------------------------------- mesh builder

        class MeshBuilder
        {
            /// <summary>Fraction of each tube's requested side count actually built (Quest budget).</summary>
            const float TubeDetail = 0.6f;

            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<int>[] _sub = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };

            static float Noise(Vector3 p, float f = 22f)
            {
                float n = Mathf.PerlinNoise(p.x * f + 31.7f, p.y * f + 3.1f)
                        + Mathf.PerlinNoise(p.y * f + 12.3f, p.z * f + 7.7f)
                        + Mathf.PerlinNoise(p.z * f + 5.1f, p.x * f + 19.9f);
                float g = f * 3.1f;
                float d = Mathf.PerlinNoise(p.x * g + 71.3f, p.y * g + 1.7f) + Mathf.PerlinNoise(p.y * g + 2.9f, p.z * g + 43.1f);
                return (n / 3f - 0.5f) * 2f + (d * 0.5f - 0.5f) * 0.9f;
            }

            public void Tube(IList<Vector3> pts, IList<float> radii, int sides, int mat, float noise = 0f,
                             float sx = 1f, float sy = 1f, bool caps = true, Vector3? refNormal = null)
            {
                if (sides > 4) sides = Mathf.Max(4, Mathf.RoundToInt(sides * TubeDetail));
                int n = pts.Count, start = _v.Count;
                Vector3 prevN = refNormal ?? Vector3.right;
                for (int i = 0; i < n; i++)
                {
                    Vector3 t = i == 0 ? pts[1] - pts[0] : i == n - 1 ? pts[n - 1] - pts[n - 2] : pts[i + 1] - pts[i - 1];
                    t.Normalize();
                    Vector3 nn = prevN - Vector3.Dot(prevN, t) * t;
                    if (nn.sqrMagnitude < 1e-6f) nn = Vector3.Cross(t, Vector3.up);
                    if (nn.sqrMagnitude < 1e-6f) nn = Vector3.Cross(t, Vector3.forward);
                    nn.Normalize();
                    prevN = nn;
                    Vector3 bb = Vector3.Cross(t, nn);
                    for (int j = 0; j < sides; j++)
                    {
                        float a = j / (float)sides * Mathf.PI * 2f;
                        Vector3 dir = nn * Mathf.Cos(a) * sx + bb * Mathf.Sin(a) * sy;
                        Vector3 p = pts[i] + dir * radii[i];
                        if (noise > 0f) p += dir.normalized * radii[i] * noise * Noise(p);
                        _v.Add(p);
                    }
                }
                var tris = _sub[mat];
                for (int i = 0; i < n - 1; i++)
                    for (int j = 0; j < sides; j++)
                    {
                        int a = start + i * sides + j, b = start + i * sides + (j + 1) % sides, c = a + sides, d = b + sides;
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(b); tris.Add(d); tris.Add(c);
                    }
                if (!caps) return;
                int c0 = _v.Count; _v.Add(pts[0]);
                int c1 = _v.Count; _v.Add(pts[n - 1]);
                int last = start + (n - 1) * sides;
                for (int j = 0; j < sides; j++)
                {
                    int j1 = (j + 1) % sides;
                    tris.Add(c0); tris.Add(start + j1); tris.Add(start + j);
                    tris.Add(c1); tris.Add(last + j); tris.Add(last + j1);
                }
            }

            public void Ellipsoid(Vector3 c, Vector3 r, Quaternion rot, int mat, float noise = 0f)
            {
                // Resolution by size: big masses stay round, knuckles and vertebrae get only a few faces.
                float size = Mathf.Max(r.x, Mathf.Max(r.y, r.z));
                int lat = size >= 0.08f ? 8 : size >= 0.03f ? 6 : 4;
                int lon = size >= 0.08f ? 12 : size >= 0.03f ? 9 : 6;
                int start = _v.Count;
                _v.Add(c + rot * new Vector3(0f, r.y, 0f));
                for (int k = 1; k < lat; k++)
                {
                    float th = Mathf.PI * k / lat;
                    for (int j = 0; j < lon; j++)
                    {
                        float ph = Mathf.PI * 2f * j / lon;
                        var unit = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        Vector3 p = c + rot * Vector3.Scale(unit, r);
                        if (noise > 0f) p += (rot * unit) * Mathf.Min(r.x, Mathf.Min(r.y, r.z)) * noise * Noise(p);
                        _v.Add(p);
                    }
                }
                int bottom = _v.Count;
                _v.Add(c + rot * new Vector3(0f, -r.y, 0f));
                var tris = _sub[mat];
                int ring0 = start + 1;
                for (int j = 0; j < lon; j++)
                {
                    int j1 = (j + 1) % lon;
                    tris.Add(start); tris.Add(ring0 + j1); tris.Add(ring0 + j);
                }
                for (int k = 0; k < lat - 2; k++)
                    for (int j = 0; j < lon; j++)
                    {
                        int j1 = (j + 1) % lon;
                        int a = ring0 + k * lon + j, b = ring0 + k * lon + j1, cc = a + lon, d = b + lon;
                        tris.Add(a); tris.Add(b); tris.Add(cc);
                        tris.Add(b); tris.Add(d); tris.Add(cc);
                    }
                int lastRing = ring0 + (lat - 2) * lon;
                for (int j = 0; j < lon; j++)
                {
                    int j1 = (j + 1) % lon;
                    tris.Add(bottom); tris.Add(lastRing + j); tris.Add(lastRing + j1);
                }
            }

            /// <summary>Nearest hit of a ray against this builder's skin triangles (Möller–Trumbore).</summary>
            public bool Raycast(Vector3 origin, Vector3 dir, out Vector3 point, out Vector3 normal)
            {
                point = normal = Vector3.zero;
                float best = float.MaxValue;
                var tris = _sub[Skin];
                for (int i = 0; i < tris.Count; i += 3)
                {
                    Vector3 a = _v[tris[i]], b = _v[tris[i + 1]], c = _v[tris[i + 2]];
                    Vector3 e1 = b - a, e2 = c - a, pv = Vector3.Cross(dir, e2);
                    float det = Vector3.Dot(e1, pv);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    float inv = 1f / det;
                    Vector3 tv = origin - a;
                    float u = Vector3.Dot(tv, pv) * inv;
                    if (u < 0f || u > 1f) continue;
                    Vector3 qv = Vector3.Cross(tv, e1);
                    float v = Vector3.Dot(dir, qv) * inv;
                    if (v < 0f || u + v > 1f) continue;
                    float t = Vector3.Dot(e2, qv) * inv;
                    if (t <= 0f || t >= best) continue;
                    Vector3 nrm = Vector3.Cross(e1, e2).normalized;
                    if (Vector3.Dot(nrm, dir) > 0f) continue; // only outward-facing skin
                    best = t; point = origin + dir * t; normal = nrm;
                }
                return best < float.MaxValue;
            }

            /// <summary>A flat, double-sided quad.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int mat)
            {
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                var t = _sub[mat];
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
                t.Add(i + 4); t.Add(i + 6); t.Add(i + 5); t.Add(i + 4); t.Add(i + 7); t.Add(i + 6);
            }

            /// <summary>An irregular, slightly domed splat lying on a surface.</summary>
            public void Blob(Vector3 p, Vector3 n, float r, int mat, System.Random rng, float stretch)
            {
                Vector3 t = Vector3.Cross(n, Vector3.up);
                if (t.sqrMagnitude < 1e-4f) t = Vector3.Cross(n, Vector3.right);
                t.Normalize();
                Vector3 b = Vector3.Cross(n, t);
                float spin = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 major = t * Mathf.Cos(spin) + b * Mathf.Sin(spin), minor = Vector3.Cross(n, major);
                const int sides = 8;
                int start = _v.Count;
                _v.Add(p + n * r * 0.12f);
                for (int j = 0; j < sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2f;
                    float rr = r * (0.55f + 0.6f * (float)rng.NextDouble());
                    _v.Add(p + (major * Mathf.Cos(a) * stretch + minor * Mathf.Sin(a)) * rr);
                }
                var tris = _sub[mat];
                for (int j = 0; j < sides; j++)
                {
                    tris.Add(start); tris.Add(start + 1 + j); tris.Add(start + 1 + (j + 1) % sides);
                }
            }

            /// <summary>Curved, tapering claw or tooth.</summary>
            public void Claw(Vector3 basePos, Vector3 dir, float len, float r, int mat = Bone)
            {
                dir.Normalize();
                Vector3 side = Vector3.Cross(dir, Vector3.up);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                Vector3 curl = Vector3.Cross(side.normalized, dir);
                var b = basePos + dir * len * 0.5f;
                var c = basePos + dir * len + curl * len * 0.25f;
                Tube(new[] { basePos, b, c }, new[] { r, r * 0.6f, 0.0005f }, 4, mat, 0f);
            }

            public Mesh ToMesh(Vector3 pivot, string name, out List<int> usedMats)
            {
                var mesh = new Mesh { name = name };
                var verts = new Vector3[_v.Count];
                for (int i = 0; i < verts.Length; i++) verts[i] = _v[i] - pivot;
                if (verts.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.vertices = verts;
                usedMats = new List<int>();
                for (int i = 0; i < _sub.Length; i++) if (_sub[i].Count > 0) usedMats.Add(i);
                mesh.subMeshCount = usedMats.Count;
                for (int i = 0; i < usedMats.Count; i++) mesh.SetTriangles(_sub[usedMats[i]], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
