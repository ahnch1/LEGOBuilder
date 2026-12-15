#nullable enable
using System;
using System.Collections.Generic;
using LEGOBuilder.Core.View;
using UnityEngine;

namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 보기 설정 창 (M5, 임시 IMGUI): 화면 버튼 "설정" 으로 열고 닫음.
    /// 조명 프리셋 · 해 방향/높이/세기 · 그림자 품질 · 바닥판 · 턴테이블 속도 · 바퀴 돌리기,
    /// 편집: 자유 모드 (공중에 뜬 블록 허용), PC: 창 크기 프리셋 · 전체 화면 (AppSettings 에 남음).
    /// </summary>
    public sealed class ViewPanel : MonoBehaviour
    {
        const float W = 300f, RowH = 30f;
        static readonly ShadowLevel[] Qualities = { ShadowLevel.Off, ShadowLevel.Low, ShadowLevel.Medium, ShadowLevel.High };

        ViewOptions options = null!;
        Rect area;
        GUIStyle? button, selected, label, small, smallSelected;
        float scale = 1f;

        public bool IsOpen { get; set; }

        public void Init(ViewOptions options) => this.options = options;

        public bool Contains(Vector2 screenPos)
        {
            if (!IsOpen || Ui.Hidden) return false;
            var p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            return new Rect(area.x * scale, area.y * scale, area.width * scale, area.height * scale).Contains(p);
        }

        void OnGUI()
        {
            if (options == null || !IsOpen || Ui.Hidden) return;
            scale = Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 120f, 1f, 4f) : 1f;
            button ??= new GUIStyle(GUI.skin.button) { fontSize = 13, normal = { textColor = Color.white }, hover = { textColor = Color.white } };
            selected ??= new GUIStyle(button) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.2f) }, hover = { textColor = new Color(1f, 0.85f, 0.2f) } };
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Color.white } };
            small ??= new GUIStyle(button) { fontSize = 11, padding = new RectOffset(2, 2, 2, 2) };
            smallSelected ??= new GUIStyle(selected) { fontSize = 11, padding = new RectOffset(2, 2, 2, 2) };
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            var sw = Screen.width / scale;
            area = new Rect(Mathf.Max(8f, sw - W - 70f), 44f, W, AppSettings.HasWindow ? 410f : 350f);
            GUI.Box(area, GUIContent.none);
            GUI.Box(area, GUIContent.none);
            var y = area.y + 8f;
            var x0 = area.x + 10f;
            var inner = W - 20f;

            Label(x0, y, "조명");
            Choices(x0 + 70f, y, inner - 70f, LightingPreset.All, p => p.Label, options.Preset, options.SetPreset);
            y += RowH;
            var yaw = Slider(x0, ref y, $"해 방향 {options.SunYawOffset:+0;-0;0}°", options.SunYawOffset, -180f, 180f);
            var pitch = Slider(x0, ref y, $"해 높이 {options.SunPitch:0}°", options.SunPitch, 5f, 90f);
            var intensity = Slider(x0, ref y, $"세기 {options.Intensity * 100:0}%", options.Intensity, 0.2f, 2.5f);
            if (yaw != options.SunYawOffset || pitch != options.SunPitch || intensity != options.Intensity)
                options.SetSun(yaw, pitch, intensity);

            Label(x0, y, "그림자");
            Choices(x0 + 70f, y, inner - 70f, Qualities, ShadowSettings.Label, options.Shadows, options.SetShadows);
            y += RowH;

            Label(x0, y, "바닥판");
            if (GUI.Button(new Rect(x0 + 70f, y, 80f, RowH - 4f), options.ShowBaseplate ? "보임" : "숨김", button)) options.SetBaseplate(!options.ShowBaseplate);
            y += RowH;

            Label(x0, y, "턴테이블");
            if (GUI.Button(new Rect(x0 + 70f, y, 80f, RowH - 4f), options.Turntable ? "켬" : "끔", options.Turntable ? selected : button)) options.SetTurntable(!options.Turntable);
            y += RowH;
            var speed = Slider(x0, ref y, $"속도 {options.TurntableSpeed:0}°/초", options.TurntableSpeed, 5f, 90f);
            if (Mathf.Abs(speed - options.TurntableSpeed) > 0.01f) options.SetTurntableSpeed(speed);

            Label(x0, y, "바퀴 돌리기");
            if (GUI.Button(new Rect(x0 + 70f, y, 80f, RowH - 4f), options.JointMotion ? "켬" : "끔", options.JointMotion ? selected : button)) options.JointMotion = !options.JointMotion;
            y += RowH;

            Label(x0, y, "자유 모드");
            var free = AppSettings.FreePlacement;
            if (GUI.Button(new Rect(x0 + 70f, y, 80f, RowH - 4f), free ? "켬" : "끔", free ? selected : button)) AppSettings.FreePlacement = !free;
            GUI.Label(new Rect(x0 + 156f, y + 4f, inner - 156f, 22f), free ? "공중에도 놓기" : "받침 있어야 놓기", label);
            y += RowH;

            if (AppSettings.HasWindow)
            {
                Label(x0, y, "창 크기 (F11 전체 화면)");
                y += RowH - 6f;
                var sizes = AppSettings.WindowSizes;
                var bw = (inner - sizes.Length * 3f) / (sizes.Length + 1);
                for (var i = 0; i < sizes.Length; i++)
                    if (GUI.Button(new Rect(x0 + i * (bw + 3f), y, bw, RowH - 4f), $"{sizes[i].x}×{sizes[i].y}", AppSettings.IsWindowSize(sizes[i]) ? smallSelected : small))
                        AppSettings.SetWindow(sizes[i]);
                if (GUI.Button(new Rect(x0 + sizes.Length * (bw + 3f), y, bw, RowH - 4f), "전체 화면", AppSettings.Fullscreen ? smallSelected : small))
                    AppSettings.ToggleFullscreen();
                y += RowH;
            }

            if (GUI.Button(new Rect(x0, y + 4f, inner, RowH - 4f), "닫기", button)) IsOpen = false;
        }

        void Label(float x, float y, string text) => GUI.Label(new Rect(x, y + 4f, Mathf.Max(80f, text.Length * 12f), 22f), text, label);

        float Slider(float x, ref float y, string text, float value, float min, float max)
        {
            GUI.Label(new Rect(x, y + 4f, 120f, 22f), text, label);
            var v = GUI.HorizontalSlider(new Rect(x + 125f, y + 10f, W - 20f - 125f, 16f), value, min, max);
            y += RowH - 4f;
            return v;
        }

        void Choices<T>(float x, float y, float width, IReadOnlyList<T> items, Func<T, string> text, T current, Action<T> pick)
        {
            var w = (width - (items.Count - 1) * 3f) / items.Count;
            for (var i = 0; i < items.Count; i++)
            {
                var isCur = EqualityComparer<T>.Default.Equals(items[i], current);
                if (GUI.Button(new Rect(x + i * (w + 3f), y, w, RowH - 4f), text(items[i]), isCur ? selected : button)) pick(items[i]);
            }
        }
    }
}
