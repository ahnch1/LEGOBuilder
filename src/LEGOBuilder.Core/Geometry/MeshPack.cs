using System.IO.Compression;
using System.Numerics;
using System.Text;

namespace LEGOBuilder.Core.Geometry;

/// <summary>
/// 메시 묶음 파일 (.bytes, LDraw 에서 변환한 부품 메시 수천 개용). 앞에 이름 → 위치 목록, 뒤에 메시마다:
///   정점 수 · 삼각형 수 · 경계 최소 · 배율 (float) + Deflate 로 줄인 본문
///   본문 = 정점 (경계 안 16비트 정수, 축마다 앞 정점과의 차) + 삼각형 번호 (앞 번호와의 차, 가변 길이 정수)
/// 읽을 때 목록만 풀고, 메시는 TryRead 할 때 하나씩 풂 (앱이 쓰는 부품만 메모리에).
/// </summary>
public sealed class MeshPack
{
    const uint Magic = 0x504D424C; // "LBMP"
    const ushort Version = 1;

    readonly byte[] data;
    readonly Dictionary<string, (int Offset, int Length)> index = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> Names => index.Keys;

    MeshPack(byte[] data) => this.data = data;

    public static MeshPack Read(byte[] data)
    {
        var pack = new MeshPack(data);
        using var r = new BinaryReader(new MemoryStream(data, false), Encoding.UTF8);
        if (r.ReadUInt32() != Magic) throw new FormatException("메시 묶음 파일이 아님");
        var version = r.ReadUInt16();
        if (version > Version) throw new FormatException($"메시 묶음 버전 {version} 은 이 프로그램({Version})보다 새 형식");
        var count = r.ReadInt32();
        for (var i = 0; i < count; i++)
        {
            var name = r.ReadString();
            pack.index[name] = (r.ReadInt32(), r.ReadInt32());
        }
        return pack;
    }

    public bool Contains(string name) => index.ContainsKey(name);

    public bool TryRead(string name, out List<Vector3> vertices, out List<(int A, int B, int C)> faces)
    {
        vertices = new List<Vector3>();
        faces = new List<(int, int, int)>();
        if (!index.TryGetValue(name, out var at)) return false;
        using var head = new BinaryReader(new MemoryStream(data, at.Offset, at.Length, false));
        var (vc, fc) = (head.ReadInt32(), head.ReadInt32());
        var min = new Vector3(head.ReadSingle(), head.ReadSingle(), head.ReadSingle());
        var scale = new Vector3(head.ReadSingle(), head.ReadSingle(), head.ReadSingle());
        const int headSize = 8 + 24;
        using var body = new BinaryReader(new DeflateStream(new MemoryStream(data, at.Offset + headSize, at.Length - headSize, false), CompressionMode.Decompress));

        var q = new int[3 * vc];
        for (var axis = 0; axis < 3; axis++)
        {
            var prev = 0;
            for (var i = 0; i < vc; i++) q[i * 3 + axis] = prev = (ushort)(prev + body.ReadInt16());
        }
        vertices.Capacity = vc;
        for (var i = 0; i < vc; i++) vertices.Add(min + new Vector3(q[i * 3], q[i * 3 + 1], q[i * 3 + 2]) * scale);
        faces.Capacity = fc;
        var last = 0;
        int Next() => last += UnZigZag(ReadVarint(body));
        for (var i = 0; i < fc; i++) faces.Add((Next(), Next(), Next()));
        return true;
    }

    /// <summary>메시들 → 묶음 파일 바이트 (이름 순)</summary>
    public static byte[] Write(IEnumerable<(string Name, IReadOnlyList<Vector3> Vertices, IReadOnlyList<(int A, int B, int C)> Faces)> meshes)
    {
        var blobs = meshes.OrderBy(m => m.Name, StringComparer.Ordinal).Select(m => (m.Name, Blob: Encode(m.Vertices, m.Faces))).ToList();
        var headLength = 4 + 2 + 4 + blobs.Sum(b => StringSize(b.Name) + 8);
        using var output = new MemoryStream();
        using var w = new BinaryWriter(output, Encoding.UTF8);
        w.Write(Magic);
        w.Write(Version);
        w.Write(blobs.Count);
        var offset = headLength;
        foreach (var (name, blob) in blobs)
        {
            w.Write(name);
            w.Write(offset);
            w.Write(blob.Length);
            offset += blob.Length;
        }
        foreach (var (_, blob) in blobs) w.Write(blob);
        w.Flush();
        if (output.Length != offset) throw new InvalidOperationException("메시 묶음 머리글 크기 계산이 틀림");
        return output.ToArray();
    }

    /// <summary>BinaryWriter.Write(string) 의 크기: 길이 (7비트 가변) + UTF-8 바이트</summary>
    static int StringSize(string s)
    {
        var n = Encoding.UTF8.GetByteCount(s);
        var prefix = 1;
        for (var v = n >> 7; v > 0; v >>= 7) prefix++;
        return prefix + n;
    }

    static byte[] Encode(IReadOnlyList<Vector3> v, IReadOnlyList<(int A, int B, int C)> f)
    {
        var min = v.Count > 0 ? v.Aggregate(Vector3.Min) : Vector3.Zero;
        var max = v.Count > 0 ? v.Aggregate(Vector3.Max) : Vector3.Zero;
        var size = max - min;
        var scale = new Vector3(Step(size.X), Step(size.Y), Step(size.Z));
        using var ms = new MemoryStream();
        using (var head = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            head.Write(v.Count);
            head.Write(f.Count);
            head.Write(min.X); head.Write(min.Y); head.Write(min.Z);
            head.Write(scale.X); head.Write(scale.Y); head.Write(scale.Z);
        }
        using (var body = new BinaryWriter(new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true)))
        {
            for (var axis = 0; axis < 3; axis++)
            {
                var prev = 0;
                foreach (var p in v)
                {
                    var value = axis switch
                    {
                        0 => Quant(p.X - min.X, scale.X),
                        1 => Quant(p.Y - min.Y, scale.Y),
                        _ => Quant(p.Z - min.Z, scale.Z),
                    };
                    body.Write((short)(value - prev)); // 16비트로 감김 → 읽을 때 ushort 로 되돌림
                    prev = value;
                }
            }
            var last = 0;
            foreach (var (a, b, c) in f)
                foreach (var i in new[] { a, b, c })
                {
                    WriteVarint(body, ZigZag(i - last));
                    last = i;
                }
        }
        return ms.ToArray();
    }

    static float Step(float size) => size > 0f ? size / ushort.MaxValue : 1f;

    static int Quant(float value, float step) => Math.Max(0, Math.Min(ushort.MaxValue, (int)Math.Round(value / step)));

    static uint ZigZag(int n) => (uint)((n << 1) ^ (n >> 31));
    static int UnZigZag(uint n) => (int)(n >> 1) ^ -(int)(n & 1);

    static void WriteVarint(BinaryWriter w, uint v)
    {
        while (v >= 0x80) { w.Write((byte)(v | 0x80)); v >>= 7; }
        w.Write((byte)v);
    }

    static uint ReadVarint(BinaryReader r)
    {
        uint result = 0;
        for (var shift = 0; shift < 35; shift += 7)
        {
            var b = r.ReadByte();
            result |= (uint)(b & 0x7F) << shift;
            if (b < 0x80) return result;
        }
        throw new FormatException("메시 묶음: 잘못된 정수");
    }
}
