#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 툴바 왼쪽 위 ≡ 메뉴: 모델 이름 · 파일/프로젝트 (새로 · 샘플 · 열기 · 저장 · 가져오기/내보내기 · 피규어) · 보기 설정.
    /// 감상 모드에서는 보기 설정만. 항목을 누르거나 바깥을 누르거나 Esc 면 닫힘.
    /// </summary>
    public sealed partial class ViewerHud
    {
        const float MenuW = 240f, MenuRowH = 30f, MenuHeaderH = 30f, MenuSepH = 9f;

        /// <summary>≡ 메뉴가 열려 있는지 (명령줄 -lbMenu 로도 염)</summary>
        public bool MenuOpen { get; set; }

        GUIStyle? menuKey;

        /// <summary>메뉴 줄 하나: Act 가 null 이면 구분선</summary>
        readonly struct MenuRow
        {
            public readonly string Icon, Label, Key;
            public readonly Action? Act;
            public readonly bool On;
            public MenuRow(string icon, string label, string key, Action? act, bool on = false) => (Icon, Label, Key, Act, On) = (icon, label, key, act, on);
            public static readonly MenuRow Line = new MenuRow("", "", "", null);
        }

        List<MenuRow> MenuRows()
        {
            var rows = new List<MenuRow>();
            if (!Ui.Showcase && edit != null)
            {
                rows.Add(new MenuRow("＋", "새로 만들기", "", onNew));
                rows.Add(new MenuRow("▤", "샘플 열기", "", onSample));
                rows.Add(new MenuRow("↗", "열기", "", onOpen));
                rows.Add(new MenuRow("↓", "저장", "Ctrl+S", onSave));
                rows.Add(MenuRow.Line);
                rows.Add(new MenuRow("⇔", "가져오기 · 내보내기", "", onExchange));
                rows.Add(new MenuRow("☺", "피규어", "", onFigures));
                rows.Add(MenuRow.Line);
            }
            rows.Add(new MenuRow("◐", "보기 설정", "", () => panel.IsOpen = !panel.IsOpen, panel.IsOpen));
            return rows;
        }

        void DrawMenu(Rect button)
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { MenuOpen = false; e.Use(); return; }

            var rows = MenuRows();
            var h = MenuHeaderH + 6f;
            foreach (var row in rows) h += row.Act == null ? MenuSepH : MenuRowH;
            var area = new Rect(button.x, Theme.ToolbarH + 4f, MenuW, h);

            // 바깥 클릭 = 닫기만 (Contains 가 화면 전체를 막아 뷰포트에도 전달되지 않음)
            if (e.type == EventType.MouseDown && !area.Contains(e.mousePosition) && !button.Contains(e.mousePosition))
            {
                MenuOpen = false;
                e.Use();
                return;
            }

            Theme.Fill(area, Theme.Panel, 8f); // 불투명 (아래 브릭 패널이 비치지 않게)
            Theme.Window(area);
            var name = title();
            GUI.Label(new Rect(area.x + 12f, area.y + 6f, area.width - 24f, 20f), name.Length > 0 ? name : "LEGOBuilder", Theme.Muted);
            menuKey ??= new GUIStyle(Theme.Muted) { alignment = TextAnchor.MiddleRight };

            var y = area.y + MenuHeaderH;
            foreach (var row in rows)
            {
                if (row.Act == null)
                {
                    Theme.Fill(new Rect(area.x + 10f, y + MenuSepH * 0.5f, area.width - 20f, 1f), Theme.Border);
                    y += MenuSepH;
                    continue;
                }
                var r = new Rect(area.x + 4f, y, area.width - 8f, MenuRowH - 2f);
                var clicked = Theme.Button(r, $"{Theme.Hint(row.Icon)}  {row.Label}", row.On);
                if (row.Key.Length > 0) GUI.Label(new Rect(r.x, r.y, r.width - 10f, r.height), row.Key, menuKey);
                if (clicked)
                {
                    MenuOpen = false;
                    row.Act();
                }
                y += MenuRowH;
            }

            // 메뉴 위 클릭 · 휠은 아래 패널(브릭 패널)로 가지 않게
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseUp || e.type == EventType.ScrollWheel) && area.Contains(e.mousePosition)) e.Use();
        }
    }
}
