#nullable enable
using System;
using System.Collections.Generic;
using LEGOBuilder.Core.Colors;
using UnityEngine;
using UnityEngine.Rendering;

namespace LEGOBuilder.App.Render
{
    /// <summary>
    /// 색마다 재질 하나 (불투명 · 반투명 바탕 재질을 복제, 크롬 · 금속 · 펄 · 고무는 광택을 바꿈).
    /// 반투명은 뒷면용 재질(앞면 컬링, 큐 2999)도 따로.
    /// </summary>
    public sealed class BrickMaterials : IDisposable
    {
        readonly Material opaqueBase, transparentBase;
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        public BrickMaterials(Material opaqueBase, Material transparentBase)
        {
            this.opaqueBase = opaqueBase;
            this.transparentBase = transparentBase;
        }

        public Material For(LegoColor color, bool back)
        {
            var key = Key(color) + (back ? "|back" : "");
            if (!materials.TryGetValue(key, out var m))
            {
                m = new Material(color.IsTransparent ? transparentBase : opaqueBase) { name = $"Brick {key}" };
                m.SetColor("_BaseColor", MeshConvert.ToUnity(color));
                var (metallic, smoothness) = Surface(color);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", smoothness);
                if (back)
                {
                    m.SetFloat("_Cull", (float)CullMode.Front);
                    m.renderQueue = (int)RenderQueue.Transparent - 1;
                }
                materials.Add(key, m);
            }
            return m;
        }

        /// <summary>색 재질 느낌 → (금속성, 매끄러움). 바탕 재질 = ABS 플라스틱 (0, 0.6)</summary>
        static (float Metallic, float Smoothness) Surface(LegoColor c) => c.Finish switch
        {
            ColorFinish.Chrome => (0.85f, 0.92f),
            ColorFinish.Metal => (0.7f, 0.5f),
            ColorFinish.Pearl => (0.45f, 0.72f),
            ColorFinish.Speckle => (0.2f, 0.5f),
            ColorFinish.Rubber => (0f, 0.15f),
            _ => c.IsTransparent ? (0f, 0.85f) : (0f, 0.6f),
        };

        /// <summary>묶음 · 재질 열쇠: 색 + 불투명도(반투명만) + 느낌</summary>
        public static string Key(LegoColor c) => c.ToHex() + (c.IsTransparent ? $"@{c.A:0.###}" : "") + (c.Finish is ColorFinish.Solid or ColorFinish.Transparent ? "" : $"~{c.Finish}");

        public void Dispose()
        {
            foreach (var m in materials.Values) UnityEngine.Object.Destroy(m);
            materials.Clear();
        }
    }
}
