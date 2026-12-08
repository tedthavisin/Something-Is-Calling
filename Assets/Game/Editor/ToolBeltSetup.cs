using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Unity.XR.CoreUtils;
using static SomethingIsCalling.EditorTools.SetupUtil;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// The flashlight's strength and visible beam, the mallet's grip, and the VR tool belt. Run by
    /// <b>Set Up Night</b> (the beam) and <b>Set Up VR</b> (the grip and the belt).
    /// </summary>
    public static class ToolBeltSetup
    {
        const string BeamMaterialPath = "Assets/Flashlight/M_FlashlightBeam.mat";
        const string BandMeshPath = "Assets/Game/Generated/ToolBelt/Band.asset";
        const string SleeveMeshPath = "Assets/Game/Generated/ToolBelt/Sleeve.asset";
        const string LoopMeshPath = "Assets/Game/Generated/ToolBelt/Loop.asset";

        /// <summary>Brighter, with a beam you can see in the air (<see cref="FlashlightBeamVisual"/>).</summary>
        public static void SetUpFlashlightBeam(Flashlight flashlight)
        {
            if (flashlight == null || flashlight.beam == null) return;
            // three times as bright, with a wider hot spot; the reach (its range, which the Echo's reactions use) as it was
            var light = flashlight.beam;
            light.intensity = 6.5f;
            light.innerSpotAngle = 30f;
            EditorUtility.SetDirty(light);

            var material = AssetDatabase.LoadAssetAtPath<Material>(BeamMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("SomethingIsCalling/LightBeam"));
                AssetDatabase.CreateAsset(material, BeamMaterialPath);
            }
            var go = Child(light.transform, "Visible Beam").gameObject;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            Get<MeshFilter>(go);
            var renderer = Get<MeshRenderer>(go);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var visual = Get<FlashlightBeamVisual>(go);
            visual.source = light;
            EditorUtility.SetDirty(visual);
        }

        /// <summary>
        /// Held by the bottom of its handle, upright: the handle up out of the fist, a face of the head forward, however
        /// the hand closed on it (instead of wherever it was grabbed).
        /// </summary>
        public static void SetUpMalletGrip(IceMallet mallet)
        {
            if (mallet == null) return;
            var grab = mallet.GetComponent<XRGrabInteractable>();
            if (grab == null) return;
            var handle = mallet.GetComponent<CapsuleCollider>();
            float bottom = handle != null ? handle.center.y - handle.height * 0.5f : -0.1f;
            var grip = Child(mallet.transform, "Grip");
            grip.localPosition = new Vector3(0f, bottom + 0.08f, 0f);
            // the hand's forward runs out through a face of the head (+X), its up along the handle (+Y)
            grip.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            grab.attachTransform = grip;
            grab.useDynamicAttach = false;
            grab.snapToColliderVolume = false;
            EditorUtility.SetDirty(grab);
        }

        /// <summary>
        /// VR: the binoculars are held level in the hand, barrels pointing the way the hand points and the eyepieces
        /// towards the player, however they were picked up, so raising them puts the eyepieces at the eyes.
        /// </summary>
        public static void SetUpBinocularGrip(Binoculars binoculars)
        {
            if (binoculars == null) return;
            var grab = binoculars.GetComponent<XRGrabInteractable>();
            if (grab == null) return;
            var grip = Child(binoculars.transform, "Grip");
            // the hand under the middle of the hinge
            grip.localPosition = new Vector3(-0.01f, 0.02f, 0f);
            grip.localRotation = Quaternion.Euler(0f, NightWorldSetup.BinocularsBarrelYaw, 0f);
            grab.attachTransform = grip;
            grab.useDynamicAttach = false;
            grab.snapToColliderVolume = false;
            EditorUtility.SetDirty(grab);
        }

        /// <summary>The belt on the VR rig, with the flashlight's holster on the left hip and the mallet's on the right.</summary>
        public static void SetUpToolBelt(GameObject rig, Flashlight flashlight, IceMallet mallet)
        {
            if (rig == null) return;
            var origin = rig.GetComponent<XROrigin>();
            var root = Child(rig.transform, "Tool Belt");
            var belt = Get<ToolBelt>(root.gameObject);
            belt.head = origin != null && origin.Camera != null ? origin.Camera.transform : rig.GetComponentInChildren<Camera>(true).transform;
            belt.floor = rig.transform;
            belt.body = rig.GetComponentInChildren<CharacterController>(true);
            // moving triggers want a body of their own
            var body = Get<Rigidbody>(root.gameObject);
            body.isKinematic = true;
            body.useGravity = false;

            Folder("Assets/Game/Generated");
            Folder("Assets/Game/Generated/ToolBelt");
            var leather = MakeMaterial("M_BeltLeather", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.16f, 0.1f, 0.06f));
                m.SetFloat("_Smoothness", 0.35f);
            });
            var buckle = MakeMaterial("M_BeltBuckle", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.55f, 0.52f, 0.46f));
                m.SetFloat("_Metallic", 0.9f);
                m.SetFloat("_Smoothness", 0.6f);
            });

            // the band round the waist, wider across the hips than front to back
            Visual(root, "Band", SaveMesh(Ring(0.185f, 0.135f, 0.05f, 0.012f, 40), BandMeshPath), leather, Vector3.zero, Quaternion.identity);
            var buckleT = Child(root, "Buckle");
            if (buckleT.GetComponent<MeshFilter>() == null)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Get<MeshFilter>(buckleT.gameObject).sharedMesh = cube.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(cube);
            }
            buckleT.localPosition = new Vector3(0f, 0f, 0.142f);
            buckleT.localRotation = Quaternion.identity;
            buckleT.localScale = new Vector3(0.06f, 0.055f, 0.01f);
            var buckleR = Get<MeshRenderer>(buckleT.gameObject);
            buckleR.sharedMaterial = buckle;
            buckleR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var holsters = new List<ToolHolster>();
            var sleeve = SaveMesh(Ring(0.036f, 0.036f, 0.09f, 0.006f, 20), SleeveMeshPath);
            var loop = SaveMesh(Ring(0.03f, 0.03f, 0.03f, 0.007f, 20), LoopMeshPath);

            if (flashlight != null)
            {
                var grab = flashlight.GetComponent<XRGrabInteractable>();
                // left hip, hanging lens down, its top facing forward
                var h = Holster(root, "Flashlight Holster", new Vector3(-0.2f, -0.02f, 0.03f), grab);
                var gripLocal = grab != null && grab.attachTransform != null ? grab.attachTransform.localRotation : Quaternion.identity;
                var hang = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                var attach = Child(h.transform, "Attach");
                attach.localRotation = hang * gripLocal;
                attach.localPosition = Vector3.zero;     // the grip sits in the sleeve
                h.attachTransform = attach;
                Visual(h.transform, "Sleeve", sleeve, leather, Vector3.zero, Quaternion.identity);
                holsters.Add(h);
            }
            if (mallet != null)
            {
                var grab = mallet.GetComponent<XRGrabInteractable>();
                // right hip, a loop the handle drops through, so it hangs head-up with the head resting on the loop
                var h = Holster(root, "Mallet Holster", new Vector3(0.2f, -0.02f, 0.03f), grab);
                var grip = grab != null ? grab.attachTransform : null;
                float headAboveGrip = mallet.head != null && grip != null ? mallet.head.localPosition.y - grip.localPosition.y : 0.3f;
                var attach = Child(h.transform, "Attach");
                attach.localRotation = Quaternion.identity;     // the grip's own frame: handle up, a face of the head forward
                attach.localPosition = new Vector3(0f, -(headAboveGrip - 0.04f), 0f);
                h.attachTransform = attach;
                Visual(h.transform, "Loop", loop, leather, Vector3.zero, Quaternion.identity);
                holsters.Add(h);
            }
            belt.holsters = holsters.ToArray();
            EditorUtility.SetDirty(belt);
        }

        static ToolHolster Holster(Transform belt, string name, Vector3 at, XRGrabInteractable tool)
        {
            var t = Child(belt, name);
            t.localPosition = at;
            t.localRotation = Quaternion.identity;
            var holster = Get<ToolHolster>(t.gameObject);
            holster.accepts = tool;
            holster.showInteractableHoverMeshes = true;
            holster.recycleDelayTime = 0.8f;
            var trigger = Get<SphereCollider>(t.gameObject);
            trigger.isTrigger = true;
            trigger.radius = 0.13f;
            trigger.center = Vector3.zero;
            EditorUtility.SetDirty(holster);
            return holster;
        }

        static void Visual(Transform parent, string name, Mesh mesh, Material material, Vector3 at, Quaternion rotation)
        {
            var t = Child(parent, name);
            t.localPosition = at;
            t.localRotation = rotation;
            t.localScale = Vector3.one;
            Get<MeshFilter>(t.gameObject).sharedMesh = mesh;
            var r = Get<MeshRenderer>(t.gameObject);
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); return existing; }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>
        /// A flat band bent into an ellipse round the Y axis (radii <paramref name="rx"/> across, <paramref name="rz"/>
        /// front to back), <paramref name="height"/> tall and <paramref name="thick"/> thick, centred on the origin.
        /// </summary>
        static Mesh Ring(float rx, float rz, float height, float thick, int sides)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            float h = height * 0.5f;
            // four walls round: outside, top, inside, bottom; each its own vertices so the edges stay sharp
            void Wall(float r0, float y0, float r1, float y1, int facing)   // facing: 1 out, -1 in, 2 up, -2 down
            {
                int start = verts.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                    var outward = new Vector3(c / rx, 0f, sn / rz).normalized;
                    var n = facing == 2 ? Vector3.up : facing == -2 ? Vector3.down : outward * facing;
                    verts.Add(new Vector3(c * (rx + r0), y0, sn * (rz + r0))); normals.Add(n);
                    verts.Add(new Vector3(c * (rx + r1), y1, sn * (rz + r1))); normals.Add(n);
                }
                for (int i = 0; i < sides; i++)
                {
                    int a = start + i * 2, b = a + 1, c = a + 2, d = a + 3;
                    // wound to face along the normal
                    var face = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                    if (Vector3.Dot(face, normals[a]) >= 0f) tris.AddRange(new[] { a, b, c, c, b, d });
                    else tris.AddRange(new[] { a, c, b, c, d, b });
                }
            }
            float t = thick * 0.5f;
            Wall(t, -h, t, h, 1);
            Wall(t, h, -t, h, 2);
            Wall(-t, h, -t, -h, -1);
            Wall(-t, -h, t, -h, -2);
            var mesh = new Mesh { name = "Belt" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
