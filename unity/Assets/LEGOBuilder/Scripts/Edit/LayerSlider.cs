#nullable enable
using LEGOBuilder.App.View;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 레이어 슬라이더 (M4 → 새 UI 3.3): 뷰포트 오른쪽 가장자리에 떠 있는 얇은 세로 슬라이더.
    /// 맨 위 = 전부 보기, 내리면 그 높이(플레이트) 이상에서 시작하는 블록을 숨김. 블록이 한 층뿐이면 숨김.
    /// </summary>
    public sealed class LayerSlider : MonoBehaviour
    {
        const float W = 44f;

        EditController edit = null!;
        Rect area;
        GUIStyle? caption;

        public void Init(EditController edit) => this.edit = edit;

        public bool Contains(Vector2 screenPos) => edit != null && Ui.EditVisible && area.width > 0f && Theme.Hit(area, screenPos);

        void OnGUI()
        {
            area = Rect.zero;
            if (edit == null || !Ui.EditVisible) return;
            var editor = edit.Editor;
            var max = editor.TopLayer + 1;
            var vp = Theme.Viewport;
            var top = vp.y + 16f;
            var bottom = vp.yMax - 40f;
            if (max <= 1 || bottom - top < 100f) return;
            Theme.Begin();
            area = new Rect(vp.xMax - W - 8f, top, W, bottom - top);
            Theme.Fill(area, new Color(Theme.Panel.r, Theme.Panel.g, Theme.Panel.b, 0.75f), 8f);
            var limit = editor.LayerLimit ?? max;
            GUI.Label(new Rect(area.x, area.y + 4f, area.width, 18f), limit >= max ? "층 전체" : $"층 {limit}", caption ??= new GUIStyle(Theme.Caption) { alignment = TextAnchor.MiddleCenter });
            var r = new Rect(area.center.x - 5f, area.y + 28f, 10f, area.height - 38f);
            var v = Mathf.RoundToInt(GUI.VerticalSlider(r, limit, max, 0f));
            if (v != limit) editor.LayerLimit = v >= max ? (int?)null : v;
        }
    }
}
