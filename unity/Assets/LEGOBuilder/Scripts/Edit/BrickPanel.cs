#nullable enable
using System.Collections.Generic;
using System.Linq;
using LEGOBuilder.App.Render;
using LEGOBuilder.App.View;
using LEGOBuilder.Core.Parts;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 왼쪽 브릭 패널 (새 UI 3.2): 검색창 · 분류 칩 (전체 · 기본 브릭 · 플레이트 · 타일 · 특수 · ★ 즐겨찾기) · 정렬 (크기순 ▲▼ · 자주 쓰는 순)
    /// · 3D 썸네일 카드 2열 (왼쪽 위 규격, 오른쪽 위 ★) · 아래 분류 아코디언 (개수, 접기/펼치기).
    /// 카드를 누르면 그 부품으로 놓기 모드. 걸러내기 · 정렬은 Core PartCatalog, 즐겨찾기 · 사용 횟수는 PartPrefs.
    /// </summary>
    public sealed class BrickPanel : MonoBehaviour
    {
        const float Pad = 10f, CardH = 78f, Gap = 8f, ChipH = 24f, RowH = 26f, SectionH = 22f, SearchH = 30f;
        const string SearchName = "lbPartSearch";

        EditController edit = null!;
        PartThumbnails thumbs = null!;
        IReadOnlyList<PartDef> parts = new List<PartDef>();
        string query = "";
        PartCategory category = PartCategory.All;
        PartSort sort = PartSort.SizeAscending;
        readonly HashSet<PartCategory> collapsed = new HashSet<PartCategory>();
        Vector2 scroll;
        float dragDistance;

        /// <summary>검색창에 글자를 치는 중 → 단축키를 받지 않음</summary>
        public bool Typing { get; private set; }

        /// <summary>마우스가 올라간 카드의 부품 이름 (상태 줄에 표시)</summary>
        public string Hover { get; private set; } = "";

        public void Init(EditController edit, PartThumbnails thumbs, IEnumerable<PartDef> parts)
        {
            (this.edit, this.thumbs) = (edit, thumbs);
            this.parts = parts.Where(p => p.Type != "placeholder").ToList();
            edit.Placed += p => PartPrefs.Used(p.Id);
        }

        public bool Contains(Vector2 screenPos) => edit != null && Ui.EditVisible && Theme.Hit(Theme.Left, screenPos);

        void OnGUI()
        {
            if (edit == null || !Ui.EditVisible) { Typing = false; Hover = ""; return; }
            Theme.Begin();
            Hover = "";
            thumbs.SetColor(edit.CurrentColor);
            var area = Theme.Left;
            Theme.Fill(area, Theme.Panel);
            Theme.Fill(new Rect(area.xMax - 1f, area.y, 1f, area.height), Theme.Border);

            var x = area.x + Pad;
            var w = area.width - Pad * 2;
            var y = DrawSearch(new Rect(x, area.y + Pad, w, SearchH));
            y = DrawChips(x, y, w);
            y = DrawSort(x, y, w);

            var list = PartCatalog.Filter(parts, query, category, sort, PartPrefs.Favorites, PartPrefs.Usage);
            var sections = PartCatalog.Sections.Select(s => (Section: s, Parts: list.Where(p => PartCatalog.CategoryOf(p) == s).ToList()))
                .Where(s => s.Parts.Count > 0).ToList();
            var footerH = sections.Count * RowH;
            var grid = new Rect(area.x, y, area.width - 1f, Mathf.Max(CardH, area.yMax - footerH - y));
            if (sections.Count == 0) GUI.Label(new Rect(x, y + 6f, w, 40f), "맞는 부품이 없습니다", Theme.Muted);
            else DrawGrid(grid, sections);
            DrawFooter(new Rect(area.x, grid.yMax, area.width - 1f, footerH), sections);
        }

        float DrawSearch(Rect r)
        {
            var e = Event.current;
            Theme.Fill(r, Theme.Bg, 6f);
            Theme.Frame(r, Typing ? Theme.Accent : Theme.Border, 1f, 6f);
            // 돋보기: 동그라미 + 손잡이
            Theme.Frame(new Rect(r.x + 9f, r.y + 9f, 10f, 10f), Theme.MutedColor, 1.5f, 5f);
            Theme.Fill(new Rect(r.x + 18f, r.y + 18f, 4f, 2f), Theme.MutedColor);
            if (Typing && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { GUI.FocusControl(null); e.Use(); }
            if (Typing && e.type == EventType.MouseDown && !r.Contains(e.mousePosition)) GUI.FocusControl(null);
            GUI.SetNextControlName(SearchName);
            var next = GUI.TextField(r, query, 40, Theme.Field);
            if (next != query) { query = next; scroll = Vector2.zero; }
            Typing = GUI.GetNameOfFocusedControl() == SearchName;
            if (query.Length == 0 && !Typing) GUI.Label(new Rect(r.x + 26f, r.y, r.width - 30f, r.height), "브릭 및 플레이트 검색…", Theme.Muted);
            if (query.Length > 0 && GUI.Button(new Rect(r.xMax - 24f, r.y + 3f, 20f, r.height - 6f), Theme.Hint("×"), Theme.Icon)) { query = ""; GUI.FocusControl(null); }
            return r.yMax + 10f;
        }

        float DrawChips(float x0, float y, float w)
        {
            var x = x0;
            foreach (var c in PartCatalog.Categories)
            {
                var label = PartCatalog.CategoryLabel(c);
                var cw = Theme.WidthOf(label, Theme.Chip) + 2f;
                if (x > x0 && x + cw > x0 + w) { x = x0; y += ChipH + 6f; }
                var r = new Rect(x, y, cw, ChipH);
                var on = category == c;
                var fav = c == PartCategory.Favorite;
                if (on) Theme.Fill(r, Theme.Accent, 5f);
                else
                {
                    Theme.Fill(r, fav ? new Color(Theme.Star.r, Theme.Star.g, Theme.Star.b, 0.12f) : Theme.Card, 5f);
                    Theme.Frame(r, fav ? new Color(Theme.Star.r, Theme.Star.g, Theme.Star.b, 0.6f) : Theme.Border, 1f, 5f);
                }
                if (GUI.Button(r, fav && !on ? $"<color=#FBBF24>{label}</color>" : label, Theme.Chip)) { category = c; scroll = Vector2.zero; }
                x += cw + 6f;
            }
            return y + ChipH + 8f;
        }

        float DrawSort(float x, float y, float w)
        {
            var size = $"크기순 {(sort == PartSort.SizeDescending ? "▼" : "▲")}";
            var sw = Theme.WidthOf(size, Theme.Chip) + 2f;
            if (Theme.Button(new Rect(x, y, sw, ChipH), size, sort != PartSort.Usage, true, Theme.Chip, outline: true))
                sort = sort == PartSort.SizeAscending ? PartSort.SizeDescending : PartSort.SizeAscending;
            const string usage = "자주 쓰는 순";
            if (Theme.Button(new Rect(x + sw + 6f, y, Theme.WidthOf(usage, Theme.Chip) + 2f, ChipH), usage, sort == PartSort.Usage, true, Theme.Chip, outline: true))
                sort = PartSort.Usage;
            return y + ChipH + 10f;
        }

        void DrawGrid(Rect view, List<(PartCategory Section, List<PartDef> Parts)> sections)
        {
            var e = Event.current;
            var titles = sections.Count > 1;
            var contentW = view.width - 16f;
            var cardW = (contentW - Pad * 2 - Gap) * 0.5f;
            var height = 0f;
            foreach (var (s, list) in sections)
            {
                if (titles) height += SectionH;
                if (!collapsed.Contains(s)) height += Mathf.Ceil(list.Count / 2f) * (CardH + Gap);
            }

            // 터치 · 마우스로 끌어서 스크롤 (스크롤 막대는 빼고), 끈 뒤에는 카드를 누르지 않음
            if (e.type == EventType.MouseDown && view.Contains(e.mousePosition)) dragDistance = 0f;
            if (e.type == EventType.MouseDrag && view.Contains(e.mousePosition) && e.mousePosition.x < view.xMax - 14f)
            {
                scroll.y = Mathf.Clamp(scroll.y - e.delta.y, 0f, Mathf.Max(0f, height - view.height));
                dragDistance += Mathf.Abs(e.delta.y);
                e.Use();
            }

            scroll = GUI.BeginScrollView(view, scroll, new Rect(0f, 0f, contentW, height), false, height > view.height, GUIStyle.none, GUI.skin.verticalScrollbar);
            var y = 0f;
            foreach (var (s, list) in sections)
            {
                if (titles)
                {
                    GUI.Label(new Rect(Pad, y + 2f, contentW, SectionH), PartCatalog.SectionLabel(s), Theme.Caption);
                    y += SectionH;
                }
                if (collapsed.Contains(s)) continue;
                for (var i = 0; i < list.Count; i++)
                {
                    var r = new Rect(Pad + (i % 2) * (cardW + Gap), y + (i / 2) * (CardH + Gap), cardW, CardH);
                    if (r.yMax >= scroll.y && r.y <= scroll.y + view.height) DrawCard(r, list[i]);
                }
                y += Mathf.Ceil(list.Count / 2f) * (CardH + Gap);
            }
            GUI.EndScrollView();
        }

        void DrawCard(Rect r, PartDef p)
        {
            var selected = ReferenceEquals(p, edit.CurrentPart);
            var hover = r.Contains(Event.current.mousePosition);
            var fill = selected ? Color.Lerp(Theme.Card, Theme.Accent, 0.18f) : hover ? Theme.CardHover : Theme.Card;
            Theme.Fill(r, fill, 7f);
            Theme.Frame(r, selected ? Theme.Accent : Theme.Border, selected ? 2f : 1f, 7f);
            GUI.Label(new Rect(r.x + 8f, r.y + 3f, r.width - 30f, 18f), PartCatalog.CardLabel(p), Theme.Small);
            var thumb = thumbs.Get(p);
            if (thumb != null) GUI.DrawTexture(new Rect(r.x + 10f, r.y + 20f, r.width - 20f, r.height - 24f), thumb, ScaleMode.ScaleToFit, true);

            var fav = PartPrefs.Favorites.Contains(p.Id);
            var star = new Rect(r.xMax - 24f, r.y + 2f, 22f, 20f);
            if (GUI.Button(star, fav ? "<color=#F59E0B>★</color>" : Theme.Hint("☆"), Theme.Icon) && dragDistance < 6f) PartPrefs.ToggleFavorite(p.Id);
            if (hover) Hover = $"{PartCatalog.Label(p)} · {p.Name}";
            if (GUI.Button(r, GUIContent.none, GUIStyle.none) && dragDistance < 6f)
            {
                edit.CurrentPart = p;
                edit.Mode = EditMode.Place;
            }
        }

        void DrawFooter(Rect r, List<(PartCategory Section, List<PartDef> Parts)> sections)
        {
            var y = r.y;
            foreach (var (s, list) in sections)
            {
                Theme.Fill(new Rect(r.x, y, r.width, 1f), Theme.Border);
                var open = !collapsed.Contains(s);
                var text = $"{Theme.Hint(open ? "▽" : "▷")}  {PartCatalog.SectionLabel(s)} {Theme.Hint($"({list.Count})")}";
                if (Theme.Button(new Rect(r.x + 4f, y + 1f, r.width - 8f, RowH - 2f), text))
                {
                    if (!collapsed.Remove(s)) collapsed.Add(s);
                }
                y += RowH;
            }
        }
    }
}
