using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.LDraw;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Tests;

public class SpecialPartsTests
{
    static string Pack(string name) => TestData.Read(Path.Combine("Parts", name));
    static PartDb Db() => PartDb.FromJson(Pack("parts_basic.json"), Pack("parts_special.json"));
    static MeshLibrary Meshes() => MeshLibrary.FromJson(Pack("meshes_special.json"));
    static PartDef P(PartDb db, string id) => db.TryGet(id, out var p) ? p : throw new KeyNotFoundException(id);

    [Fact]
    public void SpecialPack_LoadsAfterBasic()
    {
        var db = Db();
        Assert.Empty(db.Warnings);
        Assert.Equal(new[] { "basic", "special" }, db.Packs);
        Assert.Equal(43 + 11, db.Parts.Count);
        Assert.True(db.Attributions.ContainsKey("special"));

        var slope = P(db, "slope45_2x2");
        Assert.Equal(("slope", "profile_extrude", 5), (slope.Family, slope.Geom!.Gen, slope.Geom.Profile.Count));
        var wheel = P(db, "wheelplate_2x2");
        Assert.Equal(3, wheel.Bodies.Count);
        Assert.Equal(2, wheel.Joints.Count);
        Assert.Equal(new Vector3(-1f, 0.15f, 0.5f), wheel.Bodies[1].Meshes[0].At);
        var hinge = P(db, "hinge_brick_1x2");
        Assert.Equal((-90f, 90f), (hinge.Joints[0].Min, hinge.Joints[0].Max));
        Assert.Equal(new[] { (0, 0), (1, 0) }, hinge.AllStuds);
    }

    [Fact]
    public void SpecialPack_Alone_WarnsAboutRequires() =>
        Assert.Contains(PartDb.FromJson(Pack("parts_special.json")).Warnings, w => w.Contains("basic"));

    [Fact]
    public void EveryPart_BuildsWithoutFallback_AndFacesOutward()
    {
        var db = Db();
        var meshes = Meshes();
        foreach (var part in db.Parts)
        {
            var warnings = new List<string>();
            var pieces = PartGeometry.Build(part, db.Spec, meshes, warnings);
            Assert.Empty(warnings);
            Assert.All(pieces, p => Assert.False(p.Fallback));
            Assert.All(pieces, p => Assert.True(p.Mesh.SignedVolume() > 0, $"{part.Id}/{p.Body}/{p.Slot} 부피 {p.Mesh.SignedVolume()}"));
            Assert.All(pieces, p => Assert.Equal(p.Mesh.Positions.Count, p.Mesh.Normals.Count));
        }
    }

