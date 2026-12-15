#nullable enable
using System;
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
    /// 부품이 수천 개라 최근에 보인 것 Capacity 장만 두고, 오래 안 보인 것은 그림 · 메시를 내려놓음 (BrickRenderer.ReleasePart).
    /// 요청 뒤 화면에서 사라진 (스크롤로 지나간) 부품은 찍지 않음.
    /// </summary>
    public sealed class PartThumbnails : MonoBehaviour
    {
        const int Size = 128, Layer = 31, PerFrame = 3, Capacity = 160, StaleFrames = 3;
        static readonly Vector3 Origin = new Vector3(0f, -5000f, 0f);

        BrickRenderer bricks = null!;
        Spec spec = null!;
        Camera cam = null!;
        readonly Dictionary<string, (PartDef Part, RenderTexture Texture)> textures = new Dictionary<string, (PartDef, RenderTexture)>();
        readonly Dictionary<string, int> lastSeen = new Dictionary<string, int>();
        readonly Dictionary<string, string> drawnColor = new Dictionary<string, string>();
        readonly List<PartDef> queue = new List<PartDef>();
        readonly HashSet<string> queued = new HashSet<string>();

        /// <summary>메시를 내려놓으면 안 되는 부품 (지금 놓기 고스트에 쓰는 부품 등)</summary>
        public Func<PartDef, bool>? Keep { get; set; }

        /// <summary>지금 가진 썸네일 수 (확인용)</summary>
        public int Count => textures.Count;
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
            (color, colorKey) = (c, key); // 화면에 보이는 것부터 Get 이 다시 찍게 함
        }

        /// <summary>부품 썸네일 (아직 안 찍었으면 null, 다음 프레임들에 찍음)</summary>
        public Texture? Get(PartDef part)
        {
            lastSeen[part.Id] = Time.frameCount;
            var have = textures.TryGetValue(part.Id, out var t);
            // 없거나 다른 색으로 찍은 것이면 찍기 줄에 (그동안은 예전 그림)
            if ((!have || drawnColor[part.Id] != colorKey) && queued.Add(part.Id)) queue.Add(part);
            return have ? t.Texture : null;
        }

        void LateUpdate()
        {
            var n = 0;
            while (n < PerFrame && queue.Count > 0)
            {
                var part = queue[0];
                queue.RemoveAt(0);
                queued.Remove(part.Id);
                // 요청 뒤 몇 프레임 동안 안 보였으면 (스크롤로 지나감) 건너뜀
                if (!lastSeen.TryGetValue(part.Id, out var seen) || Time.frameCount - seen > StaleFrames) continue;
                Render(part);
                n++;
            }
        }

        void Render(PartDef part)
        {
            if (bricks == null) return;
            if (!textures.TryGetValue(part.Id, out var entry))
            {
                if (textures.Count >= Capacity) Evict();
                entry = (part, new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = $"thumb {part.Id}" });
                entry.Texture.Create();
                textures.Add(part.Id, entry);
            }
            var rt = entry.Texture;
            drawnColor[part.Id] = colorKey;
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

        /// <summary>가장 오래 안 보인 썸네일 하나를 지우고, 그 부품 메시도 (모델에 없으면) 내려놓음</summary>
        void Evict()
        {
            string? oldest = null;
            var oldestFrame = int.MaxValue;
            foreach (var id in textures.Keys)
            {
                var seen = lastSeen.TryGetValue(id, out var f) ? f : 0;
                if (seen < oldestFrame) (oldest, oldestFrame) = (id, seen);
            }
            if (oldest == null) return;
            var (part, rt) = textures[oldest];
            textures.Remove(oldest);
            lastSeen.Remove(oldest);
            drawnColor.Remove(oldest);
            rt.Release();
            Destroy(rt);
            if (Keep == null || !Keep(part)) bricks.ReleasePart(part);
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
