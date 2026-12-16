#nullable enable
using System;
using LEGOBuilder.App.Render;
using LEGOBuilder.App.View;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Editing;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LEGOBuilder.App.Edit
{
    public enum EditMode { View, Place, Paint, Erase, Joint, Select }

    /// <summary>
    /// 직접 쌓기 (계획서 M2): 포인터 → 레이캐스트 → 고스트, 클릭으로 놓기 · 칠하기 · 지우기.
    ///   키: B 놓기, C 칠하기, X 지우기, V · Esc 보기, R / Shift+R 회전(45°), Delete 가리킨 블록 지우기,
    ///   Ctrl+Z 되돌리기, Ctrl+Y · Ctrl+Shift+Z 다시 하기 (최근 10번), Ctrl+S 저장, PageDown / PageUp 레이어 (M4)
    ///   Ctrl+C 가리킨 블록 복사 (부품 · 색 · 회전 · 부위 색 · 관절 각도) → 놓기 모드, Ctrl+V 복사한 블록 놓기 모드로 (M8)
    ///   S 선택 (M8 박스 선택: SelectionTool), 자유 모드를 끄면 공중에 뜬 자리는 고스트가 빨강
    ///   J 관절 (M7: 클릭한 관절 부품을 골라 JointPanel 에서 각도 · 슬롯 색)
    ///   마우스 오른쪽 클릭(끌지 않고) = 가리킨 블록 지우기 (보기 모드 빼고)
    /// 판정 · 모델 변경은 Core 의 ModelEditor 가 하고, 여기서는 입력과 그리기만.
    /// </summary>
    public sealed class EditController : MonoBehaviour
    {
        ModelEditor editor = null!;
        Camera cam = null!;
        ViewerInput input = null!;
        BrickRenderer bricks = null!;
        GhostRenderer ghosts = null!;

        RayHit? hover;
        PlacementCandidate? candidate;

        public EditMode Mode
        {
            get => mode;
            set { mode = value; if (value != EditMode.Joint) selected = -1; }
        }
        EditMode mode = EditMode.Place;
        int selected = -1, selectedCount; // 관절 모드에서 고른 블록 자리 (블록 수가 바뀌면 풀림)

        /// <summary>관절 모드에서 고른 블록 (M7)</summary>
        public BrickInstance? Selected =>
            selected >= 0 && selected < editor.Model.Bricks.Count && editor.Model.Bricks.Count == selectedCount ? editor.Model.Bricks[selected] : null;
        public PartDef CurrentPart { get; set; } = null!;
        /// <summary>고른 색 (불투명도 포함). 팔레트에서 고르면 그 색의 기본 불투명도</summary>
        public LegoColor CurrentColor { get; set; }

        /// <summary>불투명도 (1 미만 = 반투명 블록, M3)</summary>
        public float Opacity
        {
            get => CurrentColor.A;
            set => CurrentColor = CurrentColor.WithAlpha(value);
        }

        /// <summary>최근 놓거나 칠한 색</summary>
        public RecentColors Recent { get; } = new RecentColors(10);
        public int Rotation { get; private set; }
        public ModelEditor Editor => editor;

        /// <summary>선택 모드에서 고른 블록이 있음 (SelectionTool 이 연결): Esc · R · Ctrl+C/V 를 선택 도구에 양보</summary>
        public Func<bool> SelectionBusy { get; set; } = () => false;

        /// <summary>Ctrl+S (저장 창 열기 등, ViewerApp 이 연결)</summary>
        public Action? SaveRequested { get; set; }

        /// <summary>마지막 동작 결과 (화면 아래 안내)</summary>
        public string Status { get; private set; } = "";

        /// <summary>블록을 놓을 때마다 (브릭 패널의 자주 쓰는 순)</summary>
        public event Action<PartDef>? Placed;

        public void Init(ModelEditor editor, Camera cam, ViewerInput input, BrickRenderer bricks, GhostRenderer ghosts, PartDef part, LegoColor color)
        {
            (this.editor, this.cam, this.input, this.bricks, this.ghosts) = (editor, cam, input, bricks, ghosts);
            (CurrentPart, CurrentColor) = (part, color);
            input.Clicked += Click;
            editor.Changed += () => bricks.Load(editor.Model, editor.Spec, editor.IsVisible);
        }

        public void Rotate(int steps) => Rotation = Placement.Mod8(Rotation + steps);

        void Update()
        {
            if (editor == null) return;
            HandleKeys();

            hover = null;
            candidate = null;
            if (Mode != EditMode.View && input.Pointer is { } p && TryHit(p, out var hit))
            {
                hover = hit;
                if (Mode == EditMode.Place) candidate = WithTemplate(editor.Preview(CurrentPart, Rotation, CurrentColor, hit));
            }

            if (!Ui.EditVisible) return; // 스크린샷 · 감상 모드: 고스트 없음
            if (Selected is { } sel) ghosts.DrawMark(sel, SelectColor, editor.Spec);
            if (candidate is { } c) ghosts.DrawPlacement(c.Brick, c.Valid, editor.Spec);
            else if (hover?.Brick is { } b)
            {
                if (Mode == EditMode.Erase) ghosts.DrawMark(b, GhostRenderer.EraseColor, editor.Spec);
                else if (Mode == EditMode.Paint) ghosts.DrawMark(b, WithAlpha(MeshConvert.ToUnity(CurrentColor), 0.7f), editor.Spec);
            }
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || input.KeysBlocked()) return;
            if (kb.ctrlKey.isPressed)
            {
                if (kb.zKey.wasPressedThisFrame) { if (kb.shiftKey.isPressed) Redo(); else Undo(); }
                if (kb.yKey.wasPressedThisFrame) Redo();
                if (kb.sKey.wasPressedThisFrame) SaveRequested?.Invoke();
                if (SelectionBusy()) return; // 선택 모드에서 고른 것이 있으면 Ctrl+C/V 는 쓰지 않음 (Ctrl+D 복제)
                if (kb.cKey.wasPressedThisFrame && hover?.Brick is { } copied) Copy(copied);
                if (kb.vKey.wasPressedThisFrame && copy is { } t) Copy(t);
                return;
            }
            if (kb.pageDownKey.wasPressedThisFrame) StepLayer(-1);
            if (kb.pageUpKey.wasPressedThisFrame) StepLayer(1);
            if (kb.bKey.wasPressedThisFrame) Mode = EditMode.Place;
            if (kb.cKey.wasPressedThisFrame) Mode = EditMode.Paint;
            if (kb.xKey.wasPressedThisFrame) Mode = EditMode.Erase;
            if (kb.jKey.wasPressedThisFrame) Mode = EditMode.Joint;
            if (kb.sKey.wasPressedThisFrame) Mode = EditMode.Select;
            if (kb.vKey.wasPressedThisFrame || (kb.escapeKey.wasPressedThisFrame && !SelectionBusy())) Mode = EditMode.View;
            if (kb.rKey.wasPressedThisFrame && !SelectionBusy()) Rotate(kb.shiftKey.isPressed ? -1 : 1);
            if (kb.deleteKey.wasPressedThisFrame && Mode != EditMode.Select && hover?.Brick is { } b) Erase(b);
        }

        /// <summary>클릭 · 탭 처리 (명령줄 -lbClick 도 이것을 부름)</summary>
        public void Click(Vector2 screenPos, ViewerInput.Button button)
        {
            if (Mode == EditMode.View || Mode == EditMode.Select || !Ui.EditVisible || !TryHit(screenPos, out var hit)) return;
            if (button == ViewerInput.Button.Secondary)
            {
                if (hit.Brick != null) Erase(hit.Brick);
                return;
            }
            switch (Mode)
            {
                case EditMode.Place:
                    var c = WithTemplate(editor.Preview(CurrentPart, Rotation, CurrentColor, hit));
                    var placed = editor.Place(c);
                    if (placed) { Recent.Use(CurrentColor); Placed?.Invoke(CurrentPart); }
                    Status = placed ? $"놓음: {Label(c.Brick)}"
                        : c.Brick.Y < 0 ? "바닥 아래에는 놓을 수 없음"
                        : c.Floating ? "받침이 없어 놓을 수 없음 (설정에서 자유 모드를 켜면 공중에 놓을 수 있음)"
                        : $"겹쳐서 놓을 수 없음{(c.Blocker != null ? $" ({Label(c.Blocker)})" : "")}";
                    break;
                case EditMode.Paint:
                    if (hit.Brick != null && editor.Recolor(hit.Brick, CurrentColor) != null)
                    {
                        Recent.Use(CurrentColor);
                        Status = $"칠함: {ColorLabel(CurrentColor)}";
                    }
                    break;
                case EditMode.Erase:
                    if (hit.Brick != null) Erase(hit.Brick);
                    break;
                case EditMode.Joint:
                    Select(hit.Brick);
                    break;
            }
        }

        BrickInstance? copy; // Ctrl+C 로 복사한 블록 (부위 색 · 관절 각도를 놓을 때 그대로)

        /// <summary>블록 복사 (M8): 부품 · 색 · 회전을 놓기 설정으로, 부위 색 · 관절 각도는 같은 부품 · 색을 놓을 때 붙임</summary>
        public void Copy(BrickInstance b)
        {
            copy = b;
            (CurrentPart, CurrentColor, Rotation) = (b.Part, b.Color, b.R);
            Mode = EditMode.Place;
            Status = $"복사함: {Label(b)} (Ctrl+V 로 다시)";
        }

        PlacementCandidate WithTemplate(PlacementCandidate c) =>
            copy is { } t && t.Part == c.Brick.Part && t.Color == c.Brick.Color && (t.Slots != null || t.Joints != null)
                ? c with { Brick = c.Brick with { Slots = t.Slots, Joints = t.Joints } }
                : c;

        /// <summary>관절 모드: 블록 고르기 (관절 · 색 슬롯이 없는 부품도 고를 수 있음, 패널이 안내)</summary>
        public void Select(BrickInstance? b)
        {
            selected = b == null ? -1 : editor.Model.Bricks.IndexOf(b);
            selectedCount = editor.Model.Bricks.Count;
            Status = b == null ? "" : b.Part.Joints.Count > 0 || b.Part.ColorSlots.Count > 1 ? $"고름: {Label(b)}" : $"고름: {Label(b)} (관절 없음)";
        }

        /// <summary>고른 블록의 관절 각도 (merge = 슬라이더 끄는 중, 되돌리기 하나로 합침)</summary>
        public void SetJoint(string jointId, float angle, bool merge)
        {
            if (Selected is { } b && editor.SetJoint(b, jointId, angle, merge) != null) Status = $"관절 {jointId} {angle:0}°";
        }

        /// <summary>고른 블록의 색 슬롯 하나를 지금 색으로</summary>
        public void PaintSlot(string slot)
        {
            if (Selected is not { } b || editor.RecolorSlot(b, slot, CurrentColor) == null) return;
            Recent.Use(CurrentColor);
            Status = $"칠함: {slot} {ColorLabel(CurrentColor)}";
        }

        public void Undo() => Status = editor.Undo() ? $"되돌림 (남은 기록 {editor.UndoCount})" : $"되돌릴 것 없음 (최근 {ModelEditor.HistoryLimit}번까지 기록)";
        public void Redo() => Status = editor.Redo() ? $"다시 함 (남은 기록 {editor.RedoCount})" : "다시 할 것 없음";

        /// <summary>레이어 한 단계 (플레이트 1장) 내리기 · 올리기. 맨 위를 넘으면 전부 보기</summary>
        public void StepLayer(int delta)
        {
            var top = editor.TopLayer;
            var cur = editor.LayerLimit ?? top + 1;
            var next = Mathf.Clamp(cur + delta, 0, top + 1);
            editor.LayerLimit = next > top ? (int?)null : next;
        }

        void Erase(BrickInstance b)
        {
            if (editor.Remove(b)) Status = $"지움: {Label(b)}";
        }

        public void SetStatus(string text) => Status = text;

        public bool TryHit(Vector2 screenPos, out RayHit hit)
        {
            var ray = cam.ScreenPointToRay(screenPos);
            return editor.Raycast(MeshConvert.ToCore(ray.origin), MeshConvert.ToCore(ray.direction), out hit);
        }

        public static string Label(BrickInstance b) => $"{PartLabel(b.Part)} {ColorLabel(b.Color)}";

        /// <summary>"red" · "trans_clear 50%" (불투명도는 반투명일 때만)</summary>
        public static string ColorLabel(LegoColor c) => c.IsTransparent ? $"{c.Name} {Mathf.RoundToInt(c.A * 100)}%" : c.Name;

        /// <summary>"brick_2x4" → "브릭 2×4"</summary>
        public static string PartLabel(PartDef p) => PartCatalog.Label(p);

        static readonly Color SelectColor = new Color(1f, 0.85f, 0.2f, 0.35f);

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
