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
    /// 마우스 · 터치 · 키보드 → 카메라 (계획서 7장: 포인터 하나로 통합)
    ///   마우스: 왼쪽 끌기 = 회전, 오른쪽 · 가운데 끌기 = 이동, 휠 = 확대 (커서 쪽)
    ///   터치:   한 손가락 = 회전, 두 손가락 = 이동 + 벌리기/오므리기 확대
    ///   키:     1~7 = 시점(등각 · 정면 · 후면 · 좌 · 우 · 상 · 하), F = 전체 보기, P = 원근/직교
    /// 화면 버튼(HUD) 위에서 시작한 끌기는 카메라에 주지 않음.
    /// </summary>
    public sealed class ViewerInput : MonoBehaviour
    {
        CameraRig rig = null!;
        Func<Vector2, bool> isOverUi = _ => false;
        bool mouseDragAllowed;
        bool touchAllowed;
        float lastPinch;
        Vector2 lastCentroid;
        int lastTouchCount;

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
            if (Touch.activeTouches.Count > 0) HandleTouch();
            else
            {
                lastTouchCount = 0;
                HandleMouse();
            }
            HandleKeys();
        }

        void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var pos = mouse.position.ReadValue();
            var anyPressed = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame;
            if (anyPressed) mouseDragAllowed = !isOverUi(pos);

            var delta = mouse.delta.ReadValue();
            if (mouseDragAllowed && delta != Vector2.zero)
            {
                if (mouse.leftButton.isPressed) rig.Orbit(delta);
                else if (mouse.rightButton.isPressed || mouse.middleButton.isPressed) rig.Pan(delta);
            }

            var scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f && !isOverUi(pos))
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
                // 손가락 수가 바뀌면 기준을 다시 잡음 (튀지 않게)
                if (lastTouchCount == 0) touchAllowed = !isOverUi(touches[0].screenPosition);
                lastTouchCount = count;
                if (count >= 2)
                {
                    lastCentroid = (touches[0].screenPosition + touches[1].screenPosition) * 0.5f;
                    lastPinch = Vector2.Distance(touches[0].screenPosition, touches[1].screenPosition);
                }
                return;
            }
            if (!touchAllowed) return;

            if (count == 1)
            {
                rig.Orbit(touches[0].delta);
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
            if (kb == null) return;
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
