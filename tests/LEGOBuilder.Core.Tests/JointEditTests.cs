using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Editing;
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Tests;

/// <summary>M7: 관절 각도 · 슬롯 색 편집 (되돌리기 포함), 감상용 돌리기</summary>
public class JointEditTests
{
    static string Pack(string name) => TestData.Read(Path.Combine("Parts", name));
    static PartDb Db() => PartDb.FromJson(Pack("parts_basic.json"), Pack("parts_special.json"));
    static LegoColor C(string name) => Palette.TryResolve(name, out var c) ? c : throw new KeyNotFoundException(name);

    static (ModelEditor Editor, BrickInstance Brick) EditorWith(string partId)
    {
        var db = Db();
        Assert.True(db.TryGet(partId, out var part));
        var model = new BrickModel { Name = "t" };
        var brick = new BrickInstance(part, 2f, 0, 2f, 0, C("red"));
        model.Bricks.Add(brick);
        return (new ModelEditor(model, db.Spec), brick);
    }

    [Fact]
    public void SetJoint_ClampsAndUndoes()
    {
        var (editor, b) = EditorWith("hinge_brick_1x2");
        var swing = b.Part.Joints[0];
        var nb = editor.SetJoint(b, swing.Id, 200f);
        Assert.NotNull(nb);
        Assert.Equal(swing.Max, nb!.JointAngle(swing));
        Assert.Same(nb, editor.Model.Bricks[0]);
        Assert.Null(editor.SetJoint(nb, swing.Id, 200f)); // 그대로
        Assert.Null(editor.SetJoint(nb, "nope", 10f));

        Assert.True(editor.Undo());
        Assert.Same(b, editor.Model.Bricks[0]);
        Assert.False(editor.CanUndo);
    }

    [Fact]
    public void SetJoint_MergeWhileDragging_IsOneUndo()
    {
        var (editor, b) = EditorWith("hinge_brick_1x2");
        var id = b.Part.Joints[0].Id;
        var cur = editor.SetJoint(b, id, 10f)!;
        cur = editor.SetJoint(cur, id, 20f, merge: true)!;
        cur = editor.SetJoint(cur, id, 30f, merge: true)!;
        Assert.Equal(30f, cur.JointAngle(cur.Part.Joints[0]));

        Assert.True(editor.Undo());
        Assert.Same(b, editor.Model.Bricks[0]);
        Assert.False(editor.CanUndo);
        Assert.True(editor.Redo());
        Assert.Equal(30f, editor.Model.Bricks[0].JointAngle(cur.Part.Joints[0]));
    }

    [Fact]
    public void SetJoint_MergeDoesNotCrossOtherEdits()
    {
        var (editor, b) = EditorWith("hinge_brick_1x2");
        var id = b.Part.Joints[0].Id;
        var cur = editor.SetJoint(b, id, 10f)!;
        cur = editor.Recolor(cur, C("blue"))!;
        editor.SetJoint(cur, id, 20f, merge: true);
        Assert.True(editor.Undo());
        Assert.Equal(10f, editor.Model.Bricks[0].JointAngle(b.Part.Joints[0]));
    }

    [Fact]
    public void RecolorSlot_ChangesOnlyThatSlot()
    {
        var (editor, b) = EditorWith("wheelplate_2x2");
        Assert.Equal(new[] { "body", "tire", "hub" }, b.Part.ColorSlots);
        var nb = editor.RecolorSlot(b, "tire", C("black"))!;
        Assert.Equal(C("black"), nb.SlotColor("tire"));
        Assert.Equal(C("red"), nb.SlotColor("body"));
        Assert.Equal(C("red"), nb.SlotColor("hub"));
        Assert.Null(editor.RecolorSlot(nb, "tire", C("black")));
        Assert.Null(editor.RecolorSlot(nb, "nope", C("blue")));

        // 다시 모두 같은 색이면 슬롯 없이 단색
        var back = editor.RecolorSlot(nb, "tire", C("red"))!;
        Assert.Null(back.Slots);

        // 모델 JSON 에 슬롯 색이 남음
        var json = ModelWriter.ToJson(editor.Model);
        editor.Undo();
        Assert.Contains("\"tire\":\"black\"", ModelWriter.ToJson(editor.Model));
        Assert.DoesNotContain("tire", json);
    }

    [Fact]
    public void Spin_TurnsOnlyContinuousJoints()
    {
        var db = Db();
        Assert.True(db.TryGet("hinge_brick_1x2", out var hinge));
        Assert.True(db.TryGet("turntable_2x2", out var tt));
        var still = JointPose.BodyTransforms(hinge, null, spin: 90f);
        Assert.All(still.Values, m => Assert.Equal(Matrix4x4.Identity, m));
        var spun = JointPose.BodyTransforms(tt, null, spin: 90f);
        Assert.Contains(spun.Values, m => m != Matrix4x4.Identity);
    }
}
