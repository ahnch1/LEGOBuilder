#nullable enable
using System;
using System.Collections.Generic;
using LEGOBuilder.App.View;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 선택 모드의 아래 패널 (컬러바 위, 뷰포트 가운데): 고른 개수 · 고르기 (모두 · 반전 · 같은 부품 · 같은 색 · 풀기) ·
    /// 옮기기 (화살표 · 위아래 · 90° 돌리기) · 복제 · 칠하기 · 지우기. 좁으면 여러 줄. 끌기 상자도 여기서 그림.
    /// </summary>
    public sealed partial class SelectionTool
    {
        static readonly Color BoxFill = new Color(0.25f, 0.6f, 1f, 0.15f), BoxLine = new Color(0.25f, 0.6f, 1f, 0.9f);
        static readonly Color RemoveFill = new Color(1f, 0.35f, 0.3f, 0.12f), RemoveLine = new Color(1f, 0.35f, 0.3f, 0.9f);
        const float RowH = 28f, Gap = 4f, GroupGap = 12f, Pad = 8f, HintH = 18f;

        Rect panelRect;

        readonly struct Tool
        {
            public readonly string Text;
            public readonly Action Run;
            public readonly bool Enabled, NewGroup;
            public Tool(string text, Action run, bool enabled = true, bool newGroup = false) => (Text, Run, Enabled, NewGroup) = (text, run, enabled, newGroup);
        }

        public bool Contains(Vector2 screenPos) => Active && Theme.Hit(panelRect, screenPos);

        List<Tool> Tools()
        {
            var any = selection.Count > 0;
            return new List<Tool>
            {
                new Tool($"모두 {Theme.Hint("Ctrl+A")}", SelectAll, edit.Editor.Model.Bricks.Count > 0, true),
                new Tool($"반전 {Theme.Hint("Ctrl+I")}", Invert, edit.Editor.Model.Bricks.Count > 0),
                new Tool("같은 부품", () => SelectSimilar(true, false), any),
                new Tool("같은 색", () => SelectSimilar(false, true), any),
                new Tool($"풀기 {Theme.Hint("Esc")}", Clear, any),
                new Tool("←", () => MoveOnScreen(-1, 0), any, true),
                new Tool("→", () => MoveOnScreen(1, 0), any),
                new Tool("↑", () => MoveOnScreen(0, 1), any),
                new Tool("↓", () => MoveOnScreen(0, -1), any),
                new Tool($"위로 {Theme.Hint("Shift+↑")}", () => Move(0, 1, 0), any),
                new Tool($"아래로 {Theme.Hint("Shift+↓")}", () => Move(0, -1, 0), any),
                new Tool($"↺ 90° {Theme.Hint("Shift+R")}", () => Rotate(-1), any),
                new Tool($"↻ 90° {Theme.Hint("R")}", () => Rotate(1), any),
                new Tool($"복제 {Theme.Hint("Ctrl+D")}", Duplicate, any, true),
                new Tool($"칠하기 {Theme.Hint(edit.CurrentColor.Name)}", Paint, any),
                new Tool($"지우기 {Theme.Hint("Del")}", Delete, any),
            };
        }

        static float ToolW(Tool t) => Theme.WidthOf(t.Text, Theme.Chip) + 4f;

        void OnGUI()
        {
            if (!Active) { panelRect = default; return; }
            GUI.matrix = Matrix4x4.identity;
            if (Time.frameCount - dragFrame <= 1)
            {
                var r = Rect.MinMaxRect(Mathf.Min(dragStart.x, dragNow.x), Screen.height - Mathf.Max(dragStart.y, dragNow.y),
                    Mathf.Max(dragStart.x, dragNow.x), Screen.height - Mathf.Min(dragStart.y, dragNow.y));
                var remove = Alt;
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, remove ? RemoveFill : BoxFill, 0, 0);
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, remove ? RemoveLine : BoxLine, 1.5f, 0);
            }

            Theme.Begin();
            var vp = Theme.Viewport;
            var tools = Tools();
            var title = selection.Count > 0 ? $"<b>{selection.Count}</b>개 선택" : Theme.Hint("선택 없음");
            var titleW = Mathf.Max(70f, Theme.WidthOf(title, Theme.Label) + 6f);

            // 줄 나누기: 패널 폭 = 뷰포트 폭 − 여백 안에서 그룹 단위로 채움
            var maxW = Mathf.Max(200f, vp.width - 24f);
            var rows = new List<List<Tool>> { new List<Tool>() };
            var rowW = new List<float> { titleW };
            foreach (var t in tools)
            {
                var w = ToolW(t) + (t.NewGroup ? GroupGap : Gap);
                if (rowW[rowW.Count - 1] + w > maxW - Pad * 2 && rows[rows.Count - 1].Count > 0)
                {
                    rows.Add(new List<Tool>());
                    rowW.Add(titleW);
                }
                rows[rows.Count - 1].Add(t);
                rowW[rowW.Count - 1] += w;
            }
            var width = Mathf.Min(maxW, Mathf.Max(rowW.ToArray()) + Pad * 2);
            var height = rows.Count * (RowH + Gap) - Gap + HintH + Pad * 1.5f;
            var bottom = Mathf.Min(colors.Top, vp.yMax) - 10f;
            panelRect = new Rect(vp.center.x - width * 0.5f, bottom - height, width, height);
            Theme.Window(panelRect);

            GUI.Label(new Rect(panelRect.x + Pad, panelRect.y + Pad * 0.5f + 3f, titleW, 22f), title, Theme.Label);
            var y = panelRect.y + Pad * 0.5f;
            foreach (var row in rows)
            {
                var x = panelRect.x + Pad + titleW;
                for (var i = 0; i < row.Count; i++)
                {
                    var t = row[i];
                    if (i > 0) x += t.NewGroup ? GroupGap : Gap;
                    if (t.NewGroup && i > 0) Theme.Fill(new Rect(x - GroupGap * 0.5f - 0.5f, y + 5f, 1f, RowH - 10f), Theme.Border);
                    var w = ToolW(t);
                    if (Theme.Button(new Rect(x, y, w, RowH), t.Text, false, t.Enabled, Theme.Chip, true)) t.Run();
                    x += w;
                }
                y += RowH + Gap;
            }
            var hint = grab ? "놓으면 옮김 · 오른쪽 클릭 / Esc 취소"
                : "고른 블록을 끌면 옮기기 · 빈 곳 끌기 = 상자 선택 · Shift/Ctrl = 더하기 · Alt = 빼기";
            GUI.Label(new Rect(panelRect.x + Pad, y - 2f, panelRect.width - Pad * 2, HintH), hint, Theme.Muted);
        }
    }
}
