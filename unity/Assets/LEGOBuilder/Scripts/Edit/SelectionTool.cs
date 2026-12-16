#nullable enable
using System.Collections.Generic;
using System.Linq;
using LEGOBuilder.App.Render;
using LEGOBuilder.App.View;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 선택 모드 (S): 여러 블록 고르기 · 옮기기.
    ///   고르기: 클릭 = 하나, Shift/Ctrl+클릭 = 넣고 빼기, Alt+클릭 = 빼기, 빈 곳 끌기 = 상자 (Shift/Ctrl 더하기 · Alt 빼기), 빈 곳 클릭 = 풀기,
    ///           Ctrl+A 전부 · Ctrl+I 반전 · Esc 풀기, 패널의 같은 부품 · 같은 색
    ///   옮기기: 고른 블록 위에서 끌기 = 바닥과 나란히 1칸씩 (고스트, 겹치면 빨강, 오른쪽 클릭 · Esc 취소), 화살표 (화면 기준 축 1칸),
    ///           Shift+↑↓ 위아래 1 플레이트, R / Shift+R 무리를 90° 돌리기, Ctrl+D 복제, Delete 지우기, 아래 패널의 칠하기 (지금 색)
    /// 바꾸는 일은 Core 의 ModelEditor (Move · RotateMany · DuplicateMany · RemoveMany · RecolorMany) 가 하고 각각 되돌리기 한 번.
    /// </summary>
    public sealed partial class SelectionTool : MonoBehaviour
    {
        static readonly Color MarkColor = new Color(0.25f, 0.6f, 1f, 0.35f);
        static readonly Color FadedMark = new Color(0.25f, 0.6f, 1f, 0.12f);
        static readonly Color HoverColor = new Color(1f, 1f, 1f, 0.18f);

        enum Op { Replace, Add, Remove }

        EditController edit = null!;
        ViewerInput input = null!;
        GhostRenderer ghosts = null!;
        Camera cam = null!;
        ColorPanel colors = null!;
        List<BrickInstance> selection = new List<BrickInstance>();
        Vector2 dragStart, dragNow;
        int dragFrame = -10, escFrame = -10;

        /// <summary>고른 블록 (되돌리기 등으로 모델에서 빠진 것은 걸러 냄)</summary>
        public IReadOnlyList<BrickInstance> Selected => selection;

        /// <summary>선택 모드에서 고른 것이 있거나 옮기는 중 (EditController 가 Esc · R · Ctrl+C/V 를 양보)</summary>
        public bool Busy => edit != null && edit.Mode == EditMode.Select && (selection.Count > 0 || grab || escFrame == Time.frameCount);

        public void Init(EditController edit, ViewerInput input, GhostRenderer ghosts, Camera cam, ColorPanel colors)
        {
            (this.edit, this.input, this.ghosts, this.cam, this.colors) = (edit, input, ghosts, cam, colors);
            input.BoxMode = () => edit.Mode == EditMode.Select;
            input.BoxDrag += (a, b) => { (dragStart, dragNow, dragFrame) = (a, b, Time.frameCount); };
            input.BoxDone += (a, b) => { dragFrame = -10; SelectBox(a, b, Alt ? Op.Remove : Additive ? Op.Add : Op.Replace); };
            input.GrabMode = TryGrab;
            input.GrabDrag += (_, now) => DragTo(now);
            input.GrabDone += (_, now) => Drop(now);
            input.GrabCancel += CancelGrab;
            input.Clicked += Click;
            edit.SelectionBusy = () => Busy;
            edit.Editor.Changed += () => selection = edit.Editor.Alive(selection);
        }

        static Keyboard? Kb => Keyboard.current;
        static bool Shift => Kb != null && Kb.shiftKey.isPressed;
        static bool Additive => Kb != null && (Kb.shiftKey.isPressed || Kb.ctrlKey.isPressed);
        static bool Alt => Kb != null && Kb.altKey.isPressed;

        bool Active => edit != null && edit.Mode == EditMode.Select && Ui.EditVisible;

        bool Has(BrickInstance b)
        {
            foreach (var s in selection) if (ReferenceEquals(s, b)) return true;
            return false;
        }

        void Click(Vector2 pos, ViewerInput.Button button)
        {
            if (!Active || button != ViewerInput.Button.Primary) return;
            var b = edit.TryHit(pos, out var hit) ? hit.Brick : null;
            if (b == null) { if (!Additive && !Alt) Set(new List<BrickInstance>()); return; }
            var next = new List<BrickInstance>(selection);
            if (Alt || (Additive && Has(b))) next.RemoveAll(s => ReferenceEquals(s, b));
            else if (Additive) next.Add(b);
            else next = new List<BrickInstance> { b };
            Set(next);
        }

        /// <summary>화면 상자 (아래가 0) 안에 가운데가 들어오는 보이는 블록을 고름 (add = 지금 선택에 더함)</summary>
        public void SelectBox(Vector2 a, Vector2 b, bool add) => SelectBox(a, b, add ? Op.Add : Op.Replace);

        void SelectBox(Vector2 a, Vector2 b, Op op)
        {
            var rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            var inBox = new List<BrickInstance>();
            var editor = edit.Editor;
            foreach (var brick in editor.Model.Bricks)
            {
                if (!editor.IsVisible(brick)) continue;
                var s = cam.WorldToScreenPoint(Center(brick));
                if (s.z > 0f && rect.Contains(new Vector2(s.x, s.y))) inBox.Add(brick);
            }
            var next = op == Op.Replace ? new List<BrickInstance>() : new List<BrickInstance>(selection);
            if (op == Op.Remove) next.RemoveAll(x => inBox.Any(y => ReferenceEquals(x, y)));
            else next.AddRange(inBox.Where(x => !next.Any(y => ReferenceEquals(x, y))));
            Set(next);
        }

        public void SelectAll() => Set(edit.Editor.Model.Bricks.Where(edit.Editor.IsVisible).ToList());

        public void Invert() => Set(edit.Editor.Model.Bricks.Where(b => edit.Editor.IsVisible(b) && !Has(b)).ToList());

        /// <summary>마지막으로 고른 블록과 같은 부품 · 같은 색 전부</summary>
        public void SelectSimilar(bool samePart, bool sameColor)
        {
            if (selection.Count > 0) Set(edit.Editor.Similar(selection[selection.Count - 1], samePart, sameColor));
        }

        public void Clear() => Set(new List<BrickInstance>());

        void Set(List<BrickInstance> next)
        {
            selection = next;
            edit.SetStatus(selection.Count == 0 ? "선택 없음" : $"{selection.Count}개 고름 (끌어서 옮기기 · 화살표 · R 돌리기 · Ctrl+D 복제 · Delete)");
        }

        Vector3 Center(BrickInstance b)
        {
            var spec = edit.Editor.Spec;
            var rot = Quaternion.Euler(0f, b.AngleDeg, 0f);
            return MeshConvert.ToUnity(b.Pivot(spec)) + rot * new Vector3((b.Part.W - 1) * 0.5f, b.Part.Height * 0.5f, (b.Part.D - 1) * 0.5f);
        }

        public void Delete()
        {
            var n = edit.Editor.RemoveMany(selection);
            selection.Clear();
            edit.SetStatus($"{n}개 지움");
        }

        public void Paint()
        {
            selection = edit.Editor.RecolorMany(selection, edit.CurrentColor);
            edit.Recent.Use(edit.CurrentColor);
            edit.SetStatus($"{selection.Count}개 칠함: {EditController.ColorLabel(edit.CurrentColor)}");
        }

        /// <summary>옮기기: dx · dz 스터드 (월드), dy 플레이트</summary>
        public void Move(int dx, int dy, int dz)
        {
            var moved = edit.Editor.Move(selection, dx, dy, dz, out var why);
            if (moved != null) selection = moved;
            edit.SetStatus(moved != null ? $"{selection.Count}개 옮김" : why ?? "");
        }

        /// <summary>무리를 90° × quarters 돌림 (양수 = 위에서 보아 시계 방향)</summary>
        public void Rotate(int quarters)
        {
            var turned = edit.Editor.RotateMany(selection, quarters, out var why);
            if (turned != null) selection = turned;
            edit.SetStatus(turned != null ? $"{selection.Count}개 {(quarters > 0 ? "오른쪽" : "왼쪽")}으로 90° 돌림" : why ?? "");
        }

        /// <summary>복제: 화면 오른쪽으로 무리 폭만큼 → 막히면 앞 · 왼쪽 · 뒤 → 그래도 막히면 위에 쌓음. 새 블록들이 선택됨</summary>
        public void Duplicate()
        {
            var editor = edit.Editor;
            var alive = editor.Alive(selection);
            if (alive.Count == 0) return;
            // 무리의 바닥 경계 상자 폭 (스터드)
            var boxes = alive.Select(b => Footprint.Of(b).Aabb()).ToList();
            var spanX = boxes.Max(a => a.Max.X) - boxes.Min(a => a.Min.X);
            var spanZ = boxes.Max(a => a.Max.Y) - boxes.Min(a => a.Min.Y);
            var span = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(spanX, spanZ) - 0.01f));
            var right = Axis(cam.transform.right);
            var fwd = Axis(cam.transform.forward);
            var tries = new[] { right, fwd, -right, -fwd }.Select(a => (a.x * span, 0, a.y * span)).ToList();
            tries.Add((0, alive.Max(b => b.Y + Mathf.Max(1, b.Part.HPlates)) - alive.Min(b => b.Y), 0));
            string? why = null;
            foreach (var (dx, dy, dz) in tries)
            {
                var copies = editor.DuplicateMany(alive, dx, dy, dz, out why);
                if (copies == null) continue;
                selection = copies;
                edit.SetStatus($"{copies.Count}개 복제함 (끌어서 옮기기)");
                return;
            }
            edit.SetStatus($"복제할 자리 없음: {why}");
        }

        void Update()
        {
            if (edit == null) return;
            if (edit.Mode != EditMode.Select) { selection.Clear(); EndGrab(); return; }
            DrawMarks();

            var kb = Kb;
            if (kb == null || input.KeysBlocked()) return;
            if (kb.escapeKey.wasPressedThisFrame && (grab || selection.Count > 0))
            {
                escFrame = Time.frameCount;
                if (grab) CancelGrab(); else Clear();
                return;
            }
            if (grab) return;
            if (kb.ctrlKey.isPressed)
            {
                if (kb.aKey.wasPressedThisFrame) SelectAll();
                if (kb.iKey.wasPressedThisFrame) Invert();
                if (kb.dKey.wasPressedThisFrame) Duplicate();
                return;
            }
            if (selection.Count == 0) return;
            if (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { Delete(); return; }
            var shift = kb.shiftKey.isPressed;
            if (kb.rKey.wasPressedThisFrame) Rotate(shift ? -1 : 1);
            if (shift && kb.upArrowKey.wasPressedThisFrame) Move(0, 1, 0);
            else if (shift && kb.downArrowKey.wasPressedThisFrame) Move(0, -1, 0);
            else if (!shift)
            {
                if (kb.upArrowKey.wasPressedThisFrame) MoveOnScreen(0, 1);
                if (kb.downArrowKey.wasPressedThisFrame) MoveOnScreen(0, -1);
                if (kb.rightArrowKey.wasPressedThisFrame) MoveOnScreen(1, 0);
                if (kb.leftArrowKey.wasPressedThisFrame) MoveOnScreen(-1, 0);
            }
        }

        /// <summary>화면 방향으로 1칸: 위쪽 = 카메라 앞을 바닥에 눕힌 방향과 가장 가까운 축, 오른쪽도 같은 식</summary>
        void MoveOnScreen(int right, int up)
        {
            var a = Axis(cam.transform.right) * right + Axis(cam.transform.forward) * up;
            Move(a.x, 0, a.y);
        }

        /// <summary>바닥에 눕힌 방향 → 가장 가까운 축 (±x 또는 ±z, 1칸)</summary>
        static Vector2Int Axis(Vector3 v) =>
            Mathf.Abs(v.x) >= Mathf.Abs(v.z) ? new Vector2Int(v.x >= 0f ? 1 : -1, 0) : new Vector2Int(0, v.z >= 0f ? 1 : -1);
    }
}
