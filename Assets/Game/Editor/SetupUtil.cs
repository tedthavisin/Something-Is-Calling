using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SomethingIsCalling.EditorTools
{
    /// <summary>Helpers shared by the setup menu items.</summary>
    public static class SetupUtil
    {
        public const string MaterialDir = "Assets/Game/Materials";
        /// <summary>The night's props and the sweep's anomalies (SourceArt/build_night.py).</summary>
        public const string NightModelPath = "Assets/Game/Models/NightParts.fbx";

        /// <summary>
        /// A child of <paramref name="parent"/> showing one part of NightParts.fbx at a local position (unrotated,
        /// unscaled). The part's materials must already exist (see <see cref="UseModel"/>).
        /// </summary>
        public static Transform NightPart(Transform parent, string name, string mesh, Vector3 localPosition, bool shadows = true)
        {
            var t = Child(parent, name);
            t.localPosition = localPosition;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            UseModel(t.gameObject, NightModelPath, mesh);
            if (!shadows) t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        /// <summary>Gives the object a mesh from a model file, with the project's own materials of the same names.</summary>
        public static void UseModel(GameObject target, string modelPath, string meshName)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var filter = source.GetComponentsInChildren<MeshFilter>(true).First(f => f.sharedMesh.name == meshName);
            Get<MeshFilter>(target).sharedMesh = filter.sharedMesh;
            Get<MeshRenderer>(target).sharedMaterials =
                filter.GetComponent<MeshRenderer>().sharedMaterials.Select(m => ProjectMaterial(m.name)).ToArray();
        }

        /// <summary>A material from Assets/Game/Materials, or else from the tower's materials.</summary>
        public static Material ProjectMaterial(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/{name}.mat");
            return m != null ? m : LookoutMaterial(name);
        }

        public static Mesh MeshFrom(string modelPath, string meshName)
            => AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Mesh>().First(m => m.name == meshName);

        public static Transform Child(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null) return child;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        public static T Get<T>(GameObject go) where T : Component
            => go.TryGetComponent(out T c) ? c : go.AddComponent<T>();

        public static TextMesh Label(Transform parent, string name, Material material, float size, Color color)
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

        public static Material MakeMaterial(string name, string shader, System.Action<Material> configure)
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

        public static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        public static Material LookoutMaterial(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/LookoutTower/Materials/{name}.mat");
            if (m == null) throw new System.InvalidOperationException($"Missing material {name}");
            return m;
        }

        public static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/LookoutTower/Audio/{name}.ogg");

        // A component added from code has empty event fields until Unity serializes it once; fill them to add listeners now.
        public static void CreateEvents(Component component)
        {
            foreach (var field in component.GetType().GetFields(System.Reflection.BindingFlags.Instance
                         | System.Reflection.BindingFlags.NonPublic))
                if (typeof(UnityEngine.Events.UnityEventBase).IsAssignableFrom(field.FieldType) && field.GetValue(component) == null)
                    field.SetValue(component, System.Activator.CreateInstance(field.FieldType));
        }
    }
}
