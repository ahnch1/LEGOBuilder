#nullable enable
using System;
using UnityEngine;

namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 앱 설정 (PlayerPrefs 에 남음): 자유 모드 (공중에 뜬 블록 허용), 창 모드 · 창 크기 (PC).
    /// 창은 기본이 창 모드이고 가장자리를 끌어 크기를 바꿀 수 있음 (Player 설정 resizableWindow). F11 = 전체 화면 ↔ 창.
    /// </summary>
    public static class AppSettings
    {
        const string FreeKey = "lb.freePlacement", FullscreenKey = "lb.fullscreen";

        /// <summary>창 크기 프리셋 (화면보다 크면 화면에 맞춰 줄임)</summary>
        public static readonly Vector2Int[] WindowSizes = { new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080) };

        public static event Action<bool>? FreePlacementChanged;

        /// <summary>자유 모드: 켜면 공중에도 놓을 수 있음 (기본), 끄면 바닥 · 다른 블록에 맞물려야 함</summary>
        public static bool FreePlacement
        {
            get => free ??= PlayerPrefs.GetInt(FreeKey, 1) != 0;
            set => SetFreePlacement(value, save: true);
        }
        static bool? free;

        /// <summary>save = false: 이번 실행에만 (명령줄 -lbFree)</summary>
        public static void SetFreePlacement(bool value, bool save)
        {
            if (value == FreePlacement) return;
            free = value;
            if (save)
            {
                PlayerPrefs.SetInt(FreeKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
            FreePlacementChanged?.Invoke(value);
        }

        /// <summary>창 크기를 바꿀 수 있는 플랫폼 (Windows 등 PC)</summary>
        public static bool HasWindow => Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.OSXPlayer or RuntimePlatform.LinuxPlayer;

        public static bool Fullscreen => Screen.fullScreenMode != FullScreenMode.Windowed;

        /// <summary>
        /// 시작할 때: 전체 화면으로 하라고 저장해 둔 게 아니면 창 모드로 (예전 판의 전체 화면 기록 · 명령줄 -screen-fullscreen 1 은 무시하지 않음:
        /// 명령줄에 -screen-fullscreen 이 있으면 손대지 않음). 창 크기는 Unity 가 지난번 크기를 기억함.
        /// </summary>
        public static void ApplyStartup(bool commandLineScreen)
        {
            if (!HasWindow || commandLineScreen) return;
            var wantFull = PlayerPrefs.GetInt(FullscreenKey, 0) != 0;
            if (wantFull == Fullscreen) return;
            if (wantFull) SetFullscreen();
            else SetWindow(Screen.width >= DisplayWidth ? WindowSizes[0] : new Vector2Int(Screen.width, Screen.height));
        }

        static int DisplayWidth => Display.main.systemWidth;
        static int DisplayHeight => Display.main.systemHeight;

        /// <summary>창 모드로, 크기 size (화면의 90% 를 넘으면 줄임)</summary>
        public static void SetWindow(Vector2Int size)
        {
            var w = Mathf.Min(size.x, Mathf.RoundToInt(DisplayWidth * 0.9f));
            var h = Mathf.Min(size.y, Mathf.RoundToInt(DisplayHeight * 0.9f));
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
            Remember(false);
        }

        /// <summary>전체 화면 (테두리 없는 창, 모니터 해상도)</summary>
        public static void SetFullscreen()
        {
            Screen.SetResolution(DisplayWidth, DisplayHeight, FullScreenMode.FullScreenWindow);
            Remember(true);
        }

        public static void ToggleFullscreen()
        {
            if (Fullscreen) SetWindow(WindowSizes[0]);
            else SetFullscreen();
        }

        static void Remember(bool full)
        {
            PlayerPrefs.SetInt(FullscreenKey, full ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>지금 창 크기가 프리셋과 같은지 (설정 창 버튼 강조)</summary>
        public static bool IsWindowSize(Vector2Int s) => !Fullscreen && Screen.width == s.x && Screen.height == s.y;
    }
}
