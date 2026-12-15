#nullable enable
using UnityEngine;

namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 가운데 3D 뷰포트 (새 UI 3.3): 카메라가 툴바 · 왼쪽 패널 · 아래 바를 뺀 영역에만 그림 (전체 보기 · 확대 중심이 그 가운데).
    /// 편집 중 배경은 어두운 무채색 (#181A1F), 감상 모드는 조명 프리셋 배경. 스크린샷 프레임(Ui.Hidden)은 화면 전체.
    /// </summary>
    public sealed class ViewportFrame : MonoBehaviour
    {
        Camera cam = null!;

        public void Init(Camera cam) => this.cam = cam;

        void LateUpdate()
        {
            if (cam == null) return;
            var r = Theme.Viewport;
            var s = Theme.Scale;
            var x = Mathf.Clamp(r.x * s, 0f, Screen.width - 1f);
            var w = Mathf.Clamp(r.width * s, 1f, Screen.width - x);
            var h = Mathf.Clamp(r.height * s, 1f, Screen.height);
            var y = Mathf.Clamp(Screen.height - r.yMax * s, 0f, Screen.height - h); // 카메라 영역은 아래가 0
            cam.pixelRect = new Rect(x, y, w, h);
            cam.backgroundColor = Ui.Showcase ? SceneLighting.Background : Theme.Bg;
        }
    }
}
