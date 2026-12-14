using System.Numerics;

namespace LEGOBuilder.Core.Model;

/// <summary>축 정렬 경계 상자 (비어 있으면 IsEmpty)</summary>
public readonly record struct Bounds3(Vector3 Min, Vector3 Max)
{
    public static Bounds3 Empty { get; } =
        new(new Vector3(float.PositiveInfinity), new Vector3(float.NegativeInfinity));

    public bool IsEmpty => Min.X > Max.X;
    public Vector3 Center => (Min + Max) * 0.5f;
    public Vector3 Size => IsEmpty ? Vector3.Zero : Max - Min;

    /// <summary>경계 구의 반지름 (카메라 맞춤용)</summary>
    public float Radius => Size.Length() * 0.5f;

    public Bounds3 Encapsulate(Vector3 p) => IsEmpty
        ? new Bounds3(p, p)
        : new Bounds3(Vector3.Min(Min, p), Vector3.Max(Max, p));

    public Bounds3 Encapsulate(Bounds3 b) => b.IsEmpty ? this : Encapsulate(b.Min).Encapsulate(b.Max);
}