    [Fact]
    public void ProfileExtrude_VolumeIsAreaTimesLength()
    {
        // 45° 슬로프 윤곽: 넓이 = 2×1.2 − (1×1 삼각형 = 0.5) = 1.9
        var profile = new[] { new Vector2(-0.5f, 0), new Vector2(1.5f, 0), new Vector2(1.5f, 1.2f), new Vector2(0.5f, 1.2f), new Vector2(-0.5f, 0.2f) };
        var m = GeometryRegistry.ProfileExtrude(profile, -0.5f, 1.5f);
        Assert.Equal(1.9f * 2f, m.SignedVolume(), 3);
        Assert.Equal(1.9f * 2f, GeometryRegistry.ProfileExtrude(Enumerable.Reverse(profile).ToArray(), -0.5f, 1.5f).SignedVolume(), 3);
        // 오목한 윤곽 (L 자)
        var l = new[] { new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 1), new Vector2(1, 1), new Vector2(1, 2), new Vector2(0, 2) };
        Assert.Equal(3f, GeometryRegistry.ProfileExtrude(l, 0f, 1f).SignedVolume(), 3);
        Assert.Equal(MathF.PI * 0.25f * 2f, GeometryRegistry.Cylinder(Vector3.Zero, Vector3.UnitX, 0.5f, 2f, 64).SignedVolume(), 2);
    }

    [Fact]
    public void UnknownGeneratorOrMesh_FallsBackToBox()
    {
        var part = new PartDef { Id = "x", Type = "special", W = 2, D = 1, HPlates = 3, Height = 1.2f, Geom = new GeomDef { Gen = "mesh", Mesh = "nope" } };
        var warnings = new List<string>();
        var pieces = PartGeometry.Build(part, Spec.Default, Meshes(), warnings);
        Assert.Single(warnings);
        Assert.True(pieces[0].Fallback);
        Assert.Equal(2f * 1.2f, pieces[0].Mesh.SignedVolume(), 1);
    }

    [Fact]
    public void JointPose_RotatesChildAroundOrigin()
    {
        var db = Db();
        var tt = P(db, "turntable_2x2");
        var pose = JointPose.BodyTransforms(tt, new Dictionary<string, float> { ["spin"] = 90f });
        Assert.Equal(Matrix4x4.Identity, pose["base"]);
        // 위판의 (1.5, 0.4, 0.5) 는 중심 (0.5, _, 0.5) 둘레로 90° → (0.5, 0.4, −0.5) (Unity 와 같은 방향: +x → −z)
        var p = Vector3.Transform(new Vector3(1.5f, 0.4f, 0.5f), pose["top"]);
        Assert.Equal(0.5f, p.X, 4);
        Assert.Equal(-0.5f, p.Z, 4);

        var hinge = P(db, "hinge_brick_1x2").Joints[0];
        Assert.Equal(90f, hinge.Clamp(120f));
        Assert.Equal(-170f, P(db, "wheelplate_2x2").Joints[0].Clamp(190f));
    }

    [Fact]
    public void Model_SlotsJointsAndPacks_RoundTrip()
    {
        var db = Db();
        Palette.TryResolve("red", out var red);
        Palette.TryResolve("black", out var black);
        var wheel = new BrickInstance(P(db, "wheelplate_2x2"), 2, 0, 2, 0, red)
        {
            Slots = new Dictionary<string, LegoColor> { ["body"] = red, ["tire"] = black },
            Joints = new Dictionary<string, float> { ["left"] = 30f },
        };
        var model = new BrickModel { Name = "car" };
        model.Bricks.Add(wheel);
        model.Bricks.Add(new BrickInstance(P(db, "brick_2x2"), 2, 1, 2, 0, red));
        var json = ModelWriter.ToJson(model);
        Assert.Contains("\"packs\"", json);
        Assert.Contains("\"tire\":\"black\"", json);

        var back = ModelLoader.Parse(json, db);
        Assert.Empty(back.Warnings);
        var w = back.Bricks[0];
        Assert.Equal(black, w.SlotColor("tire"));
        Assert.Equal(red, w.SlotColor("hub")); // 없는 슬롯 = 대표 색
        Assert.Equal(30f, w.JointAngle(w.Part.Joints[0]));
        Assert.Equal(0f, w.JointAngle(w.Part.Joints[1]));

        var basicOnly = TestData.BasicDb();
        var odd = ModelLoader.Parse(json, basicOnly);
        Assert.Contains(odd.Warnings, x => x.Contains("special"));
        Assert.True(odd.Bricks[0].IsPlaceholder);
    }

    [Fact]
    public void LDrawReader_FlattensSubfilesAndPullsStuds()
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // 20×20 LDU 윗면 사각형 (−y 가 위) + 스터드 하나 + 뒤집어 넣은 하위 파일
            ["part.dat"] = """
                0 BFC CERTIFY CCW
                4 16 -10 0 -10 10 0 -10 10 0 10 -10 0 10
                1 16 0 0 0 1 0 0 0 1 0 0 0 1 stud.dat
                0 BFC INVERTNEXT
                1 16 0 24 0 1 0 0 0 1 0 0 0 1 s\sub.dat
                """,
            ["s\\sub.dat"] = "0 BFC CERTIFY CCW\n3 16 0 0 0 20 0 0 0 0 20\n",
            ["stud.dat"] = "3 16 0 0 0 1 0 0 0 0 1\n",
        };
        var mesh = new LDrawPartReader(n => files.TryGetValue(n, out var t) ? t : null).Read("part.dat");
        Assert.Empty(mesh.Missing);
        Assert.Single(mesh.Studs);
        Assert.True(mesh.Studs[0].Up);
        Assert.Equal(3, mesh.Faces.Count);         // 사각형 2 + 삼각형 1 (스터드는 빠짐)
        Assert.Contains(new Vector3(1f, -1.2f, 0f), mesh.Vertices); // LDU ÷ 20, y 뒤집기

        // 윗면 사각형 앞면은 위 (앱 규약: cross(b−a, c−a) 가 바깥)
        var (a, b, c) = mesh.Faces[0];
        var n = Vector3.Cross(mesh.Vertices[b] - mesh.Vertices[a], mesh.Vertices[c] - mesh.Vertices[a]);
        Assert.True(n.Y > 0);
        // INVERTNEXT 로 넣은 삼각형은 같은 감김이 뒤집힘
        var (d, e, f) = mesh.Faces[2];
        var n2 = Vector3.Cross(mesh.Vertices[e] - mesh.Vertices[d], mesh.Vertices[f] - mesh.Vertices[d]);
        Assert.True(n2.Y < 0);
    }
}
