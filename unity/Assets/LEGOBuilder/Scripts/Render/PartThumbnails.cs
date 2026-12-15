#nullable enable
using System.Collections.Generic;
using LEGOBuilder.Core;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.View;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LEGOBuilder.App.Render
{
    /// <summary>
    /// 브릭 카드 썸네일 (새 UI 3.2): 부품을 지금 색으로 등각 시점에서 찍은 작은 RenderTexture.
    /// 화면 밖 먼 곳(Origin)에 조각을 잠깐 놓고 전용 레이어 · 꺼 둔 카메라로 한 장씩 찍음 (프레임마다 몇 장, 처음 요청된 것부터).
    /// 색이 바뀌면 이미 만든 것을 다시 찍음 (그동안은 예전 그림).
    /// </summary>
    public sealed class PartThumbnails : MonoBehaviour
    {
        const int Size = 128, Layer = 31, PerFrame = 3;
        static readonly Vector3 Origin = new Vector3(0f, -5000f, 0f);

        BrickRenderer bricks = null!;
        Spec spec = null!;
        Camera cam = null!;
        readonly Dictionary<string, (PartDef Part, RenderTexture Texture)> textures = new Dictionary<string, (PartDef, RenderTexture)>();
        readonly List<PartDef> queue = new List<PartDef>();
        readonly HashSet<string> queued = new HashSet<string>();
        readonly List<(MeshFilter Filter, MeshRenderer Renderer)> pool = new List<(MeshFilter, MeshRenderer)>();
        LegoColor color;
        string colorKey = "";

        public void Init(BrickRenderer bricks, Spec spec, Camera main, LegoColor color)
        {
            (this.bricks, this.spec, this.color) = (bricks, spec, color);
            colorKey = BrickMaterials.Key(color);
            main.cullingMask &= ~(1 << Layer);
            cam = new GameObject("Thumbnail Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.enabled = false;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            var bg = View.Theme.Card;
            cam.backgroundColor = new Color(bg.r, bg.g, bg.b, 0f);
            cam.orthographic = true;
            cam.allowHDR = false;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            var urp = cam.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing = false;
            urp.renderShadows = false;
        }

        /// <summary>썸네일 색 (보통 지금 고른 색). 바뀌면 전부 다시 찍음</summary>
        public void SetColor(LegoColor c)
        {
            var key = BrickMaterials.Key(c);
            if (key == colorKey) return;
            (color, colorKey) = (c, key);
            queue.Clear();
            queued.Clear();
            foreach (var (part, _) in textures.Values) if (queued.Add(part.Id)) queue.Add(part);
        }

        /// <summary>부품 썸네일 (아직 안 찍었으면 null, 다음 프레임들에 찍음)</summary>
        public Texture? Get(PartDef part)
        {
            if (textures.TryGetValue(part.Id, out var t)) return t.Texture;
            if (queued.Add(part.Id)) queue.Add(part);
            return null;
        }

        void LateUpdate()
        {
            for (var n = 0; n < PerFrame && queue.Count > 0; n++)
            {
                var part = queue[0];
                queue.RemoveAt(0);
                Render(part);
            }
        }

        void Render(PartDef part)
        {
            if (bricks == null) return;
            queued.Remove(part.Id);
            if (!textures.TryGetValue(part.Id, out var entry))
            {
                entry = (part, new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = $"thumb {part.Id}" });
                entry.Texture.Create();
                textures.Add(part.Id, entry);
            }
            var rt = entry.Texture;
            var brick = new BrickInstance(part, 0f, 0, 0f, 0, color);
            var root = Matrix4x4.Translate(Origin + MeshConvert.ToUnity(brick.Pivot(spec)));
            var used = 0;
            var bounds = new Bounds();
            foreach (var (mesh, local, slot) in bricks.Pieces(brick, spec))
            {
                if (used == pool.Count) pool.Add(CreatePiece());
                var (filter, renderer) = pool[used++];
                var m = root * local;
                filter.sharedMesh = mesh;
                renderer.sharedMaterial = bricks.MaterialFor(brick.SlotColor(slot));
                filter.transform.SetPositionAndRotation(m.GetPosition(), m.rotation);
                filter.transform.localScale = m.lossyScale;
                filter.gameObject.SetActive(true);
                var b = Transform(mesh.bounds, m);
                if (used == 1) bounds = b; else bounds.Encapsulate(b);
            }
            Aim(bounds);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            for (var i = 0; i < used; i++) pool[i].Filter.gameObject.SetActive(false);
        }

        /// <summary>등각 시점, 부품이 그림을 꽉 채우게 (직교)</summary>
        void Aim(Bounds b)
        {
            var (yaw, pitch) = ViewMath.Angles(ViewPreset.Iso);
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            var radius = Mathf.Max(0.5f, b.extents.magnitude);
            cam.transform.SetPositionAndRotation(b.center - rot * Vector3.forward * (radius * 3f + 5f), rot);
            var inv = Quaternion.Inverse(rot);
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (var i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = inv * (corner - b.center);
                (minX, maxX, minY, maxY) = (Mathf.Min(minX, p.x), Mathf.Max(maxX, p.x), Mathf.Min(minY, p.y), Mathf.Max(maxY, p.y));
            }
            // 화면 중심을 투영 범위 가운데로
            cam.transform.position += rot * new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, 0f);
            cam.orthographicSize = Mathf.Max((maxY - minY) * 0.5f, (maxX - minX) * 0.5f) * 1.08f;
        }

        static Bounds Transform(Bounds local, Matrix4x4 m)
        {
            var result = new Bounds(m.MultiplyPoint3x4(local.center), Vector3.zero);
            for (var i = 0; i < 8; i++)
                result.Encapsulate(m.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return result;
        }

        (MeshFilter, MeshRenderer) CreatePiece()
        {
            var go = new GameObject("Thumbnail Piece") { layer = Layer };
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return (go.AddComponent<MeshFilter>(), renderer);
        }

        void OnDestroy()
        {
            foreach (var (_, rt) in textures.Values) { rt.Release(); Destroy(rt); }
            textures.Clear();
        }
    }
}
