using LEGOBuilder.Core.Geometry;
using UnityEngine;
using UnityEngine.Rendering;

namespace LEGOBuilder.App.Render
{
    /// <summary>Core 의 MeshData / Bounds3 (System.Numerics) → Unity Mesh / Bounds</summary>
    public static class MeshConvert
    {
        public static Mesh ToMesh(MeshData data, string name)
        {
            var count = data.VertexCount;
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            for (var i = 0; i < count; i++)
            {
                positions[i] = ToUnity(data.Positions[i]);
                normals[i] = ToUnity(data.Normals[i]);
            }

            var mesh = new Mesh { name = name };
            if (count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetTriangles(data.Triangles, 0, true);
            mesh.UploadMeshData(true); // CPU 사본은 버림 (메모리 절약)
            return mesh;
        }

        public static Vector3 ToUnity(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        public static System.Numerics.Vector3 ToCore(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);

        public static Bounds ToUnity(LEGOBuilder.Core.Model.Bounds3 b)
        {
            if (b.IsEmpty) return new Bounds(Vector3.zero, Vector3.one);
            var u = new Bounds();
            u.SetMinMax(ToUnity(b.Min), ToUnity(b.Max));
            return u;
        }

        /// <summary>System.Numerics 행렬 (행 벡터, v × M) → Unity 행렬 (열 벡터, M × v): 전치</summary>
        public static Matrix4x4 ToUnity(System.Numerics.Matrix4x4 m) => new Matrix4x4(
            new Vector4(m.M11, m.M12, m.M13, m.M14), new Vector4(m.M21, m.M22, m.M23, m.M24),
            new Vector4(m.M31, m.M32, m.M33, m.M34), new Vector4(m.M41, m.M42, m.M43, m.M44));

        public static Color ToUnity(LEGOBuilder.Core.Colors.LegoColor c) => new Color(c.R, c.G, c.B, c.A);
    }
}
