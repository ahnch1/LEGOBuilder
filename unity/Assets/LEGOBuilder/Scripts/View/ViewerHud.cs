#nullable enable
using System;
using System.Collections.Generic;
using LEGOBuilder.Core.View;
using UnityEngine;

namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 화면 버튼 (M1 임시: IMGUI). 시점 프리셋 · 전체 보기 · 원근/직교 + 모델 정보,
    /// M5: 설정(보기 설정 창) · 감상 모드 · 턴테이블 · 스크린샷. 감상 모드에서는 편집 UI 가 숨고 이 버튼들과 정보 줄만.
    /// 정식 UI(UI Toolkit, PC 왼쪽 패널 · 폰 아래 시트)는 M2 이후 교체.
    /// </summary>
    public sealed class ViewerHud : MonoBehaviour
    {
        static readonly ViewPreset[] Presets =
            { ViewPreset.Iso, ViewPreset.Front, ViewPreset.Back, ViewPreset.Left, ViewPreset.Right, ViewPreset.Top, ViewPreset.Bottom };

        CameraRig rig = null!;
        Func<string> info = () => "";
        ViewOptions options = null!;
        ViewPanel panel = null!;
        readonly List<Rect> screenRects = new List<Rect>(); // 버튼 영역 (화면 픽셀, 위가 0)
        GUIStyle? button, selected, label;
        float scale = 1f;

        public void Init(CameraRig rig, Func<string> info, ViewOptions options, ViewPanel panel)
        {
            (this.rig, this.info, this.options, this.panel) = (rig, info, options, panel);
        }

        /// <summary>입력 위치(아래가 0인 화면 좌표)가 버튼 위인지</summary>
        public bool Contains(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            foreach (var r in screenRects) if (r.Contains(p)) return true;
            return false;
        }

        void OnGUI()
        {
            screenRects.Clear();
            if (rig == null || Ui.Hidden) return;
            scale = Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 120f, 1f, 4f) : 1f;
            button ??= new GUIStyle(GUI.skin.button) { fontSize = 14, normal = { textColor = Color.white }, hover = { textColor = Color.white }, active = { textColor = Color.white } };
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = new Color(0.1f, 0.1f, 0.1f) } };
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            const float w = 64f, h = 32f, gap = 4f, x0 = 8f;
            var y = 8f;
            var x = x0;
            foreach (var preset in Presets)
            {
                if (Button(new Rect(x, y, w, h), ViewMath.Label(preset))) rig.SetPreset(preset);
                x += w + gap;
            }
            // M5: 설정 · 감상 · 턴테이블 · 스크린샷
            x += gap * 3;
            if (Button(new Rect(x, y, w, h), "설정", panel.IsOpen)) panel.IsOpen = !panel.IsOpen;
            x += w + gap;
            if (Button(new Rect(x, y, w * 1.4f, h), Ui.Showcase ? "편집으로 H" : "감상 모드 H", Ui.Showcase)) options.SetShowcase(!Ui.Showcase);
            x += w * 1.4f + gap;
            if (Button(new Rect(x, y, w * 1.4f, h), "턴테이블 T", options.Turntable)) options.SetTurntable(!options.Turntable);
            x += w * 1.4f + gap;
            if (Button(new Rect(x, y, w * 1.4f, h), "스크린샷 K")) options.TakeScreenshot();
            x = x0;
            y += h + gap;
            if (Button(new Rect(x, y, w * 1.5f, h), "전체 보기")) rig.Fit();
            x += w * 1.5f + gap;
            if (Button(new Rect(x, y, w * 1.5f, h), rig.Orthographic ? "직교 → 원근" : "원근 → 직교")) rig.ToggleProjection();

            var infoRect = new Rect(x0, Screen.height / scale - 28f, Screen.width / scale - 16f, 24f);
            GUI.Label(infoRect, info(), label);
        }

        bool Button(Rect r, string text, bool on = false)
        {
            screenRects.Add(new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale));
            selected ??= new GUIStyle(button) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.2f) }, hover = { textColor = new Color(1f, 0.85f, 0.2f) } };
            return GUI.Button(r, text, on ? selected : button);
        }
    }
}
