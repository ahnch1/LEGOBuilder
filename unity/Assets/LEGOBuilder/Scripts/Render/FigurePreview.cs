#nullable enable
using System.Collections.Generic;
using LEGOBuilder.Core;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LEGOBuilder.App.Render
{
    /// <summary>
    /// 피규어 갤러리의 3D 뷰어 (doc/Figure gallery.md 3.2): 피규어 하나를 화면 밖 먼 곳에 놓고 전용 레이어 · 꺼 둔 원근 카메라로 RenderTexture 에 찍음.
    /// 돌리기 (Yaw · Pitch) · 확대 (Zoom) · 튀어 오르기 (Pop) 는 갤러리 창이 정하고, 창이 떠 있는 동안 프레임마다 Render.
    /// 조각 메시 · 재질은 BrickRenderer 것을 씀 (바뀐 피규어 = 새 부품 id, 이전 것은 ReleasePart).
    /// </summary>
    public sealed class FigurePreview : MonoBehaviour
    {
        const int Layer = 30;
        static readonly Vector3 Origin = new Vector3(0f, -6000f, 0f);
        const float Fov = 30f;

        BrickRenderer bricks = null!;
        Spec spec = null!;
        Camera cam = null!;
        RenderTexture? rt;
        PartDef? part;
        readonly List<(MeshFilter Filter, MeshRenderer Renderer)> pool = new List<(MeshFilter, MeshRenderer)>();
        int used;
        Bounds bounds;

        /// <summary>돌린 각도 (도): 0 = 정면 (피규어 앞 = −z 를 봄)</summary>
        public float Yaw { get; set; } = -25f;
        public float Pitch { get; set; } = 12f;

        /// <summary>1 = 피규어가 꽉 차게, 클수록 가까이</summary>
        public float Zoom { get; set; } = 1f;

        /// <summary>위로 튀어 오른 높이 (교체 애니메이션)</summary>
        public float Pop { get; set; }

        public Texture? Texture => rt;

        public void Init(BrickRenderer bricks, Spec spec, Camera main)
        {
            (this.bricks, this.spec) = (bricks, spec);
            main.cullingMask &= ~(1 << Layer);
            cam = new GameObject("Figure Preview Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.enabled = false;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = View.Theme.Bg;
            cam.fieldOfView = Fov;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 200f;
            var urp = cam.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing = false;
            urp.renderShadows = false;
        }

        /// <summary>보여 줄 피규어 (바뀌면 조각을 다시 놓음)</summary>
        public void Show(PartDef figure)
        {
            if (ReferenceEquals(figure, part)) return;
            if (part != null && part.Id != figure.Id) bricks.ReleasePart(part);
            part = figure;
            var brick = new BrickInstance(figure, 0f, 0, 0f, 0, Palette.Fallback);
            used = 0;
            foreach (var (mesh, local, slot) in bricks.Pieces(brick, spec))
            {
                if (used == pool.Count) pool.Add(CreatePiece());
                var (filter, renderer) = pool[used];
                filter.sharedMesh = mesh;
                renderer.sharedMaterial = bricks.MaterialFor(brick.SlotColor(slot));
                filter.transform.localPosition = local.GetPosition();
                filter.transform.localRotation = local.rotation;
                filter.gameObject.SetActive(true);
                var b = new Bounds(local.MultiplyPoint3x4(mesh.bounds.center), mesh.bounds.size);
                if (used == 0) bounds = b; else bounds.Encapsulate(b);
                used++;
            }
            for (var i = used; i < pool.Count; i++) pool[i].Filter.gameObject.SetActive(false);
        }

        /// <summary>그림 크기 (화면 픽셀) 에 맞춰 RenderTexture 를 만들고 지금 각도로 찍음</summary>
        public void Render(int width, int height)
        {
            if (part == null || width < 8 || height < 8) return;
            if (rt == null || rt.width != width || rt.height != height)
            {
                if (rt != null) { rt.Release(); Destroy(rt); }
                rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "figure preview" };
                rt.Create();
            }
            transform.position = Origin + Vector3.up * Pop;
            // 피규어 중심을 보고 Yaw · Pitch 만큼 돌아간 자리에서: 높이가 화면을 채우는 거리
            var center = Origin + bounds.center;
            var rot = Quaternion.Euler(Pitch, -Yaw, 0f);
            var radius = Mathf.Max(bounds.extents.y, bounds.extents.x * height / (float)width) * 1.25f;
            var distance = radius / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(0.3f, Zoom);
            cam.transform.SetPositionAndRotation(center - rot * Vector3.forward * distance, rot);
            cam.aspect = width / (float)height;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
        }

        (MeshFilter, MeshRenderer) CreatePiece()
        {
            var go = new GameObject("Figure Piece") { layer = Layer };
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return (go.AddComponent<MeshFilter>(), renderer);
        }

        void OnDestroy()
        {
            if (rt != null) { rt.Release(); Destroy(rt); }
        }
    }
}
