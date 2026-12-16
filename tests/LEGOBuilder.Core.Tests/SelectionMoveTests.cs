using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Editing;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.Rules;

namespace LEGOBuilder.Core.Tests;

/// <summary>선택 무리 옮기기 미리 보기 · 90° 돌리기 · 복제 · 비슷한 블록 고르기, 되돌리기 기록 10개</summary>
public class SelectionMoveTests
{
    static string Pack(string name) => TestData.Read(Path.Combine("Parts", name));
    static readonly PartDb Db = PartDb.FromJson(Pack("parts_basic.json"), Pack("parts_special.json"));
    static LegoColor C(string name) => Palette.TryResolve(name, out var c) ? c : throw new KeyNotFoundException(name);

    static ModelEditor Setup(params (float X, int Y, float Z, string Color)[] bricks)
    {
        Assert.True(Db.TryGet("brick_2x4", out var b24));
        var model = new BrickModel { Name = "t" };
        foreach (var (x, y, z, color) in bricks) model.Bricks.Add(new BrickInstance(b24, x, y, z, 0, C(color)));
        return new ModelEditor(model, Db.Spec);
    }

    static string Key(BrickInstance b) => $"{b.X},{b.Y},{b.Z},{b.R}";

    [Fact]
    public void CheckMove_PreviewsWithoutChanging()
    {
        var ed = Setup((0, 0, 0, "red"), (6, 0, 0, "red"));
        var v = ed.Version;
        var first = new[] { ed.Model.Bricks[0] };
        ed.CheckMove(first, 5f, 0, 0f, out var why); // x 4.5..6.5 → 두 번째 블록 (5.5..7.5) 과 겹침
        Assert.Contains("겹쳐", why);
        var preview = ed.CheckMove(first, 2f, 0, 1f, out why);
        Assert.Null(why);
        Assert.Equal((2f, 1f), (preview[0].X, preview[0].Z));
        Assert.Equal(0f, ed.Model.Bricks[0].X);
        Assert.Equal(v, ed.Version);
        Assert.False(ed.CanUndo);
    }

    [Fact]
    public void RotateMany_FourQuartersRestores_AndIsOneUndoEach()
    {
        var ed = Setup((0, 0, 0, "red"), (0, 3, 0, "blue"), (2, 0, 0, "red"));
        var before = ed.Model.Bricks.Select(Key).ToList();
        var group = ed.Model.Bricks.ToList();
        for (var i = 0; i < 4; i++)
        {
            group = ed.RotateMany(group, 1, out var why) ?? throw new Xunit.Sdk.XunitException(why);
            Assert.All(group, b => Assert.Equal(MathF.Round(b.X), b.X)); // 스터드가 격자에 맞음
        }
        Assert.Equal(before, ed.Model.Bricks.Select(Key));
        Assert.Equal(4, ed.UndoCount);
        Assert.True(ed.Undo());
        Assert.Equal(6, ed.Model.Bricks[0].R);
    }

    [Fact]
    public void RotateMany_SwapsFootprint()
    {
        var ed = Setup((0, 0, 0, "red"));
        var b = ed.Model.Bricks[0];
        var size0 = Footprint.Of(b);
        var rotated = ed.RotateMany(new[] { b }, 1, out _)!;
        Assert.Equal(2, rotated[0].R);
        Assert.NotEqual(size0, Footprint.Of(rotated[0]));
        Assert.True(ed.Undo());
        Assert.Same(b, ed.Model.Bricks[0]);
    }

    [Fact]
    public void DuplicateMany_AddsCopies_AndRejectsOverlap()
    {
        var ed = Setup((0, 0, 0, "red"), (0, 3, 0, "blue"));
        var group = ed.Model.Bricks.ToList();
        Assert.Null(ed.DuplicateMany(group, 1f, 0, 0f, out var why)); // 원본과 겹침
        Assert.Contains("겹쳐", why);
        var copies = ed.DuplicateMany(group, 0f, 0, 6f, out why);
        Assert.NotNull(copies);
        Assert.Equal(4, ed.Model.Bricks.Count);
        Assert.Equal(new[] { "blue" }, copies!.Where(c => c.Y == 3).Select(c => c.Color.Name));
        Assert.True(ed.Undo());
        Assert.Equal(group, ed.Model.Bricks);
    }

    [Fact]
    public void Similar_FindsSamePartOrColor()
    {
        var ed = Setup((0, 0, 0, "red"), (6, 0, 0, "blue"), (12, 0, 0, "red"));
        Assert.Equal(2, ed.Similar(ed.Model.Bricks[0], false, true).Count);
        Assert.Equal(3, ed.Similar(ed.Model.Bricks[0], true, false).Count);
        ed.LayerLimit = 0; // 전부 숨김
        Assert.Empty(ed.Similar(ed.Model.Bricks[0], true, false));
    }

    [Fact]
    public void History_KeepsOnlyLastTen()
    {
        var ed = Setup((0, 0, 0, "red"));
        var colors = new[] { "blue", "yellow", "green", "black", "white" };
        for (var i = 0; i < 15; i++) ed.Recolor(ed.Model.Bricks[0], C(colors[i % colors.Length]));
        Assert.Equal(ModelEditor.HistoryLimit, ed.UndoCount);
        Assert.Equal(10, ModelEditor.HistoryLimit);
        var undone = 0;
        while (ed.Undo()) undone++;
        Assert.Equal(10, undone);
        Assert.Equal(10, ed.RedoCount);
        Assert.Equal(C(colors[4]), ed.Model.Bricks[0].Color); // 15번 중 앞 5번은 되돌릴 수 없음 → 5번째 색
        while (ed.Redo()) { }
        Assert.Equal(C(colors[14 % 5]), ed.Model.Bricks[0].Color);
    }
}
