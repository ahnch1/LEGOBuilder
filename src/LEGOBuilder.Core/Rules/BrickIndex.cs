using System.Numerics;
using System.Runtime.CompilerServices;
using LEGOBuilder.Core.Model;

namespace LEGOBuilder.Core.Rules;

/// <summary>
/// 점유 격자: 블록의 바닥 경계가 걸치는 칸(x, z)마다 블록 목록 (칸 해시 = 브로드페이즈).
/// 후보만 골라 <see cref="Footprint"/> 로 정확히 판정한다. 블록은 참조로 구분 (값이 같은 record 도 다른 블록).
/// </summary>
public sealed class BrickIndex
{
    readonly Dictionary<(int X, int Z), List<BrickInstance>> cells = new();
    readonly Dictionary<BrickInstance, Footprint> footprints = new(ReferenceComparer.Instance);

    public int Count => footprints.Count;
    public IEnumerable<BrickInstance> Bricks => footprints.Keys;

    public BrickIndex() { }
    public BrickIndex(IEnumerable<BrickInstance> bricks) { foreach (var b in bricks) Add(b); }

    public void Add(BrickInstance b)
    {
        var f = Footprint.Of(b);
        footprints[b] = f;
        foreach (var key in Cells(f))
        {
            if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<BrickInstance>();
            list.Add(b);
        }
    }

    public bool Remove(BrickInstance b)
    {
        if (!footprints.TryGetValue(b, out var f)) return false;
        footprints.Remove(b);
        foreach (var key in Cells(f))
            if (cells.TryGetValue(key, out var list))
            {
                list.RemoveAll(x => ReferenceEquals(x, b));
                if (list.Count == 0) cells.Remove(key);
            }
        return true;
    }

    public void Clear()
    {
        cells.Clear();
        footprints.Clear();
    }

    public bool Contains(BrickInstance b) => footprints.ContainsKey(b);

    /// <summary>바닥 사각형이 겹치는 블록 (높이 무시)</summary>
    public IEnumerable<BrickInstance> Overlapping2D(Footprint f)
    {
        var seen = new HashSet<BrickInstance>(ReferenceComparer.Instance);
        foreach (var key in Cells(f))
        {
            if (!cells.TryGetValue(key, out var list)) continue;
            foreach (var b in list)
                if (seen.Add(b) && footprints[b].Overlaps2D(f)) yield return b;
        }
    }

    /// <summary>f 자리에 놓으면 부딪히는 블록 (ignore 는 빼고: 자기 자신을 옮길 때)</summary>
    public BrickInstance? FindCollision(Footprint f, BrickInstance? ignore = null)
    {
        foreach (var b in Overlapping2D(f))
            if (!ReferenceEquals(b, ignore) && footprints[b].Overlaps(f)) return b;
        return null;
    }

    /// <summary>
    /// 화면 광선이 처음 닿는 곳: 블록(스터드는 빼고 본체 상자) 또는 바닥 y = 0 (ground 가 있으면 그 범위 안만).
    /// 블록 수만큼 훑지만 5,000개도 1ms 미만이라 마우스 움직일 때마다 불러도 됨.
    /// </summary>
    /// visible: 보이는 블록만 맞힘 (레이어 슬라이더로 숨긴 블록은 통과)
    public bool Raycast(Vector3 origin, Vector3 dir, Spec spec, (Vector2 Min, Vector2 Max)? ground, out RayHit hit,
        Func<BrickInstance, bool>? visible = null)
    {
        hit = default;
        var best = float.PositiveInfinity;
        foreach (var b in footprints.Keys)
        {
            if (visible != null && !visible(b)) continue;
            if (!RayBox(origin, dir, b, spec, out var t, out var n) || t >= best) continue;
            best = t;
            hit = new RayHit(b, origin + dir * t, n, t);
        }
        if (dir.Y < -1e-6f)
        {
            var t = -origin.Y / dir.Y;
            var p = origin + dir * t;
            var inside = ground is not { } g || (p.X >= g.Min.X && p.X <= g.Max.X && p.Z >= g.Min.Y && p.Z <= g.Max.Y);
            if (t > 0 && t < best && inside)
            {
                best = t;
                hit = new RayHit(null, p, Vector3.UnitY, t);
            }
        }
        return !float.IsPositiveInfinity(best);
    }

