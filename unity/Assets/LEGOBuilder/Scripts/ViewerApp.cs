#nullable enable
using System;
using System.Collections;
using LEGOBuilder.App.Render;
using LEGOBuilder.App.View;
using LEGOBuilder.Core;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.View;
using UnityEngine;

namespace LEGOBuilder.App
{
    /// <summary>
    /// 앱 시작점 (M1 뷰어): 씬이 비어 있어도 스스로 붙어서
    ///   부품 DB(Resources/Parts) · 샘플 모델(Resources/Models) 읽기 → 인스턴싱 렌더러 → 카메라 · 입력 · 화면 버튼 · 조명.
    /// 명령줄 (확인 · 자동 테스트용): -lbView top|front|… , -lbOrtho, -lbStress 블록수 (성능 모델), -lbShot 파일.png (찍고 종료)
    /// </summary>
    public sealed class ViewerApp : MonoBehaviour
    {
        const string PartsResource = "Parts/parts_basic";
        const string SampleModelResource = "Models/sample_house";

        BrickRenderer? bricks;
        CameraRig? rig;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<ViewerApp>() == null) new GameObject("LEGOBuilder").AddComponent<ViewerApp>();
        }

        void Start()
        {
            Debug.Log($"{AppInfo.Title} 시작");
            Application.targetFrameRate = 60;

            var db = PartDb.FromJson(LoadText(PartsResource));
            var model = Arg("-lbStress") is { } stress && int.TryParse(stress, out var count)
                ? StressModelUncapped(db, count)
                : ModelLoader.Parse(LoadText(SampleModelResource), db);
            foreach (var w in db.Warnings) Debug.LogWarning($"부품 DB: {w}");
            foreach (var w in model.Warnings) Debug.LogWarning($"모델: {w}");

            bricks = new BrickRenderer(LoadMaterial("Materials/Brick_Opaque"), LoadMaterial("Materials/Brick_Transparent"));
            bricks.Load(model, db.Spec);

            var cam = Camera.main != null ? Camera.main : new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            rig = cam.gameObject.AddComponent<CameraRig>();
            var bounds = MeshConvert.ToUnity(model.Bounds(db.Spec));
            if (model.Baseplate is { } bp) bounds.Encapsulate(new Bounds(new Vector3((bp.W - 1) * 0.5f, 0f, (bp.D - 1) * 0.5f), new Vector3(bp.W, 0.4f, bp.D)));
            rig.Init(bounds);

            var hud = gameObject.AddComponent<ViewerHud>();
            hud.Init(rig, $"{AppInfo.Title} · {model.Name} · 블록 {model.Bricks.Count}개 · 부품 {db.Parts.Count}종" +
                          (model.Warnings.Count > 0 ? $" · 경고 {model.Warnings.Count}" : ""));
            gameObject.AddComponent<ViewerInput>().Init(rig, hud.Contains);
            SceneLighting.Setup(cam);

            ApplyCommandLine();
        }

        void Update() => bricks?.Draw();

        void OnDestroy() => bricks?.Dispose();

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

        void ApplyCommandLine()
        {
            if (Arg("-lbView") is { } view && Enum.TryParse<ViewPreset>(view, true, out var preset))
            {
                rig!.SetPreset(preset);
                rig.SnapToGoal();
            }
            if (Array.IndexOf(Args, "-lbOrtho") >= 0) rig!.ToggleProjection();
            if (Arg("-lbShot") is { } shot) StartCoroutine(ScreenshotAndQuit(shot));
        }

        IEnumerator ScreenshotAndQuit(string path)
        {
            while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null; // 스플래시 페이드가 화면을 어둡게 덮음
            for (var i = 0; i < 10; i++) yield return null; // 그림자 · 조명이 자리 잡도록 몇 프레임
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
