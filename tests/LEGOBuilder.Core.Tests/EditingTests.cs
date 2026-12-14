using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Editing;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.Rules;

namespace LEGOBuilder.Core.Tests;

public class EditingTests
{
    static readonly PartDb Db = TestData.BasicDb();
    static readonly Spec Spec = Db.Spec;
    static PartDef P(string id) => Db.TryGet(id, out var p) ? p : throw new KeyNotFoundException(id);
    static LegoColor C(string name) => Palette.TryResolve(name, out var c) ? c : throw new KeyNotFoundException(name);
    static BrickInstance B(string id, float x, int y, float z, int r = 0) => new(P(id), x, y, z, r, C("red"));

    static ModelEditor Editor(params BrickInstance[] bricks)
    {
        var m = new BrickModel { Name = "t", Baseplate = new Baseplate(16, 16, C("green")) };
        m.Bricks.AddRange(bricks);
        return new ModelEditor(m, Spec);
    }

    // 위에서 곧장 내려다보는 광선
    static Ray Down(float x, float z) => new(new Vector3(x, 50f, z), -Vector3.UnitY);
    readonly record struct Ray(Vector3 Origin, Vector3 Dir);

    [Fact]
    public void Footprint_SideBySide_Touching_IsNotCollision()
    {
        var a = Footprint.Of(B("brick_2x4", 0, 0, 0));
        Assert.False(a.Overlaps(Footprint.Of(B("brick_2x4", 2, 0, 0))));   // x 로 딱 붙음
        Assert.False(a.Overlaps(Footprint.Of(B("brick_2x4", 0, 3, 0))));   // 바로 위 층
        Assert.True(a.Overlaps(Footprint.Of(B("brick_2x4", 1, 0, 0))));    // 한 칸 겹침
        Assert.True(a.Overlaps(Footprint.Of(B("plate_1x1", 1, 2, 3))));    // 브릭 안 높이
    }

    [Fact]
    public void Footprint_45Degrees_UsesRotatedRectangle()
    {
        // 2×2 를 45° 로 돌리면 대각선 끝이 축 정렬 경계보다 안쪽: 모서리 칸 블록과는 안 겹침
        var rotated = Footprint.Of(B("brick_2x2", 0, 0, 0, r: 1));
        Assert.True(rotated.Overlaps(Footprint.Of(B("brick_1x1", 0, 0, 0))));
        var (min, max) = rotated.Aabb();
        // 칸 (−1, 1) 은 축 정렬 경계(x ≥ −0.71, z ≤ 1.41)와는 겹치지만 마름모 밖
        Assert.True(min.X < -0.5f && max.Y > 0.5f);
        Assert.False(rotated.Overlaps(Footprint.Of(B("brick_1x1", -1, 0, 1))));
    }

    [Fact]
    public void Index_FindsCollision_AndForgetsRemoved()
    {
        var a = B("brick_2x4", 0, 0, 0);
        var index = new BrickIndex(new[] { a });
        var probe = Footprint.Of(B("brick_1x1", 1, 1, 3));
        Assert.Same(a, index.FindCollision(probe));
        Assert.True(index.Remove(a));
        Assert.Null(index.FindCollision(probe));
        Assert.Equal(0, index.Count);
    }

    [Fact]
    public void Raycast_HitsTopOfBrick_ThenGround()
    {
        var e = Editor(B("brick_2x2", 3, 0, 3));
        Assert.True(e.Raycast(Down(3.2f, 3.4f).Origin, -Vector3.UnitY, out var hit));
        Assert.NotNull(hit.Brick);
        Assert.Equal(1.2f, hit.Point.Y, 3);
        Assert.Equal(Vector3.UnitY, hit.Normal);

        Assert.True(e.Raycast(new Vector3(8, 50, 8), -Vector3.UnitY, out hit));
        Assert.Null(hit.Brick);
        Assert.Equal(0f, hit.Point.Y, 3);

        Assert.False(e.Raycast(new Vector3(40, 50, 40), -Vector3.UnitY, out _)); // 바닥판 밖
    }

