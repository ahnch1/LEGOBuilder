using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Editing;
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.Rules;

namespace LEGOBuilder.Core.Tests;

/// <summary>M8 나머지: 박스 선택 동작(여러 블록 지우기 · 칠하기 · 옮기기), 자유 모드(결합 검사), 가려진 스터드</summary>
public class SelectionTests
{
    static string Pack(string name) => TestData.Read(Path.Combine("Parts", name));
    static PartDb Db() => PartDb.FromJson(Pack("parts_basic.json"), Pack("parts_special.json"));
    static LegoColor C(string name) => Palette.TryResolve(name, out var c) ? c : throw new KeyNotFoundException(name);

    static (ModelEditor Editor, PartDef Brick24, PartDef Plate) Setup(params (float X, int Y, float Z)[] bricks)
    {
        var db = Db();
        Assert.True(db.TryGet("brick_2x4", out var b24));
        Assert.True(db.TryGet("plate_2x2", out var plate));
        var model = new BrickModel { Name = "t" };
        foreach (var (x, y, z) in bricks) model.Bricks.Add(new BrickInstance(b24, x, y, z, 0, C("red")));
        return (new ModelEditor(model, db.Spec), b24, plate);
    }

    [Fact]
    public void RemoveMany_IsOneUndo_AndRestoresOrder()
    {
        var (editor, _, _) = Setup((0, 0, 0), (4, 0, 0), (8, 0, 0));
        var all = editor.Model.Bricks.ToList();
        Assert.Equal(2, editor.RemoveMany(new[] { all[0], all[2] }));
        Assert.Single(editor.Model.Bricks);
        Assert.Same(all[1], editor.Model.Bricks[0]);
        Assert.True(editor.Undo());
        Assert.Equal(all, editor.Model.Bricks);
        Assert.True(editor.Redo());
        Assert.Single(editor.Model.Bricks);
    }

    [Fact]
    public void RecolorMany_ReturnsNewBricks()
    {
        var (editor, _, _) = Setup((0, 0, 0), (4, 0, 0));
        var news = editor.RecolorMany(editor.Model.Bricks.ToList(), C("blue"));
        Assert.All(editor.Model.Bricks, b => Assert.Equal(C("blue"), b.Color));
        Assert.Equal(editor.Model.Bricks, news);
        Assert.True(editor.Undo());
        Assert.All(editor.Model.Bricks, b => Assert.Equal(C("red"), b.Color));
        Assert.Empty(editor.Alive(news)); // 되돌린 뒤엔 예전 선택이 없음
    }

    [Fact]
    public void Move_ChecksCollisionAndGround()
    {
        var (editor, _, _) = Setup((0, 0, 0), (0, 3, 0), (6, 0, 0));
        var group = editor.Model.Bricks.Take(2).ToList();
        Assert.Null(editor.Move(group, 5f, 0, 0f, out var why)); // x 4.5..6.5 → 세 번째 블록 (5.5..7.5) 과 겹침
        Assert.Contains("겹쳐", why);
        Assert.Null(editor.Move(group, 0f, -1, 0f, out why));
        Assert.Contains("바닥", why);

        var moved = editor.Move(group, 0f, 0, 3f, out why);
        Assert.NotNull(moved);
        Assert.Equal(new[] { 3f, 3f }, moved!.Select(b => b.Z));
        Assert.Equal(3, moved[1].Y);
        Assert.True(editor.Undo());
        Assert.Equal(group, editor.Model.Bricks.Take(2));
    }

    [Fact]
    public void FreeMode_Off_RejectsFloating()
    {
        var (editor, b24, plate) = Setup((0, 0, 0));
        var floating = new PlacementCandidate(new BrickInstance(plate, 10, 6, 10, 0, C("red")), true, null);
        Assert.True(editor.CheckSupport(floating).Valid); // 기본 = 자유 모드
        editor.FreePlacement = false;
        var checkedC = editor.CheckSupport(floating);
        Assert.False(checkedC.Valid);
        Assert.True(checkedC.Floating);
        Assert.False(editor.Place(floating));

        var onTop = new PlacementCandidate(new BrickInstance(plate, 1, 3, 1, 0, C("red")), true, null);
        Assert.True(editor.CheckSupport(onTop).Valid);
        var under = new BrickInstance(plate, 1, 3, 1, 0, C("red"));
        Assert.True(Support.IsSupported(editor.Index, under));
        var side = new BrickInstance(b24, 2, 1, 0, 0, C("red")); // x = 4 로 옮기면 옆에 붙기만 (1 플레이트 떠 있음)
        Assert.False(Support.IsSupported(editor.Index, side with { X = 4 }));
        Assert.True(Support.IsSupported(editor.Index, new BrickInstance(b24, 4, 0, 0, 0, C("red")))); // 바닥
    }

    [Fact]
    public void StudCulling_HidesCoveredStudsOnly()
    {
        var (editor, b24, plate) = Setup((0, 0, 0));
        var model = editor.Model;
        var bottom = model.Bricks[0];
        // 2×2 플레이트를 브릭 2×4 의 반쪽 위에 → 스터드 4개 가려짐
        model.Bricks.Add(new BrickInstance(plate, 0, 3, 0, 0, C("blue")));
        var covered = StudCulling.Covered(model.Bricks);
        Assert.True(covered.TryGetValue(bottom, out var mask));
        Assert.Equal(4, mask!.Count(m => m));
        Assert.False(covered.ContainsKey(model.Bricks[1]));

        // 반투명 덮개 · 숨긴 덮개는 가리지 않음
        model.Bricks[1] = model.Bricks[1] with { Color = C("trans_clear") };
        Assert.Empty(StudCulling.Covered(model.Bricks));
        model.Bricks[1] = model.Bricks[1] with { Color = C("blue") };
        Assert.Empty(StudCulling.Covered(model.Bricks, b => b.Y < 3));
    }
}
