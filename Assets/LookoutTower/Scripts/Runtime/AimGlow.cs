using System.Collections.Generic;
using UnityEngine;

namespace LookoutTower
{
    /// <summary>
    /// Brightens a set of renderers while a VR controller points at them (an <see cref="IAimTarget"/>'s highlight).
    /// Uses property blocks on each material slot, so the shared materials stay as they are.
    /// </summary>
    public class AimGlow
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static MaterialPropertyBlock s_Block;

        readonly Renderer[] _renderers;
        readonly Color _tint;
        bool _on;

        public AimGlow(Renderer[] renderers, Color? tint = null)
        {
            _renderers = renderers ?? new Renderer[0];
            _tint = tint ?? new Color(1.6f, 1.35f, 0.9f, 1f);
        }

        /// <summary>The renderers under <paramref name="root"/> (text and particles left out).</summary>
        public static AimGlow On(Component root)
        {
            var list = new List<Renderer>();
            if (root != null)
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    if (r is MeshRenderer || r is SkinnedMeshRenderer)
                        if (r.GetComponent<TextMesh>() == null) list.Add(r);
            return new AimGlow(list.ToArray());
        }

        public void Set(bool on)
        {
            if (on == _on) return;
            _on = on;
            if (s_Block == null) s_Block = new MaterialPropertyBlock();
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    s_Block.Clear();
                    if (on && mats[i] != null)
                    {
                        int id = mats[i].HasProperty(BaseColorId) ? BaseColorId : mats[i].HasProperty(ColorId) ? ColorId : -1;
                        if (id != -1) s_Block.SetColor(id, mats[i].GetColor(id) * _tint);
                    }
                    r.SetPropertyBlock(s_Block, i);
                }
            }
        }
    }
}
