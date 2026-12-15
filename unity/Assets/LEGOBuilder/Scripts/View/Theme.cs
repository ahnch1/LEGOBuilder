#nullable enable
using UnityEngine;

namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 새 UI 다크 테마 (doc/new UI.md 2장): 색 · 글꼴 스타일 · 화면 배치 (상단 툴바 · 왼쪽 브릭 패널 · 아래 컬러바 · 가운데 뷰포트).
    /// 모든 IMGUI 패널은 OnGUI 처음에 Begin() → 같은 스킨 · 배율. 좌표는 GUI 단위 (배율 적용 전, 위가 0).
    /// </summary>
    public static class Theme
    {
        public static readonly Color Bg = Hex(0x181A1F);       // 뷰포트 · 최하위 배경
        public static readonly Color Panel = Hex(0x22252C);    // 툴바 · 사이드바 · 아래 바
        public static readonly Color Card = Hex(0x2B2F38);     // 툴바 그룹 · 브릭 카드
        public static readonly Color CardHover = Hex(0x343945);
        public static readonly Color Border = Hex(0x3A3F4B);
        public static readonly Color TextColor = Hex(0xF1F5F9);
        public static readonly Color MutedColor = Hex(0x94A3B8);
        public static readonly Color Accent = Hex(0x3B82F6);
        public static readonly Color Star = Hex(0xF59E0B);
        public const string MutedHex = "#94A3B8";
        public const string AccentHex = "#60A5FA";

        public const float LeftW = 252f, BottomH = 44f;

        /// <summary>상단 툴바 높이 (툴바가 매 프레임 정함, 창이 좁으면 그룹이 두 줄)</summary>
        public static float ToolbarH { get; set; } = 112f;

        public static float Scale => Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 120f, 1f, 4f) : 1f;
        public static float Width => Screen.width / Scale;
        public static float Height => Screen.height / Scale;

        /// <summary>왼쪽 브릭 패널 영역</summary>
        public static Rect Left => new Rect(0f, ToolbarH, LeftW, Height - ToolbarH);

        /// <summary>아래 컬러바 영역 (뷰포트 아래)</summary>
        public static Rect Bottom => new Rect(LeftW, Height - BottomH, Width - LeftW, BottomH);

        /// <summary>3D 뷰포트 (GUI 단위): 스크린샷 = 화면 전체, 감상 모드 = 툴바 아래 전체, 편집 = 패널 사이</summary>
        public static Rect Viewport =>
            Ui.Hidden ? new Rect(0f, 0f, Width, Height)
            : Ui.Showcase ? new Rect(0f, ToolbarH, Width, Height - ToolbarH)
            : new Rect(LeftW, ToolbarH, Mathf.Max(1f, Width - LeftW), Mathf.Max(1f, Height - ToolbarH - BottomH));

        /// <summary>입력 위치 (아래가 0인 화면 픽셀) 가 GUI 영역 안인지</summary>
        public static bool Hit(Rect gui, Vector2 screenPos)
        {
            var s = Scale;
            return new Rect(gui.x * s, gui.y * s, gui.width * s, gui.height * s).Contains(new Vector2(screenPos.x, Screen.height - screenPos.y));
        }

        static GUISkin? skin;
        static GUIStyle? label, muted, caption, tool, chip, icon, small, field, center;

        /// <summary>OnGUI 처음에: 다크 스킨 + 화면 배율</summary>
        public static void Begin()
        {
            if (skin == null) skin = CreateSkin();
            GUI.skin = skin;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
        }

        public static GUIStyle Label => label ??= new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true, normal = { textColor = TextColor } };
        public static GUIStyle Muted => muted ??= new GUIStyle(Label) { fontSize = 12, normal = { textColor = MutedColor } };
        public static GUIStyle Caption => caption ??= new GUIStyle(Label) { fontSize = 12, padding = new RectOffset(0, 0, 0, 0), clipping = TextClipping.Overflow, normal = { textColor = MutedColor } };
        public static GUIStyle Small => small ??= new GUIStyle(Label) { fontSize = 11 };
        public static GUIStyle Center => center ??= new GUIStyle(Label) { alignment = TextAnchor.MiddleCenter };

        /// <summary>배경 없는 글자 버튼 (배경은 ToolButton 이 직접 그림)</summary>
        public static GUIStyle Tool => tool ??= new GUIStyle(Label)
        {
            alignment = TextAnchor.MiddleLeft, padding = new RectOffset(6, 6, 0, 0), margin = new RectOffset(0, 0, 0, 0),
            normal = { background = null, textColor = TextColor }, hover = { background = null, textColor = Color.white },
            active = { background = null, textColor = Color.white },
        };

        public static GUIStyle Chip => chip ??= new GUIStyle(Tool) { fontSize = 12, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(8, 8, 0, 0) };

        /// <summary>여백 없는 가운데 글자 (아이콘 · ★ · 화살표 버튼)</summary>
        public static GUIStyle Icon => icon ??= new GUIStyle(Chip) { fontSize = 14, padding = new RectOffset(0, 0, 0, 0) };

        public static GUIStyle Field => field ??= new GUIStyle(GUI.skin.textField)
        {
            fontSize = 13, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(26, 24, 0, 0),
            normal = { background = null, textColor = TextColor }, hover = { background = null, textColor = TextColor },
            focused = { background = null, textColor = TextColor }, active = { background = null, textColor = TextColor },
        };

        public static void Fill(Rect r, Color c, float radius = 0f) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);

        public static void Frame(Rect r, Color c, float width = 1f, float radius = 0f) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, width, radius);

        /// <summary>떠 있는 창 배경 (설정 · 관절 · 선택 창)</summary>
        public static void Window(Rect r)
        {
            Fill(r, new Color(Panel.r, Panel.g, Panel.b, 0.97f), 8f);
            Frame(r, Border, 1f, 8f);
        }

        /// <summary>
        /// 납작한 버튼: on = 강조 (파란 배경), 마우스를 올리면 밝게, enabled=false 면 흐리게 · 눌리지 않음.
        /// 글자는 리치 텍스트 (단축키는 Hint() 로 흐리게).
        /// </summary>
        public static bool Button(Rect r, string text, bool on = false, bool enabled = true, GUIStyle? style = null, bool outline = false)
        {
            var hover = enabled && r.Contains(Event.current.mousePosition);
            if (on) Fill(r, new Color(Accent.r, Accent.g, Accent.b, 0.28f), 5f);
            else if (hover) Fill(r, CardHover, 5f);
            if (on) Frame(r, Accent, 1f, 5f);
            else if (outline) Frame(r, Border, 1f, 5f);
            if (!enabled) text = $"<color={MutedHex}88>{StripColor(text)}</color>";
            var clicked = GUI.Button(r, text, style ?? Tool);
            return clicked && enabled;
        }

        /// <summary>스킨 버튼의 "켜짐" 모양 (파란 배경 · 흰 글자): 설정 창 등의 고른 항목</summary>
        public static GUIStyle SelectedButton(GUIStyle button) => new GUIStyle(button)
        {
            fontStyle = FontStyle.Bold,
            normal = { background = button.onNormal.background, textColor = Color.white },
            hover = { background = button.onHover.background, textColor = Color.white },
        };

        /// <summary>단축키 · 아이콘처럼 흐린 글자</summary>
        public static string Hint(string s) => $"<color={MutedHex}>{s}</color>";

        static string StripColor(string s) => System.Text.RegularExpressions.Regex.Replace(s, "</?color[^>]*>", "");

        /// <summary>리치 텍스트를 뺀 글자 폭</summary>
        public static float WidthOf(string text, GUIStyle style) => style.CalcSize(new GUIContent(text)).x;

        static GUISkin CreateSkin()
        {
            var s = Object.Instantiate(GUI.skin);
            s.name = "LEGOBuilder Dark";
            var card = Solid(Card);
            var hover = Solid(CardHover);
            var press = Solid(new Color(Accent.r, Accent.g, Accent.b, 0.5f));
            var bg = Solid(Panel);
            var field = Solid(Bg);
            foreach (var st in new[] { s.button, s.toggle })
            {
                st.normal.background = card; st.hover.background = hover; st.active.background = press;
                st.onNormal.background = press; st.onHover.background = press; st.focused.background = card;
                st.normal.textColor = st.hover.textColor = st.active.textColor = st.focused.textColor = TextColor;
                st.onNormal.textColor = st.onHover.textColor = Color.white;
                st.border = new RectOffset(1, 1, 1, 1);
            }
            s.toggle.normal.background = null; s.toggle.hover.background = null; s.toggle.onNormal.background = null; s.toggle.onHover.background = null;
            s.box.normal.background = bg;
            s.box.normal.textColor = TextColor;
            s.window.normal.background = bg;
            s.window.onNormal.background = bg;
            s.label.normal.textColor = TextColor;
            s.textField.normal.background = field; s.textField.hover.background = field; s.textField.focused.background = field;
            s.textField.normal.textColor = s.textField.hover.textColor = s.textField.focused.textColor = TextColor;
            s.verticalScrollbar.normal.background = Solid(Panel);
            s.verticalScrollbarThumb.normal.background = Solid(Border);
            s.horizontalScrollbar.normal.background = Solid(Panel);
            s.horizontalScrollbarThumb.normal.background = Solid(Border);
            s.horizontalSlider.normal.background = Solid(Border);
            s.verticalSlider.normal.background = Solid(Border);
            s.horizontalSliderThumb.normal.background = Solid(Accent);
            s.horizontalSliderThumb.hover.background = Solid(Hex(0x60A5FA));
            s.horizontalSliderThumb.active.background = Solid(Hex(0x93C5FD));
            s.verticalSliderThumb.normal.background = Solid(Accent);
            s.verticalSliderThumb.hover.background = Solid(Hex(0x60A5FA));
            s.verticalSliderThumb.active.background = Solid(Hex(0x93C5FD));
            s.settings.cursorColor = TextColor;
            s.settings.selectionColor = new Color(Accent.r, Accent.g, Accent.b, 0.5f);
            return s;
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
