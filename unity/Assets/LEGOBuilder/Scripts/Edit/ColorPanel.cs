#nullable enable
using System.Collections.Generic;
using System.Linq;
using LEGOBuilder.App.Render;
using LEGOBuilder.App.View;
using LEGOBuilder.Core.Colors;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 아래 컬러바 (M3 → 새 UI 3.4): 뷰포트 아래 한 줄. 왼쪽 색상표 고르기 (자주 쓰는 색 · 반투명 · 금속/펄 · 기타 · 전체, 위로 펼치는 메뉴),
    /// 가운데 정사각형 색 칸 한 줄 (넘치면 휠 · 끌기 · ◀▶ 로 옆으로), 최근 색, 오른쪽 끝 "불투명도 100%" (누르면 슬라이더).
    /// 색 이름은 마우스를 올리면 상태 줄에 보임.
    /// </summary>
    public sealed class ColorPanel : MonoBehaviour
    {
        const float Swatch = 22f, Gap = 5f, Pad = 10f, ArrowW = 18f, MaxRecent = 6;

        static readonly string[] TabLabels = { "자주 쓰는 색", "반투명", "금속 · 펄", "기타", "전체" };

        EditController edit = null!;
        List<LegoColor>[] tabs = new List<LegoColor>[0];
        int tab;
        float scrollX, dragDistance;
        bool tabMenu, opacityOpen;
        Rect tabButton, tabRect, opacityButton, opacityRect;

        /// <summary>바 윗변 (GUI 좌표) — 선택 창 등이 이 위에</summary>
        public float Top { get; private set; } = 9999f;

        /// <summary>마우스가 올라간 색 이름 (상태 줄에 표시)</summary>
        public string Hover { get; private set; } = "";

        public void Init(EditController edit)
        {
            this.edit = edit;
            var all = Palette.All.ToList();
            tabs = new[]
            {
                Palette.Common.ToList(),
                all.Where(c => c.IsTransparent).ToList(),
                all.Where(c => c.Finish is ColorFinish.Chrome or ColorFinish.Metal or ColorFinish.Pearl).ToList(),
                all.Where(c => c.Finish is ColorFinish.Rubber or ColorFinish.Speckle or ColorFinish.Glow).ToList(),
                all,
            };
        }

        public bool Contains(Vector2 screenPos) =>
            edit != null && View.Ui.EditVisible &&
            (Theme.Hit(Theme.Bottom, screenPos) || tabMenu && Theme.Hit(tabRect, screenPos) || opacityOpen && Theme.Hit(opacityRect, screenPos));

        void OnGUI()
        {
            if (edit == null || !View.Ui.EditVisible) { Hover = ""; tabMenu = opacityOpen = false; return; }
            Theme.Begin();
            Hover = "";
            var e = Event.current;
            if (e.type == EventType.MouseDown)
            {
                dragDistance = 0f;
                // 펼친 메뉴 밖을 누르면 닫힘
                if (tabMenu && !tabRect.Contains(e.mousePosition) && !tabButton.Contains(e.mousePosition)) tabMenu = false;
                if (opacityOpen && !opacityRect.Contains(e.mousePosition) && !opacityButton.Contains(e.mousePosition)) opacityOpen = false;
            }

            var bar = Theme.Bottom;
            Top = bar.y;
            Theme.Fill(bar, Theme.Panel);
            Theme.Fill(new Rect(bar.x, bar.y, bar.width, 1f), Theme.Border);
            var ctrlY = bar.y + 8f;
            var ctrlH = bar.height - 16f;

            var tabText = $"{TabLabels[tab]} {Theme.Hint("▲")}";
            tabButton = new Rect(bar.x + Pad, ctrlY, Theme.WidthOf(tabText, Theme.Chip) + 4f, ctrlH);
            if (Theme.Button(tabButton, tabText, tabMenu, true, Theme.Chip, outline: true)) { tabMenu = !tabMenu; opacityOpen = false; }

            var opText = $"불투명도 {Mathf.RoundToInt(edit.CurrentColor.A * 100)}%";
            var ow = Theme.WidthOf(opText, Theme.Chip) + 4f;
            opacityButton = new Rect(bar.xMax - Pad - ow, ctrlY, ow, ctrlH);
            if (Theme.Button(opacityButton, opText, opacityOpen, true, Theme.Chip)) { opacityOpen = !opacityOpen; tabMenu = false; }

            // 최근 색 (불투명도 왼쪽)
            var recent = edit.Recent.Items.Take((int)MaxRecent).ToList();
            var right = opacityButton.x - 14f;
            if (recent.Count > 0)
            {
                var rx = right - recent.Count * (Swatch + Gap);
                GUI.Label(new Rect(rx - 34f, bar.y + (bar.height - 16f) * 0.5f, 32f, 16f), "최근", Theme.Caption);
                for (var i = 0; i < recent.Count; i++)
                    DrawSwatch(new Rect(rx + i * (Swatch + Gap), bar.y + (bar.height - Swatch) * 0.5f, Swatch, Swatch), recent[i], exact: true);
                right = rx - 50f;
                Theme.Fill(new Rect(right + 8f, bar.y + 10f, 1f, bar.height - 20f), Theme.Border);
            }

            DrawRow(Rect.MinMaxRect(tabButton.xMax + 12f, bar.y, right, bar.yMax), tabs[tab]);
            if (tabMenu) DrawTabMenu();
            if (opacityOpen) DrawOpacity();
        }

        /// <summary>색 칸 한 줄: 넘치면 양끝 ◀▶ · 휠 · 끌기로 옆으로</summary>
        void DrawRow(Rect row, List<LegoColor> colors)
        {
            if (row.width < Swatch * 2) return;
            var e = Event.current;
            var contentW = colors.Count * (Swatch + Gap) - Gap;
            var overflow = contentW > row.width;
            var inner = overflow ? new Rect(row.x + ArrowW + 2f, row.y, row.width - (ArrowW + 2f) * 2, row.height) : row;
            var maxScroll = Mathf.Max(0f, contentW - inner.width);
            if (overflow)
            {
                var page = Mathf.Max(Swatch + Gap, inner.width - (Swatch + Gap) * 2);
                if (Theme.Button(new Rect(row.x, row.y + 10f, ArrowW, row.height - 20f), Theme.Hint("◀"), false, scrollX > 0f, Theme.Icon)) scrollX -= page;
                if (Theme.Button(new Rect(row.xMax - ArrowW, row.y + 10f, ArrowW, row.height - 20f), Theme.Hint("▶"), false, scrollX < maxScroll, Theme.Icon)) scrollX += page;
                if (e.type == EventType.ScrollWheel && inner.Contains(e.mousePosition)) { scrollX += (e.delta.y + e.delta.x) * 12f; e.Use(); }
                if (e.type == EventType.MouseDrag && inner.Contains(e.mousePosition)) { scrollX -= e.delta.x; dragDistance += Mathf.Abs(e.delta.x); e.Use(); }
            }
            scrollX = Mathf.Clamp(scrollX, 0f, maxScroll);
            GUI.BeginGroup(inner);
            var y = (inner.height - Swatch) * 0.5f;
            var first = Mathf.Max(0, Mathf.FloorToInt(scrollX / (Swatch + Gap)));
            for (var i = first; i < colors.Count; i++)
            {
                var x = i * (Swatch + Gap) - scrollX;
                if (x > inner.width) break;
                DrawSwatch(new Rect(x, y, Swatch, Swatch), colors[i], exact: false);
            }
            GUI.EndGroup();
        }

        void DrawTabMenu()
        {
            const float rowH = 26f;
            tabRect = new Rect(tabButton.x, tabButton.y - 8f - TabLabels.Length * rowH - 12f, 170f, TabLabels.Length * rowH + 12f);
            Theme.Window(tabRect);
            for (var i = 0; i < TabLabels.Length; i++)
            {
                var text = $"{TabLabels[i]} {Theme.Hint($"({tabs[i].Count})")}";
                if (Theme.Button(new Rect(tabRect.x + 6f, tabRect.y + 6f + i * rowH, tabRect.width - 12f, rowH - 2f), text, i == tab))
                {
                    (tab, scrollX, tabMenu) = (i, 0f, false);
                }
            }
        }

        void DrawOpacity()
        {
            opacityRect = new Rect(opacityButton.xMax - 240f, opacityButton.y - 8f - 48f, 240f, 48f);
            Theme.Window(opacityRect);
            GUI.Label(new Rect(opacityRect.x + 12f, opacityRect.y, 70f, opacityRect.height), "불투명도", Theme.Muted);
            var slider = new Rect(opacityRect.x + 80f, opacityRect.y + 18f, opacityRect.width - 96f, 14f);
            var a = GUI.HorizontalSlider(slider, edit.CurrentColor.A, 0.1f, 1f);
            if (Mathf.Abs(a - edit.CurrentColor.A) > 0.001f) edit.Opacity = a > 0.98f ? 1f : a;
        }

        /// <summary>색 칸. exact = 투명도까지 같아야 선택 표시 (최근 색)</summary>
        void DrawSwatch(Rect r, LegoColor c, bool exact)
        {
            var cur = edit.CurrentColor;
            var isSelected = exact ? c == cur : c.Code == cur.Code && c.Name == cur.Name;
            var opaque = MeshConvert.ToUnity(c);
            opaque.a = 1f;
            Theme.Fill(r, opaque, 4f);
            Theme.Frame(r, new Color(1f, 1f, 1f, 0.12f), 1f, 4f);
            if (c.IsTransparent) // 반투명 표시: 오른쪽 아래 작은 흰 칸, 금속 · 펄은 위쪽 흰 줄
                Theme.Fill(new Rect(r.xMax - 8f, r.yMax - 8f, 6f, 6f), new Color(1f, 1f, 1f, 0.9f), 1f);
            else if (c.Finish is ColorFinish.Chrome or ColorFinish.Metal or ColorFinish.Pearl)
                Theme.Fill(new Rect(r.x + 3f, r.y + 2f, r.width - 6f, 3f), new Color(1f, 1f, 1f, 0.7f), 1f);
            if (isSelected)
            {
                Theme.Frame(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), Color.white, 2f, 5f);
                Theme.Frame(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), Theme.Accent, 2f, 6f);
            }
            if (r.Contains(Event.current.mousePosition)) Hover = Describe(c);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none) && dragDistance < 6f) edit.CurrentColor = c;
        }

        public static string Describe(LegoColor c) =>
            $"{c.Name}{(c.Code >= 0 ? $" (LDraw {c.Code})" : "")}{(c.IsTransparent ? $" · 불투명도 {Mathf.RoundToInt(c.A * 100)}%" : "")}";
    }
}
