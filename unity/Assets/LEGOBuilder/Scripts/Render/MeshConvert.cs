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

        public static Color ToUnity(LEGOBuilder.Core.Colors.LegoColor c) => new Color(c.R, c.G, c.B, c.A);
    }
}
