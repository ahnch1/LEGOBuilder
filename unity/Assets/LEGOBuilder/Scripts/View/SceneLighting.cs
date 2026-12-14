#nullable enable
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 기본 조명 (M1): 방향광(해) + 반구광(하늘 · 지평선 · 바닥 환경광) + 부드러운 그림자.
    /// 프리셋(낮 · 스튜디오 · 저녁) · 각도 조절은 M5.
    /// </summary>
    public static class SceneLighting
    {
        /// <summary>배경색: 어느 각도(하면 포함)에서 봐도 같은 밝은 회청색. 그라디언트 · 바닥 on/off 는 M5</summary>
        public static readonly Color Background = new Color(0.84f, 0.87f, 0.91f);

        public static void Setup(Camera cam)
        {
            var sun = FindSun() ?? CreateSun();
            sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;  // 모바일 품질 단계에서는 URP 설정이 하드 그림자로 낮춤
            sun.shadowStrength = 0.75f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.70f, 0.75f, 0.84f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.58f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.34f, 0.32f);

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            // 템플릿 볼륨의 후처리(비네트 · 톤매핑)는 블록 색을 어둡고 탁하게 만들어 끔. 계단 현상은 URP 설정의 MSAA 로
            if (cam.TryGetComponent<UniversalAdditionalCameraData>(out var urp)) urp.renderPostProcessing = false;
        }

        static Light? FindSun()
        {
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l.type == LightType.Directional) return l;
            return null;
        }

        static Light CreateSun()
        {
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            return light;
        }
    }
}
