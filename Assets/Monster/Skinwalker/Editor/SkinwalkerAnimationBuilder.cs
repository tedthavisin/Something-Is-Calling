using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Generates the skinwalker's animation clips (Idle, Walk, Run, Eat, Climb, Cling) and its Animator Controller.
    /// Walk and run are in place: the legs are solved with two-bone IK so the feet stay planted while a mover
    /// carries the monster at <see cref="SkinwalkerController.WalkSpeed"/> / <see cref="SkinwalkerController.RunSpeed"/>.
    /// Called by <see cref="SkinwalkerBuilder"/>; every clip keys every joint so the Animator fully resets the pose
    /// each frame (the procedural idle layer relies on that).
    /// </summary>
    public static class SkinwalkerAnimationBuilder
    {
        const float Fps = 30f;

        // Gaits. Ground speed = stride / (stance * period); keep these in step with SkinwalkerController.
        const float WalkPeriod = 1.3f, WalkStride = 0.55f, WalkLift = 0.10f, WalkStance = 0.6f;
        const float RunPeriod = 0.62f, RunStride = 1.0f, RunLift = 0.2f, RunStance = 0.38f;
        const float EatLength = 3.4f;
        // Climbing a tower leg, facing it: hand over hand, the opposite foot stepping up with each reach.
        const float ClimbPeriod = 1.1f, ClingLength = 3f;

        class Pose
        {
            public readonly Dictionary<string, Vector3> euler = new Dictionary<string, Vector3>();
            public Vector3 hips;        // offset from the hips' rest position
            public Vector3 headScale = Vector3.one;
            public void Set(string bone, float x, float y = 0f, float z = 0f) => euler[bone] = new Vector3(x, y, z);
        }

        public static RuntimeAnimatorController Build(Transform root, string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(folder.Substring(0, folder.LastIndexOf('/')), folder.Substring(folder.LastIndexOf('/') + 1));

            var paths = new Dictionary<string, string>();
            foreach (var t in root.GetComponentsInChildren<Transform>())
                if (t != root) paths[t.name] = AnimationUtility.CalculateTransformPath(t, root);
            Vector3 hipsRest = root.Find(paths["Hips"]).localPosition;

            var idle = MakeClip("Skinwalker_Idle", folder, 2f, true, paths, hipsRest, (p, t) => { });
            var walk = MakeClip("Skinwalker_Walk", folder, WalkPeriod, true, paths, hipsRest, Walk);
            var run = MakeClip("Skinwalker_Run", folder, RunPeriod, true, paths, hipsRest, Run);
            var eat = MakeClip("Skinwalker_Eat", folder, EatLength, false, paths, hipsRest, Eat);
            var climb = MakeClip("Skinwalker_Climb", folder, ClimbPeriod, true, paths, hipsRest, Climb);
            var cling = MakeClip("Skinwalker_Cling", folder, ClingLength, true, paths, hipsRest, Cling);

            string ctrlPath = folder + "/Skinwalker.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Eat", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Climb", AnimatorControllerParameterType.Bool);
            var sm = ctrl.layers[0].stateMachine;

            var loco = ctrl.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, 1f);
            tree.AddChild(run, 2f);
            loco.writeDefaultValues = true;
            sm.defaultState = loco;

            // on a tower leg: clinging still (Speed 0) or climbing (any gait)
            var climbState = ctrl.CreateBlendTreeInController("Climbing", out BlendTree climbTree, 0);
            climbTree.blendType = BlendTreeType.Simple1D;
            climbTree.blendParameter = "Speed";
            climbTree.useAutomaticThresholds = false;
            climbTree.AddChild(cling, 0f);
            climbTree.AddChild(climb, 1f);
            climbTree.AddChild(climb, 2f);
            climbState.writeDefaultValues = true;
            var toClimb = loco.AddTransition(climbState);
            toClimb.AddCondition(AnimatorConditionMode.If, 0f, "Climb");
            toClimb.hasExitTime = false;
            toClimb.duration = 0.3f;
            var offLeg = climbState.AddTransition(loco);
            offLeg.AddCondition(AnimatorConditionMode.IfNot, 0f, "Climb");
            offLeg.hasExitTime = false;
            offLeg.duration = 0.3f;

            var eatState = sm.AddState("Eat");
            eatState.motion = eat;
            eatState.tag = "Eat";
            eatState.writeDefaultValues = true;

            var toEat = loco.AddTransition(eatState);
            toEat.AddCondition(AnimatorConditionMode.If, 0f, "Eat");
            toEat.hasExitTime = false;
            toEat.duration = 0.15f;
            var back = eatState.AddTransition(loco);
            back.hasExitTime = true;
            back.exitTime = 0.94f;
            back.duration = 0.2f;

            AssetDatabase.SaveAssets();
            return ctrl;
        }

        // ---------------------------------------------------------------- clips

        static AnimationClip MakeClip(string name, string folder, float length, bool loop, Dictionary<string, string> paths,
                                      Vector3 hipsRest, System.Action<Pose, float> sample)
        {
            int frames = Mathf.Max(2, Mathf.RoundToInt(length * Fps));
            var rot = new Dictionary<string, AnimationCurve[]>();
            foreach (var bone in paths.Keys)
                rot[bone] = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
            var prev = new Dictionary<string, Quaternion>();
            var hips = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
            var scale = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };

            for (int i = 0; i <= frames; i++)
            {
                float t = length * i / frames;
                var pose = new Pose();
                sample(pose, t);
                foreach (var bone in paths.Keys)
                {
                    pose.euler.TryGetValue(bone, out Vector3 e);
                    Quaternion q = Quaternion.Euler(e);
                    if (prev.TryGetValue(bone, out Quaternion pq) && Quaternion.Dot(pq, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    prev[bone] = q;
                    var c = rot[bone];
                    c[0].AddKey(t, q.x); c[1].AddKey(t, q.y); c[2].AddKey(t, q.z); c[3].AddKey(t, q.w);
                }
                Vector3 hp = hipsRest + pose.hips;
                hips[0].AddKey(t, hp.x); hips[1].AddKey(t, hp.y); hips[2].AddKey(t, hp.z);
                for (int k = 0; k < 3; k++) scale[k].AddKey(t, pose.headScale[k]);
            }

            var clip = new AnimationClip { name = name, frameRate = Fps };
            string[] q4 = { "localRotation.x", "localRotation.y", "localRotation.z", "localRotation.w" };
            string[] v3 = { "x", "y", "z" };
            foreach (var bone in paths.Keys)
                for (int k = 0; k < 4; k++) clip.SetCurve(paths[bone], typeof(Transform), q4[k], Smooth(rot[bone][k]));
            for (int k = 0; k < 3; k++)
            {
                clip.SetCurve(paths["Hips"], typeof(Transform), "localPosition." + v3[k], Smooth(hips[k]));
                clip.SetCurve(paths["Head"], typeof(Transform), "localScale." + v3[k], Smooth(scale[k]));
            }
            clip.EnsureQuaternionContinuity();

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            string path = $"{folder}/{name}.anim";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        static AnimationCurve Smooth(AnimationCurve c)
        {
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        // ---------------------------------------------------------------- walk / run

        static void Walk(Pose p, float t)
        {
            float ph = t / WalkPeriod * Mathf.PI * 2f;
            p.hips = new Vector3(0f, -0.02f + 0.018f * Mathf.Cos(ph * 2f), 0f);
            Legs(p, t, WalkPeriod, WalkStride, WalkLift, WalkStance, 22f);

            // Slow, lurching, hunched: shoulders roll against the stride, the head stays level and staring.
            p.Set("Spine", 6f + 2f * Mathf.Cos(ph * 2f), 4f * Mathf.Cos(ph), 2.5f * Mathf.Sin(ph));
            p.Set("Neck", -4f - 2f * Mathf.Cos(ph * 2f));
            p.Set("Head", -3f - 1.5f * Mathf.Cos(ph * 2f), -3f * Mathf.Cos(ph));
            float swing = 12f * Mathf.Cos(ph - 0.5f);
            p.Set("Arm_L", swing, 0f, 2f);
            p.Set("Arm_R", -swing, 0f, -2f);
        }

        static void Run(Pose p, float t)
        {
            float ph = t / RunPeriod * Mathf.PI * 2f;
            p.hips = new Vector3(0f, -0.08f + 0.035f * Mathf.Cos(ph * 2f), 0.02f);
            Legs(p, t, RunPeriod, RunStride, RunLift, RunStance, 30f);

            // Low predatory sprint: torso pitched forward, head craned up at its prey, long arms flailing.
            p.Set("Spine", 24f + 4f * Mathf.Cos(ph * 2f), 7f * Mathf.Cos(ph), 3f * Mathf.Sin(ph));
            p.Set("Neck", -16f - 3f * Mathf.Cos(ph * 2f));
            p.Set("Head", -10f - 3f * Mathf.Cos(ph * 2f + 0.6f), -5f * Mathf.Cos(ph));
            p.Set("Jaw", 16f + 5f * Mathf.Sin(ph * 2f));
            float swing = 40f * Mathf.Cos(ph - 0.35f);
            p.Set("Arm_L", -18f + swing, 0f, 8f);
            p.Set("Arm_R", -18f - swing, 0f, -8f);
            Webs(p, 16f + 5f * Mathf.Sin(ph * 2f));
        }

        /// <summary>Both legs through one gait cycle; the right leg runs half a cycle behind the left.</summary>
        static void Legs(Pose p, float t, float period, float stride, float lift, float stance, float pushDeg)
        {
            Vector2 ball0 = YZ(SkinwalkerBuilder.PBall);
            for (int l = 0; l < 2; l++)
            {
                float u = Mathf.Repeat(t / period + (l == 0 ? 0f : 0.5f), 1f);
                float y, z, foot;
                if (u < stance)
                {
                    float w = u / stance; // planted, sliding back under the body
                    z = ball0.y + stride * 0.5f - stride * w;
                    y = ball0.x;
                    foot = pushDeg * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, w)); // heel peels up to push off
                }
                else
                {
                    float w = (u - stance) / (1f - stance); // swinging forward
                    z = ball0.y - stride * 0.5f + stride * Mathf.SmoothStep(0f, 1f, w);
                    y = ball0.x + lift * Mathf.Sin(Mathf.PI * w);
                    foot = Mathf.Lerp(pushDeg, 0f, Mathf.SmoothStep(0f, 1f, w)) + 10f * Mathf.Sin(Mathf.PI * w);
                }
                SolveLeg(p, l == 0 ? "_L" : "_R", new Vector2(y, z), foot, new Vector2(p.hips.y, p.hips.z));
            }
        }

        /// <summary>
        /// Two-bone IK in the leg's side plane. Points are (y, z); angles are rotations about X, measured as
        /// atan2(z, y) to match Unity (positive X swings a hanging limb backward). The knee bends forward.
        /// </summary>
        static void SolveLeg(Pose p, string side, Vector2 ball, float footDeg, Vector2 hipsOffset)
        {
            Vector2 hip0 = YZ(SkinwalkerBuilder.PHip), knee0 = YZ(SkinwalkerBuilder.PKnee);
            Vector2 hock0 = YZ(SkinwalkerBuilder.PHock), ball0 = YZ(SkinwalkerBuilder.PBall);
            float l1 = (knee0 - hip0).magnitude, l2 = (hock0 - knee0).magnitude;

            float footRad = footDeg * Mathf.Deg2Rad;
            Vector2 hip = hip0 + hipsOffset;
            Vector2 hock = ball - Rotate(ball0 - hock0, footRad);
            Vector2 d = hock - hip;
            float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);
            hock = hip + d.normalized * dist;

            float beta = Angle(d);
            float a = Mathf.Acos(Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f));
            Vector2 kneeA = hip + Dir(beta + a) * l1, kneeB = hip + Dir(beta - a) * l1;
            Vector2 knee = kneeA.y > kneeB.y ? kneeA : kneeB; // the more forward (larger z) solution

            float thigh = Wrap(Angle(knee - hip) - Angle(knee0 - hip0));
            float shin = Wrap(Angle(hock - knee) - Angle(hock0 - knee0) - thigh);
            float foot = Wrap(footRad - thigh - shin);
            p.Set("Thigh" + side, thigh * Mathf.Rad2Deg);
            p.Set("Shin" + side, shin * Mathf.Rad2Deg);
            p.Set("Foot" + side, foot * Mathf.Rad2Deg);
        }

        // ---------------------------------------------------------------- climb

        /// <summary>
        /// Facing the leg (the mover leans it in): long arms reach overhead one after the other and haul down, the
        /// opposite knee comes up to step, the back hunches with each pull and the head stays tipped up the leg.
        /// </summary>
        static void Climb(Pose p, float t)
        {
            float ph = t / ClimbPeriod * Mathf.PI * 2f;
            float c = Mathf.Cos(ph);
            p.hips = new Vector3(0f, -0.06f + 0.05f * Mathf.Cos(ph * 2f), 0.06f);
            // the back straightened up against the leg (the rest pose hunches forward), arching with each pull
            p.Set("Spine", -42f + 6f * Mathf.Cos(ph * 2f), 6f * c, 4f * Mathf.Sin(ph));
            p.Set("Neck", 6f - 4f * Mathf.Cos(ph * 2f));
            p.Set("Head", -6f, 6f * c);
            p.Set("Jaw", 10f + 4f * Mathf.Sin(ph * 2f));
            Webs(p, 10f + 4f * Mathf.Sin(ph * 2f));
            // one arm high, reaching for the next hold, while the other hauls down
            p.Set("Arm_L", -150f + 32f * c, 0f, 9f + 5f * c);      // +z draws the left arm in, towards the leg
            p.Set("Arm_R", -150f - 32f * c, 0f, -9f + 5f * c);
            // the foot opposite the reaching hand steps up
            Vector2 ball0 = YZ(SkinwalkerBuilder.PBall);
            for (int l = 0; l < 2; l++)
            {
                float up = 0.5f + 0.5f * (l == 0 ? -c : c);            // left foot high when the right arm reaches
                // feet braced forward against the leg, the stepping one drawn right up under the body
                var ball = ball0 + new Vector2(0.3f + 0.4f * up, 0.45f + 0.15f * up);
                SolveLeg(p, l == 0 ? "_L" : "_R", ball, 35f - 25f * up, new Vector2(p.hips.y, p.hips.z));
            }
        }

        /// <summary>Holding still on the leg: both hands up gripping, knees tucked, a slow shiver. The head (the idle
        /// layer turns it) watches the player.</summary>
        static void Cling(Pose p, float t)
        {
            float ph = t / ClingLength * Mathf.PI * 2f;
            float shiver = Mathf.Sin(t * 23f) * 0.8f + Mathf.Sin(t * 37f) * 0.5f;
            p.hips = new Vector3(0f, -0.1f + 0.015f * Mathf.Sin(ph), 0.08f);
            p.Set("Spine", -38f + 2f * Mathf.Sin(ph) + shiver * 0.5f);
            p.Set("Neck", 8f);
            p.Set("Head", 0f);
            p.Set("Jaw", 8f);
            Webs(p, 8f);
            p.Set("Arm_L", -158f + shiver, 0f, 10f);
            p.Set("Arm_R", -154f - shiver, 0f, -10f);
            Vector2 ball0 = YZ(SkinwalkerBuilder.PBall);
            SolveLeg(p, "_L", ball0 + new Vector2(0.6f, 0.55f), 15f, new Vector2(p.hips.y, p.hips.z));
            SolveLeg(p, "_R", ball0 + new Vector2(0.42f, 0.5f), 20f, new Vector2(p.hips.y, p.hips.z));
        }

        // ---------------------------------------------------------------- eat

        /// <summary>
        /// Rears back, unhinges (the head swells to about twice its size, splaying wide, and the jaw drops past 100°), holds the gape
        /// trembling, lunges and snaps shut at <see cref="SkinwalkerController.BiteTime"/>, gulps, and settles.
        /// </summary>
        static void Eat(Pose p, float t)
        {
            float jaw = Track(t, (0f, 0f), (0.35f, 14f), (0.95f, 108f), (1.45f, 114f), (1.62f, 0f), (3.4f, 0f));
            if (t > 0.95f && t < 1.45f) jaw += Mathf.Sin(t * 47f) * 2.5f + Mathf.Sin(t * 31f) * 1.5f; // straining tremble
            p.Set("Jaw", jaw);
            Webs(p, jaw);

            // The skull swells and splays: much wider than it grows long, so the gape is a maw rather than a slot.
            float swell = Track(t, (0f, 0f), (0.35f, 0f), (1.0f, 1f), (2.2f, 1f), (2.95f, 0f), (3.4f, 0f));
            p.headScale = Vector3.LerpUnclamped(Vector3.one, new Vector3(2.8f, 2.1f, 1.8f), swell);
            p.Set("Head", Track(t, (0f, 0f), (0.5f, -15f), (1.0f, -44f), (1.45f, -46f), (1.62f, 0f), (1.95f, -30f), (2.45f, -30f), (3.1f, 0f), (3.4f, 0f)),
                  0f, Track(t, (0f, 0f), (1.0f, 0f), (1.3f, 6f), (1.45f, 0f), (3.4f, 0f)));
            p.Set("Neck", Track(t, (0f, 0f), (0.5f, -14f), (1.0f, -4f), (1.45f, -2f), (1.62f, 24f), (2.0f, -12f), (2.6f, -6f), (3.2f, 0f), (3.4f, 0f)));
            p.Set("Spine", Track(t, (0f, 0f), (0.5f, -8f), (1.0f, 14f), (1.45f, 16f), (1.62f, 32f), (2.0f, 14f), (2.7f, 4f), (3.3f, 0f), (3.4f, 0f)),
                  Track(t, (0f, 0f), (1.55f, 0f), (1.7f, 4f), (1.85f, -3f), (2.1f, 0f), (3.4f, 0f)));

            // Arms spread wide around the gape (framing it, not hiding it), then sweep in to haul the prey in as the jaws close.
            float reach = Track(t, (0f, 0f), (0.5f, -10f), (1.1f, -40f), (1.45f, -44f), (1.62f, -50f), (2.1f, -20f), (3.1f, 0f), (3.4f, 0f));
            float inward = Track(t, (0f, 0f), (0.5f, -6f), (1.1f, -30f), (1.45f, -34f), (1.62f, 16f), (2.1f, 10f), (3.1f, 0f), (3.4f, 0f));
            p.Set("Arm_L", reach, 0f, inward);
            p.Set("Arm_R", reach, 0f, -inward);

            // Feet stay planted while the body drops and lunges.
            p.hips = new Vector3(0f,
                Track(t, (0f, 0f), (0.5f, 0.02f), (1.0f, -0.12f), (1.45f, -0.14f), (1.62f, -0.18f), (2.2f, -0.08f), (3.2f, 0f), (3.4f, 0f)),
                Track(t, (0f, 0f), (1.45f, 0f), (1.62f, 0.14f), (2.4f, 0.08f), (3.2f, 0f), (3.4f, 0f)));
            Vector2 ball0 = YZ(SkinwalkerBuilder.PBall);
            SolveLeg(p, "_L", ball0, 0f, new Vector2(p.hips.y, p.hips.z));
            SolveLeg(p, "_R", ball0, 0f, new Vector2(p.hips.y, p.hips.z));
        }

        static void Webs(Pose p, float jaw)
        {
            float[] f = SkinwalkerBuilder.WebFractions();
            for (int i = 0; i < f.Length; i++)
                p.Set($"Web{(i < SkinwalkerBuilder.WebCount ? "_L" : "_R")}{i % SkinwalkerBuilder.WebCount}", jaw * f[i]);
        }

        // ---------------------------------------------------------------- math

        /// <summary>Eased interpolation through (time, value) keys.</summary>
        static float Track(float t, params (float time, float value)[] keys)
        {
            if (t <= keys[0].time) return keys[0].value;
            for (int i = 1; i < keys.Length; i++)
                if (t <= keys[i].time)
                {
                    float w = Mathf.InverseLerp(keys[i - 1].time, keys[i].time, t);
                    return Mathf.Lerp(keys[i - 1].value, keys[i].value, Mathf.SmoothStep(0f, 1f, w));
                }
            return keys[keys.Length - 1].value;
        }

        static Vector2 YZ(Vector3 v) => new Vector2(v.y, v.z);
        static float Angle(Vector2 v) => Mathf.Atan2(v.y, v.x);
        static Vector2 Dir(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        static Vector2 Rotate(Vector2 v, float a) => new Vector2(v.x * Mathf.Cos(a) - v.y * Mathf.Sin(a), v.x * Mathf.Sin(a) + v.y * Mathf.Cos(a));
        static float Wrap(float a) => Mathf.Repeat(a + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;
    }
}
