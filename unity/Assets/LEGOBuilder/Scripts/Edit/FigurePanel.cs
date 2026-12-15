#nullable enable
using System.Linq;
using LEGOBuilder.App.Render;
using LEGOBuilder.Core.Figures;
using LEGOBuilder.Core.Parts;
using UnityEngine;
using Theme = LEGOBuilder.App.View.Theme;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 피규어 갤러리 창 (doc/Figure gallery.md): 화면 전체를 덮는 창.
    ///   위 = 제목 · 조합 가능 수 · 이름 · 현재 피규어 저장 · 모델에 놓기 · 닫기
    ///   왼쪽 30% = 부위 커스터마이저 (FigurePanel.Customizer.cs), 오른쪽 70% = 3D 뷰어 (FigurePreview) + 아래 갤러리 카드 (기본 + 내 피규어)
    ///   좁은 화면 (세로 · 폰) 은 뷰어 → 갤러리 → 커스터마이저 세로로.
    /// 저장은 언제나 새 피규어 (갤러리 = 등록한 피규어, 부품 패널의 피규어 분류에 나옴). Esc = 닫기.
    /// </summary>
    public sealed partial class FigurePanel : MonoBehaviour
    {
        const float HeaderH = 52f, GalleryH = 128f, CardW = 92f, Pad = 10f;

        FigureLibrary library = null!;
        FigurePreview preview = null!;
        PartThumbnails thumbs = null!;
        EditController edit = null!;
        FigureDef current = new FigureDef();
        PartDef? currentPart;
        int previewSerial;
        string figureName = "";
        string? loadedId; // 갤러리에서 불러와 바꾸지 않은 피규어
        Rect viewerRect;
        Vector2 galleryScroll;
        float targetYaw = -25f, targetPitch = 12f, popTime = -1f;
        bool autoRotate, dragging;
        string toast = "";
        float toastUntil;
        readonly System.Random rng = new System.Random();

        public bool IsOpen { get; private set; }

        /// <summary>떠 있으면 화면 전체가 창</summary>
        public bool Contains(Vector2 screenPos) => IsOpen;

        /// <summary>이름 칸에 글자를 치는 중</summary>
        public bool Typing { get; private set; }

        public string Status { get; private set; } = "";

        public void Init(FigureLibrary library, FigurePreview preview, PartThumbnails thumbs, EditController edit)
        {
            (this.library, this.preview, this.thumbs, this.edit) = (library, preview, thumbs, edit);
            var first = library.Gallery.All.FirstOrDefault();
            Load(first ?? FigureBuilder.Random(new FigureDef { Id = "new" }, library.Catalog, rng));
        }

        /// <summary>창 열기 (id 를 주면 그 피규어를 불러옴)</summary>
        public void Show(string? figureId = null)
        {
            if (figureId != null && library.Gallery.Find(figureId) is { } f) Load(f);
            IsOpen = true;
        }

        public void Close()
        {
            IsOpen = false;
            Typing = false;
            GUI.FocusControl(null);
        }

        void Load(FigureDef f)
        {
            loadedId = f.Id;
            figureName = f.Name;
            SetCurrent(f, pop: true);
            loadedId = f.Id; // SetCurrent 가 지움
        }

        /// <summary>지금 피규어를 바꿈 → 미리 보기 부품을 새로 만들고 튀어 오르기</summary>
        void SetCurrent(FigureDef f, bool pop = true)
        {
            current = f;
            loadedId = null;
            currentPart = library.ToPart(f with { Id = $"__preview{++previewSerial}", Name = figureName });
            preview.Show(currentPart);
            if (pop) popTime = Time.unscaledTime;
        }

        void Save()
        {
            var saved = library.Gallery.Add(current, figureName);
            figureName = saved.Name;
            loadedId = saved.Id;
            current = saved;
            Toast($"갤러리에 저장: {saved.Name}");
            Status = $"피규어 저장: {saved.Name}";
        }

        /// <summary>모델에 놓기: 저장하지 않은 피규어면 먼저 저장 → 그 부품으로 놓기 모드</summary>
        void Place()
        {
            if (loadedId == null || library.Gallery.Find(loadedId) == null) Save();
            if (library.Gallery.Find(loadedId!) is not { } f || library.PartOf(f) is not { } part) return;
            edit.CurrentPart = part;
            edit.Mode = EditMode.Place;
            Status = $"피규어 놓기: {f.Name}";
            Close();
        }

        public void Randomize()
        {
            SetCurrent(FigureBuilder.Random(current, library.Catalog, rng));
            targetYaw += 360f;
            Toast("랜덤 조합! " + string.Join(" · ", library.Catalog.Slots.Select(s => s.Find(current.Part(s.Id)).Name)));
        }

        void Toast(string text) => (toast, toastUntil) = (text, Time.unscaledTime + 2.5f);

        void Update()
        {
            if (!IsOpen) return;
            var dt = Time.unscaledDeltaTime;
            if (autoRotate && !dragging) targetYaw += 30f * dt;
            preview.Yaw = Mathf.Lerp(preview.Yaw, targetYaw, 1f - Mathf.Exp(-dt * 9f));
            preview.Pitch = Mathf.Lerp(preview.Pitch, targetPitch, 1f - Mathf.Exp(-dt * 9f));
            var t = popTime < 0f ? 1f : (Time.unscaledTime - popTime) / 0.32f;
            preview.Pop = t < 1f ? Mathf.Sin(t * Mathf.PI) * 0.45f : 0f;
        }

        void LateUpdate()
        {
            if (!IsOpen || View.Ui.Hidden) return;
            preview.Render(Mathf.RoundToInt(viewerRect.width * Theme.Scale), Mathf.RoundToInt(viewerRect.height * Theme.Scale));
        }

        void OnGUI()
        {
            if (!IsOpen || View.Ui.Hidden) { Typing = false; return; }
            Theme.Begin();
            GUI.depth = -20;
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { Close(); e.Use(); return; }

            var (sw, sh) = (Theme.Width, Theme.Height);
            Theme.Fill(new Rect(0f, 0f, sw, sh), Theme.Bg);
            DrawHeader(new Rect(0f, 0f, sw, HeaderH));
            Rect left, gallery;
            if (sw >= 760f)
            {
                var lw = Mathf.Max(260f, sw * 0.3f);
                left = new Rect(0f, HeaderH, lw, sh - HeaderH);
                viewerRect = new Rect(lw + Pad, HeaderH + Pad, sw - lw - Pad * 2, sh - HeaderH - GalleryH - Pad * 3);
                gallery = new Rect(lw + Pad, viewerRect.yMax + Pad, sw - lw - Pad * 2, GalleryH);
            }
            else
            {
                viewerRect = new Rect(Pad, HeaderH + Pad, sw - Pad * 2, (sh - HeaderH) * 0.4f);
                gallery = new Rect(Pad, viewerRect.yMax + Pad, sw - Pad * 2, GalleryH);
                left = new Rect(0f, gallery.yMax + Pad, sw, sh - gallery.yMax - Pad);
            }
            DrawCustomizer(left);
            DrawViewer(viewerRect);
            DrawGallery(gallery);
            // 아래 창 (브릭 패널 · 툴바) 이 누름을 받지 않게
            if (e.isMouse || e.type == EventType.ScrollWheel) e.Use();
        }

        void DrawHeader(Rect r)
        {
            Theme.Fill(r, Theme.Panel);
            Theme.Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), Theme.Border);
            var x = r.x + 16f;
            var y = r.y + 11f;
            GUI.Label(new Rect(x, y + 2f, 140f, 26f), "<b>피규어 갤러리</b>", Theme.Label);
            x += 116f;
            var combos = $"조합 {library.Catalog.Combinations:N0}가지";
            GUI.Label(new Rect(x, y + 4f, 200f, 22f), Theme.Hint(combos), Theme.Small);
            x += Theme.WidthOf(combos, Theme.Small) + 16f;

            var right = r.xMax - 12f;
            if (Theme.Button(new Rect(right - 70f, y, 70f, 30f), $"닫기 {Theme.Hint("Esc")}", style: Theme.Chip, outline: true)) Close();
            right -= 78f;
            if (Theme.Button(new Rect(right - 104f, y, 104f, 30f), "■ 모델에 놓기", style: Theme.Chip, outline: true)) Place();
            right -= 112f;
            if (Theme.Button(new Rect(right - 150f, y, 150f, 30f), "＋ 현재 피규어 저장", on: true, style: Theme.Chip)) Save();
            right -= 158f;

            // 이름 칸 (남는 자리)
            var nameW = Mathf.Clamp(right - x - 50f, 80f, 220f);
            if (right - x > 130f)
            {
                GUI.Label(new Rect(right - nameW - 40f, y + 5f, 40f, 22f), "이름", Theme.Muted);
                GUI.SetNextControlName("lbFigureName");
                var next = GUI.TextField(new Rect(right - nameW, y, nameW, 30f), figureName, 24, Theme.Field);
                if (next != figureName) { figureName = next; loadedId = null; }
                Typing = GUI.GetNameOfFocusedControl() == "lbFigureName";
                if (Typing && Event.current.type == EventType.MouseDown && !new Rect(right - nameW, y, nameW, 30f).Contains(Event.current.mousePosition))
                    GUI.FocusControl(null);
            }
        }

        void DrawViewer(Rect r)
        {
            var e = Event.current;
            Theme.Fill(r, Theme.Panel, 8f);
            if (preview.Texture != null) GUI.DrawTexture(r, preview.Texture, ScaleMode.StretchToFill, false);
            Theme.Frame(r, Theme.Border, 1f, 8f);

            // 끌기 = 돌리기, 휠 = 확대
            if (e.type == EventType.MouseDown && r.Contains(e.mousePosition)) dragging = true;
            if (e.type == EventType.MouseUp) dragging = false;
            if (dragging && e.type == EventType.MouseDrag)
            {
                targetYaw += e.delta.x * 0.5f;
                targetPitch = Mathf.Clamp(targetPitch + e.delta.y * 0.3f, -60f, 80f);
                preview.Yaw = targetYaw;
                preview.Pitch = targetPitch;
            }
            if (e.type == EventType.ScrollWheel && r.Contains(e.mousePosition)) preview.Zoom = Mathf.Clamp(preview.Zoom * (e.delta.y > 0 ? 0.9f : 1.1f), 0.5f, 3f);

            // 카메라 프리셋 (왼쪽 위) · 자동 회전 (오른쪽 위) · 랜덤 조합 (오른쪽 아래)
            var x = r.x + 8f;
            foreach (var (label, yaw, pitch) in new[] { ("정면", 0f, 6f), ("측면", 90f, 6f), ("후면", 180f, 6f), ("초기화", -25f, 12f) })
            {
                var w = Theme.WidthOf(label, Theme.Chip) + 4f;
                if (Theme.Button(new Rect(x, r.y + 8f, w, 26f), label, style: Theme.Chip, outline: true))
                {
                    targetYaw = Nearest(yaw);
                    targetPitch = pitch;
                    if (label == "초기화") { preview.Zoom = 1f; autoRotate = false; }
                }
                x += w + 4f;
            }
            const string spin = "◎ 자동 회전";
            var sw = Theme.WidthOf(spin, Theme.Chip) + 4f;
            if (Theme.Button(new Rect(r.xMax - sw - 8f, r.y + 8f, sw, 26f), spin, autoRotate, style: Theme.Chip, outline: true)) autoRotate = !autoRotate;
            if (Theme.Button(new Rect(r.xMax - 128f, r.yMax - 46f, 120f, 38f), "<b>⚄ 랜덤 조합</b>", on: true, style: Theme.Chip)) Randomize();

            if (Time.unscaledTime < toastUntil && toast.Length > 0)
            {
                var tw = Mathf.Min(r.width - 160f, Theme.WidthOf(toast, Theme.Small) + 24f);
                var tr = new Rect(r.center.x - tw / 2f, r.yMax - 44f, tw, 30f);
                Theme.Fill(tr, new Color(0f, 0f, 0f, 0.65f), 6f);
                GUI.Label(tr, toast, CenterSmall);
            }
        }

        /// <summary>지금 돌아간 각도에서 가장 가까운 같은 방향 (빙빙 돌지 않게)</summary>
        float Nearest(float yaw) => targetYaw + Mathf.DeltaAngle(targetYaw, yaw);

        void DrawGallery(Rect r)
        {
            Theme.Fill(r, Theme.Panel, 8f);
            Theme.Frame(r, Theme.Border, 1f, 8f);
            var all = library.Gallery.All.ToList();
            GUI.Label(new Rect(r.x + 10f, r.y + 6f, r.width, 18f), $"갤러리 컬렉션 {Theme.Hint($"기본 {library.Gallery.Presets.Count} · 내 피규어 {library.Gallery.Mine.Count}")}", Theme.Caption);
            var view = new Rect(r.x + 6f, r.y + 26f, r.width - 12f, r.height - 30f);
            var content = new Rect(0f, 0f, all.Count * (CardW + 8f), view.height - 14f);
            var e = Event.current;
            if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition)) { galleryScroll.x += e.delta.y * 30f; e.Use(); }
            galleryScroll = GUI.BeginScrollView(view, galleryScroll, content, true, false, GUI.skin.horizontalScrollbar, GUIStyle.none);
            for (var i = 0; i < all.Count; i++)
            {
                var f = all[i];
                var card = new Rect(i * (CardW + 8f), 0f, CardW, content.height);
                var on = f.Id == loadedId;
                Theme.Fill(card, on ? Color.Lerp(Theme.Card, Theme.Accent, 0.2f) : Theme.Card, 7f);
                Theme.Frame(card, on ? Theme.Accent : Theme.Border, on ? 2f : 1f, 7f);
                if (library.PartOf(f) is { } part && thumbs.Get(part) is { } tex)
                    GUI.DrawTexture(new Rect(card.x + 6f, card.y + 4f, card.width - 12f, card.height - 26f), tex, ScaleMode.ScaleToFit, true);
                GUI.Label(new Rect(card.x + 4f, card.yMax - 21f, card.width - 8f, 18f), (f.Preset ? Theme.Hint("★ ") : "") + f.Name, CenterSmall);
                if (!f.Preset && GUI.Button(new Rect(card.xMax - 22f, card.y + 2f, 20f, 20f), Theme.Hint("×"), Theme.Icon))
                {
                    library.Gallery.Remove(f.Id);
                    Toast($"갤러리에서 지움: {f.Name}");
                    break;
                }
                if (GUI.Button(card, GUIContent.none, GUIStyle.none)) Load(f);
            }
            GUI.EndScrollView();
        }

        static GUIStyle? centerSmall;
        static GUIStyle CenterSmall => centerSmall ??= new GUIStyle(Theme.Small) { alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip };
    }
}
