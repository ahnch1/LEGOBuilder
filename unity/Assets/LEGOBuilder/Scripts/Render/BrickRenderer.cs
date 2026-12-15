#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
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
    /// 모델 그리기: (부품 조각, 색) 묶음마다 메시 1개 + 위치 행렬 목록 → Graphics.RenderMeshInstanced.
    /// 부품 = 조각 여러 개 (M6: 본체 · 색 슬롯 · 메시, Core 의 PartGeometry), 조각 행렬 = 블록 × 관절 자세 × 조각 위치.
    /// 메시는 조각마다 한 번만 만들고, 재질은 색마다 하나 (BrickMaterials).
    /// 가려진 면 제거 (M8): 바로 위 불투명 기본 블록에 덮인 스터드는 그리지 않음 (Core StudCulling). 그런 블록은 본체만 + 보이는 스터드를 따로 인스턴싱.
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

        readonly BrickMaterials materials;
        readonly Dictionary<string, List<(Mesh Mesh, PartPiece Piece)>> parts = new Dictionary<string, List<(Mesh, PartPiece)>>();
        readonly MeshLibrary? meshLibrary;
        readonly Dictionary<string, Mesh> bodies = new Dictionary<string, Mesh>(); // 스터드 없는 본체 (부품마다)
        Mesh? studMesh;
        readonly List<Batch> batches = new List<Batch>();
        Mesh? baseplateMesh;
        Material? baseplateMaterial;
        Bounds worldBounds;
        Vector3 sortedFrom = new Vector3(float.NaN, 0f, 0f);
        readonly List<(float Dist, Matrix4x4 M)> sortBuffer = new List<(float, Matrix4x4)>();

        public int BrickCount { get; private set; }

        /// <summary>가려져서 그리지 않은 스터드 수 (M8)</summary>
        public int HiddenStuds { get; private set; }

        /// <summary>바닥판 그리기 (M5 보기 설정)</summary>
        public bool ShowBaseplate { get; set; } = true;
        public int DrawCallsPerFrame { get; private set; }

        /// <summary>감상용 관절 움직이기 (M7): 무한 회전 관절(바퀴 · 턴테이블)에 더하는 각도. 바뀌면 다음 Draw 에서 다시 묶음</summary>
        public float JointSpin
        {
            get => jointSpin;
            set { if (value != jointSpin) { jointSpin = value; spinDirty = hasSpinning; } }
        }
        float jointSpin;
        bool hasSpinning, spinDirty;
        (BrickModel Model, Spec Spec, Func<BrickInstance, bool>? Visible)? loaded;

        public BrickRenderer(Material opaqueBase, Material transparentBase, MeshLibrary? meshLibrary)
        {
            materials = new BrickMaterials(opaqueBase, transparentBase);
            this.meshLibrary = meshLibrary;
        }

        /// <summary>모델을 바꿔 끼움 (메시 · 재질 캐시는 유지). visible = 그릴 블록 (레이어 슬라이더)</summary>
        public void Load(BrickModel model, Spec spec, Func<BrickInstance, bool>? visible = null)
        {
            batches.Clear();
            loaded = (model, spec, visible);
            hasSpinning = model.Bricks.Any(b => b.Part.Joints.Any(j => j.IsContinuous));
            spinDirty = false;
            var byKey = new Dictionary<string, Batch>();
            var covered = StudCulling.Covered(model.Bricks, visible);
            HiddenStuds = covered.Values.Sum(m => m.Count(x => x));
            foreach (var brick in model.Bricks)
            {
                if (visible != null && !visible(brick)) continue;
                var part = brick.Part;
                var pos = MeshConvert.ToUnity(brick.Pivot(spec));
                var rot = Quaternion.Euler(0f, brick.AngleDeg, 0f);
                var brickMatrix = Matrix4x4.TRS(pos, rot, Vector3.one);
                var center = pos + rot * new Vector3((part.W - 1) * 0.5f, part.Height * 0.5f, (part.D - 1) * 0.5f);
                var size = Vector3.one * (Mathf.Sqrt(part.W * part.W + part.D * part.D + part.Height * part.Height) + (part.Bodies.Count > 0 ? 2f : 0f));
                var bounds = new Bounds(center, size);
                if (covered.TryGetValue(brick, out var mask))
                {
                    // 기본 부품: 본체 + 가려지지 않은 스터드만
                    var color = brick.SlotColor(part.ColorSlots.Count > 0 ? part.ColorSlots[0] : "body");
                    var ck = BrickMaterials.Key(color);
                    Add(byKey, $"{part.Id}#body|{ck}", BodyMesh(part, spec), color, brickMatrix, bounds);
                    studMesh ??= MeshConvert.ToMesh(BoxStudsGenerator.Stud(spec), "stud");
                    for (var s = 0; s < mask.Length; s++)
                    {
                        if (mask[s]) continue;
                        var (i, j) = part.Studs[s];
                        Add(byKey, $"stud|{ck}", studMesh, color, brickMatrix * Matrix4x4.Translate(new Vector3(i, part.Height, j)), bounds);
                    }
                    continue;
                }
                var index = 0;
                foreach (var (mesh, local, slot) in Pieces(brick, spec))
                {
                    var color = brick.SlotColor(slot);
                    Add(byKey, $"{part.Id}#{index++}|{BrickMaterials.Key(color)}", mesh, color, brickMatrix * local, bounds);
                }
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
                baseplateMaterial = materials.For(plate.Color, back: false);
            }

            worldBounds = MeshConvert.ToUnity(model.Bounds(spec));
            if (baseplateMesh != null) worldBounds.Encapsulate(baseplateMesh.bounds);
            worldBounds.Expand(1f);
        }

        void Add(Dictionary<string, Batch> byKey, string key, Mesh mesh, LegoColor color, Matrix4x4 matrix, Bounds bounds)
        {
            if (!byKey.TryGetValue(key, out var batch))
            {
                batch = new Batch
                {
                    Mesh = mesh,
                    Material = materials.For(color, back: false),
                    BackMaterial = color.IsTransparent ? materials.For(color, back: true) : null,
                    Transparent = color.IsTransparent,
                    Bounds = bounds,
                };
                byKey.Add(key, batch);
                batches.Add(batch);
            }
            batch.Matrices.Add(matrix);
            batch.Bounds.Encapsulate(bounds);
        }

        /// <summary>색 재질 (썸네일 등 다른 그리기에서 같이 씀)</summary>
        public Material MaterialFor(LegoColor color) => materials.For(color, back: false);

        Mesh BodyMesh(PartDef part, Spec spec)
        {
            if (!bodies.TryGetValue(part.Id, out var mesh))
                bodies.Add(part.Id, mesh = MeshConvert.ToMesh(BoxStudsGenerator.Body(part, spec), $"{part.Id}#body"));
            return mesh;
        }

        /// <summary>이번 프레임에 그리기 (Update 에서 매번). camera = 반투명 정렬 기준</summary>
        public void Draw(Vector3 camera)
        {
            if (spinDirty && loaded is { } l) Load(l.Model, l.Spec, l.Visible);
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

        /// <summary>
        /// 블록의 조각들: 메시 · 블록 기준 행렬 (관절 자세 × 조각 위치) · 색 슬롯. 고스트도 같이 씀.
        /// 메시는 부품마다 한 번만 만듦 (생성기 · 메시가 없으면 상자로 대신하고 경고 한 번).
        /// </summary>
        public IEnumerable<(Mesh Mesh, Matrix4x4 Local, string Slot)> Pieces(BrickInstance brick, Spec spec)
        {
            var part = brick.Part;
            if (!parts.TryGetValue(part.Id, out var list))
            {
                var warnings = new List<string>();
                list = PartGeometry.Build(part, spec, meshLibrary, warnings)
                    .Select((p, i) => (MeshConvert.ToMesh(p.Mesh, $"{part.Id}#{i}"), p)).ToList();
                foreach (var w in warnings) Debug.LogWarning($"부품 메시: {w}");
                parts.Add(part.Id, list);
            }
            var pose = part.Joints.Count > 0 ? JointPose.BodyTransforms(part, brick.Joints, jointSpin) : null;
            foreach (var (mesh, piece) in list)
            {
                var local = pose != null && pose.TryGetValue(piece.Body, out var body) ? MeshConvert.ToUnity(body) : Matrix4x4.identity;
                if (piece.At != System.Numerics.Vector3.Zero) local *= Matrix4x4.Translate(MeshConvert.ToUnity(piece.At));
                yield return (mesh, local, piece.Slot);
            }
        }

        /// <summary>
        /// 부품 메시 캐시를 내려놓음 (썸네일만 찍고 모델에는 없는 부품: LDraw 부품 수천 개를 훑어도 메모리가 쌓이지 않게).
        /// 지금 모델에 있는 부품이면 그대로 둠.
        /// </summary>
        public void ReleasePart(PartDef part)
        {
            if (loaded is { } l && l.Model.Bricks.Any(b => ReferenceEquals(b.Part, part))) return;
            if (!parts.Remove(part.Id, out var list)) return;
            foreach (var (m, _) in list) UnityEngine.Object.Destroy(m);
            if (meshLibrary == null) return;
            foreach (var body in part.AllBodies)
            {
                if (body.Geom?.Mesh is { } name) meshLibrary.Forget(name);
                foreach (var m in body.Meshes) meshLibrary.Forget(m.Mesh);
            }
        }

        public void Dispose()
        {
            foreach (var list in parts.Values) foreach (var (m, _) in list) UnityEngine.Object.Destroy(m);
            foreach (var m in bodies.Values) UnityEngine.Object.Destroy(m);
            if (studMesh != null) UnityEngine.Object.Destroy(studMesh);
            materials.Dispose();
            if (baseplateMesh != null) UnityEngine.Object.Destroy(baseplateMesh);
            parts.Clear();
            bodies.Clear();
            batches.Clear();
        }
    }
}
