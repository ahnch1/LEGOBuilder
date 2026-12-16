#nullable enable
using System;
using System.Collections.Generic;
using LEGOBuilder.App.Edit;
using LEGOBuilder.Core.View;
using UnityEngine;

namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 상단 그룹 툴바 (새 UI 3.1): 카메라/뷰 · 작업 모드 · 파일/프로젝트 · 도구 네 그룹을 카드로, 아이콘 + 글자 + 흐린 단축키.
    /// 창이 좁으면 그룹이 다음 줄로. 오른쪽 끝에 앱 · 모델 이름.
    /// 뷰포트 오른쪽 아래에 반투명 상태 줄 (새 UI 3.3). 감상 모드에서는 카메라 · 작업 모드 그룹만.
    /// </summary>
    public sealed class ViewerHud : MonoBehaviour
    {
        /// <summary>툴바 버튼 하나: 글자 (리치 텍스트) · 강조 · 사용 가능 · 동작</summary>
        readonly struct Item
        {
            public readonly string Text;
            public readonly bool On, Enabled;
            public readonly Action Act;
            public Item(string text, Action act, bool on = false, bool enabled = true) => (Text, Act, On, Enabled) = (text, act, on, enabled);
        }

        const float RowH = 26f, Pad = 8f, CaptionH = 18f, GroupGap = 8f, ItemGap = 2f;

        static readonly (ViewPreset Preset, string Icon)[] Presets =
        {
            (ViewPreset.Iso, "◈"), (ViewPreset.Front, "□"), (ViewPreset.Back, "■"), (ViewPreset.Left, "◁"),
            (ViewPreset.Right, "▷"), (ViewPreset.Top, "△"), (ViewPreset.Bottom, "▽"),
        };

        CameraRig rig = null!;
        ViewOptions options = null!;
        ViewPanel panel = null!;
        EditController edit = null!;
        Func<string> title = () => "", info = () => "";
        Action onNew = () => { }, onSample = () => { }, onOpen = () => { }, onSave = () => { }, onExchange = () => { }, onFigures = () => { };
        GUIStyle? status;

        public void Init(CameraRig rig, ViewOptions options, ViewPanel panel, EditController edit, Func<string> title, Func<string> info,
            Action onNew, Action onSample, Action onOpen, Action onSave, Action onExchange, Action onFigures)
        {
            (this.rig, this.options, this.panel, this.edit, this.title, this.info) = (rig, options, panel, edit, title, info);
            (this.onNew, this.onSample, this.onOpen, this.onSave, this.onExchange, this.onFigures) = (onNew, onSample, onOpen, onSave, onExchange, onFigures);
        }

        /// <summary>입력 위치(아래가 0인 화면 좌표)가 툴바 위인지</summary>
        public bool Contains(Vector2 screenPos) => rig != null && !Ui.Hidden && Theme.Hit(new Rect(0f, 0f, Theme.Width, Theme.ToolbarH), screenPos);

        void OnGUI()
        {
            if (rig == null || Ui.Hidden) return;
            Theme.Begin();
            var groups = Groups();
            var sw = Theme.Width;

            // 그룹 배치 (넘치면 다음 줄)
            var layout = new List<(Rect Box, int Index)>();
            float x = Pad, y = Pad, lineH = 0f;
            for (var i = 0; i < groups.Count; i++)
            {
                var size = Measure(groups[i].Rows);
                if (x > Pad && x + size.x > sw - Pad) { x = Pad; y += lineH + GroupGap; lineH = 0f; }
                layout.Add((new Rect(x, y, size.x, size.y), i));
                x += size.x + GroupGap;
                lineH = Mathf.Max(lineH, size.y);
            }
            Theme.ToolbarH = y + lineH + Pad;

            Theme.Fill(new Rect(0f, 0f, sw, Theme.ToolbarH), Theme.Panel);
            Theme.Fill(new Rect(0f, Theme.ToolbarH - 1f, sw, 1f), Theme.Border);
            foreach (var (box, i) in layout) DrawGroup(box, groups[i].Caption, groups[i].Rows);

            // 오른쪽 끝: 앱 · 모델 이름 (자리가 있으면)
            var name = title();
            var nameW = Theme.WidthOf(name, Theme.Muted);
            var lastRight = 0f;
            foreach (var (box, _) in layout) if (box.y < Pad + 1f) lastRight = Mathf.Max(lastRight, box.xMax);
            if (lastRight + nameW + Pad * 3 < sw) GUI.Label(new Rect(sw - nameW - Pad * 2, Pad, nameW + 4f, 20f), name, Theme.Muted);

            DrawStatus();
        }

        List<(string Caption, List<List<Item>> Rows)> Groups()
        {
            var camera = new List<List<Item>> { new List<Item>(), new List<Item>() };
            for (var i = 0; i < Presets.Length; i++)
            {
                var (preset, icon) = Presets[i];
                camera[i < 4 ? 0 : 1].Add(new Item($"{Theme.Hint(icon)} {ViewMath.Label(preset)}", () => rig.SetPreset(preset)));
            }
            camera.Add(new List<Item>
            {
                new Item($"{Theme.Hint("▣")} 전체 보기", rig.Fit),
                new Item($"{Theme.Hint("↔")} {(rig.Orthographic ? "직교→원근" : "원근→직교")}", rig.ToggleProjection, rig.Orthographic),
            });
            var work = new List<List<Item>>
            {
                new List<Item> { new Item($"{Theme.Hint("▶")} {(Ui.Showcase ? "편집으로" : "감상 모드")} {Theme.Hint("(H)")}", () => options.SetShowcase(!Ui.Showcase), Ui.Showcase) },
                new List<Item> { new Item($"{Theme.Hint("◎")} 턴테이블 {Theme.Hint("(T)")}", () => options.SetTurntable(!options.Turntable), options.Turntable) },
                new List<Item>
                {
                    new Item($"{Theme.Hint("◉")} 스크린샷 {Theme.Hint("(K)")}", () => options.TakeScreenshot()),
                    new Item($"{Theme.Hint("≡")} 설정", () => panel.IsOpen = !panel.IsOpen, panel.IsOpen),
                },
            };
            var result = new List<(string, List<List<Item>>)> { ("카메라/뷰", camera), ("작업 모드", work) };
            if (Ui.Showcase || edit == null) return result;

            var editor = edit.Editor;
            result.Add(("파일/프로젝트", new List<List<Item>>
            {
                new List<Item> { new Item($"{Theme.Hint("＋")} 새로", onNew), new Item($"{Theme.Hint("▤")} 샘플", onSample), new Item($"{Theme.Hint("↗")} 열기", onOpen) },
                new List<Item> { new Item($"{Theme.Hint("↓")} 저장", onSave), new Item($"{Theme.Hint("⇔")} 가져오기 · 내보내기", onExchange), new Item($"{Theme.Hint("☺")} 피규어", onFigures) },
                new List<Item> { new Item($"{Theme.Hint("←")} 되돌리기 {Theme.Hint(editor.UndoCount.ToString())}", edit.Undo, false, editor.CanUndo), new Item($"{Theme.Hint("→")} 다시 하기 {Theme.Hint(editor.RedoCount.ToString())}", edit.Redo, false, editor.CanRedo) },
            }));
            result.Add(("도구", new List<List<Item>>
            {
                new List<Item> { Mode(EditMode.View, "○", "보기", "V"), Mode(EditMode.Place, "■", "놓기", "B") },
                new List<Item> { Mode(EditMode.Paint, "◆", "칠하기", "C"), Mode(EditMode.Erase, "×", "지우기", "X") },
                new List<Item>
                {
                    Mode(EditMode.Joint, "∠", "관절", "J"), Mode(EditMode.Select, "□", "선택", "S"),
                    new Item("−", () => edit.Rotate(-1)),
                    new Item($"{Theme.Hint("⊙")} 회전 {edit.Rotation * 45}°", () => edit.Rotate(1)),
                    new Item("+", () => edit.Rotate(1)),
                },
            }));
            return result;
        }

        Item Mode(EditMode mode, string icon, string label, string key) =>
            new Item($"{Theme.Hint(icon)} {label} {Theme.Hint($"({key})")}", () => edit.Mode = mode, edit.Mode == mode);

        static float ItemW(Item item) => Theme.WidthOf(item.Text, Theme.Tool) + 2f;

        static Vector2 Measure(List<List<Item>> rows)
        {
            var w = 0f;
            foreach (var row in rows)
            {
                var rw = 0f;
                foreach (var item in row) rw += ItemW(item) + ItemGap;
                w = Mathf.Max(w, rw);
            }
            return new Vector2(w + Pad * 2 - ItemGap, CaptionH + rows.Count * RowH + Pad * 1.5f);
        }

        static void DrawGroup(Rect box, string caption, List<List<Item>> rows)
        {
            Theme.Fill(box, Theme.Card, 7f);
            Theme.Frame(box, Theme.Border, 1f, 7f);
            GUI.Label(new Rect(box.x + Pad + 2f, box.y + 5f, box.width, CaptionH), caption, Theme.Caption);
            var y = box.y + CaptionH + Pad * 0.5f;
            foreach (var row in rows)
            {
                var x = box.x + Pad;
                foreach (var item in row)
                {
                    var w = ItemW(item);
                    if (Theme.Button(new Rect(x, y, w, RowH - 2f), item.Text, item.On, item.Enabled)) item.Act();
                    x += w + ItemGap;
                }
                y += RowH;
            }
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
