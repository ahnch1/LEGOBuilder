#nullable enable
using System.Collections.Generic;
using LEGOBuilder.App.Render;
using LEGOBuilder.App.View;
using LEGOBuilder.Core.Model;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>선택 모드의 끌어 옮기기: 고른 블록 위에서 끌면 바닥과 나란히 1칸씩 (고스트, 겹치면 빨강), 놓으면 Move 한 번</summary>
    public sealed partial class SelectionTool
    {
        // 끌어 옮기기: 잡은 점을 지나는 수평면 위에서 움직인 만큼 (스터드로 반올림)
        bool grab;
        Plane grabPlane;
        Vector3 grabFrom;
        Vector2Int grabDelta;
        List<BrickInstance>? grabPreview;
        string? grabWhy;

        bool TryGrab(Vector2 pos)
        {
            if (!Active || selection.Count == 0 || Additive || Alt) return false;
            if (!edit.TryHit(pos, out var hit) || hit.Brick == null || !Has(hit.Brick)) return false;
            grabFrom = MeshConvert.ToUnity(hit.Point);
            grabPlane = new Plane(Vector3.up, grabFrom);
            return true;
        }

        void DragTo(Vector2 screen)
        {
            if (!Active) return;
            var ray = cam.ScreenPointToRay(screen);
            if (!grabPlane.Raycast(ray, out var enter) || enter > cam.farClipPlane) return;
            var d = ray.GetPoint(enter) - grabFrom;
            var delta = new Vector2Int(Mathf.RoundToInt(d.x), Mathf.RoundToInt(d.z));
            if (grab && delta == grabDelta) return;
            grab = true;
            grabDelta = delta;
            grabPreview = edit.Editor.CheckMove(selection, delta.x, 0, delta.y, out grabWhy);
            edit.SetStatus(grabWhy != null && delta != Vector2Int.zero ? grabWhy : $"옮기는 중: x {delta.x:+0;-0;0} · z {delta.y:+0;-0;0} (오른쪽 클릭 · Esc 취소)");
        }

        void Drop(Vector2 screen)
        {
            if (!grab) return;
            DragTo(screen);
            var d = grabDelta;
            EndGrab();
            if (d != Vector2Int.zero) Move(d.x, 0, d.y);
            else edit.SetStatus("제자리");
        }

        void CancelGrab()
        {
            if (!grab) return;
            EndGrab();
            edit.SetStatus("옮기기 취소");
        }

        void EndGrab()
        {
            grab = false;
            grabPreview = null;
            grabDelta = Vector2Int.zero;
        }

        void DrawMarks()
        {
            if (!Ui.EditVisible) return;
            var spec = edit.Editor.Spec;
            if (grab && grabPreview != null && grabDelta != Vector2Int.zero)
            {
                foreach (var b in selection) ghosts.DrawMark(b, FadedMark, spec);
                foreach (var n in grabPreview) ghosts.DrawPlacement(n, grabWhy == null, spec);
                return;
            }
            foreach (var b in selection) ghosts.DrawMark(b, MarkColor, spec);
            if (!input.Grabbing && input.Pointer is { } p && edit.TryHit(p, out var hit) && hit.Brick is { } h && !Has(h))
                ghosts.DrawMark(h, HoverColor, spec);
        }
    }
}
