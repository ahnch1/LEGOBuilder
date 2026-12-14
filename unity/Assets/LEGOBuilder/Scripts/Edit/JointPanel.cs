#nullable enable
using LEGOBuilder.App.Render;
using LEGOBuilder.App.View;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 관절 패널 (M7, 임시 IMGUI): 관절 모드에서 고른 블록의 관절마다 각도 슬라이더 · 0° 버튼,
    /// 색 슬롯마다 "지금 색으로 칠하기" 버튼, 바퀴 · 턴테이블 움직이기 (감상용, 저장 안 됨).
    /// 슬라이더를 끄는 동안의 변경은 되돌리기 하나로 합침.
    /// </summary>
    public sealed class JointPanel : MonoBehaviour
    {
        const float W = 280f, H = 26f, Gap = 4f, Pad = 8f;

        EditController edit = null!;
        ViewOptions view = null!;
        GUIStyle? box, label, button;
        float scale = 1f;
        Rect area;
        string dragging = "";

        public void Init(EditController edit, ViewOptions view) => (this.edit, this.view) = (edit, view);

        public bool Contains(Vector2 screenPos)
        {
            if (!Visible) return false;
            var p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            return new Rect(area.x * scale, area.y * scale, area.width * scale, area.height * scale).Contains(p);
        }

        bool Visible => edit != null && Ui.EditVisible && edit.Mode == EditMode.Joint;

        void OnGUI()
        {
            if (!Visible) return;
            scale = Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 120f, 1f, 4f) : 1f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            box ??= new GUIStyle(GUI.skin.box) { normal = { background = Texture2D.whiteTexture } };
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Color.white } };
            button ??= new GUIStyle(GUI.skin.button) { fontSize = 13, normal = { textColor = Color.white }, hover = { textColor = Color.white } };

            var b = edit.Selected;
            var joints = b?.Part.Joints.Count ?? 0;
            var slots = b != null && b.Part.ColorSlots.Count > 1 ? b.Part.ColorSlots.Count : 0;
            var rows = 2 + (b == null ? 1 : joints * 2 + (slots > 0 ? 1 + slots : 0) + (joints == 0 && slots == 0 ? 1 : 0));
            area = new Rect(Screen.width / scale - W - 80f, 124f, W, Pad * 2 + rows * (H + Gap));

            var old = GUI.color;
            GUI.color = new Color(0.1f, 0.12f, 0.15f, 0.8f);
            GUI.Box(area, GUIContent.none, box);
            GUI.color = old;

            var y = area.y + Pad;
            var x = area.x + Pad;
            var w = W - Pad * 2;
            GUI.Label(new Rect(x, y, w, H), b == null ? "관절" : $"관절 · {EditController.Label(b)}", label);
            y += H + Gap;

            if (b == null)
            {
                GUI.Label(new Rect(x, y, w, H), "힌지 · 턴테이블 · 바퀴를 누르세요", label);
                y += H + Gap;
            }
            else
            {
                if (joints == 0 && slots == 0)
                {
                    GUI.Label(new Rect(x, y, w, H), "움직이는 부분 · 색 슬롯이 없는 부품", label);
                    y += H + Gap;
                }
                var held = (Mouse.current?.leftButton.isPressed ?? false) || (Touchscreen.current?.primaryTouch.press.isPressed ?? false);
                if (!held) dragging = "";
                foreach (var j in b.Part.Joints)
                {
                    var angle = b.JointAngle(j);
                    var (min, max) = j.IsContinuous ? (-180f, 180f) : (j.Min, j.Max);
                    var shown = j.IsContinuous ? Mathf.DeltaAngle(0f, angle) : angle;
                    GUI.Label(new Rect(x, y, w - 50f, H), $"{j.Id} ({(j.IsContinuous ? "무한 회전" : $"{j.Min:0}~{j.Max:0}°")}): {shown:0}°", label);
                    if (GUI.Button(new Rect(x + w - 46f, y, 46f, H - 2f), "0°", button)) edit.SetJoint(j.Id, j.Clamp(0f), false);
                    y += H + Gap;
                    var next = GUI.HorizontalSlider(new Rect(x, y + 6f, w, H), shown, min, max);
                    if (!j.IsFixed && Mathf.Abs(next - shown) > 0.01f)
                    {
                        edit.SetJoint(j.Id, Mathf.Round(next), merge: dragging == j.Id);
                        dragging = j.Id;
                    }
                    y += H + Gap;
                }
                if (slots > 0)
                {
                    GUI.Label(new Rect(x, y, w, H), "부위 색 (누르면 지금 색으로)", label);
                    y += H + Gap;
                    foreach (var slot in b.Part.ColorSlots)
                    {
                        var c = b.SlotColor(slot);
                        GUI.color = MeshConvert.ToUnity(c.WithAlpha(1f));
                        GUI.Box(new Rect(x, y + 3f, 20f, H - 6f), GUIContent.none, box);
                        GUI.color = old;
                        if (GUI.Button(new Rect(x + 26f, y, w - 26f, H - 2f), $"{slot}: {c.Name}", button)) edit.PaintSlot(slot);
                        y += H + Gap;
                    }
                }
            }
            var spin = GUI.Toggle(new Rect(x, y, w, H), view.JointMotion, " 바퀴 · 턴테이블 돌리기 (N)");
            if (spin != view.JointMotion) view.JointMotion = spin;
            GUI.matrix = Matrix4x4.identity;
        }
    }
}
