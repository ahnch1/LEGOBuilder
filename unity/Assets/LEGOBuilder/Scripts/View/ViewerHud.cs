#nullable enable
using System;
using System.Collections.Generic;
using LEGOBuilder.App.Edit;
using LEGOBuilder.Core.View;
using UnityEngine;

namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 상단 한 줄 툴바: 왼쪽 ≡ 메뉴 (파일/프로젝트 · 설정, ViewerHud.Menu.cs) → 도구 (왼쪽부터) … 작업 모드 · 카메라/뷰 (오른쪽 정렬).
    /// 자리가 모자라면 단축키 → 글자 순으로 빼서 아이콘만 (마우스를 올리면 이름 풍선). 아이콘만으로도 넘치면 오른쪽 묶음이 둘째 줄로.
    /// 뷰포트 오른쪽 아래에 반투명 상태 줄. 감상 모드에서는 도구 없이 메뉴 · 작업 모드 · 카메라만.
    /// </summary>
    public sealed partial class ViewerHud : MonoBehaviour
    {
        /// <summary>툴바 버튼 하나: 아이콘 · 이름 · 단축키 · 아이콘만일 때 글자 · 강조 · 사용 가능 · 동작</summary>
        readonly struct Item
        {
            public readonly string Icon, Label, Key, Short;
            public readonly bool On, Enabled;
            public readonly Action Act;

            public Item(string icon, string label, string key, Action act, bool on = false, bool enabled = true, string? shortText = null) =>
                (Icon, Label, Key, Act, On, Enabled, Short) = (icon, label, key, act, on, enabled, shortText ?? icon);

            /// <summary>0 = 아이콘 + 이름 + 단축키, 1 = 아이콘 + 이름, 2 = 아이콘만</summary>
            public string Text(int level)
            {
                if (Label.Length == 0 || level >= 2) return Short;
                var s = $"{Theme.Hint(Icon)} {Label}";
                return level == 0 && Key.Length > 0 ? $"{s} {Theme.Hint($"({Key})")}" : s;
            }

            public string Tip => Key.Length > 0 ? $"{Label} ({Key})" : Label;
        }

        const float BarPad = 6f, RowH = 28f, Pad = 8f, GroupGap = 14f, ItemGap = 2f, MenuButtonW = 34f, IconW = 30f;

        /// <summary>도구 · 작업 모드 · 카메라 단계 (앞에서부터 해 보고 들어가는 첫 단계)</summary>
        static readonly (int Tools, int Work, int Camera)[] Levels = { (0, 0, 0), (1, 1, 0), (1, 1, 2), (1, 2, 2), (2, 2, 2) };

        static readonly (ViewPreset Preset, string Icon)[] Presets =
        {
            (ViewPreset.Iso, "◈"), (ViewPreset.Front, "□"), (ViewPreset.Back, "■"), (ViewPreset.Left, "◁"),
            (ViewPreset.Right, "▷"), (ViewPreset.Top, "▲"), (ViewPreset.Bottom, "▼"),
        };

        CameraRig rig = null!;
        ViewOptions options = null!;
        ViewPanel panel = null!;
        EditController edit = null!;
        Func<string> title = () => "", info = () => "";
        Action onNew = () => { }, onSample = () => { }, onOpen = () => { }, onSave = () => { }, onExchange = () => { }, onFigures = () => { };
        GUIStyle? status, tipStyle;
        string? tip;
        Rect tipAt;

        public void Init(CameraRig rig, ViewOptions options, ViewPanel panel, EditController edit, Func<string> title, Func<string> info,
            Action onNew, Action onSample, Action onOpen, Action onSave, Action onExchange, Action onFigures)
        {
            (this.rig, this.options, this.panel, this.edit, this.title, this.info) = (rig, options, panel, edit, title, info);
            (this.onNew, this.onSample, this.onOpen, this.onSave, this.onExchange, this.onFigures) = (onNew, onSample, onOpen, onSave, onExchange, onFigures);
        }

        /// <summary>입력 위치(아래가 0인 화면 좌표)가 툴바 위인지. 메뉴가 열려 있으면 화면 전체 (바깥 클릭 = 메뉴 닫기만)</summary>
        public bool Contains(Vector2 screenPos) =>
            rig != null && !Ui.Hidden && (MenuOpen || Theme.Hit(new Rect(0f, 0f, Theme.Width, Theme.ToolbarH), screenPos));

        void OnGUI()
        {
            if (rig == null || Ui.Hidden) return;
            Theme.Begin();
            GUI.depth = -5; // 메뉴가 브릭 패널 위에
            var sw = Theme.Width;
            var tools = Ui.Showcase || edit == null ? new List<Item>() : Tools();
            var work = Work();
            var camera = Camera();

            // 단계 고르기: 한 줄에 들어가는 첫 단계
            var leftStart = BarPad + MenuButtonW + GroupGap;
            var avail = sw - leftStart - Pad;
            var level = Levels[Levels.Length - 1];
            var fits = false;
            foreach (var l in Levels)
            {
                if (RowWidth(tools, l.Tools) + GroupGap + RowWidth(work, l.Work) + GroupGap + RowWidth(camera, l.Camera) > avail) continue;
                (level, fits) = (l, true);
                break;
            }
            var rightW = RowWidth(work, level.Work) + GroupGap + RowWidth(camera, level.Camera);
            var rightY = fits ? BarPad : BarPad + RowH + BarPad;
            Theme.ToolbarH = rightY + RowH + BarPad;

            Theme.Fill(new Rect(0f, 0f, sw, Theme.ToolbarH), Theme.Panel);
            Theme.Fill(new Rect(0f, Theme.ToolbarH - 1f, sw, 1f), Theme.Border);
            tip = null;

            var menuButton = new Rect(BarPad, BarPad, MenuButtonW, RowH);
            if (Theme.Button(menuButton, "≡", MenuOpen, style: Theme.Icon)) MenuOpen = !MenuOpen;
            if (!MenuOpen && menuButton.Contains(Event.current.mousePosition)) (tip, tipAt) = ("메뉴: 파일 · 프로젝트 · 설정", menuButton);
            Separator(leftStart - GroupGap * 0.5f);

            var leftEnd = DrawRow(tools, level.Tools, leftStart, BarPad);
            var rightX = sw - Pad - rightW;
            var workEnd = DrawRow(work, level.Work, rightX, rightY);
            Separator(workEnd + GroupGap * 0.5f - ItemGap, rightY);
            DrawRow(camera, level.Camera, workEnd + GroupGap - ItemGap, rightY);

            // 가운데 빈자리: 모델 이름 (자리가 있으면)
            var name = title();
            var nameW = Theme.WidthOf(name, Theme.Muted);
            var gapL = leftEnd + GroupGap;
            var gapR = fits ? rightX - GroupGap : sw - Pad;
            if (gapR - gapL > nameW + 8f) GUI.Label(new Rect(gapL + (gapR - gapL - nameW) * 0.5f, BarPad + 4f, nameW + 4f, 20f), name, Theme.Muted);

            if (MenuOpen) DrawMenu(menuButton);
            else if (tip != null) DrawTip();
            DrawStatus();
        }

        List<Item> Tools()
        {
            var editor = edit.Editor;
            var deg = edit.Rotation * 45;
            return new List<Item>
            {
                Mode(EditMode.View, "○", "보기", "V"), Mode(EditMode.Place, "■", "놓기", "B"), Mode(EditMode.Paint, "◆", "칠하기", "C"),
                Mode(EditMode.Erase, "×", "지우기", "X"), Mode(EditMode.Joint, "∠", "관절", "J"), Mode(EditMode.Select, "⊡", "선택", "S"),
                new Item("−", "", "", () => edit.Rotate(-1)),
                new Item("⊙", $"회전 {deg}°", "R", () => edit.Rotate(1), shortText: $"⊙{deg}°"),
                new Item("+", "", "", () => edit.Rotate(1)),
                new Item("←", $"되돌리기 {Theme.Hint(editor.UndoCount.ToString())}", "Ctrl+Z", edit.Undo, false, editor.CanUndo),
                new Item("→", $"다시 하기 {Theme.Hint(editor.RedoCount.ToString())}", "Ctrl+Y", edit.Redo, false, editor.CanRedo),
            };
        }

        List<Item> Work() => new List<Item>
        {
            new Item("▶", Ui.Showcase ? "편집으로" : "감상 모드", "H", () => options.SetShowcase(!Ui.Showcase), Ui.Showcase),
            new Item("↺", "턴테이블", "T", () => options.SetTurntable(!options.Turntable), options.Turntable),
            new Item("⊙", "스크린샷", "K", () => options.TakeScreenshot()),
        };

        List<Item> Camera()
        {
            var list = new List<Item>();
            for (var i = 0; i < Presets.Length; i++)
            {
                var (preset, icon) = Presets[i];
                list.Add(new Item(icon, ViewMath.Label(preset), (i + 1).ToString(), () => rig.SetPreset(preset)));
            }
            list.Add(new Item("▣", "전체 보기", "F", rig.Fit));
            list.Add(new Item("↔", rig.Orthographic ? "직교" : "원근", "P", rig.ToggleProjection, rig.Orthographic));
            return list;
        }

        Item Mode(EditMode mode, string icon, string label, string key) => new Item(icon, label, key, () => edit.Mode = mode, edit.Mode == mode);

        /// <summary>아이콘만 보이는 버튼 글자 (기호가 작아 보이지 않게 조금 크게)</summary>
        static GUIStyle IconStyle => iconStyle ??= new GUIStyle(Theme.Icon) { fontSize = 17 };
        static GUIStyle? iconStyle;

        static float ItemW(Item item, int level) =>
            item.Label.Length == 0 || level >= 2 ? Mathf.Max(IconW, Theme.WidthOf(item.Short, IconStyle) + 10f) : Theme.WidthOf(item.Text(level), Theme.Tool) + 2f;

        static float RowWidth(List<Item> items, int level)
        {
            var w = 0f;
            foreach (var item in items) w += ItemW(item, level) + ItemGap;
            return w;
        }

        /// <summary>버튼 한 줄을 그리고 끝 x 를 돌려줌. 줄여 보이는 버튼에 마우스가 있으면 이름 풍선</summary>
        float DrawRow(List<Item> items, int level, float x, float y)
        {
            foreach (var item in items)
            {
                var w = ItemW(item, level);
                var r = new Rect(x, y, w, RowH);
                var compact = item.Label.Length == 0 || level >= 2;
                if (Theme.Button(r, item.Text(level), item.On, item.Enabled, compact ? IconStyle : null)) item.Act();
                if (level > 0 && item.Label.Length > 0 && r.Contains(Event.current.mousePosition)) (tip, tipAt) = (item.Tip, r);
                x += w + ItemGap;
            }
            return x;
        }

        static void Separator(float x, float y = BarPad) => Theme.Fill(new Rect(x, y + 5f, 1f, RowH - 10f), Theme.Border);

        /// <summary>줄여 보이는 버튼 아래 이름 풍선</summary>
        void DrawTip()
        {
            tipStyle ??= new GUIStyle(Theme.Small) { alignment = TextAnchor.MiddleCenter, richText = true };
            var text = tip!;
            var w = Theme.WidthOf(text, tipStyle) + 14f;
            var r = new Rect(Mathf.Clamp(tipAt.center.x - w * 0.5f, 4f, Theme.Width - w - 4f), tipAt.yMax + 6f, w, 22f);
            Theme.Fill(r, Theme.Card, 5f);
            Theme.Frame(r, Theme.Border, 1f, 5f);
            GUI.Label(r, text, tipStyle);
        }

        /// <summary>뷰포트 오른쪽 아래 반투명 상태 줄 (블록 수 · 지금 동작)</summary>
        void DrawStatus()
        {
            var text = info();
            if (text.Length == 0) return;
            status ??= new GUIStyle(Theme.Muted) { alignment = TextAnchor.LowerRight, normal = { textColor = new Color(Theme.TextColor.r, Theme.TextColor.g, Theme.TextColor.b, 0.75f) } };
            var vp = Theme.Viewport;
            var r = new Rect(vp.x + 12f, vp.yMax - 26f, vp.width - 24f - 40f, 20f); // 오른쪽 40 = 레이어 슬라이더 자리
            var size = status.CalcSize(new GUIContent(text));
            var bg = new Rect(Mathf.Max(r.x, r.xMax - size.x - 10f), r.y - 2f, Mathf.Min(r.width, size.x + 14f), 22f);
            Theme.Fill(bg, new Color(Theme.Bg.r, Theme.Bg.g, Theme.Bg.b, 0.55f), 5f);
            GUI.Label(new Rect(r.x, r.y, r.width - 2f, r.height), text, status);
        }
    }
}
