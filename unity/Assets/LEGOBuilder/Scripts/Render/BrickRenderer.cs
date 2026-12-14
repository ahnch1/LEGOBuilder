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
    /// 메시는 부품마다 한 번만 만들고, 재질은 색마다 하나 (불투명 · 반투명 바탕 재질을 복제).
    /// GameObject 를 만들지 않으므로 수천 개도 가볍다. 매 프레임 Draw() 를 불러야 보인다.
    /// </summary>
    public sealed class BrickRenderer : IDisposable
    {
        const int MaxPerCall = 1023;

        sealed class Batch
        {
            public Mesh Mesh = null!;
            public Material Material = null!;
            public bool Transparent;
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
        }

        readonly Material opaqueBase, transparentBase;
        readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly List<Batch> batches = new List<Batch>();
        Mesh? baseplateMesh;
        Material? baseplateMaterial;
        Bounds worldBounds;

        public int BrickCount { get; private set; }
        public int DrawCallsPerFrame { get; private set; }

        public BrickRenderer(Material opaqueBase, Material transparentBase)
        {
            this.opaqueBase = opaqueBase;
            this.transparentBase = transparentBase;
        }

        /// <summary>모델을 바꿔 끼움 (메시 · 재질 캐시는 유지)</summary>
        public void Load(BrickModel model, Spec spec)
        {
            batches.Clear();
            var byKey = new Dictionary<string, Batch>();
            foreach (var brick in model.Bricks)
            {
                var key = brick.Part.Id + "|" + ColorKey(brick.Color);
                if (!byKey.TryGetValue(key, out var batch))
                {
                    batch = new Batch
                    {
                        Mesh = MeshFor(brick.Part, spec),
                        Material = MaterialFor(brick.Color),
                        Transparent = brick.Color.IsTransparent,
                    };
                    byKey.Add(key, batch);
                    batches.Add(batch);
                }
                var pos = MeshConvert.ToUnity(brick.Pivot(spec));
                batch.Matrices.Add(Matrix4x4.TRS(pos, Quaternion.Euler(0f, brick.AngleDeg, 0f), Vector3.one));
            }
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
                baseplateMaterial = MaterialFor(plate.Color);
            }

            worldBounds = MeshConvert.ToUnity(model.Bounds(spec));
            if (baseplateMesh != null) worldBounds.Encapsulate(baseplateMesh.bounds);
            worldBounds.Expand(1f);
        }

        /// <summary>이번 프레임에 그리기 (Update 에서 매번)</summary>
        public void Draw()
        {
            var calls = 0;
            if (baseplateMesh != null && baseplateMaterial != null)
            {
                var rp = Params(baseplateMaterial, castShadows: true);
                Graphics.RenderMesh(rp, baseplateMesh, 0, Matrix4x4.identity);
                calls++;
            }
            foreach (var b in batches)
            {
                var rp = Params(b.Material, castShadows: !b.Transparent);
                for (var start = 0; start < b.Matrices.Count; start += MaxPerCall)
                {
                    Graphics.RenderMeshInstanced(rp, b.Mesh, 0, b.Matrices, Math.Min(MaxPerCall, b.Matrices.Count - start), start);
                    calls++;
                }
            }
            DrawCallsPerFrame = calls;
        }

        RenderParams Params(Material m, bool castShadows) => new RenderParams(m)
        {
            worldBounds = worldBounds,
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

        Material MaterialFor(LegoColor color)
        {
            var key = ColorKey(color);
            if (!materials.TryGetValue(key, out var m))
            {
                m = new Material(color.IsTransparent ? transparentBase : opaqueBase) { name = $"Brick {key}" };
                m.SetColor("_BaseColor", MeshConvert.ToUnity(color));
                materials.Add(key, m);
            }
            return m;
        }

        static string ColorKey(LegoColor c) => c.ToHex() + (c.IsTransparent ? $"@{c.A:0.###}" : "");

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
