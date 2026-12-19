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
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.View;
using UnityEngine;

namespace LEGOBuilder.App
{
    /// <summary>
    /// 앱 시작점: 씬이 비어 있어도 스스로 붙어서
    ///   색상표(Resources/Colors) · 부품 DB(Resources/Parts) 읽기 → 모델 (자동 저장이 있으면 그것, 없으면 샘플) → 인스턴싱 렌더러
    ///   → 카메라 · 입력 · 화면 버튼 · 조명 → 편집(M2) · 색 팔레트(M3) · 저장/열기 · 자동 저장(M4) · 감상 설정(M5).
    /// 명령줄 (확인 · 자동 테스트용): -lbView top|front|… , -lbOrtho, -lbStress 블록수 (성능 모델),
    ///   -lbImport 파일.ldr (LDraw 모델 가져오기), -lbExport ldr|gltf|stl[=경로] (내보내기, 클릭 뒤), -lbExchange (가져오기 · 내보내기 창),
    ///   -lbMode view|place|paint|erase|joint, -lbJoint 관절=각도,… · -lbSlot 슬롯 (관절 모드 클릭으로 고른 블록에) · -lbSpin 각도 (바퀴 · 턴테이블 돌린 모습), -lbPart 부품id, -lbRot 0~7, -lbColor 색, -lbAlpha 0.1~1, -lbPointer x,y (포인터 고정), -lbClick (그 자리 클릭),
    ///   -lbLight day|studio|evening, -lbShadow off|low|medium|high, -lbShowcase, -lbTurntable 속도, -lbNoBaseplate,
    ///   -lbSettings (보기 설정 창 열기), -lbMenu (≡ 메뉴 열기),-lbCapture 파일.png (UI 없는 스크린샷, -lbShot 전에), -lbLayer n (레이어 상한), -lbSaveAs 이름 (클릭 뒤 보관함에 저장), -lbModel 이름 (보관함의 모델 열기), -lbFresh (자동 저장 무시하고 샘플), -lbNew [가로x세로] (새로 만들기 창, 크기를 주면 바로 새 모델),
    ///   -lbFigure [피규어id] (피규어 갤러리 열기) · -lbFigureRandom n (랜덤 조합 n번), -lbShot 파일.png (찍고 종료, 자동 저장 안 함)
    /// </summary>
    public sealed partial class ViewerApp : MonoBehaviour
    {
        const string ColorsResource = "Colors/colors";
        const string PartsResource = "Parts/parts_basic";
        const string SpecialPartsResource = "Parts/parts_special";
        const string SpecialMeshesResource = "Parts/meshes_special";
        const string SampleModelResource = "Models/sample_house";
        const string LDrawPartsResource = "Parts/parts_ldraw";
        const string LDrawMeshFolder = "Parts/LDraw/";

        BrickRenderer? bricks;
        GhostRenderer? ghosts;
        CameraRig? rig;
        Camera? cam;
        ViewerInput? input;
        EditController? edit;
        FilePanel? files;
        ExchangePanel? exchange;
        NewModelPanel? newPanel;
        FigurePanel? figurePanel;
        FigureLibrary figures = null!;
        ViewOptions? view;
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
            AppSettings.ApplyStartup(Environment.GetCommandLineArgs().Any(a => a.StartsWith("-screen-", StringComparison.OrdinalIgnoreCase)));

            Palette.Install(ColorTable.FromJson(LoadText(ColorsResource)));
            Debug.Log($"색상표 {Palette.Current.All.Count}색 ({Palette.Current.Source})");
            var started = Time.realtimeSinceStartup;
            db = PartDb.FromJson(LoadText(PartsResource), LoadText(SpecialPartsResource));
            if (Resources.Load<TextAsset>(LDrawPartsResource) is { } ldrawParts) db.AddPack(ldrawParts.text); // LDraw 에서 넣은 부품 (없어도 됨)
            foreach (var w in db.Warnings) Debug.LogWarning($"부품 DB: {w}");
            var meshes = MeshLibrary.FromJson(LoadText(SpecialMeshesResource));
            meshes.PackLoader = LoadMeshPack;
            Debug.Log($"부품 {db.Parts.Count}개 ({db.Packs.Count}팩) · 메시 {meshes.Names.Count}개 + LDraw 묶음 ({(Time.realtimeSinceStartup - started) * 1000f:0}ms)");
            figures = LoadFigures(); // 모델보다 먼저: 모델 파일의 피규어를 부품으로
            store = new ModelStore(System.IO.Path.Combine(Application.persistentDataPath, "Models"));
            var model = FirstModel();

