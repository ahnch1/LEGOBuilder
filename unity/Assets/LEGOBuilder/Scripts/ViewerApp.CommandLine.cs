#nullable enable
using System;
using System.Collections;
using System.Linq;
using LEGOBuilder.App.Edit;
using LEGOBuilder.App.Render;
using LEGOBuilder.App.View;
using LEGOBuilder.Core;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Editing;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.View;
using UnityEngine;

namespace LEGOBuilder.App
{
    /// <summary>ViewerApp 의 명령줄 처리 (확인 · 자동 테스트용, 목록은 ViewerApp 설명 참고)</summary>
    public sealed partial class ViewerApp
    {
        static readonly string[] Args = Environment.GetCommandLineArgs();

        /// <summary>성능 측정: 60fps 상한 · 수직 동기를 풀어 여유를 봄</summary>
        static BrickModel StressModelUncapped(PartDb db, int count)
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            return StressModel.Create(db, count);
        }

        static string? Arg(string name)
        {
            var i = Array.IndexOf(Args, name);
            return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null;
        }

        static bool Flag(string name) => Array.IndexOf(Args, name) >= 0;

        /// <summary>"1,2,-3" → 정수 배열 (없거나 틀리면 null)</summary>
        static int[]? Ints(string name)
        {
            if (Arg(name) is not { } v) return null;
            var parts = v.Split(',');
            var result = new int[parts.Length];
            for (var i = 0; i < parts.Length; i++) if (!int.TryParse(parts[i], out result[i])) return null;
            return result;
        }

        void ApplyCommandLine()
        {
            if (Arg("-lbImport") is { } import) exchange!.Import(import);
            if (Flag("-lbNew"))
            {
                if (NewModel.TryParse(Arg("-lbNew"), out var nw, out var nd)) Replace(NewModel.Create(nw, nd));
                else newPanel!.Show();
            }
            if (Arg("-lbView") is { } viewArg && Enum.TryParse<ViewPreset>(viewArg, true, out var preset))
            {
                rig!.SetPreset(preset);
                rig.SnapToGoal();
            }
            if (Flag("-lbOrtho")) rig!.ToggleProjection();
            if (Arg("-lbMode") is { } mode && Enum.TryParse<EditMode>(mode, true, out var m)) edit!.Mode = m;
            if (Arg("-lbPart") is { } partId && db.TryGet(partId, out var part)) edit!.CurrentPart = part;
            if (Arg("-lbRot") is { } rot && int.TryParse(rot, out var r)) edit!.Rotate(r);
            if (Arg("-lbColor") is { } color && Palette.TryResolve(color, out var c)) edit!.CurrentColor = c;
            if (Arg("-lbAlpha") is { } alpha && float.TryParse(alpha, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var a)) edit!.Opacity = a;
            if (Arg("-lbPointer") is { } ptr && ptr.Split(',') is { Length: 2 } xy &&
                float.TryParse(xy[0], out var px) && float.TryParse(xy[1], out var py))
                input!.PointerOverride = new Vector2(px, py);
            if (Arg("-lbLight") is { } light && LightingPreset.Find(light) is { } lp) view!.SetPreset(lp);
            if (Arg("-lbShadow") is { } shadow && Enum.TryParse<ShadowLevel>(shadow, true, out var sq)) view!.SetShadows(sq);
            if (Flag("-lbShowcase")) view!.SetShowcase(true);
            if (Flag("-lbExchange")) exchange!.Show();
            ApplyFigureCommandLine();
            if (Flag("-lbSettings")) GetComponent<ViewPanel>().IsOpen = true;
            if (Flag("-lbMenu")) GetComponent<ViewerHud>().MenuOpen = true;
            if (Arg("-lbFilter") is { } filter) GetComponent<BrickPanel>().SetFilter(filter);
            if (Flag("-lbNoBaseplate")) view!.SetBaseplate(false);
            if (Arg("-lbTurntable") is { } tt && float.TryParse(tt, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var speed))
            {
                view!.SetTurntableSpeed(speed);
                view.SetTurntable(true);
            }
            if (Arg("-lbFree") is { } free) AppSettings.SetFreePlacement(free != "off", save: false); // 저장된 설정은 그대로
            if (Arg("-lbLayer") is { } layer && int.TryParse(layer, out var lim)) edit!.Editor.LayerLimit = lim;
            if (Arg("-lbShot") is { } shot) StartCoroutine(ScreenshotAndQuit(shot));
        }

