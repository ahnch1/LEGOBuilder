#nullable enable
using System;
using LEGOBuilder.Core.Model;
using UnityEngine;
using Theme = LEGOBuilder.App.View.Theme;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 새로 만들기 창: 바닥판 크기 (가로 × 세로 스터드) 를 추천 크기 버튼 · −/+ · 숫자 입력으로 정하고 "만들기".
    /// 크기 범위 · 추천 크기는 Core 의 NewModel. 마지막에 고른 크기는 PlayerPrefs 에 남음.
    /// 저장 안 한 변경이 있으면 창 안에 경고 (만들기 = 그 변경을 버림). Enter = 만들기, Esc = 닫기.
    /// </summary>
    public sealed class NewModelPanel : MonoBehaviour
    {
        const string PrefKey = "lb.newBaseplate";
        const float W = 420f, H = 318f, StudMm = 8f;

        Func<bool> dirty = () => false;
        Action<int, int> onCreate = (_, _) => { };
        int w = NewModel.DefaultSize, d = NewModel.DefaultSize;
        string wText = "", dText = "";
        GUIStyle? number;

        public bool IsOpen { get; private set; }

        /// <summary>창이 떠 있으면 화면 어디든 창 차지</summary>
        public bool Contains(Vector2 screenPos) => IsOpen;

        public void Init(Func<bool> dirty, Action<int, int> onCreate)
        {
            (this.dirty, this.onCreate) = (dirty, onCreate);
            if (NewModel.TryParse(PlayerPrefs.GetString(PrefKey, ""), out var pw, out var pd)) (w, d) = (pw, pd);
        }

        public void Show()
        {
            IsOpen = true;
            SetSize(w, d);
        }

        void SetSize(int nw, int nd)
        {
            (w, d) = (NewModel.Clamp(nw), NewModel.Clamp(nd));
            (wText, dText) = (w.ToString(), d.ToString());
        }

        void Create()
        {
            IsOpen = false;
            PlayerPrefs.SetString(PrefKey, $"{w}x{d}");
            PlayerPrefs.Save();
            onCreate(w, d);
        }

        void OnGUI()
        {
            if (!IsOpen || View.Ui.Hidden) return;
            Theme.Begin();
            GUI.depth = -10;
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { IsOpen = false; e.Use(); return; }
            var enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);

            var (sw, sh) = (Theme.Width, Theme.Height);
            Theme.Fill(new Rect(0, 0, sw, sh), new Color(0f, 0f, 0f, 0.45f));
            var warn = dirty();
            var h = H + (warn ? 22f : 0f);
            var r = new Rect((sw - W) / 2f, Mathf.Max(8f, (sh - h) / 2f), W, h);
            Theme.Window(r);
            var x = r.x + 16f;
            var y = r.y + 12f;
            var inner = W - 32f;

            GUI.Label(new Rect(x, y, inner, 24f), "<b>새로 만들기</b>", Theme.Label);
            y += 28f;
            GUI.Label(new Rect(x, y, inner, 20f), "바닥판 크기 (스터드)", Theme.Muted);
            y += 24f;

            // 추천 크기: 4개씩 두 줄
            const int cols = 4;
            var bw = (inner - (cols - 1) * 6f) / cols;
            for (var i = 0; i < NewModel.Presets.Count; i++)
            {
                var (pw, pd) = NewModel.Presets[i];
                var br = new Rect(x + (i % cols) * (bw + 6f), y + (i / cols) * 34f, bw, 28f);
                if (Theme.Button(br, NewModel.Label(pw, pd), on: pw == w && pd == d, style: Theme.Chip, outline: true)) SetSize(pw, pd);
            }
            y += 2 * 34f + 8f;

            // 가로 · 세로 직접 입력
            var rowY = y;
            Stepper(x, ref y, "가로", ref w, ref wText);
            Stepper(x, ref y, "세로", ref d, ref dText);
            if (Theme.Button(new Rect(x + 186f, rowY + 18f, 34f, 30f), "⇔", style: Theme.Icon, outline: true)) SetSize(d, w);

            // 미리 보기: 비율대로 초록 판 + 실제 크기
            var box = new Rect(x + inner - 120f, rowY, 120f, 80f);
            var k = Mathf.Min(box.width / w, box.height / d);
            var pr = new Rect(box.center.x - w * k / 2f, box.center.y - d * k / 2f, w * k, d * k);
            Theme.Fill(pr, new Color(0.18f, 0.55f, 0.27f), 3f);
            Theme.Frame(pr, Theme.Border, 1f, 3f);
            y += 6f;
            GUI.Label(new Rect(x, y, inner, 20f),
                Theme.Hint($"{NewModel.Label(w, d)} 스터드 · 실제 {w * StudMm / 10f:0.#} × {d * StudMm / 10f:0.#} cm · 범위 {NewModel.MinSize}~{NewModel.MaxSize}"), Theme.Small);
            y += 24f;
            if (warn)
            {
                GUI.Label(new Rect(x, y, inner, 20f), $"<color=#F59E0B>저장하지 않은 변경이 사라집니다.</color>", Theme.Small);
                y += 22f;
            }

            var by = r.yMax - 46f;
            var half = (inner - 8f) / 2f;
            if (Theme.Button(new Rect(x, by, half, 34f), "만들기  " + Theme.Hint("Enter"), on: true, style: Theme.Chip) || enter)
            {
                if (enter) e.Use();
                Create();
                return;
            }
            if (Theme.Button(new Rect(x + half + 8f, by, half, 34f), "취소  " + Theme.Hint("Esc"), style: Theme.Chip, outline: true)) IsOpen = false;
        }

        /// <summary>"가로  [−] [ 32 ] [+]": 숫자 칸은 읽을 수 있을 때만 반영, 벗어나면 범위로 맞춤</summary>
        void Stepper(float x, ref float y, string label, ref int value, ref string text)
        {
            GUI.Label(new Rect(x, y + 5f, 40f, 22f), label, Theme.Label);
            if (Theme.Button(new Rect(x + 44f, y, 30f, 30f), "−", style: Theme.Icon, outline: true)) { value = NewModel.Clamp(value - 1); text = value.ToString(); }
            number ??= new GUIStyle(GUI.skin.textField) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            var next = GUI.TextField(new Rect(x + 80f, y, 60f, 30f), text, 3, number);
            if (next != text)
            {
                text = next;
                if (int.TryParse(next, out var v) && v > 0) value = NewModel.Clamp(v);
            }
            if (Theme.Button(new Rect(x + 146f, y, 30f, 30f), "+", style: Theme.Icon, outline: true)) { value = NewModel.Clamp(value + 1); text = value.ToString(); }
            y += 36f;
        }
    }
}
