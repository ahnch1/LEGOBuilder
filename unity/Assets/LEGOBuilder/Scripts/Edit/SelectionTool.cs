#nullable enable
using System.Collections.Generic;
using System.Linq;
using LEGOBuilder.App.Render;
using LEGOBuilder.App.View;
using LEGOBuilder.Core.Model;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 박스 선택 (M8, 선택 모드 S): 끌어서 상자 안 블록 고르기 (Shift = 더하기), 클릭 = 하나 고르기 (Shift = 넣고 빼기), 빈 곳 클릭 = 풀기.
    /// 고른 블록: Delete 지우기, 화살표 옮기기 (화면 기준 가까운 축으로 1칸), Shift+↑↓ 위아래 1 플레이트, Ctrl+A 전부, 아래 패널의 칠하기 (지금 색).
    /// 바꾸는 일은 Core 의 ModelEditor (RemoveMany · RecolorMany · Move) 가 하고 되돌리기 한 번에 돌아감.
    /// </summary>
    public sealed class SelectionTool : MonoBehaviour
    {
        static readonly Color MarkColor = new Color(0.25f, 0.6f, 1f, 0.35f);
        static readonly Color BoxFill = new Color(0.25f, 0.6f, 1f, 0.15f), BoxLine = new Color(0.25f, 0.6f, 1f, 0.9f);
        const float PanelH = 34f, PanelW = 690f;

        EditController edit = null!;
        ViewerInput input = null!;
        GhostRenderer ghosts = null!;
        Camera cam = null!;
        ColorPanel colors = null!;
        List<BrickInstance> selection = new List<BrickInstance>();
        Vector2 dragStart, dragNow;
        int dragFrame = -10;
        Rect panelRect;
        GUIStyle? button, label;
        float scale = 1f;

        /// <summary>고른 블록 (되돌리기 등으로 모델에서 빠진 것은 걸러 냄)</summary>
        public IReadOnlyList<BrickInstance> Selected => selection;

        public void Init(EditController edit, ViewerInput input, GhostRenderer ghosts, Camera cam, ColorPanel colors)
        {
            (this.edit, this.input, this.ghosts, this.cam, this.colors) = (edit, input, ghosts, cam, colors);
            input.BoxMode = () => edit.Mode == EditMode.Select;
            input.BoxDrag += (a, b) => { (dragStart, dragNow, dragFrame) = (a, b, Time.frameCount); };
            input.BoxDone += (a, b) => { dragFrame = -10; SelectBox(a, b, Shift); };
            input.Clicked += Click;
            edit.Editor.Changed += () => selection = edit.Editor.Alive(selection);
        }

        static bool Shift => Keyboard.current != null && Keyboard.current.shiftKey.isPressed;

        public bool Contains(Vector2 screenPos) =>
            selection.Count > 0 && edit.Mode == EditMode.Select && Ui.EditVisible &&
            new Rect(panelRect.x * scale, panelRect.y * scale, panelRect.width * scale, panelRect.height * scale)
                .Contains(new Vector2(screenPos.x, Screen.height - screenPos.y));

        void Click(Vector2 pos, ViewerInput.Button button)
        {
            if (edit.Mode != EditMode.Select || !Ui.EditVisible || button != ViewerInput.Button.Primary) return;
            var b = edit.TryHit(pos, out var hit) ? hit.Brick : null;
            if (b == null) { if (!Shift) Set(new List<BrickInstance>()); return; }
            var next = Shift ? new List<BrickInstance>(selection) : new List<BrickInstance>();
            if (Shift && next.Remove(b)) { Set(next); return; }
            next.Add(b);
            Set(next);
        }

        /// <summary>화면 상자 (아래가 0) 안에 가운데가 들어오는 보이는 블록을 고름</summary>
        public void SelectBox(Vector2 a, Vector2 b, bool add)
        {
            var rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            var next = add ? new List<BrickInstance>(selection) : new List<BrickInstance>();
            var editor = edit.Editor;
            foreach (var brick in editor.Model.Bricks)
            {
                if (!editor.IsVisible(brick)) continue;
                var s = cam.WorldToScreenPoint(Center(brick));
                if (s.z > 0f && rect.Contains(new Vector2(s.x, s.y)) && !next.Contains(brick)) next.Add(brick);
            }
            Set(next);
        }

        public void SelectAll() => Set(edit.Editor.Model.Bricks.Where(edit.Editor.IsVisible).ToList());

        void Set(List<BrickInstance> next)
        {
            selection = next;
            edit.SetStatus(selection.Count == 0 ? "선택 풀림" : $"{selection.Count}개 고름 (Delete 지우기 · 화살표 옮기기 · Shift+↑↓ 위아래)");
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

        void Update()
        {
            if (edit == null) return;
            if (edit.Mode != EditMode.Select) { selection.Clear(); return; }
            if (Ui.EditVisible) foreach (var b in selection) ghosts.DrawMark(b, MarkColor, edit.Editor.Spec);

            var kb = Keyboard.current;
            if (kb == null || input.KeysBlocked()) return;
            if (kb.ctrlKey.isPressed)
            {
                if (kb.aKey.wasPressedThisFrame) SelectAll();
                return;
            }
            if (selection.Count == 0) return;
            if (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { Delete(); return; }
            var shift = kb.shiftKey.isPressed;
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

        void OnGUI()
        {
            if (edit == null || edit.Mode != EditMode.Select || !Ui.EditVisible) return;
            scale = Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 120f, 1f, 4f) : 1f;
            GUI.matrix = Matrix4x4.identity;
            if (Time.frameCount - dragFrame <= 1)
            {
                var r = Rect.MinMaxRect(Mathf.Min(dragStart.x, dragNow.x), Screen.height - Mathf.Max(dragStart.y, dragNow.y),
                    Mathf.Max(dragStart.x, dragNow.x), Screen.height - Mathf.Min(dragStart.y, dragNow.y));
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, BoxFill, 0, 0);
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, BoxLine, 1.5f, 0);
            }
            if (selection.Count == 0) return;

            button ??= new GUIStyle(GUI.skin.button) { fontSize = 13, normal = { textColor = Color.white }, hover = { textColor = Color.white } };
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Color.white } };
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var sw = Screen.width / scale;
            panelRect = new Rect(Mathf.Max(8f, (sw - PanelW) * 0.5f), colors.Top - PanelH - 6f, PanelW, PanelH);
            GUI.Box(panelRect, GUIContent.none);
            GUI.Box(panelRect, GUIContent.none);
            var x = panelRect.x + 8f;
            var y = panelRect.y + 4f;
            GUI.Label(new Rect(x, y + 3f, 90f, 22f), $"{selection.Count}개 고름", label);
            x += 90f;
            if (GUI.Button(new Rect(x, y, 80f, 26f), "지우기", button)) Delete();
            x += 84f;
            if (GUI.Button(new Rect(x, y, 140f, 26f), $"칠하기 ({edit.CurrentColor.Name})", button)) Paint();
            x += 144f;
            foreach (var (text, r, u) in new[] { ("←", -1, 0), ("→", 1, 0), ("↑", 0, 1), ("↓", 0, -1) })
            {
                if (GUI.Button(new Rect(x, y, 34f, 26f), text, button)) MoveOnScreen(r, u);
                x += 37f;
            }
            x += 6f;
            if (GUI.Button(new Rect(x, y, 52f, 26f), "위로", button)) Move(0, 1, 0);
            x += 55f;
            if (GUI.Button(new Rect(x, y, 64f, 26f), "아래로", button)) Move(0, -1, 0);
            x += 70f;
            if (GUI.Button(new Rect(x, y, panelRect.xMax - 8f - x, 26f), "선택 풀기", button)) Set(new List<BrickInstance>());
        }
    }
}