            var transparent = LoadMaterial("Materials/Brick_Transparent");
            bricks = new BrickRenderer(LoadMaterial("Materials/Brick_Opaque"), transparent, meshes);
            bricks.Load(model, db.Spec);
            ghosts = new GhostRenderer(bricks, transparent);

            cam = Camera.main != null ? Camera.main : new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            rig = cam.gameObject.AddComponent<CameraRig>();
            rig.Init(FitBounds(model));

            var editor = new ModelEditor(model, db.Spec);
            var hud = gameObject.AddComponent<ViewerHud>();
            var panel = gameObject.AddComponent<BrickPanel>();
            var layers = gameObject.AddComponent<LayerSlider>();
            var thumbs = gameObject.AddComponent<PartThumbnails>();
            gameObject.AddComponent<ViewportFrame>().Init(cam);
            var colors = gameObject.AddComponent<ColorPanel>();
            files = gameObject.AddComponent<FilePanel>();
            exchange = gameObject.AddComponent<ExchangePanel>();
            newPanel = gameObject.AddComponent<NewModelPanel>();
            var viewPanel = gameObject.AddComponent<ViewPanel>();
            var jointPanel = gameObject.AddComponent<JointPanel>();
            var selection = gameObject.AddComponent<SelectionTool>();
            figurePanel = gameObject.AddComponent<FigurePanel>();
            var figurePreview = gameObject.AddComponent<FigurePreview>();
            input = gameObject.AddComponent<ViewerInput>();
            // 뷰포트 밖 (툴바 · 왼쪽 패널 · 아래 바) 이거나 떠 있는 창 위면 3D 입력을 받지 않음
            input.Init(rig, p => !Theme.Hit(Theme.Viewport, p) || files.Contains(p) || exchange.Contains(p) || newPanel.Contains(p) || figurePanel.Contains(p) || hud.Contains(p) || viewPanel.Contains(p)
                || panel.Contains(p) || layers.Contains(p) || colors.Contains(p) || jointPanel.Contains(p) || selection.Contains(p));
            input.KeysBlocked = () => files.IsOpen || exchange.IsOpen || newPanel.IsOpen || figurePanel.IsOpen || panel.Typing;

