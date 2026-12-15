#nullable enable
using System.Linq;
using LEGOBuilder.App.Render;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Figures;
using UnityEngine;
using Theme = LEGOBuilder.App.View.Theme;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 피규어 갤러리 왼쪽 부품 커스터마이저 (doc/Figure gallery.md 3.1): 부위마다 한 줄
    ///   "머리  3 / 16" · [◀ 이름 ▶] · 부위 색 칩. 줄을 누르면 펼쳐져서 그 부위의 모든 선택지 (한 번에 고르기) + 색상표.
    /// </summary>
    public sealed partial class FigurePanel
    {
        const float RowH = 64f, ChipH = 26f, Swatch = 22f;

        int expanded = -1;   // 펼친 부위
        string colorRole = ""; // 펼친 부위에서 색을 칠할 부위 색
        Vector2 leftScroll;

        void DrawCustomizer(Rect area)
        {
            Theme.Fill(area, Theme.Panel);
            Theme.Fill(new Rect(area.xMax - 1f, area.y, 1f, area.height), Theme.Border);
            var w = area.width - 16f - Pad * 2;
            var slots = library.Catalog.Slots;
            var heights = new float[slots.Count];
            var total = 8f;
            for (var i = 0; i < slots.Count; i++) total += heights[i] = RowH + (i == expanded ? ExpandedHeight(slots[i], w) : 0f) + 6f;

            var e = Event.current;
            if (e.type == EventType.ScrollWheel && area.Contains(e.mousePosition))
            {
                leftScroll.y = Mathf.Clamp(leftScroll.y + e.delta.y * 20f, 0f, Mathf.Max(0f, total - area.height));
                e.Use();
            }
            leftScroll = GUI.BeginScrollView(area, leftScroll, new Rect(0f, 0f, area.width - 16f, total), false, total > area.height, GUIStyle.none, GUI.skin.verticalScrollbar);
            var y = 8f;
            for (var i = 0; i < slots.Count; i++)
            {
                DrawSlot(new Rect(Pad, y, w, heights[i] - 6f), i, slots[i]);
                y += heights[i];
            }
            GUI.EndScrollView();
        }

        void DrawSlot(Rect r, int index, FigureSlot slot)
        {
            var open = index == expanded;
            Theme.Fill(r, open ? Theme.CardHover : Theme.Card, 7f);
            Theme.Frame(r, open ? Theme.Accent : Theme.Border, 1f, 7f);
            var option = slot.Find(current.Part(slot.Id));
            var at = slot.IndexOf(option.Id);

            // 머리글: 이름 · 번호 / 개수 · 펼치기
            var head = new Rect(r.x, r.y, r.width, 22f);
            GUI.Label(new Rect(r.x + 10f, r.y + 4f, 80f, 18f), $"<b>{slot.Label}</b>", Theme.Small);
            GUI.Label(new Rect(r.xMax - 90f, r.y + 4f, 80f, 18f), Theme.Hint($"{at + 1} / {slot.Options.Count} {(open ? "▴" : "▾")}"), RightSmall);
            if (GUI.Button(head, GUIContent.none, GUIStyle.none)) Toggle(index, slot);

            // ◀ 이름 ▶
            var y = r.y + 26f;
            if (Theme.Button(new Rect(r.x + 8f, y, 30f, ChipH), "◀", style: Theme.Icon, outline: true)) Step(slot, at, -1);
            if (Theme.Button(new Rect(r.x + 42f, y, r.width - 84f - 70f, ChipH), option.Name, style: Theme.Chip, outline: true)) Toggle(index, slot);
            if (Theme.Button(new Rect(r.xMax - 38f - 70f, y, 30f, ChipH), "▶", style: Theme.Icon, outline: true)) Step(slot, at, 1);

            // 부위 색 칩 (대표 색)
            var cx = r.xMax - 8f - slot.Roles.Count * (Swatch - 4f) - 4f;
            for (var k = 0; k < slot.Roles.Count; k++)
            {
                var role = slot.Roles[k];
                var sr = new Rect(cx + k * (Swatch - 4f), y + 2f, Swatch, Swatch);
                DrawSwatch(sr, ColorOf(role), open && role == colorRole);
                if (GUI.Button(sr, GUIContent.none, GUIStyle.none)) { expanded = index; colorRole = role; }
            }
            if (open) DrawExpanded(new Rect(r.x + 8f, r.y + RowH, r.width - 16f, r.height - RowH), slot, option);
        }

        float ExpandedHeight(FigureSlot slot, float w)
        {
            var rows = 1;
            var x = 0f;
            foreach (var o in slot.Options)
            {
                var cw = Theme.WidthOf(o.Name, Theme.Chip) + 4f;
                if (x > 0f && x + cw > w - 16f) { rows++; x = 0f; }
                x += cw + 4f;
            }
            var swatchRows = Mathf.CeilToInt(Palette.Common.Count / Mathf.Max(1f, Mathf.Floor((w - 16f) / (Swatch + 4f))));
            return rows * (ChipH + 4f) + 28f + swatchRows * (Swatch + 4f) + 8f;
        }

        void DrawExpanded(Rect r, FigureSlot slot, FigureOption option)
        {
            // 모든 선택지 (한 번에 고르기)
            float x = r.x, y = r.y;
            foreach (var o in slot.Options)
            {
                var cw = Theme.WidthOf(o.Name, Theme.Chip) + 4f;
                if (x > r.x && x + cw > r.xMax) { x = r.x; y += ChipH + 4f; }
                if (Theme.Button(new Rect(x, y, cw, ChipH), o.Name, o.Id == option.Id, style: Theme.Chip, outline: true)) SetCurrent(current.Choose(slot, o));
                x += cw + 4f;
            }
            y += ChipH + 8f;

            // 색: 부위 색 고르기 + 색상표
            x = r.x;
            foreach (var role in slot.Roles)
            {
                var label = FigureCatalog.RoleLabel(role);
                var cw = Theme.WidthOf(label, Theme.Chip) + 26f;
                if (Theme.Button(new Rect(x, y, cw, 22f), "   " + label, role == colorRole, style: Theme.Chip, outline: true)) colorRole = role;
                DrawSwatch(new Rect(x + 6f, y + 5f, 12f, 12f), ColorOf(role), false);
                x += cw + 4f;
            }
            y += 26f;
            var perRow = Mathf.Max(1, Mathf.FloorToInt(r.width / (Swatch + 4f)));
            var colors = Palette.Common;
            var now = current.Color(colorRole);
            for (var i = 0; i < colors.Count; i++)
            {
                var c = colors[i];
                var sr = new Rect(r.x + (i % perRow) * (Swatch + 4f), y + (i / perRow) * (Swatch + 4f), Swatch, Swatch);
                DrawSwatch(sr, c, c.FileName == now || c.Name == now);
                if (GUI.Button(sr, GUIContent.none, GUIStyle.none)) SetCurrent(current.WithColor(colorRole, c.FileName), pop: false);
            }
        }

        void Toggle(int index, FigureSlot slot)
        {
            expanded = expanded == index ? -1 : index;
            if (expanded == index && !slot.Roles.Contains(colorRole)) colorRole = slot.Roles[0];
        }

        void Step(FigureSlot slot, int at, int delta)
        {
            var n = slot.Options.Count;
            SetCurrent(current.Choose(slot, slot.Options[((at + delta) % n + n) % n]));
        }

        LegoColor ColorOf(string role)
        {
            Palette.TryResolve(current.Color(role), out var c);
            return c;
        }

        static void DrawSwatch(Rect r, LegoColor c, bool selected)
        {
            Theme.Fill(r, new Color(c.R, c.G, c.B, Mathf.Max(0.35f, c.A)), 4f);
            Theme.Frame(r, selected ? Theme.TextColor : Theme.Border, selected ? 2f : 1f, 4f);
        }

        static GUIStyle? rightSmall;
        static GUIStyle RightSmall => rightSmall ??= new GUIStyle(Theme.Small) { alignment = TextAnchor.UpperRight };
    }
}
