#nullable enable
using System;
using System.Collections.Generic;
using LEGOBuilder.Core;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using UnityEngine;
using UnityEngine.Rendering;

namespace LEGOBuilder.App.Render
{
    /// <summary>
    /// 모델 그리기: (부품, 색) 묶음마다 메시 1개 + 위치 행렬 목록 → Graphics.RenderMeshInstanced.
    /// 메시는 부품마다 한 번만 만들고, 재질은 색마다 하나 (불투명 · 반투명 바탕 재질을 복제, 크롬 · 금속 · 펄 · 고무는 광택을 바꿈).
    /// 반투명 (M3): 뒷면 먼저(큐 2999, 앞면 컬링) → 앞면(큐 3000), 묶음 안은 카메라에서 먼 것부터 그리도록 정렬, 그림자는 드리우지 않음.
    /// GameObject 를 만들지 않으므로 수천 개도 가볍다. 매 프레임 Draw() 를 불러야 보인다.
    /// </summary>
    public sealed class BrickRenderer : IDisposable
    {
        const int MaxPerCall = 1023;

        sealed class Batch
        {
            public Mesh Mesh = null!;
            public Material Material = null!;
            public Material? BackMaterial; // 반투명: 안쪽(뒷면) 먼저
            public bool Transparent;
            public Bounds Bounds;
            public float Radius;
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
        }

        readonly Material opaqueBase, transparentBase;
        readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly List<Batch> batches = new List<Batch>();
        Mesh? baseplateMesh;
        Material? baseplateMaterial;
        Bounds worldBounds;
        Vector3 sortedFrom = new Vector3(float.NaN, 0f, 0f);
        readonly List<(float Dist, Matrix4x4 M)> sortBuffer = new List<(float, Matrix4x4)>();

        public int BrickCount { get; private set; }

        /// <summary>바닥판 그리기 (M5 보기 설정)</summary>
        public bool ShowBaseplate { get; set; } = true;
        public int DrawCallsPerFrame { get; private set; }

        public BrickRenderer(Material opaqueBase, Material transparentBase)
        {
            this.opaqueBase = opaqueBase;
            this.transparentBase = transparentBase;
        }

        /// <summary>모델을 바꿔 끼움 (메시 · 재질 캐시는 유지). visible = 그릴 블록 (레이어 슬라이더)</summary>
        public void Load(BrickModel model, Spec spec, Func<BrickInstance, bool>? visible = null)
        {
            batches.Clear();
            var byKey = new Dictionary<string, Batch>();
            foreach (var brick in model.Bricks)
            {
                if (visible != null && !visible(brick)) continue;
                var key = brick.Part.Id + "|" + ColorKey(brick.Color);
                if (!byKey.TryGetValue(key, out var batch))
                {
                    batch = new Batch
                    {
                        Mesh = MeshFor(brick.Part, spec),
                        Material = MaterialFor(brick.Color, back: false),
                        BackMaterial = brick.Color.IsTransparent ? MaterialFor(brick.Color, back: true) : null,
                        Transparent = brick.Color.IsTransparent,
                        Radius = Mathf.Sqrt(brick.Part.W * brick.Part.W + brick.Part.D * brick.Part.D + brick.Part.Height * brick.Part.Height),
                    };
                    byKey.Add(key, batch);
                    batches.Add(batch);
                }
                var pos = MeshConvert.ToUnity(brick.Pivot(spec));
                var rot = Quaternion.Euler(0f, brick.AngleDeg, 0f);
                batch.Matrices.Add(Matrix4x4.TRS(pos, rot, Vector3.one));
                var center = pos + rot * new Vector3((brick.Part.W - 1) * 0.5f, brick.Part.Height * 0.5f, (brick.Part.D - 1) * 0.5f);
                var size = Vector3.one * batch.Radius;
                if (batch.Matrices.Count == 1) batch.Bounds = new Bounds(center, size);
                else batch.Bounds.Encapsulate(new Bounds(center, size));
            }
            sortedFrom = new Vector3(float.NaN, 0f, 0f);
            // 불투명을 먼저 (반투명은 큐 3000 이라 어차피 뒤에 그려지지만 목록도 맞춰 둠)
            batches.Sort((a, b) => a.Transparent.CompareTo(b.Transparent));
            BrickCount = model.Bricks.Count;

            var bpName = model.Baseplate is { } bp ? $"baseplate_{bp.W}x{bp.D}" : null;
            if (baseplateMesh != null && baseplateMesh.name != bpName)
            {
                UnityEngine.Object.Destroy(baseplateMesh);
                baseplateMesh = null;
            }
            if (model.Baseplate is { } plate)
            {
                // 크기가 같으면 메시를 다시 만들지 않음 (편집할 때마다 Load 가 불림)
                baseplateMesh ??= MeshConvert.ToMesh(BoxStudsGenerator.Baseplate(plate.W, plate.D, spec), bpName!);
                baseplateMaterial = MaterialFor(plate.Color, back: false);
            }

            worldBounds = MeshConvert.ToUnity(model.Bounds(spec));
            if (baseplateMesh != null) worldBounds.Encapsulate(baseplateMesh.bounds);
            worldBounds.Expand(1f);
        }