            edit = gameObject.AddComponent<EditController>();
            var firstPart = db.TryGet("brick_2x4", out var p24) ? p24 : db.Parts.First();
            Palette.TryResolve("red", out var red);
            edit.Init(editor, cam, input, bricks, ghosts, firstPart, red);
            colors.Init(edit);
            selection.Init(edit, input, ghosts, cam, colors);
            editor.FreePlacement = AppSettings.FreePlacement;
            AppSettings.FreePlacementChanged += free => editor.FreePlacement = free;
            files.Init(store, editor, db, Replace);
            exchange.Init(editor, db, meshes, Replace);
            edit.SaveRequested = files.ShowSave;
            newPanel.Init(() => editor.IsDirty, (w, d) => Replace(NewModel.Create(w, d)));
            thumbs.Init(bricks, db.Spec, cam, red);
            thumbs.Keep = p => ReferenceEquals(p, edit.CurrentPart); // 놓기 고스트가 쓰는 부품 메시는 남김
            panel.Init(edit, thumbs, db.Parts);
            figurePreview.Init(bricks, db.Spec, cam);
            figurePanel.Init(figures, figurePreview, thumbs, edit);
            panel.OpenFigures = () => figurePanel.Show();
            figures.Changed += () => panel.Refresh(db.Parts);
            layers.Init(edit);
            SceneLighting.Setup(cam);
            view = gameObject.AddComponent<ViewOptions>();
            view.Init(rig, bricks, input, () => editor.Model.Name);
            viewPanel.Init(view);
            jointPanel.Init(edit, view);
            hud.Init(rig, view, viewPanel, edit,
                title: () => $"{AppInfo.Title} · {editor.Model.Name}{(editor.IsDirty ? "*" : "")}",
                info: () => colors.Hover.Length > 0 ? colors.Hover : panel.Hover.Length > 0 ? panel.Hover : Info(editor),
                onNew: newPanel.Show,
                onSample: () => files.ConfirmIfDirty("샘플 열기를", () => Replace(LoadSample())),
                onOpen: files.ShowOpen, onSave: files.ShowSave, onExchange: exchange.Show, onFigures: () => figurePanel.Show());
            if (Arg("-lbShot") == null && Arg("-lbStress") == null) gameObject.AddComponent<AutoSaver>().Init(store, editor);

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
            var last = view != null && view.Status.Length > 0 ? view.Status
                : figurePanel != null && figurePanel.Status.Length > 0 && (edit == null || edit.Status.Length == 0) ? figurePanel.Status
                : exchange != null && exchange.Status.Length > 0 && (edit == null || edit.Status.Length == 0) ? exchange.Status
                : files != null && files.Status.Length > 0 && (edit == null || edit.Status.Length == 0) ? files.Status : edit?.Status ?? "";
            if (Ui.Showcase) return $"블록 {m.Bricks.Count}개 · {view?.Preset.Label} 조명{(last.Length > 0 ? $" · {last}" : "")}";
            var status = last.Length > 0 ? $" · {last}" : "";
            var layer = editor.LayerLimit is { } l ? $" · 층 {l} 아래만" : "";
            var mode = edit == null ? "" : edit.Mode switch
            {
                EditMode.Place => $" · 놓기: {EditController.PartLabel(edit.CurrentPart)} {EditController.ColorLabel(edit.CurrentColor)} {edit.Rotation * 45}° (R 회전)",
                EditMode.Paint => $" · 칠하기: {EditController.ColorLabel(edit.CurrentColor)}",
                EditMode.Erase => " · 지우기",
                EditMode.Joint => edit.Selected is { } s ? $" · 관절: {EditController.Label(s)}" : " · 관절: 블록을 누르세요",
                EditMode.Select => " · 선택: 끌어서 상자 (Shift 더하기) · 클릭 하나",
                _ => "",
            };
            var free = edit != null && edit.Mode == EditMode.Place && !editor.FreePlacement ? " · 자유 모드 끔" : "";
            return $"블록 {m.Bricks.Count}개{layer}{mode}{free}{status}";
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

        static string LoadText(string resource)
        {
            var asset = Resources.Load<TextAsset>(resource);
            if (asset == null) throw new InvalidOperationException($"Resources/{resource} 없음");
            return asset.text;
        }

        /// <summary>LDraw 메시 묶음 (Resources/Parts/LDraw/묶음.bytes): 처음 쓸 때 한 번 읽고 에셋은 내려놓음 (바이트는 MeshPack 이 가짐)</summary>
        static byte[]? LoadMeshPack(string pack)
        {
            var asset = Resources.Load<TextAsset>(LDrawMeshFolder + pack);
            if (asset == null) { Debug.LogWarning($"메시 묶음 Resources/{LDrawMeshFolder}{pack} 없음"); return null; }
            var bytes = asset.bytes;
            Resources.UnloadAsset(asset);
            Debug.Log($"메시 묶음 {pack} 읽음 ({bytes.Length / 1024} KB)");
            return bytes;
        }

        static Material LoadMaterial(string resource)
        {
            var m = Resources.Load<Material>(resource);
            if (m == null) throw new InvalidOperationException($"Resources/{resource} 없음 (메뉴 LEGOBuilder › Setup › Create Brick Materials)");
            return m;
        }
    }
}