    /// <summary>블록 로컬 상자(회전 전)와 광선: 광선을 로컬로 돌려 축 정렬 상자 판정</summary>
    static bool RayBox(Vector3 origin, Vector3 dir, BrickInstance b, Spec spec, out float t, out Vector3 normal)
    {
        var pivot = b.Pivot(spec);
        var deg = b.AngleDeg;
        var o = Placement.RotateY(origin - pivot, -deg);
        var d = Placement.RotateY(dir, -deg);
        var min = new Vector3(-0.5f, 0f, -0.5f);
        var max = new Vector3(b.Part.W - 0.5f, b.Part.Height, b.Part.D - 0.5f);

        float tNear = float.NegativeInfinity, tFar = float.PositiveInfinity;
        var axis = -1;
        var sign = 0f;
        for (var i = 0; i < 3; i++)
        {
            var (oi, di, lo, hi) = (o.Get(i), d.Get(i), min.Get(i), max.Get(i));
            if (MathF.Abs(di) < 1e-9f)
            {
                if (oi < lo || oi > hi) { t = 0; normal = default; return false; }
                continue;
            }
            var t1 = (lo - oi) / di;
            var t2 = (hi - oi) / di;
            var s = -1f;
            if (t1 > t2) { (t1, t2) = (t2, t1); s = 1f; }
            if (t1 > tNear) { tNear = t1; axis = i; sign = s; }
            tFar = MathF.Min(tFar, t2);
            if (tNear > tFar || tFar < 0) { t = 0; normal = default; return false; }
        }
        if (axis < 0 || tNear < 0) { t = 0; normal = default; return false; } // 안에서 시작 · 평행
        var local = Vector3.Zero.With(axis, sign);
        normal = Placement.RotateY(local, deg);
        t = tNear;
        return true;
    }

    static IEnumerable<(int, int)> Cells(Footprint f)
    {
        var (min, max) = f.Aabb();
        // 칸 k 는 [k−0.5, k+0.5]. 경계에 딱 닿는 칸은 빼려고 ε 만큼 안쪽으로
        int x0 = Cell(min.X + Footprint.Epsilon), x1 = Cell(max.X - Footprint.Epsilon);
        int z0 = Cell(min.Y + Footprint.Epsilon), z1 = Cell(max.Y - Footprint.Epsilon);
        for (var x = x0; x <= x1; x++)
            for (var z = z0; z <= z1; z++)
                yield return (x, z);
    }

    static int Cell(float v) => (int)MathF.Floor(v + 0.5f);

    /// <summary>블록을 값이 아니라 참조로 구분 (값이 같은 record 도 다른 블록)</summary>
    public sealed class ReferenceComparer : IEqualityComparer<BrickInstance>
    {
        public static readonly ReferenceComparer Instance = new();
        public bool Equals(BrickInstance? a, BrickInstance? b) => ReferenceEquals(a, b);
        public int GetHashCode(BrickInstance b) => RuntimeHelpers.GetHashCode(b);
    }
}

/// <summary>광선이 닿은 곳: Brick 이 null 이면 바닥. Normal 은 닿은 면의 바깥 방향</summary>
public readonly record struct RayHit(BrickInstance? Brick, Vector3 Point, Vector3 Normal, float Distance);

static class Vector3Axis
{
    public static float Get(this Vector3 v, int i) => i == 0 ? v.X : i == 1 ? v.Y : v.Z;
    public static Vector3 With(this Vector3 v, int i, float value) =>
        i == 0 ? new Vector3(value, v.Y, v.Z) : i == 1 ? new Vector3(v.X, value, v.Z) : new Vector3(v.X, v.Y, value);
}