    [Fact]
    public void Raycast_SideOfRotatedBrick_NormalIsRotated()
    {
        var e = Editor(B("brick_1x4", 5, 0, 5, r: 2)); // 90°: 로컬 +z 가 월드 +x
        // 피벗 (5,5) 에서 x 쪽으로 뻗음 → x ∈ [4.5, 8.5], z ∈ [4.5, 5.5]
        Assert.True(e.Raycast(new Vector3(7, 0.6f, -10), Vector3.UnitZ, out var hit));
        Assert.Equal(4.5f, hit.Point.Z, 3);
        Assert.Equal(-1f, hit.Normal.Z, 3);
    }

    [Fact]
    public void Solve_OnTop_StacksAndCentersOnCursor()
    {
        var e = Editor(B("brick_2x4", 2, 0, 2));
        e.Raycast(new Vector3(3, 50, 4), -Vector3.UnitY, out var hit);
        var c = e.Preview(P("plate_2x2"), 0, C("blue"), hit);
        Assert.True(c.Valid);
        Assert.Equal(3, c.Brick.Y);                   // 브릭 위
        // 2×2 가운데 (x+0.5, z+0.5) 가 커서 (3, 4) 근처
        Assert.InRange(c.Brick.X + 0.5f, 2.5f, 3.5f);
        Assert.InRange(c.Brick.Z + 0.5f, 3.5f, 4.5f);
    }

    [Fact]
    public void Solve_SideFace_SameLevel_AndBlockedIsInvalid()
    {
        var e = Editor(B("brick_1x1", 4, 0, 4), B("brick_1x1", 6, 0, 4));
        // 왼쪽 블록의 +x 옆면 → 같은 높이, x = 5 칸
        e.Raycast(new Vector3(20, 0.6f, 4), -Vector3.UnitX, out var hit); // 오른쪽 블록 +x 면에 먼저 닿음
        var c = e.Preview(P("brick_1x1"), 0, C("blue"), hit);
        Assert.Equal((7f, 0, 4f), (c.Brick.X, c.Brick.Y, c.Brick.Z));
        Assert.True(c.Valid);

        var wide = e.Preview(P("brick_1x2"), 2, C("blue"), hit); // 90°: x 로 2칸 → 옆 블록과 겹칠 수 있음
        Assert.Equal(wide.Blocker == null, wide.Valid);
    }

    [Fact]
    public void Solve_UnderBrickAtGround_IsInvalid()
    {
        var e = Editor(B("brick_2x2", 4, 0, 4));
        var hit = new RayHit(e.Model.Bricks[0], new Vector3(4.5f, 0f, 4.5f), -Vector3.UnitY, 1f);
        Assert.False(e.Preview(P("plate_1x1"), 0, C("blue"), hit).Valid);
    }

    [Fact]
    public void Solve_On45Brick_SnapsPivotToItsStud()
    {
        var below = B("brick_2x2", 8, 0, 8, r: 1);
        var e = Editor(below);
        var studs = below.Part.Studs.Select(s => Placement.LocalToWorld(new Vector3(s.I, 0, s.J), new Vector3(8, 0, 8), 45f)).ToList();
        var target = studs[3];
        var hit = new RayHit(below, new Vector3(target.X, 1.2f, target.Z), Vector3.UnitY, 1f);
        var c = e.Preview(P("brick_1x1"), 1, C("blue"), hit);
        Assert.Equal(target.X, c.Brick.X, 3);
        Assert.Equal(target.Z, c.Brick.Z, 3);
        Assert.Equal(3, c.Brick.Y);
        Assert.True(c.Valid);
    }

    [Fact]
    public void Editor_Place_Remove_Recolor_UpdatesModelAndIndex()
    {
        var e = Editor();
        var changes = 0;
        e.Changed += () => changes++;
        e.Raycast(new Vector3(5, 50, 5), -Vector3.UnitY, out var hit);
        var c = e.Preview(P("brick_2x2"), 0, C("red"), hit);
        Assert.True(e.Place(c));
        Assert.False(e.Place(c));                       // 같은 자리 두 번은 안 됨
        Assert.Single(e.Model.Bricks);

        var nb = e.Recolor(e.Model.Bricks[0], C("yellow"));
        Assert.NotNull(nb);
        Assert.Equal("yellow", e.Model.Bricks[0].Color.Name);
        Assert.True(e.Index.Contains(nb!));

        Assert.True(e.Remove(nb!));
        Assert.Empty(e.Model.Bricks);
        Assert.Equal(0, e.Index.Count);
        Assert.Equal(3, changes);
    }
}
