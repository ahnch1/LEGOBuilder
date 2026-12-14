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
    /// <summary>
    /// 앱 시작점: 씬이 비어 있어도 스스로 붙어서
    ///   색상표(Resources/Colors) · 부품 DB(Resources/Parts) 읽기 → 모델 (자동 저장이 있으면 그것, 없으면 샘플) → 인스턴싱 렌더러
    ///   → 카메라 · 입력 · 화면 버튼 · 조명 → 편집(M2) · 색 팔레트(M3) · 저장/열기 · 자동 저장(M4).
    /// 명령줄 (확인 · 자동 테스트용): -lbView top|front|… , -lbOrtho, -lbStress 블록수 (성능 모델),
    ///   -lbMode view|place|paint|erase, -lbPart 부품id, -lbRot 0~7, -lbColor 색, -lbAlpha 0.1~1, -lbPointer x,y (포인터 고정), -lbClick (그 자리 클릭),
    ///   -lbLayer n (레이어 상한), -lbSaveAs 이름 (클릭 뒤 보관함에 저장), -lbModel 이름 (보관함의 모델 열기), -lbFresh (자동 저장 무시하고 샘플), -lbShot 파일.png (찍고 종료, 자동 저장 안 함)
    /// </summary>
    public sealed class ViewerApp : MonoBehaviour
    {
        const string ColorsResource = "Colors/colors";
        const string PartsResource = "Parts/parts_basic";
        const string SampleModelResource = "Models/sample_house";
        const int NewBaseplateSize = 32;

        BrickRenderer? bricks;
        GhostRenderer? ghosts;
        CameraRig? rig;
        Camera? cam;
        ViewerInput? input;
        EditController? edit;
        FilePanel? files;
        PartDb db = null!;
        ModelStore store = null!;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<ViewerApp>() == null) new GameObject("LEGOBuilder").AddComponent<ViewerApp>();
        }

        void Start()
        {
            Debug.Log($"{AppInfo.Title} 시작");
            Application.targetFrameRate = 60;

            Palette.Install(ColorTable.FromJson(LoadText(ColorsResource)));
            Debug.Log($"색상표 {Palette.Current.All.Count}색 ({Palette.Current.Source})");
            db = PartDb.FromJson(LoadText(PartsResource));
            foreach (var w in db.Warnings) Debug.LogWarning($"부품 DB: {w}");
            store = new ModelStore(System.IO.Path.Combine(Application.persistentDataPath, "Models"));
            var model = FirstModel();

            var transparent = LoadMaterial("Materials/Brick_Transparent");
            bricks = new BrickRenderer(LoadMaterial("Materials/Brick_Opaque"), transparent);
            bricks.Load(model, db.Spec);
            ghosts = new GhostRenderer(bricks, transparent);

            cam = Camera.main != null ? Camera.main : new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            rig = cam.gameObject.AddComponent<CameraRig>();
            rig.Init(FitBounds(model));

            var editor = new ModelEditor(model, db.Spec);
            var hud = gameObject.AddComponent<ViewerHud>();
            var panel = gameObject.AddComponent<EditPanel>();
            var colors = gameObject.AddComponent<ColorPanel>();
            files = gameObject.AddComponent<FilePanel>();
            input = gameObject.AddComponent<ViewerInput>();
            input.Init(rig, p => files.Contains(p) || hud.Contains(p) || panel.Contains(p) || colors.Contains(p));
            input.KeysBlocked = () => files.IsOpen;

            edit = gameObject.AddComponent<EditController>();
            var firstPart = db.TryGet("brick_2x4", out var p24) ? p24 : db.Parts.First();
            Palette.TryResolve("red", out var red);
            edit.Init(editor, cam, input, bricks, ghosts, firstPart, red);
            colors.Init(edit);
            files.Init(store, editor, db, Replace);
            edit.SaveRequested = files.ShowSave;
            panel.Init(edit, colors, db.Parts,
                onNew: () => files.ConfirmIfDirty("새로 만들기를", () => Replace(NewModel())),
                onSample: () => files.ConfirmIfDirty("샘플 열기를", () => Replace(LoadSample())),
                onOpen: files.ShowOpen, onSave: files.ShowSave);
            hud.Init(rig, () => colors.Hover.Length > 0 ? colors.Hover : Info(editor));
            if (Arg("-lbShot") == null && Arg("-lbStress") == null) gameObject.AddComponent<AutoSaver>().Init(store, editor);
            SceneLighting.Setup(cam);

            ApplyCommandLine();
        }

        void Update()
        {
            if (cam != null) bricks?.Draw(cam.transform.position);
        }

        void OnDestroy()
        {
            ghosts?.Dispose();
            bricks?.Dispose();
        }

        string Info(ModelEditor editor)
        {
            var m = editor.Model;
            var last = files != null && files.Status.Length > 0 && (edit == null || edit.Status.Length == 0) ? files.Status : edit?.Status ?? "";
            var status = last.Length > 0 ? $" · {last}" : "";
            var layer = editor.LayerLimit is { } l ? $" · 층 {l} 아래만" : "";
            var mode = edit == null ? "" : edit.Mode switch
            {
                EditMode.Place => $" · 놓기: {EditController.PartLabel(edit.CurrentPart)} {EditController.ColorLabel(edit.CurrentColor)} {edit.Rotation * 45}° (R 회전)",
                EditMode.Paint => $" · 칠하기: {EditController.ColorLabel(edit.CurrentColor)}",
                EditMode.Erase => " · 지우기",
                _ => "",
            };
            return $"{AppInfo.Title} · {m.Name}{(editor.IsDirty ? "*" : "")} · 블록 {m.Bricks.Count}개{layer}{mode}{status}";
        }

        /// <summary>시작 모델: -lbStress → 성능 모델, -lbModel → 보관함, 자동 저장 (-lbFresh · -lbShot 이 아니면), 없으면 샘플</summary>
        BrickModel FirstModel()
        {
            if (Arg("-lbStress") is { } stress && int.TryParse(stress, out var count)) return StressModelUncapped(db, count);
            if (Arg("-lbModel") is { } name && store.Load(name, db) is { } named) return Report(named, name);
            if (!Flag("-lbFresh") && Arg("-lbShot") == null)
            {
                try
                {
                    if (store.LoadAutosave(db) is { } auto) return Report(auto, "자동 저장");
                }
                catch (Exception e) { Debug.LogWarning($"자동 저장을 읽지 못함: {e.Message}"); }
            }
            return LoadSample();
        }

        static BrickModel Report(BrickModel model, string from)
        {
            Debug.Log($"모델 열기: {from} ({model.Name}, 블록 {model.Bricks.Count}개)");
            foreach (var w in model.Warnings) Debug.LogWarning($"모델: {w}");
            return model;
        }

        BrickModel LoadSample()
        {
            var model = ModelLoader.Parse(LoadText(SampleModelResource), db);
            foreach (var w in model.Warnings) Debug.LogWarning($"모델: {w}");
            return model;
        }

        static BrickModel NewModel()
        {
            Palette.TryResolve("green", out var green);
            return new BrickModel { Name = "새 모델", Baseplate = new Baseplate(NewBaseplateSize, NewBaseplateSize, green) };
        }

        /// <summary>새로 만들기 · 샘플 열기: 모델을 갈아 끼우고 카메라를 맞춤</summary>
        void Replace(BrickModel model)
        {
            edit!.Editor.Load(model);
            rig!.Init(FitBounds(model));
        }

        Bounds FitBounds(BrickModel model)
        {
            var bounds = MeshConvert.ToUnity(model.Bounds(db.Spec));
            if (model.Baseplate is { } bp) bounds.Encapsulate(new Bounds(new Vector3((bp.W - 1) * 0.5f, 0f, (bp.D - 1) * 0.5f), new Vector3(bp.W, 0.4f, bp.D)));
            return bounds;
        }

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

        void ApplyCommandLine()
        {
            if (Arg("-lbView") is { } view && Enum.TryParse<ViewPreset>(view, true, out var preset))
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
            Debug.Log($"스크린샷 {path} · 블록 {bricks?.BrickCount} · 그리기 호출 {bricks?.DrawCallsPerFrame} · 프레임 {ms:F1}ms ({1000f / ms:F0}fps)");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        static string LoadText(string resource)
        {
            var asset = Resources.Load<TextAsset>(resource);
            if (asset == null) throw new InvalidOperationException($"Resources/{resource} 없음");
            return asset.text;
        }

        static Material LoadMaterial(string resource)
        {
            var m = Resources.Load<Material>(resource);
            if (m == null) throw new InvalidOperationException($"Resources/{resource} 없음 (메뉴 LEGOBuilder › Setup › Create Brick Materials)");
            return m;
        }
    }
}
