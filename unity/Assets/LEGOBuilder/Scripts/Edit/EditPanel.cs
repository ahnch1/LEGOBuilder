#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using LEGOBuilder.Core.Parts;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 편집 패널 (M2 임시: IMGUI). 모드(보기 · 놓기 · 칠하기 · 지우기 · 관절 · 선택) · 회전, 둘째 줄 새로 · 샘플 · 열기 · 저장 · 되돌리기 · 다시 하기 (M4),
    /// 오른쪽 레이어 슬라이더 (M4: 아래로 내리면 위층을 숨김),
    /// 왼쪽 부품 목록(종류별). 색 팔레트는 ColorPanel. 정식 UI 는 나중에 UI Toolkit 으로.
    /// </summary>
    public sealed class EditPanel : MonoBehaviour
    {
        static readonly (EditMode Mode, string Label)[] Modes =
            { (EditMode.View, "보기 V"), (EditMode.Place, "놓기 B"), (EditMode.Paint, "칠하기 C"), (EditMode.Erase, "지우기 X"), (EditMode.Joint, "관절 J"), (EditMode.Select, "선택 S") };

        const float Top = 80f, Gap = 4f, H = 32f, ListW = 150f;

        EditController edit = null!;
        IReadOnlyList<(string Kind, List<PartDef> Parts)> groups = Array.Empty<(string, List<PartDef>)>();
        ColorPanel colors = null!;
        Action onNew = () => { }, onSample = () => { }, onOpen = () => { }, onSave = () => { }, onExchange = () => { };
        readonly List<Rect> screenRects = new List<Rect>();
        Vector2 scroll;
        GUIStyle? button, selected, header;
        float scale = 1f;

        public void Init(EditController edit, ColorPanel colors, IEnumerable<PartDef> parts, Action onNew, Action onSample, Action onOpen, Action onSave, Action onExchange)
        {
            this.edit = edit;
            this.colors = colors;
            (this.onNew, this.onSample, this.onOpen, this.onSave, this.onExchange) = (onNew, onSample, onOpen, onSave, onExchange);
            var order = new[] { "brick", "plate", "tile", "special" };
            groups = parts
                .Where(p => p.Type != "placeholder")
                .GroupBy(p => p.Type)
                .OrderBy(g => Array.IndexOf(order, g.Key) is var i && i >= 0 ? i : 99)
                .Select(g => (g.Key == "special" ? "특수" : EditController.PartLabel(g.First()).Split(' ')[0],
                    g.Key == "special" ? g.ToList() : g.OrderBy(p => p.W).ThenBy(p => p.D).ToList()))
                .ToList();
        }

        /// <summary>입력 위치(아래가 0인 화면 좌표)가 패널 위인지</summary>
        public bool Contains(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            foreach (var r in screenRects) if (r.Contains(p)) return true;
            return false;
        }

        void OnGUI()
        {
            if (edit == null || !View.Ui.EditVisible) { screenRects.Clear(); return; }
            scale = Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 120f, 1f, 4f) : 1f;
            button ??= new GUIStyle(GUI.skin.button) { fontSize = 14, normal = { textColor = Color.white }, hover = { textColor = Color.white } };
            selected ??= new GUIStyle(button) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.2f) }, hover = { textColor = new Color(1f, 0.85f, 0.2f) } };
            header ??= new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.15f, 0.15f, 0.2f) } };
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            screenRects.Clear();

            // 파일 · 되돌리기 (둘째 줄, ViewerHud 의 전체 보기 · 원근 오른쪽)
            var fx = 230f;
            foreach (var (text, act, enabled) in new (string, Action, bool)[]
            {
                ("새로", onNew, true), ("샘플", onSample, true), ("열기", onOpen, true), ("저장", onSave, true), ("가져오기 · 내보내기", onExchange, true),
                ("되돌리기", edit.Undo, edit.Editor.CanUndo), ("다시 하기", edit.Redo, edit.Editor.CanRedo),
            })
            {
                var w = text.Length > 6 ? 150f : text.Length > 2 ? 76f : 52f;
                GUI.enabled = enabled;
                if (Button(new Rect(fx, Top - H - Gap, w, H), text)) act();
                GUI.enabled = true;
                fx += w + Gap;
            }

            // 모드 · 회전 (세 번째 줄)
            var x = 8f;
            foreach (var (mode, label) in Modes)
            {
                if (Button(new Rect(x, Top, 72f, H), label, edit.Mode == mode)) edit.Mode = mode;
                x += 72f + Gap;
            }
            x += Gap * 2;
            if (Button(new Rect(x, Top, 36f, H), "−")) edit.Rotate(-1);
            x += 36f + Gap;
            if (Button(new Rect(x, Top, 60f, H), $"회전 {edit.Rotation * 45}°")) edit.Rotate(1);
            x += 60f + Gap;
            if (Button(new Rect(x, Top, 36f, H), "+")) edit.Rotate(1);

            var paletteTop = Mathf.Min(colors.Top, Screen.height / scale - 60f);
            DrawLayerSlider(Top + H + Gap * 2, paletteTop - Gap * 2);

            // 왼쪽 부품 목록 (놓기 모드에서만)
            if (edit.Mode != EditMode.Place) return;
            var listTop = Top + H + Gap * 2;
            var view = new Rect(8f, listTop, ListW, Mathf.Max(H * 2, paletteTop - listTop - Gap * 2));
            var contentH = groups.Sum(g => 22f + g.Parts.Count * (H - 4f + 2f));
            Register(view);
            GUI.Box(view, GUIContent.none);
            scroll = GUI.BeginScrollView(view, scroll, new Rect(0, 0, ListW - 20f, contentH));
            var y = 0f;
            foreach (var (kind, parts) in groups)
            {
                GUI.Label(new Rect(6f, y + 2f, ListW, 20f), kind, header);
                y += 22f;
                foreach (var p in parts)
                {
                    var style = ReferenceEquals(p, edit.CurrentPart) ? selected : button;
                    if (GUI.Button(new Rect(4f, y, ListW - 28f, H - 4f), $"{p.W} × {p.D}", style)) edit.CurrentPart = p;
                    y += H - 4f + 2f;
                }
            }
            GUI.EndScrollView();
        }

        /// <summary>오른쪽 세로 레이어 슬라이더: 맨 위 = 전부 보기, 내리면 그 높이(플레이트) 이상에서 시작하는 블록을 숨김</summary>
        void DrawLayerSlider(float top, float bottom)
        {
            var editor = edit.Editor;
            var max = editor.TopLayer + 1;
            if (max <= 1 || bottom - top < 80f) return;
            var x = Screen.width / scale - 52f;
            var limit = editor.LayerLimit ?? max;
            GUI.Label(new Rect(x - 12f, top, 64f, 20f), limit >= max ? "층 전체" : $"층 {limit}", header);
            var r = new Rect(x + 12f, top + 24f, 20f, bottom - top - 24f);
            Register(new Rect(x - 12f, top, 64f, bottom - top));
            var v = Mathf.RoundToInt(GUI.VerticalSlider(r, limit, max, 0f));
            if (v != limit) editor.LayerLimit = v >= max ? (int?)null : v;
        }

        bool Button(Rect r, string text, bool isSelected = false)
        {
            Register(r);
            return GUI.Button(r, text, isSelected ? selected : button);
        }

        void Register(Rect r) => screenRects.Add(new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale));
    }
}
