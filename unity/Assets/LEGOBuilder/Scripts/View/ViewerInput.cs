#nullable enable
using System;
using LEGOBuilder.Core.View;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace LEGOBuilder.App.View
{
    /// <summary>
    /// 마우스 · 터치 · 키보드 → 카메라 + 클릭 (계획서 7장: 포인터 하나로 통합)
    ///   마우스: 왼쪽 끌기 = 회전, 오른쪽 · 가운데 끌기 = 이동, 휠 = 확대 (커서 쪽)
    ///   터치:   한 손가락 = 회전, 두 손가락 = 이동 + 벌리기/오므리기 확대
    ///   키:     1~7 = 시점(등각 · 정면 · 후면 · 좌 · 우 · 상 · 하), F = 전체 보기, P = 원근/직교
    /// 조금만 움직이고 뗀 것은 끌기가 아니라 클릭(탭) → Clicked (편집에 씀).
    /// 상자 끌기 (M8 박스 선택): BoxMode 가 참이면 왼쪽 끌기 · 한 손가락 끌기는 회전 대신 BoxDrag (시작, 지금) → 뗄 때 BoxDone.
    /// 끌어 옮기기: 누른 곳에서 GrabMode 가 참이면 (선택한 블록 위) 왼쪽 끌기 · 한 손가락 끌기 = GrabDrag (시작, 지금) → 뗄 때 GrabDone,
    ///   끄는 중 오른쪽 버튼 · 두 번째 손가락 = GrabCancel.
    /// 화면 버튼(HUD) 위에서 시작한 누름은 카메라 · 클릭에 주지 않음.
    /// </summary>
    public sealed class ViewerInput : MonoBehaviour
    {
        public enum Button { Primary, Secondary }

        /// <summary>클릭 · 탭 (화면 좌표, 아래가 0)</summary>
        public event Action<Vector2, Button>? Clicked;

        /// <summary>상자 끌기 중 (시작, 지금 위치) · 끝 (시작, 끝). 화면 좌표, 아래가 0</summary>
        public event Action<Vector2, Vector2>? BoxDrag, BoxDone;

        /// <summary>참이면 왼쪽 끌기 = 상자 (선택 모드)</summary>
        public Func<bool> BoxMode { get; set; } = () => false;
        bool boxing;

        /// <summary>끌어 옮기기 중 (시작, 지금) · 끝 (시작, 끝) · 취소. 화면 좌표, 아래가 0</summary>
        public event Action<Vector2, Vector2>? GrabDrag, GrabDone;
        public event Action? GrabCancel;

        /// <summary>누른 곳 (화면 좌표) 에서 끌면 옮기기인지 (선택 모드: 선택한 블록 위)</summary>
        public Func<Vector2, bool> GrabMode { get; set; } = _ => false;
        bool grabArmed, grabbing;

        /// <summary>끌어 옮기는 중</summary>
        public bool Grabbing => grabbing;

        CameraRig rig = null!;
        Func<Vector2, bool> isOverUi = _ => false;
        bool pressAllowed, dragging, tapCandidate;
        Vector2 pressPos;
        float lastPinch;
        Vector2 lastCentroid;
        int lastTouchCount;

        /// <summary>고스트를 보여 줄 포인터 위치 (화면 버튼 위면 null). 터치는 마지막으로 닿은 곳</summary>
        public Vector2? Pointer { get; private set; }

        /// <summary>테스트 · 스크린샷용: 이 위치를 포인터로 고정</summary>
        public Vector2? PointerOverride { get; set; }

        /// <summary>글자 입력 중 (저장 이름 등) 이면 true → 단축키를 받지 않음</summary>
        public Func<bool> KeysBlocked { get; set; } = () => false;

        public void Init(CameraRig rig, Func<Vector2, bool> isOverUi)
        {
            this.rig = rig;
            this.isOverUi = isOverUi;
        }

        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() => EnhancedTouchSupport.Disable();

        void Update()
        {
            if (rig == null) return;
            if (Touch.activeTouches.Count > 0 || lastTouchCount > 0) HandleTouch();
            else HandleMouse();
            HandleKeys();
            if (PointerOverride is { } p) Pointer = p;
        }

        /// <summary>이만큼(픽셀) 넘게 움직여야 끌기. 고해상도 화면은 더 크게</summary>
        static float DragThreshold => 6f * (Screen.dpi > 0 ? Mathf.Max(1f, Screen.dpi / 96f) : 1f);

        void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var pos = mouse.position.ReadValue();
            var overUi = isOverUi(pos);
            Pointer = overUi ? (Vector2?)null : pos;

            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
            {
                if (grabbing) { grabbing = grabArmed = false; GrabCancel?.Invoke(); pressAllowed = false; }
                else
                {
                    pressAllowed = !overUi;
                    dragging = false;
                    pressPos = pos;
                    grabArmed = pressAllowed && mouse.leftButton.wasPressedThisFrame && GrabMode(pos);
                }
            }
            var anyHeld = mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed;
            if (anyHeld && pressAllowed && !dragging && (pos - pressPos).magnitude > DragThreshold) dragging = true;

            var delta = mouse.delta.ReadValue();
            if (pressAllowed && dragging && mouse.leftButton.isPressed && grabArmed)
            {
                grabbing = true;
                GrabDrag?.Invoke(pressPos, pos);
            }
            else if (pressAllowed && dragging && mouse.leftButton.isPressed && (boxing || BoxMode()))
            {
                boxing = true;
                BoxDrag?.Invoke(pressPos, pos);
            }
            else if (pressAllowed && dragging && delta != Vector2.zero)
            {
                if (mouse.leftButton.isPressed) rig.Orbit(delta);
                else if (mouse.rightButton.isPressed || mouse.middleButton.isPressed) rig.Pan(delta);
            }

            if (mouse.leftButton.wasReleasedThisFrame)
            {
                if (grabbing) GrabDone?.Invoke(pressPos, pos);
                grabbing = grabArmed = false;
            }
            if (boxing && mouse.leftButton.wasReleasedThisFrame)
            {
                boxing = false;
                BoxDone?.Invoke(pressPos, pos);
            }
            if (pressAllowed && !dragging)
            {
                if (mouse.leftButton.wasReleasedThisFrame) Clicked?.Invoke(pos, Button.Primary);
                else if (mouse.rightButton.wasReleasedThisFrame) Clicked?.Invoke(pos, Button.Secondary);
            }

            var scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f && !overUi)
            {
                // Windows 는 한 칸에 120, 다른 곳은 1 인 경우가 있어 맞춤
                var notches = Mathf.Abs(scroll) >= 30f ? scroll / 120f : scroll;
                rig.Zoom(Mathf.Pow(0.88f, notches), pos);
            }
        }

        void HandleTouch()
        {
            var touches = Touch.activeTouches;
            var count = touches.Count;
            if (count != lastTouchCount)
            {
                if (lastTouchCount == 0)
                {
                    // 첫 손가락: 탭이 될 수도, 회전이 될 수도
                    pressPos = touches[0].screenPosition;
                    pressAllowed = !isOverUi(pressPos);
                    dragging = false;
                    tapCandidate = pressAllowed;
                    grabArmed = pressAllowed && GrabMode(pressPos);
                }
                else if (count == 0)
                {
                    // 모두 뗌: 거의 안 움직였으면 탭
                    if (tapCandidate && !dragging) Clicked?.Invoke(pressPos, Button.Primary);
                    if (boxing) BoxDone?.Invoke(pressPos, Pointer ?? pressPos);
                    if (grabbing) GrabDone?.Invoke(pressPos, Pointer ?? pressPos);
                    boxing = grabbing = grabArmed = false;
                    tapCandidate = false;
                }
                if (count >= 2)
                {
                    tapCandidate = false; // 두 손가락이 되면 탭 아님
                    if (boxing) BoxDrag?.Invoke(pressPos, pressPos); // 상자 취소 (빈 상자)
                    boxing = false;
                    if (grabbing) GrabCancel?.Invoke(); // 두 손가락 = 옮기기 취소
                    grabbing = grabArmed = false;
                    lastCentroid = (touches[0].screenPosition + touches[1].screenPosition) * 0.5f;
                    lastPinch = Vector2.Distance(touches[0].screenPosition, touches[1].screenPosition);
                }
                lastTouchCount = count;
                return;
            }
            if (!pressAllowed || count == 0) return;

            if (count == 1)
            {
                var p = touches[0].screenPosition;
                Pointer = p;
                if (!dragging && (p - pressPos).magnitude > DragThreshold) dragging = true;
                if (dragging && grabArmed && lastTouchCount == 1)
                {
                    grabbing = true;
                    GrabDrag?.Invoke(pressPos, p);
                }
                else if (dragging && (boxing || BoxMode()) && lastTouchCount == 1)
                {
                    boxing = true;
                    BoxDrag?.Invoke(pressPos, p);
                }
                else if (dragging) rig.Orbit(touches[0].delta);
                return;
            }
            var centroid = (touches[0].screenPosition + touches[1].screenPosition) * 0.5f;
            var pinch = Vector2.Distance(touches[0].screenPosition, touches[1].screenPosition);
            rig.Pan(centroid - lastCentroid);
            if (lastPinch > 1f && pinch > 1f) rig.Zoom(lastPinch / pinch, centroid);
            lastCentroid = centroid;
            lastPinch = pinch;
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || KeysBlocked() || kb.ctrlKey.isPressed) return;
            if (kb.digit1Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Iso);
            if (kb.digit2Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Front);
            if (kb.digit3Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Back);
            if (kb.digit4Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Left);
            if (kb.digit5Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Right);
            if (kb.digit6Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Top);
            if (kb.digit7Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Bottom);
            if (kb.fKey.wasPressedThisFrame) rig.Fit();
            if (kb.pKey.wasPressedThisFrame) rig.ToggleProjection();
        }
    }
}