        IEnumerator ScreenshotAndQuit(string path)
        {
            while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null; // 스플래시 페이드가 화면을 어둡게 덮음
            for (var i = 0; i < 10; i++) yield return null; // 그림자 · 조명이 자리 잡도록 몇 프레임
            if (Flag("-lbClick") && input!.PointerOverride is { } click)
            {
                edit!.Click(click, ViewerInput.Button.Primary);
                Debug.Log($"클릭 ({click.x}, {click.y}): {edit.Status}");
            }
            // M7: 관절 모드에서 클릭으로 고른 블록에 -lbJoint 관절=각도[,관절=각도] · -lbSlot 슬롯 (지금 색으로)
            foreach (var pair in (Arg("-lbJoint") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=');
                if (kv.Length == 2 && float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var deg))
                    edit!.SetJoint(kv[0], deg, false);
                Debug.Log($"관절 {pair}: {edit!.Status}");
            }
            // M8 박스 선택: -lbBox x0,y0,x1,y1 (화면 좌표, 선택 모드) → -lbMove dx,dy,dz (스터드 · 플레이트) · -lbTurnSel 90°횟수 · -lbDupSel · -lbDeleteSel
            if (Ints("-lbBox") is { Length: 4 } box)
            {
                var sel = GetComponent<SelectionTool>();
                sel.SelectBox(new Vector2(box[0], box[1]), new Vector2(box[2], box[3]), false);
                Debug.Log($"상자 선택: {sel.Selected.Count}개");
                if (Ints("-lbMove") is { Length: 3 } mv) { sel.Move(mv[0], mv[1], mv[2]); Debug.Log($"옮기기: {edit!.Status}"); }
                if (Ints("-lbTurnSel") is { Length: 1 } turn) { sel.Rotate(turn[0]); Debug.Log($"돌리기: {edit!.Status}"); }
                if (Flag("-lbDupSel")) { sel.Duplicate(); Debug.Log($"복제: {edit!.Status}"); }
                if (Flag("-lbDeleteSel")) { sel.Delete(); Debug.Log($"지우기: {edit!.Status}"); }
            }
            foreach (var ex in (Arg("-lbExport") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = ex.Split(new[] { '=' }, 2);
                exchange!.Export(kv[0], kv.Length > 1 ? kv[1] : null);
            }
            if (Arg("-lbSlot") is { } slot) { edit!.PaintSlot(slot); Debug.Log($"슬롯 {slot}: {edit.Status}"); }
            if (Arg("-lbSpin") is { } spin && float.TryParse(spin, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var spinDeg))
                bricks!.JointSpin = spinDeg;
            yield return null;
            if (Arg("-lbCapture") is { } capture)
            {
                view!.TakeScreenshot(capture);
                for (var i = 0; i < 3; i++) yield return null;
            }
            if (Arg("-lbSaveAs") is { } saveAs)
            {
                edit!.Editor.Model.Name = saveAs;
                store.Save(saveAs, edit.Editor.Model);
                edit.Editor.MarkSaved();
                Debug.Log($"모델 저장 {store.PathFor(saveAs)}");
            }
            // 평균 프레임 시간 (성능 확인용, targetFrameRate 60 이 상한)
            const int frames = 120;
            var start = Time.realtimeSinceStartup;
            for (var i = 0; i < frames; i++) yield return null;
            var ms = (Time.realtimeSinceStartup - start) * 1000f / frames;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"스크린샷 {path} · 블록 {bricks?.BrickCount} · 가린 스터드 {bricks?.HiddenStuds} · 그리기 호출 {bricks?.DrawCallsPerFrame} · 프레임 {ms:F1}ms ({1000f / ms:F0}fps)");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }
    }
}
