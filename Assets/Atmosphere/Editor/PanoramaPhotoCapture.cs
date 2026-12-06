using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>
    /// Takes the <see cref="PanoramaPhoto"/> from the scene: renders the six directions around its viewpoint in fake
    /// daylight (the moon turned up, the fog thinned, a pale sky), with the Echo, the snowfall and the eyeshine hidden,
    /// unrolls them into one wide strip, and prints it as an old black-and-white photo with heading ticks along the top.
    /// </summary>
    public static class PanoramaPhotoCapture
    {
        const int FaceSize = 1024;

        [MenuItem("Tools/Something Is Calling/Retake Panorama Photo")]
        static void Retake()
        {
            var photo = Object.FindAnyObjectByType<PanoramaPhoto>();
            if (photo == null) { Debug.LogWarning("No PanoramaPhoto in the open scene."); return; }
            Capture(photo);
        }

        public static Texture2D Capture(PanoramaPhoto photo)
        {
            Transform vp = photo.viewpoint != null ? photo.viewpoint : photo.transform;
            var faces = RenderFaces(photo, vp.position);
            int w = photo.width;
            int h = Mathf.RoundToInt(w * (photo.top - photo.bottom) / photo.span);
            var img = Unroll(faces, photo, w, h);
            foreach (var f in faces) Object.DestroyImmediate(f);
            var print = Print(img, w, h, photo);

            File.WriteAllBytes(photo.texturePath, print.EncodeToPNG());
            Object.DestroyImmediate(print);
            AssetDatabase.ImportAsset(photo.texturePath);
            if (AssetImporter.GetAtPath(photo.texturePath) is TextureImporter ti)
            {
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 4096;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(photo.texturePath);
            if (photo.paper != null && photo.paper.sharedMaterial != null)
            {
                photo.paper.sharedMaterial.SetTexture("_BaseMap", tex);
                EditorUtility.SetDirty(photo.paper.sharedMaterial);
            }
            Debug.Log($"Panorama photo saved to {photo.texturePath} ({w} x {h} before the border).");
            return tex;
        }

        /// <summary>+X, -X, +Y, -Y, +Z, -Z, each a 90° square view, in daylight, without the Echo.</summary>
        static Texture2D[] RenderFaces(PanoramaPhoto photo, Vector3 at)
        {
            var hidden = new List<GameObject>();
            foreach (var e in Object.FindObjectsByType<EchoStalker>())
                if (e.gameObject.activeSelf) { e.gameObject.SetActive(false); hidden.Add(e.gameObject); }
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>())
                if (ps.gameObject.activeSelf) { ps.gameObject.SetActive(false); hidden.Add(ps.gameObject); }

            var lights = new List<(Light l, float i)>();
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l.type == LightType.Directional) { lights.Add((l, l.intensity)); l.intensity *= photo.sunlight; }
            Color sky = RenderSettings.ambientSkyColor, eq = RenderSettings.ambientEquatorColor, gr = RenderSettings.ambientGroundColor;
            float amb = RenderSettings.ambientIntensity, fog = RenderSettings.fogDensity;
            RenderSettings.ambientSkyColor = sky * photo.skylight;
            RenderSettings.ambientEquatorColor = eq * photo.skylight;
            RenderSettings.ambientGroundColor = gr * photo.skylight;
            RenderSettings.fogDensity = fog * photo.fogScale;
            Color fogColour = RenderSettings.fogColor;
            RenderSettings.fogColor = new Color(0.62f, 0.66f, 0.7f);

            var go = new GameObject("Panorama Capture Camera") { hideFlags = HideFlags.HideAndDontSave };
            var faces = new Texture2D[6];
            var rt = new RenderTexture(FaceSize, FaceSize, 24, RenderTextureFormat.ARGB32);
            try
            {
                var cam = go.AddComponent<Camera>();
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.renderShadows = true;
                cam.fieldOfView = 90f;
                cam.aspect = 1f;
                cam.nearClipPlane = photo.near;
                cam.farClipPlane = 400f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.72f, 0.75f, 0.78f);    // a pale, overcast day
                cam.allowHDR = false;
                cam.allowMSAA = false;
                cam.targetTexture = rt;
                go.transform.position = at;
                Vector3[] fwd = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                Vector3[] up = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };
                for (int i = 0; i < 6; i++)
                {
                    go.transform.rotation = Quaternion.LookRotation(fwd[i], up[i]);
                    var request = new RenderPipeline.StandardRequest { destination = rt };
                    if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                    else cam.Render();
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    var tex = new Texture2D(FaceSize, FaceSize, TextureFormat.RGBA32, false, false);
                    tex.ReadPixels(new Rect(0, 0, FaceSize, FaceSize), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    faces[i] = tex;
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                rt.Release();
                Object.DestroyImmediate(rt);
                foreach (var (l, i) in lights) l.intensity = i;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = eq;
                RenderSettings.ambientGroundColor = gr;
                RenderSettings.ambientIntensity = amb;
                RenderSettings.fogDensity = fog;
                RenderSettings.fogColor = fogColour;
                foreach (var g in hidden) g.SetActive(true);
            }
            return faces;
        }

        /// <summary>Heading across, elevation down: the strip a panoramic camera would have taken.</summary>
        static Color[] Unroll(Texture2D[] faces, PanoramaPhoto photo, int w, int h)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float pitch = Mathf.Lerp(photo.bottom, photo.top, (y + 0.5f) / h) * Mathf.Deg2Rad;
                for (int x = 0; x < w; x++)
                {
                    float yaw = (photo.centreHeading - photo.span * 0.5f + photo.span * (x + 0.5f) / w) * Mathf.Deg2Rad;
                    var d = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
                    px[y * w + x] = Sample(faces, d);
                }
            }
            return px;
        }

        static Color Sample(Texture2D[] faces, Vector3 d)
        {
            float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z);
            int face;
            float u, v;
            // u, v in -1..1 across each face as its camera saw it (right, up)
            if (ax >= ay && ax >= az)
            {
                face = d.x > 0 ? 0 : 1;
                u = d.x > 0 ? -d.z / ax : d.z / ax;
                v = d.y / ax;
            }
            else if (ay >= az)
            {
                face = d.y > 0 ? 2 : 3;
                u = d.x / ay;
                v = d.y > 0 ? -d.z / ay : d.z / ay;
            }
            else
            {
                face = d.z > 0 ? 4 : 5;
                u = d.z > 0 ? d.x / az : -d.x / az;
                v = d.y / az;
            }
            return faces[face].GetPixelBilinear(u * 0.5f + 0.5f, v * 0.5f + 0.5f);
        }

        /// <summary>Black and white, a little contrast, warm silver tone, grain, darker corners, and a paper border with heading ticks.</summary>
        static Texture2D Print(Color[] img, int w, int h, PanoramaPhoto photo)
        {
            int side = Mathf.RoundToInt(w * 0.018f), topBorder = Mathf.RoundToInt(w * 0.04f);
            int W = w + side * 2, H = h + side + topBorder;
            var paper = new Color(0.86f, 0.83f, 0.76f);
            var ink = new Color(0.16f, 0.15f, 0.14f);
            var outPx = new Color[W * H];
            for (int i = 0; i < outPx.Length; i++) outPx[i] = paper;

            var rnd = new System.Random(590);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = img[y * w + x];
                    float l = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
                    l = Mathf.Clamp01((l - 0.5f) * 1.25f + 0.52f);
                    l = l * l * (3f - 2f * l) * 0.7f + l * 0.3f;                  // gentle S-curve
                    float fx = (x + 0.5f) / w - 0.5f, fy = (y + 0.5f) / h - 0.5f;
                    l *= 1f - 0.35f * (fx * fx * 1.2f + fy * fy * 2.4f);            // darker toward the edges
                    l += ((float)rnd.NextDouble() - 0.5f) * 0.06f;                   // grain
                    l = Mathf.Clamp01(l) * 0.92f + 0.03f;
                    outPx[(y + side) * W + (x + side)] = new Color(l * 1.03f, l * 0.99f, l * 0.88f);
                }
            }

            // heading ticks along the top border: short every 5°, longer every 15°, longest every 45°
            int tickBase = h + side;
            float start = photo.centreHeading - photo.span * 0.5f;
            for (int deg = Mathf.CeilToInt(start / 5f) * 5; deg <= start + photo.span + 0.01f; deg += 5)
            {
                int x = side + Mathf.RoundToInt((deg - start) / photo.span * (w - 1));
                int len = deg % 45 == 0 ? topBorder / 2 : deg % 15 == 0 ? topBorder / 3 : topBorder / 6;
                int thick = deg % 45 == 0 ? 3 : 2;
                for (int y = tickBase; y < tickBase + len && y < H; y++)
                    for (int t = -thick / 2; t <= thick / 2; t++)
                        if (x + t >= 0 && x + t < W) outPx[y * W + x + t] = ink;
            }

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.SetPixels(outPx);
            tex.Apply();
            return tex;
        }
    }
}