        /// <summary>이번 프레임에 그리기 (Update 에서 매번). camera = 반투명 정렬 기준</summary>
        public void Draw(Vector3 camera)
        {
            SortTransparent(camera);
            var calls = 0;
            if (ShowBaseplate && baseplateMesh != null && baseplateMaterial != null)
            {
                var rp = Params(baseplateMaterial, castShadows: true, worldBounds);
                Graphics.RenderMesh(rp, baseplateMesh, 0, Matrix4x4.identity);
                calls++;
            }
            foreach (var b in batches)
            {
                if (b.BackMaterial != null) calls += DrawBatch(b, b.BackMaterial);
                calls += DrawBatch(b, b.Material);
            }
            DrawCallsPerFrame = calls;
        }

        int DrawBatch(Batch b, Material m)
        {
            // 반투명은 묶음 자체 경계 → URP 가 묶음끼리도 먼 것부터 그림
            var rp = Params(m, castShadows: !b.Transparent, b.Transparent ? b.Bounds : worldBounds);
            var calls = 0;
            for (var start = 0; start < b.Matrices.Count; start += MaxPerCall)
            {
                Graphics.RenderMeshInstanced(rp, b.Mesh, 0, b.Matrices, Math.Min(MaxPerCall, b.Matrices.Count - start), start);
                calls++;
            }
            return calls;
        }

        /// <summary>카메라가 움직였으면 반투명 묶음 안을 먼 것 → 가까운 것 순으로</summary>
        void SortTransparent(Vector3 camera)
        {
            if ((camera - sortedFrom).sqrMagnitude < 0.01f) return;
            sortedFrom = camera;
            foreach (var b in batches)
            {
                if (!b.Transparent || b.Matrices.Count < 2) continue;
                sortBuffer.Clear();
                foreach (var m in b.Matrices) sortBuffer.Add(((m.GetPosition() - camera).sqrMagnitude, m));
                sortBuffer.Sort((x, y) => y.Dist.CompareTo(x.Dist));
                for (var i = 0; i < sortBuffer.Count; i++) b.Matrices[i] = sortBuffer[i].M;
            }
        }

        RenderParams Params(Material m, bool castShadows, Bounds bounds) => new RenderParams(m)
        {
            worldBounds = bounds,
            shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
            receiveShadows = true,
        };

        /// <summary>부품 메시 (부품마다 한 번만 만듦, 고스트도 같이 씀)</summary>
        public Mesh MeshFor(PartDef part, Spec spec)
        {
            var id = part.Id;
            if (!meshes.TryGetValue(id, out var mesh))
            {
                mesh = MeshConvert.ToMesh(BoxStudsGenerator.ForPart(part, spec), id);
                meshes.Add(id, mesh);
            }
            return mesh;
        }

        Material MaterialFor(LegoColor color, bool back)
        {
            var key = ColorKey(color) + (back ? "|back" : "");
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

        static string ColorKey(LegoColor c) => c.ToHex() + (c.IsTransparent ? $"@{c.A:0.###}" : "") + (c.Finish is ColorFinish.Solid or ColorFinish.Transparent ? "" : $"~{c.Finish}");

        public void Dispose()
        {
            foreach (var m in meshes.Values) UnityEngine.Object.Destroy(m);
            foreach (var m in materials.Values) UnityEngine.Object.Destroy(m);
            if (baseplateMesh != null) UnityEngine.Object.Destroy(baseplateMesh);
            meshes.Clear();
            materials.Clear();
            batches.Clear();
        }
    }
}
