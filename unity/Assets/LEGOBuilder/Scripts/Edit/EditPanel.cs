#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using LEGOBuilder.App.Render;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Parts;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 편집 패널 (M2 임시: IMGUI). 모드(보기 · 놓기 · 칠하기 · 지우기) · 회전 · 새로/샘플,
    /// 왼쪽 부품 목록(종류별), 아래 색 팔레트. 정식 UI 는 나중에 UI Toolkit 으로.
    /// </summary>
    public sealed class EditPanel : MonoBehaviour
    {
        static readonly (EditMode Mode, string Label)[] Modes =
            { (EditMode.View, "보기 V"), (EditMode.Place, "놓기 B"), (EditMode.Paint, "칠하기 C"), (EditMode.Erase, "지우기 X") };

        const float Top = 80f, Gap = 4f, H = 32f, ListW = 150f, Swatch = 28f;

        EditController edit = null!;
        IReadOnlyList<(string Kind, List<PartDef> Parts)> groups = Array.Empty<(string, List<PartDef>)>();
        IReadOnlyList<LegoColor> colors = Array.Empty<LegoColor>();
        Action onNew = () => { }, onSample = () => { };
        readonly List<Rect> screenRects = new List<Rect>();
        Vector2 scroll;
        GUIStyle? button, selected, header;
        float scale = 1f;

        public void Init(EditController edit, IEnumerable<PartDef> parts, Action onNew, Action onSample)
        {
            this.edit = edit;
            this.onNew = onNew;
            this.onSample = onSample;
            var order = new[] { "brick", "plate", "tile" };
            groups = parts
                .GroupBy(p => p.Type)
                .OrderBy(g => Array.IndexOf(order, g.Key) is var i && i >= 0 ? i : 99)
                .Select(g => (EditController.PartLabel(g.First()).Split(' ')[0], g.OrderBy(p => p.W).ThenBy(p => p.D).ToList()))
                .ToList();
            colors = Palette.All.ToList();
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
            if (edit == null) return;
            scale = Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 120f, 1f, 4f) : 1f;
            button ??= new GUIStyle(GUI.skin.button) { fontSize = 14, normal = { textColor = Color.white }, hover = { textColor = Color.white } };
            selected ??= new GUIStyle(button) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.2f) }, hover = { textColor = new Color(1f, 0.85f, 0.2f) } };
            header ??= new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.15f, 0.15f, 0.2f) } };
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            screenRects.Clear();
            var (sw, sh) = (Screen.width / scale, Screen.height / scale);

            // 모드 · 회전 · 새로/샘플 (세 번째 줄)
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
            x += 36f + Gap * 3;
            if (Button(new Rect(x, Top, 56f, H), "새로")) onNew();
            x += 56f + Gap;
            if (Button(new Rect(x, Top, 56f, H), "샘플")) onSample();

            // 아래 색 팔레트 (화면 폭에 맞춰 줄바꿈), 그 아래 줄은 ViewerHud 의 정보 줄
            var perRow = Mathf.Max(1, Mathf.FloorToInt((sw - 16f) / (Swatch + 2f)));
            var rows = Mathf.CeilToInt(colors.Count / (float)perRow);
            var paletteTop = sh - 32f - rows * (Swatch + 2f);
            for (var i = 0; i < colors.Count; i++)
            {
                var r = new Rect(8f + (i % perRow) * (Swatch + 2f), paletteTop + (i / perRow) * (Swatch + 2f), Swatch, Swatch);
                DrawSwatch(r, colors[i]);
            }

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

        void DrawSwatch(Rect r, LegoColor c)
        {
            Register(r);
            var isSelected = c == edit.CurrentColor;
            if (isSelected) GUI.DrawTexture(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, Color.black, 0, 0);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, MeshConvert.ToUnity(c), 0, 0);
            if (c.IsTransparent) GUI.DrawTexture(new Rect(r.x + 4f, r.y + 4f, 8f, 8f), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, Color.white, 0, 0);
            if (GUI.Button(r, new GUIContent("", c.Name), GUIStyle.none)) edit.CurrentColor = c;
        }

        bool Button(Rect r, string text, bool isSelected = false)
        {
            Register(r);
            return GUI.Button(r, text, isSelected ? selected : button);
        }

        void Register(Rect r) => screenRects.Add(new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale));
    }
}
