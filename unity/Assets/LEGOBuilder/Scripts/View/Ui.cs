namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 화면 UI 표시 상태 (M5): Hidden = 스크린샷 찍는 프레임 (UI · 고스트 모두 숨김),
    /// Showcase = 감상 모드 (편집 패널 · 팔레트를 숨기고 시점 버튼만).
    /// </summary>
    public static class Ui
    {
        public static bool Hidden { get; set; }
        public static bool Showcase { get; set; }

        /// <summary>편집 UI (편집 패널 · 색 팔레트 · 고스트) 를 그릴지</summary>
        public static bool EditVisible => !Hidden && !Showcase;
    }
}
