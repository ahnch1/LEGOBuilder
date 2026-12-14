#nullable enable
using System;
using LEGOBuilder.Core;
using LEGOBuilder.Core.Model;
using UnityEngine;
using UnityEngine.Rendering;

namespace LEGOBuilder.App.Render
{
    /// <summary>
    /// 편집 표시 (계획서 4.1): 놓을 자리의 반투명 고스트(놓을 수 없으면 빨강), 지우기 · 칠하기 대상 강조.
    /// 블록 메시는 BrickRenderer 의 것을 같이 씀. 매 프레임 Draw* 를 불러야 보임.
    /// </summary>
    public sealed class GhostRenderer : IDisposable
    {
        static readonly Color Invalid = new Color(0.95f, 0.15f, 0.1f, 0.55f);
        static readonly Color EraseMark = new Color(1f, 0.2f, 0.15f, 0.45f);

        readonly BrickRenderer bricks;
        readonly Material ghost, mark;

        public GhostRenderer(BrickRenderer bricks, Material transparentBase)
        {
            this.bricks = bricks;
            ghost = new Material(transparentBase) { name = "Ghost" };
            mark = new Material(transparentBase) { name = "Mark" };
        }

        /// <summary>놓을 블록 미리 보기: 고른 색을 반투명으로, 겹치면 빨강</summary>
        public void DrawPlacement(BrickInstance brick, bool valid, Spec spec)
        {
            var c = MeshConvert.ToUnity(brick.Color);
            ghost.SetColor("_BaseColor", valid ? new Color(c.r, c.g, c.b, 0.6f) : Invalid);
            Draw(ghost, brick, spec, 1f);
        }

        /// <summary>지울 블록 (빨강) · 칠할 블록 (새 색) 을 조금 크게 덮어 그림</summary>
        public void DrawMark(BrickInstance brick, Color color, Spec spec)
        {
            mark.SetColor("_BaseColor", color);
            Draw(mark, brick, spec, 1.02f);
        }

        public static Color EraseColor => EraseMark;

        void Draw(Material m, BrickInstance brick, Spec spec, float scale)
        {
            var rot = Quaternion.Euler(0f, brick.AngleDeg, 0f);
            var pivot = MeshConvert.ToUnity(brick.Pivot(spec));
            // 블록 가운데를 기준으로 키움 (피벗 기준이면 한쪽으로 밀림)
            var center = pivot + rot * new Vector3((brick.Part.W - 1) * 0.5f, brick.Part.Height * 0.5f, (brick.Part.D - 1) * 0.5f);
            var matrix = Matrix4x4.TRS(center, rot, Vector3.one * scale) * Matrix4x4.Translate(-(Quaternion.Inverse(rot) * (center - pivot)));
            var rp = new RenderParams(m) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            foreach (var (mesh, local, _) in bricks.Pieces(brick, spec)) Graphics.RenderMesh(rp, mesh, 0, matrix * local);
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(ghost);
            UnityEngine.Object.Destroy(mark);
        }
    }
}
