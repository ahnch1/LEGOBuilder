#nullable enable
using System.Collections.Generic;
using System.Linq;
using LEGOBuilder.App.Render;
using LEGOBuilder.Core.Colors;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 색 팔레트 (M3, 임시 IMGUI): 화면 아래. 분류 탭(자주 쓰는 색 · 반투명 · 금속/펄 · 기타 · 전체, LDraw 색상표 기준),
    /// 최근 쓴 색, 불투명도 슬라이더 (1 미만이면 반투명 블록). 색 이름은 마우스를 올리면 정보 줄에 보임.
    /// </summary>
    public sealed class ColorPanel : MonoBehaviour
    {
        const float Swatch = 26f, Gap = 2f, RowH = 28f, InfoH = 30f, MaxRows = 3;

        static readonly string[] TabLabels = { "자주 쓰는 색", "반투명", "금속 · 펄", "기타", "전체" };

        EditController edit = null!;
        List<LegoColor>[] tabs = new List<LegoColor>[0];
        int tab;
        Vector2 scroll;
        readonly List<Rect> screenRects = new List<Rect>();
        GUIStyle? button, selected, label;
        float scale = 1f;

        /// <summary>패널 윗변 (GUI 좌표, 배율 적용 전) — 부품 목록이 이 위까지</summary>
        public float Top { get; private set; } = 9999f;

        /// <summary>마우스가 올라간 색 이름 (정보 줄에 표시)</summary>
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

        public bool Contains(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            foreach (var r in screenRects) if (r.Contains(p)) return true;
            return false;
        }

        void OnGUI()
        {
            if (edit == null || !View.Ui.EditVisible) { screenRects.Clear(); Hover = ""; return; }
            scale = Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 120f, 1f, 4f) : 1f;
            button ??= new GUIStyle(GUI.skin.button) { fontSize = 13, normal = { textColor = Color.white }, hover = { textColor = Color.white } };
            selected ??= new GUIStyle(button) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.2f) }, hover = { textColor = new Color(1f, 0.85f, 0.2f) } };
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = new Color(0.1f, 0.1f, 0.15f) } };
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            screenRects.Clear();
            Hover = "";
            var (sw, sh) = (Screen.width / scale, Screen.height / scale);

            var colors = tabs[tab];
            var perRow = Mathf.Max(1, Mathf.FloorToInt((sw - 32f) / (Swatch + Gap)));
            var rows = Mathf.CeilToInt(colors.Count / (float)perRow);
            var visibleRows = Mathf.Min(rows, MaxRows);
            var gridH = visibleRows * (Swatch + Gap);
            var gridTop = sh - InfoH - gridH;
            var barTop = gridTop - RowH - Gap;
            Top = barTop;

            // 탭 · 최근 색 · 불투명도
            var x = 8f;
            for (var i = 0; i < TabLabels.Length; i++)
            {
                var w = 18f + TabLabels[i].Length * 11f;
                var r = new Rect(x, barTop, w, RowH - 2f);
                Register(r);
                if (GUI.Button(r, TabLabels[i], i == tab ? selected : button)) { tab = i; scroll = Vector2.zero; }
                x += w + Gap;
            }
            x += 12f;
            GUI.Label(new Rect(x, barTop + 4f, 40f, 22f), "최근", label);
            x += 34f;
            foreach (var c in edit.Recent.Items)
            {
                DrawSwatch(new Rect(x, barTop + 1f, Swatch - 2f, Swatch - 2f), c, exact: true);
                x += Swatch + Gap;
            }
            x = Mathf.Max(x + 12f, sw - 250f);
            GUI.Label(new Rect(x, barTop + 4f, 110f, 22f), $"불투명도 {Mathf.RoundToInt(edit.CurrentColor.A * 100)}%", label);
            var slider = new Rect(x + 108f, barTop + 9f, 130f, 16f);
            Register(new Rect(slider.x - 4f, barTop, slider.width + 8f, RowH));
            var a = GUI.HorizontalSlider(slider, edit.CurrentColor.A, 0.1f, 1f);
            if (Mathf.Abs(a - edit.CurrentColor.A) > 0.001f) edit.Opacity = a > 0.98f ? 1f : a;

            // 색 칸 (줄이 많으면 스크롤)
            var view = new Rect(8f, gridTop, sw - 16f, gridH);
            Register(view);
            var content = new Rect(0, 0, view.width - (rows > visibleRows ? 18f : 0f), rows * (Swatch + Gap));
            scroll = GUI.BeginScrollView(view, scroll, content);
            for (var i = 0; i < colors.Count; i++)
                DrawSwatch(new Rect((i % perRow) * (Swatch + Gap), (i / perRow) * (Swatch + Gap), Swatch, Swatch), colors[i], exact: false, register: false);
            GUI.EndScrollView();
        }

        /// <summary>색 칸. exact = 투명도까지 같아야 선택 표시 (최근 색)</summary>
        void DrawSwatch(Rect r, LegoColor c, bool exact, bool register = true)
        {
            if (register) Register(r);
            var cur = edit.CurrentColor;
            var isSelected = exact ? c == cur : c.Code == cur.Code && c.Name == cur.Name;
            if (isSelected) GUI.DrawTexture(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, Color.black, 0, 0);
            var opaque = MeshConvert.ToUnity(c);
            opaque.a = 1f;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, opaque, 0, 0);
            if (c.IsTransparent) // 반투명 표시: 오른쪽 아래 작은 흰 칸, 금속 · 펄은 위쪽 흰 줄
                GUI.DrawTexture(new Rect(r.xMax - 9f, r.yMax - 9f, 7f, 7f), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(1f, 1f, 1f, 0.9f), 0, 0);
            else if (c.Finish is ColorFinish.Chrome or ColorFinish.Metal or ColorFinish.Pearl)
                GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, 3f), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(1f, 1f, 1f, 0.7f), 0, 0);
            if (r.Contains(Event.current.mousePosition)) Hover = Describe(c);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) edit.CurrentColor = c;
        }

        public static string Describe(LegoColor c) =>
            $"{c.Name}{(c.Code >= 0 ? $" (LDraw {c.Code})" : "")}{(c.IsTransparent ? $" · 불투명도 {Mathf.RoundToInt(c.A * 100)}%" : "")}";

        void Register(Rect r) => screenRects.Add(new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale));
    }
}
