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
    /// 왼쪽 브릭 패널 (새 UI 3.2): 검색창 · 분류 칩 (전체 · 브릭 · 슬로프 · 플레이트 · 타일 · ★ · 더보기 ▾ = 나머지 묶음)
    /// · 시대 ▾ · 시리즈 ▾ (doc/Lego_Category.md 분류) · 정렬 (크기순 ▲▼ · 자주 쓰는 순)
    /// · 3D 썸네일 카드 2열, 묶음 머리글 (개수, 누르면 접기/펼치기).
    /// 카드를 누르면 그 부품으로 놓기 모드. 걸러내기 · 정렬은 Core PartCatalog (조건이 바뀔 때만 다시), 즐겨찾기 · 사용 횟수는 PartPrefs.
    /// </summary>
    public sealed class BrickPanel : MonoBehaviour
    {
        const float Pad = 10f, CardH = 78f, Gap = 8f, ChipH = 24f, SectionH = 24f, SearchH = 30f, ItemH = 26f;
        const string SearchName = "lbPartSearch";
        static readonly string[] MainChips = { PartCatalog.All, "brick", "slope", "plate", "tile", "figure", PartCatalog.Favorite };

        enum Menu { None, More, Era, Series }

        EditController edit = null!;
        PartThumbnails thumbs = null!;
        IReadOnlyList<PartDef> parts = new List<PartDef>();
        readonly Dictionary<string, int> totals = new Dictionary<string, int>();
        string query = "", category = PartCatalog.All, era = "", series = "";
        PartSort sort = PartSort.SizeAscending;
        readonly HashSet<string> collapsed = new HashSet<string>();
        Vector2 scroll;
        float dragDistance;
        Menu menu;
        Rect menuRect;
        bool blocked; // 펼친 메뉴 아래의 카드는 누르지 않음
        string filterKey = "";
        List<(string Group, List<PartDef> Parts)> sections = new List<(string, List<PartDef>)>();

        /// <summary>검색창에 글자를 치는 중 → 단축키를 받지 않음</summary>
        public bool Typing { get; private set; }

        /// <summary>마우스가 올라간 카드의 부품 이름 (상태 줄에 표시)</summary>
        public string Hover { get; private set; } = "";

        /// <summary>피규어 갤러리 열기 (피규어 분류의 "피규어 만들기" 단추)</summary>
        public System.Action? OpenFigures { get; set; }

        public void Init(EditController edit, PartThumbnails thumbs, IEnumerable<PartDef> parts)
        {
            (this.edit, this.thumbs) = (edit, thumbs);
            Refresh(parts);
            edit.Placed += p => PartPrefs.Used(p.Id);
        }

        /// <summary>부품 목록을 다시 받음 (갤러리에 피규어를 등록 · 삭제했을 때)</summary>
        public void Refresh(IEnumerable<PartDef> all)
        {
            parts = all.Where(p => p.Type != "placeholder" && p.Status != PartDef.Unlisted).ToList();
            totals.Clear();
            foreach (var g in parts.GroupBy(PartCatalog.GroupOf)) totals[g.Key] = g.Count();
            filterKey = "";
        }

        public bool Contains(Vector2 screenPos) => edit != null && Ui.EditVisible && Theme.Hit(Theme.Left, screenPos);

        void OnGUI()
        {
            if (edit == null || !Ui.EditVisible) { Typing = false; Hover = ""; menu = Menu.None; return; }
            Theme.Begin();
            Hover = "";
            thumbs.SetColor(edit.CurrentColor);
            var e = Event.current;
            var area = Theme.Left;
            Theme.Fill(area, Theme.Panel);
            Theme.Fill(new Rect(area.xMax - 1f, area.y, 1f, area.height), Theme.Border);
            if (menu != Menu.None && e.type == EventType.MouseDown && !menuRect.Contains(e.mousePosition)) menu = Menu.None;
            blocked = menu != Menu.None && menuRect.Contains(e.mousePosition);
            // IMGUI 는 먼저 그린 컨트롤이 누름을 가져감 → 메뉴 위 마우스 입력 동안은 아래 컨트롤을 끔 (그림은 그대로)
            GUI.enabled = !(blocked && e.isMouse);

            var x = area.x + Pad;
            var w = area.width - Pad * 2;
            var y = DrawSearch(new Rect(x, area.y + Pad, w, SearchH));
            y = DrawChips(x, y, w);
            y = DrawFilters(x, y, w);
            if (category == "figure" && OpenFigures != null)
            {
                if (Theme.Button(new Rect(x, y, w, 30f), "☺ 피규어 만들기 · 갤러리", on: true, style: Theme.Chip) && !blocked) OpenFigures();
                y += 38f;
            }

            Refilter();
            var grid = new Rect(area.x, y, area.width - 1f, Mathf.Max(CardH, area.yMax - y));
            if (sections.Count == 0) GUI.Label(new Rect(x, y + 6f, w, 40f), category == "figure" ? "등록한 피규어가 없습니다" : "맞는 부품이 없습니다", Theme.Muted);
            else DrawGrid(grid);
            GUI.enabled = true;
            DrawMenu();
        }

        /// <summary>명령줄 -lbFilter 분류,시대,시리즈,검색어 (빈 칸 = 전체)</summary>
        public void SetFilter(string text)
        {
            var f = text.Split(',');
            string At(int i) => i < f.Length ? f[i].Trim() : "";
            category = At(0).Length > 0 ? At(0) : PartCatalog.All;
            (era, series, query) = (At(1), At(2), At(3));
        }

        void Refilter()
        {
            var key = $"{query}|{category}|{sort}|{era}|{series}|{PartPrefs.Version}";
            if (key == filterKey) return;
            filterKey = key;
            var list = PartCatalog.Filter(parts, new PartFilter(query, category, sort, era, series), PartPrefs.Favorites, PartPrefs.Usage);
            sections = list.GroupBy(PartCatalog.GroupOf).Select(g => (g.Key, g.ToList())).ToList();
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
            if (query.Length == 0 && !Typing) GUI.Label(new Rect(r.x + 26f, r.y, r.width - 30f, r.height), "부품 이름 · 번호 · 크기 검색…", Theme.Muted);
            if (query.Length > 0 && GUI.Button(new Rect(r.xMax - 24f, r.y + 3f, 20f, r.height - 6f), Theme.Hint("×"), Theme.Icon)) { query = ""; GUI.FocusControl(null); }
            return r.yMax + 10f;
        }

        float DrawChips(float x0, float y, float w)
        {
            var x = x0;
            var other = !MainChips.Contains(category);
            var labels = MainChips.Select(c => (Id: c, Label: PartCatalog.CategoryLabel(c)))
                .Append((Id: "", Label: other ? $"{PartCatalog.CategoryLabel(category)} ▾" : "더보기 ▾"));
            foreach (var (id, label) in labels)
            {
                var cw = Theme.WidthOf(label, Theme.Chip) + 2f;
                if (x > x0 && x + cw > x0 + w) { x = x0; y += ChipH + 6f; }
                var r = new Rect(x, y, cw, ChipH);
                var more = id.Length == 0;
                var on = more ? other : category == id;
                var fav = id == PartCatalog.Favorite;
                if (on) Theme.Fill(r, Theme.Accent, 5f);
                else
                {
                    Theme.Fill(r, fav ? new Color(Theme.Star.r, Theme.Star.g, Theme.Star.b, 0.12f) : Theme.Card, 5f);
                    Theme.Frame(r, fav ? new Color(Theme.Star.r, Theme.Star.g, Theme.Star.b, 0.6f) : Theme.Border, 1f, 5f);
                }
                if (GUI.Button(r, fav && !on ? $"<color=#FBBF24>{label}</color>" : label, Theme.Chip) && !blocked)
                {
                    if (more) Open(Menu.More, r, PartCatalog.Sections.Count);
                    else Select(id);
                }
                x += cw + 6f;
            }
            return y + ChipH + 8f;
        }

        float DrawFilters(float x, float y, float w)
        {
            var half = (w - 6f) / 2f;
            var eraRect = new Rect(x, y, half, ChipH);
            var seriesRect = new Rect(x + half + 6f, y, half, ChipH);
            if (Theme.Button(eraRect, $"{PartCatalog.EraLabel(era)} ▾", era.Length > 0, true, Theme.Chip, outline: true) && !blocked)
                Open(Menu.Era, eraRect, PartCatalog.Eras.Count + 1);
            if (Theme.Button(seriesRect, $"{PartCatalog.SeriesLabel(series)} ▾", series.Length > 0, true, Theme.Chip, outline: true) && !blocked)
                Open(Menu.Series, seriesRect, PartCatalog.SeriesList.Count);
            y += ChipH + 6f;

            var size = $"크기순 {(sort == PartSort.SizeDescending ? "▼" : "▲")}";
            var sw = Theme.WidthOf(size, Theme.Chip) + 2f;
            if (Theme.Button(new Rect(x, y, sw, ChipH), size, sort != PartSort.Usage, true, Theme.Chip, outline: true) && !blocked)
                sort = sort == PartSort.SizeAscending ? PartSort.SizeDescending : PartSort.SizeAscending;
            const string usage = "자주 쓰는 순";
            if (Theme.Button(new Rect(x + sw + 6f, y, Theme.WidthOf(usage, Theme.Chip) + 2f, ChipH), usage, sort == PartSort.Usage, true, Theme.Chip, outline: true) && !blocked)
                sort = PartSort.Usage;
            return y + ChipH + 10f;
        }

        void Select(string c)
        {
            category = c;
            scroll = Vector2.zero;
            menu = Menu.None;
        }

        void Open(Menu m, Rect below, int items)
        {
            if (menu == m) { menu = Menu.None; return; }
            menu = m;
            var area = Theme.Left;
            var width = Mathf.Max(below.width, 170f);
            var x = Mathf.Min(below.x, area.xMax - width - 4f);
            menuRect = new Rect(x, below.yMax + 4f, width, items * ItemH + 8f);
        }

        void DrawMenu()
        {
            if (menu == Menu.None) return;
            Theme.Window(menuRect);
            var y = menuRect.y + 4f;
            void Item(string label, bool on, System.Action pick)
            {
                if (Theme.Button(new Rect(menuRect.x + 4f, y, menuRect.width - 8f, ItemH - 2f), label, on)) { pick(); menu = Menu.None; }
                y += ItemH;
            }
            switch (menu)
            {
                case Menu.More:
                    foreach (var g in PartCatalog.Sections)
                        Item($"{PartCatalog.CategoryLabel(g)} {Theme.Hint($"({(totals.TryGetValue(g, out var n) ? n : 0)})")}", category == g, () => Select(g));
                    break;
                case Menu.Era:
                    foreach (var v in PartCatalog.Eras.Append("unknown")) Item(PartCatalog.EraLabel(v), era == v, () => { era = v; scroll = Vector2.zero; });
                    break;
                case Menu.Series:
                    foreach (var v in PartCatalog.SeriesList) Item(PartCatalog.SeriesLabel(v), series == v, () => { series = v; scroll = Vector2.zero; });
                    break;
            }
        }

        void DrawGrid(Rect view)
        {
            var e = Event.current;
            var contentW = view.width - 16f;
            var cardW = (contentW - Pad * 2 - Gap) * 0.5f;
            var height = 0f;
            foreach (var (g, list) in sections)
                height += SectionH + (collapsed.Contains(g) ? 0f : Mathf.Ceil(list.Count / 2f) * (CardH + Gap));

            // 터치 · 마우스로 끌어서 스크롤 (스크롤 막대는 빼고), 끈 뒤에는 카드를 누르지 않음
            if (e.type == EventType.MouseDown && view.Contains(e.mousePosition)) dragDistance = 0f;
            if (!blocked && e.type == EventType.MouseDrag && view.Contains(e.mousePosition) && e.mousePosition.x < view.xMax - 14f)
            {
                scroll.y = Mathf.Clamp(scroll.y - e.delta.y, 0f, Mathf.Max(0f, height - view.height));
                dragDistance += Mathf.Abs(e.delta.y);
                e.Use();
            }

            scroll = GUI.BeginScrollView(view, scroll, new Rect(0f, 0f, contentW, height), false, height > view.height, GUIStyle.none, GUI.skin.verticalScrollbar);
            var y = 0f;
            foreach (var (g, list) in sections)
            {
                var open = !collapsed.Contains(g);
                var head = new Rect(Pad - 4f, y + 1f, contentW - Pad, SectionH - 2f);
                var text = $"{Theme.Hint(open ? "▽" : "▷")} {PartCatalog.CategoryLabel(g)} {Theme.Hint($"({list.Count})")}";
                if (Theme.Button(head, text, false, true, Theme.Caption) && !blocked && dragDistance < 6f)
                {
                    if (!collapsed.Remove(g)) collapsed.Add(g);
                }
                y += SectionH;
                if (!open) continue;
                // 보이는 줄만 그림 (부품이 수천 개)
                var rows = Mathf.CeilToInt(list.Count / 2f);
                var first = Mathf.Max(0, Mathf.FloorToInt((scroll.y - y) / (CardH + Gap)));
                var last = Mathf.Min(rows - 1, Mathf.FloorToInt((scroll.y + view.height - y) / (CardH + Gap)));
                for (var row = first; row <= last; row++)
                    for (var c = 0; c < 2 && row * 2 + c < list.Count; c++)
                        DrawCard(new Rect(Pad + c * (cardW + Gap), y + row * (CardH + Gap), cardW, CardH), list[row * 2 + c]);
                y += rows * (CardH + Gap);
            }
            GUI.EndScrollView();
        }

        void DrawCard(Rect r, PartDef p)
        {
            var selected = ReferenceEquals(p, edit.CurrentPart);
            var hover = !blocked && r.Contains(Event.current.mousePosition);
            var fill = selected ? Color.Lerp(Theme.Card, Theme.Accent, 0.18f) : hover ? Theme.CardHover : Theme.Card;
            Theme.Fill(r, fill, 7f);
            Theme.Frame(r, selected ? Theme.Accent : Theme.Border, selected ? 2f : 1f, 7f);
            // 긴 이름 (LDraw 부품) 은 두 줄까지, 그만큼 그림을 줄임
            var label = PartCatalog.CardLabel(p);
            var lines = Theme.WidthOf(label, Theme.Small) > r.width - 30f ? 2 : 1;
            var labelH = lines * 13f + 4f;
            GUI.Label(new Rect(r.x + 8f, r.y + 3f, r.width - 30f, labelH), label, lines == 1 ? Theme.Small : Wrapped);
            var thumb = thumbs.Get(p);
            if (thumb != null) GUI.DrawTexture(new Rect(r.x + 10f, r.y + 2f + labelH, r.width - 20f, r.height - 6f - labelH), thumb, ScaleMode.ScaleToFit, true);

            var fav = PartPrefs.Favorites.Contains(p.Id);
            var star = new Rect(r.xMax - 24f, r.y + 2f, 22f, 20f);
            if (GUI.Button(star, fav ? "<color=#F59E0B>★</color>" : Theme.Hint("☆"), Theme.Icon) && dragDistance < 6f && !blocked) PartPrefs.ToggleFavorite(p.Id);
            if (hover) Hover = Describe(p);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none) && dragDistance < 6f && !blocked)
            {
                edit.CurrentPart = p;
                edit.Mode = EditMode.Place;
            }
        }

        static GUIStyle? wrapped;
        static GUIStyle Wrapped => wrapped ??= new GUIStyle(Theme.Small) { wordWrap = true, clipping = TextClipping.Clip, alignment = TextAnchor.UpperLeft };

        /// <summary>상태 줄: 이름 · 크기 · 처음 나온 해 · 시리즈 (LDraw 부품은 번호도)</summary>
        static string Describe(PartDef p)
        {
            var parts = new List<string> { PartCatalog.Label(p) };
            if (p.Type == "figure") parts.Add("피규어 · 갤러리에 등록 · 2×1");
            else if (p.Type == "ldraw") parts.Add($"{p.W}×{p.D}" + (p.LDraw is { } f ? $" · {f.Replace(".dat", "")}" : ""));
            else if (p.Name.Length > 0) parts.Add(p.Name);
            if (p.Year > 0) parts.Add($"{p.Year}년~");
            if (p.Series.Count > 0) parts.Add(string.Join("·", p.Series.Select(Core.Taxonomy.PartTaxonomy.SeriesLabel)));
            if (p.Exclusive != null) parts.Add($"{p.Exclusive} 전용");
            return string.Join(" · ", parts);
        }
    }
}
