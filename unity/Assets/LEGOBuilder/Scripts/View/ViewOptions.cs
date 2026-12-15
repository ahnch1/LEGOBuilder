#nullable enable
using System;
using System.Collections;
using System.IO;
using LEGOBuilder.App.Render;
using LEGOBuilder.Core.View;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 감상 설정 (M5): 조명 프리셋 · 해 방향/높이/세기, 그림자 품질, 바닥판, 턴테이블, 감상 모드, 스크린샷.
    /// 키: L 조명 프리셋 바꾸기, T 턴테이블, H 감상 모드, F12 · K 스크린샷 (UI · 고스트 없이 PNG),
    ///   F11 전체 화면 ↔ 창 (PC), N 바퀴 · 턴테이블 돌리기 (M7: 무한 회전 관절을 <see cref="JointMotionSpeed"/>°/초로, 저장 데이터는 그대로).
    /// 스크린샷 폴더: Windows = 사진\LEGOBuilder, 그 밖 = persistentDataPath/Screenshots.
    /// </summary>
    public sealed class ViewOptions : MonoBehaviour
    {
        CameraRig rig = null!;
        BrickRenderer bricks = null!;
        ViewerInput input = null!;
        Func<string> modelName = () => "";

        /// <summary>무한 회전 관절 움직이기 (M7 감상용)</summary>
        public bool JointMotion { get; set; }
        public float JointMotionSpeed { get; set; } = 90f;

        public LightingPreset Preset { get; private set; } = LightingPreset.Day;
        public float SunYawOffset { get; private set; }
        public float SunPitch { get; private set; } = LightingPreset.Day.SunPitch;
        public float Intensity { get; private set; } = 1f;
        public ShadowLevel Shadows { get; private set; } = ShadowLevel.High;
        public float TurntableSpeed { get; set; } = 20f;
        public bool Turntable => rig.TurntableSpeed != 0f;
        public bool ShowBaseplate => bricks.ShowBaseplate;

        /// <summary>마지막 스크린샷 결과 (정보 줄)</summary>
        public string Status { get; private set; } = "";

        public static string ScreenshotFolder =>
            Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "LEGOBuilder")
                : Path.Combine(Application.persistentDataPath, "Screenshots");

        public void Init(CameraRig rig, BrickRenderer bricks, ViewerInput input, Func<string> modelName)
        {
            (this.rig, this.bricks, this.input, this.modelName) = (rig, bricks, input, modelName);
            SetShadows(SceneLighting.DefaultShadows);
            SetPreset(LightingPreset.Day);
        }

        public void SetPreset(LightingPreset p)
        {
            Preset = p;
            SunYawOffset = 0f;
            SunPitch = p.SunPitch;
            Intensity = 1f;
            ApplyLight();
        }

        public void SetSun(float yawOffset, float pitch, float intensity)
        {
            SunYawOffset = Mathf.Repeat(yawOffset + 180f, 360f) - 180f;
            SunPitch = Mathf.Clamp(pitch, 5f, 90f);
            Intensity = Mathf.Clamp(intensity, 0.2f, 2.5f);
            ApplyLight();
        }

        void ApplyLight() => SceneLighting.Apply(Preset, SunYawOffset, SunPitch, Intensity);

        public void SetShadows(ShadowLevel q)
        {
            Shadows = q;
            SceneLighting.SetShadows(q);
        }

        public void SetBaseplate(bool show) => bricks.ShowBaseplate = show;

        public void SetTurntable(bool on) => rig.TurntableSpeed = on ? TurntableSpeed : 0f;

        public void SetTurntableSpeed(float speed)
        {
            TurntableSpeed = speed;
            if (Turntable) rig.TurntableSpeed = speed;
        }

        public void SetShowcase(bool on) => Ui.Showcase = on;

        void Update()
        {
            if (bricks != null && JointMotion) bricks.JointSpin = Mathf.Repeat(bricks.JointSpin + JointMotionSpeed * Time.deltaTime, 360f);
            var kb = Keyboard.current;
            if (rig == null || kb == null || input.KeysBlocked() || kb.ctrlKey.isPressed) return;
            if (kb.nKey.wasPressedThisFrame) JointMotion = !JointMotion;
            if (kb.hKey.wasPressedThisFrame) SetShowcase(!Ui.Showcase);
            if (kb.tKey.wasPressedThisFrame) SetTurntable(!Turntable);
            if (kb.lKey.wasPressedThisFrame)
            {
                var i = (IndexOf(Preset) + 1) % LightingPreset.All.Count;
                SetPreset(LightingPreset.All[i]);
            }
            if (kb.f12Key.wasPressedThisFrame || kb.kKey.wasPressedThisFrame) TakeScreenshot();
            if (kb.f11Key.wasPressedThisFrame && AppSettings.HasWindow) AppSettings.ToggleFullscreen();
        }

        static int IndexOf(LightingPreset p)
        {
            for (var i = 0; i < LightingPreset.All.Count; i++) if (LightingPreset.All[i] == p) return i;
            return 0;
        }

        /// <summary>UI · 고스트 없이 화면을 PNG 로 저장 (path 생략 = 스크린샷 폴더에 시각 이름)</summary>
        public void TakeScreenshot(string? path = null) => StartCoroutine(Capture(path));

        IEnumerator Capture(string? path)
        {
            Ui.Hidden = true;
            yield return null;                       // 이번 프레임에 이미 그린 고스트 · UI 가 빠진 다음 프레임
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            Ui.Hidden = false;
            try
            {
                path ??= Path.Combine(ScreenshotFolder, ScreenshotName.For(modelName(), DateTime.Now));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Status = $"스크린샷: {path}";
                Debug.Log($"스크린샷 저장 {path} ({tex.width}×{tex.height})");
            }
            catch (Exception e)
            {
                Status = $"스크린샷 실패: {e.Message}";
                Debug.LogWarning(Status);
            }
            finally { Destroy(tex); }
        }
    }
}
