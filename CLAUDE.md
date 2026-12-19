# LEGOBuilder

레고 블록 모델러 & 3D 뷰어. Unity (URP) + C#, PC(Windows) · 안드로이드. 기획: doc/LEGO_모델러_계획서.md (doc/ 는 저장소에 넣지 않음, doc/README.md 만)

## 구조

- LEGOBuilder.sln (dotnet · VS2022 · VSCode): Unity 와 무관한 코드
  - src/LEGOBuilder.Core (netstandard2.1): 순수 C# 엔진, UnityEngine 비의존. AppInfo(이름 · 버전), Polyfills(init · required 등 최신 문법 보충)
    - Spec(규격: 스터드 1 · 플레이트 0.4 · 브릭 1.2), Colors(LDConfigReader: LDraw 색상표 파서 · ColorTable: colors.json · Palette: 지금 색상표(내장 33색 → 앱이 Install) · ColorFinish: 크롬 · 펄 · 금속 · 고무 …), Parts(부품 DB JSON 로더, 팩 여러 개: basic + special + ldraw, "patch": true 항목은 기존 부품에 분류만 덧씀, "studs": "all", 분류 필드 group · era · year · series · exclusive · ldrawOrigin. PartShapes: geom · bodies · joints · colorSlots · collision. PartCatalog: 브릭 패널용 한국어 이름 · 검색 · 앱 묶음(GroupOf) · 시대 · 시리즈 거르기(PartFilter) · 정렬 · 즐겨찾기/사용 횟수 문자열), Model(새 모델 NewModel: 바닥판 크기 범위 4~96 · 추천 크기 · "32x16" 읽기 · lego-model JSON 읽기 ModelLoader · 쓰기 ModelWriter · 보관함 ModelStore(폴더의 이름.json, _autosave.json) · 배치 · 회전 45° 단위 · 성능용 StressModel), Geometry(BoxStudsGenerator · GeometryRegistry 생성기 box_studs/box/profile_extrude/cylinder/mesh/composite · MeshLibrary: lego-meshes JSON + 메시 묶음 "묶음/이름" 을 처음 쓸 때 PackLoader 로 읽음 · Forget · MeshPack: .bytes 메시 묶음 (16비트 양자화 · 차분 · Deflate, 메시마다 따로 풂) · PartGeometry: 부품 → 조각(본체 · 색 슬롯 · 메시) + JointPose 관절 자세 · StudCulling: 위에 불투명 기본 블록이 덮은 스터드 표시), LDraw(LDrawPartReader: .dat → 메시, BFC · 스터드 분리 (KeepStud: 옆 스터드는 메시에 남김) · LDrawPartImport: 부품 하나 → 격자 맞춤 메시 · 크기 · 윗면 스터드 · LDraw 원점 · LDrawModelFile: 모델 .ldr/.mpd 가져오기 · 내보내기, 관절 부품 제외, 기본 블록은 W<D 면 −90°), Export(ModelExport: 색별 묶음 → glTF(.gltf, data URI) · STL(바이너리, mm, z 위)), View(시점 프리셋 · 맞춤 거리 계산 · LightingPreset 낮/스튜디오/저녁 · ShadowLevel 끔~높음 · ScreenshotName), Rules(Footprint: 회전 사각형 SAT 충돌 · BrickIndex: 점유 격자 · 레이캐스트 · Support: 받침 검사(바닥 · 위아래 블록과 겹침)), Editing(PlacementSolver: 격자 스냅 · ModelEditor: 놓기 · 지우기 · 칠하기 · 관절 각도 SetJoint(끄는 중엔 기록 합침) · 슬롯 칠하기 RecolorSlot + Undo/Redo(자리 i 의 Old→New 기록 묶음, 여러 블록 = 되돌리기 한 번, 최근 HistoryLimit = 10번만 · UndoCount/RedoCount) · 여러 블록 RemoveMany · RecolorMany · Move · CheckMove(미리 보기) · RotateMany/CheckRotate(무리 90°, 격자 중심) · DuplicateMany · Similar(같은 부품/색) (ModelEditor.Selection.cs) · 자유 모드 FreePlacement(끄면 받침 없는 블록 못 놓음) · 레이어 상한 LayerLimit · IsDirty, RecentColors), Taxonomy(doc/Lego_Category.md 부품 분류: Csv · RebrickableIndex(부품 · LD 대응 · 프린트 P/몰드 변형 M 가족 · 부품 → 세트 · 미니피규어 인벤토리 포함) · PartTaxonomy(LDraw → Rebrickable 찾기: LD 대응 → 같은 번호 → .dat 키워드 → 무늬 뗀 몰드, 연도 · 테마는 가족 전체) · PartEra(~1977 기본 · 1978~83 과도기 · 1984~99 특수 · 2000~ 현대) · ThemeUsage(대분류 테마 80% 이상 = 전용, 2개 이상 = 공용) · PartGroups(Rebrickable 분류 → 앱 묶음 + 쌓기용 여부, LDraw !CATEGORY 대체, For(분류, 이름): 이름이 Duplo 로 시작하면 듀플로 묶음 · Quatro/Primo 는 제외) · TaxonomyFiles(읽기 · lego-taxonomy JSON · 누락 CSV)), LDrawHeader(.dat 머리말: 종류 · !CATEGORY · !KEYWORDS), Figures(미니피규어: FigureCatalog = lego-figure-parts 부위 6칸(머리 · 얼굴 · 상체 · 하체 · 왼손 · 오른손) × 선택지 · 역할(hair · head · torso · arms · hands · hips · legs · left · right)별 기본 색 · 조합 수, FigureDef = 피규어 하나(칸 → 선택지 id, 역할 → 색, 부품 id fig_아이디), FigureBuilder = 피규어 → PartDef(2×1, type/group figure, 본체 하나에 메시 여러 개, 역할 = 색 슬롯, 무늬 고정색 = SlotDefaults, Figure = JSON) · 랜덤, FigureGallery = lego-figures (기본 프리셋 + 내 피규어 파일, 저장 = 늘 새 id)). 모델 JSON 은 쓰인 피규어 정의를 "figures" 에 담음 → ModelLoader 가 PartDb.FigureFactory 로 다시 만들어 Unlisted 부품으로 추가 (브릭 패널에 안 보임). 피규어 부품의 칠하기는 SlotDefaults 가 이겨서 부위 색은 관절 모드의 슬롯 칠하기로
    - 좌표 · 회전 · 메시 앞면 방향은 Unity 규약과 같게 (좌수계, Quaternion.Euler(0, 각도, 0))
    - 빌드하면 DLL · PDB 를 unity/Assets/Plugins/LEGOBuilder/ 로 복사 (CopyToUnity, 저장소에 넣지 않음) → Unity 가 자동으로 다시 읽음
  - tests/LEGOBuilder.Core.Tests (net8.0, xUnit)
  - tools/LEGOBuilder.Tools (net8.0, 개발용 명령줄): colors <LDConfig.ldr> <colors.json> = LDraw 색상표 → Resources/Colors/colors.json, ldraw-import <ldraw폴더> <부품.dat> <메시이름> [meshes.json] [dx,dy,dz] = LDraw 부품 → meshes_special.json (부피 · 범위 · DB 초안 출력), categorize <ldraw폴더> <rebrickable폴더> <taxonomy.json> [missing.csv] = LDraw 부품 분류 (몇 초), ldraw-pack <ldraw폴더> <taxonomy.json> <Resources/Parts 폴더> [최대삼각형=40000] = 분류의 쌓기용 · 무늬 없는 부품 → parts_ldraw.json + LDraw/ldraw_묶음.bytes (기존 부품은 분류만 덧씀, 뺀 부품 data/ldraw_pack_skipped.txt, 10초쯤), figure-pack <ldraw폴더> data/figure_options.json <Resources 폴더> = 피규어 선택지 → Figures/figure_parts.json + Parts/LDraw/ldraw_minifig.bytes (표준 미니피그 조립 위치, 상체에 팔 · 손 자동, 부품 메시를 면 색으로 나눔: 16 = 역할 색 · 그 밖 = 고정색 조각 _cN, 발 = y 0 · 다리 구멍이 스터드 (0,0)(1,0))
- data/: 도구가 만든 자료 (저장소에 넣음). ldraw_taxonomy.json = LDraw 부품 분류 (부품 한 줄씩: rb · 분류 · 앱 묶음 group · 쌓기용 build · 첫 연도 · 시대 · 테마 비중 · 전용/공용 · 클래식 시리즈), ldraw_missing.csv = Rebrickable 못 찾은 LDraw 부품 + LDraw 파일 없는 Rebrickable 부품 상위 500. 다시 만들기: dotnet run --project tools/LEGOBuilder.Tools -- categorize "doc/LDraw complete/ldraw" doc/rebrickable/all_downloads data/ldraw_taxonomy.json data/ldraw_missing.csv. figure_options.json = 피규어 선택지 (손으로 고침: "parts" 파일:역할[@틀] · "extra" LDraw 줄 · "m"/"at" 손 안 회전 · 위치, 맨 아래 help) → figure-pack 으로 다시 만들기
- unity/: Unity 6.7 LTS (6000.7.0f1) 프로젝트 (화면 · 렌더링 · 입력). URP 빈 템플릿(urp-blank)에서 시작
  - 패키지: URP 17.7.0 · Input System 6.7.0 · Newtonsoft.Json 3.2.2 · uGUI (Packages/manifest.json)
  - Assets/LEGOBuilder/Scripts: Unity 스크립트, 이름공간 LEGOBuilder.App (LEGOBuilder.Unity 는 Unity.* 를 가림)
    - ViewerApp: 시작점 (씬에 스스로 붙음, 시작 로그 "LEGOBuilder v버전 시작"). Resources 의 부품 DB · 샘플 모델을 읽어 렌더러 · 카메라 · 입력 · 버튼 · 조명을 붙임
    - Render/BrickRenderer: (부품 조각, 색) 묶음별 (조각 행렬 = 블록 × 관절 자세 × 조각 위치, 슬롯별 색) RenderMeshInstanced (1023개씩). 색 재질 느낌별 금속성 · 매끄러움. 반투명: 그림자 끔, 뒷면(큐 2999) → 앞면(3000) 2패스, 카메라 거리로 정렬. 가려진 스터드는 안 그림(덮인 블록 = 본체 + 보이는 스터드 따로 인스턴싱). BrickMaterials: 색별 재질. MeshConvert: Core 메시 → Unity Mesh. Render/PartThumbnails: 카드 썸네일 (지금 색, 레이어 31 · 꺼 둔 카메라로 RenderTexture, 프레임마다 몇 장, 최근 160장만 두고 오래된 것은 그림 · 메시를 내려놓음 BrickRenderer.ReleasePart)
    - View/CameraRig(궤도 · 이동 · 커서 쪽 확대 · 시점 전환 · 원근/직교 · 턴테이블) · ViewerInput(마우스 · 터치 · 키 1~7 · F · P) · ViewerHud(+ .Menu: 상단 한 줄 툴바 = 왼쪽 ≡ 메뉴(파일/프로젝트 · 피규어 · 보기 설정) → 도구 · 되돌리기 (왼쪽부터) … 작업 모드 · 카메라/뷰 (오른쪽 정렬), 자리가 모자라면 단축키 → 글자를 빼고 아이콘만 (마우스 올리면 이름 풍선), 그래도 넘치면 오른쪽 묶음이 둘째 줄 + 뷰포트 오른쪽 아래 상태 줄) · Theme(다크 테마 색 · 스킨 · 화면 배치: 툴바 · 왼쪽 패널 252 · 아래 바 44 · 뷰포트, 모든 OnGUI 는 Theme.Begin()) · ViewportFrame(카메라 영역 = 뷰포트, 편집 중 배경 #181A1F, 감상 모드는 조명 배경, 스크린샷은 화면 전체) · SceneLighting(프리셋 · 해 방향/높이/세기 · 배경, 그림자 단계는 URP 설정 복사본을 고침, 후처리 끔)
    - View/ViewOptions(M5 감상 설정 상태 · 키 L 조명 · T 턴테이블 · H 감상 모드 · N 바퀴 · 턴테이블 돌리기(BrickRenderer.JointSpin, 저장 안 됨) · F12/K 스크린샷 = UI · 고스트 없는 PNG, Windows 사진\LEGOBuilder · F11 전체 화면 ↔ 창) · ViewPanel(설정 창: 보기 + 자유 모드 + PC 창 크기) · AppSettings(PlayerPrefs: 자유 모드 · 전체 화면 여부, 시작 때 창 모드로) · Ui(Hidden = 스크린샷 프레임, Showcase = 감상 모드 → 편집 UI 숨김)
    - ViewerApp.CommandLine.cs: 명령줄 처리 (partial). ViewerApp.Figures.cs: 피규어 카탈로그 · 프리셋 · 내 피규어(persistentDataPath/Figures/figures.json) 읽기, -lbFigure · -lbFigureRandom
    - Edit/FigureLibrary(갤러리 피규어 → 부품 DB 등록 · 지운 것은 Unlisted · PartDb.FigureFactory) · FigurePanel(+ .Customizer: 툴바 ☺ 피규어 = 전체 화면 피규어 갤러리, doc/Figure gallery.md: 왼쪽 30% 부위 6칸 ◀▶ · 펼치면 선택지 칩 · 역할 색, 가운데 360° 뷰어(끌기 회전 · 휠 확대 · 정면/측면/후면/초기화 · 자동 회전 · 바꿀 때 튀는 효과) · 랜덤 조합 + 토스트, 아래 갤러리(기본 4 + 내 피규어, × 지우기), 이름 · 현재 피규어 저장 · 모델에 놓기 = 저장 후 놓기 모드, 760px 미만은 세로 배치) · Render/FigurePreview(레이어 30 · 꺼 둔 카메라 → RenderTexture). 브릭 패널 피규어 칩 = 등록한 피규어만 + 만들기 버튼
    - Edit/EditController(M2 직접 쌓기: 포인터 → Core 레이캐스트 → 고스트, 클릭 = 모드별 동작. 키 B 놓기 · C 칠하기 · X 지우기 · J 관절 · S 선택 · V/Esc 보기 · R/Shift+R 45° 회전 · Delete, 오른쪽 클릭 = 지우기) · BrickPanel(새 UI 왼쪽 브릭 패널: 검색 · 분류 칩 (전체 · 브릭 · 슬로프 · 플레이트 · 타일 · ★ · 더보기 ▾ = 나머지 묶음) · 시대 ▾ · 시리즈 ▾ · 크기순/자주 쓰는 순 · 3D 썸네일 카드 2열 (보이는 줄만) · 묶음 머리글 (개수, 눌러 접기), 거르기는 조건이 바뀔 때만, 즐겨찾기 · 놓은 횟수는 PartPrefs = PlayerPrefs) · LayerSlider(뷰포트 오른쪽 레이어 슬라이더) · JointPanel(M7 임시 IMGUI: 관절 모드에서 고른 블록의 각도 슬라이더 · 부위(슬롯) 색 · 바퀴 돌리기) · ColorPanel(새 UI 아래 컬러바: 색상표 메뉴(자주 쓰는 색 · 반투명 · 금속/펄 · 기타 · 전체) · 색 칸 한 줄(휠 · 끌기 · ◀▶) · 최근 색 · 불투명도 팝업). SelectionTool(+ .Drag · .Panel, 선택 모드: 고른 블록 위 끌기 = 옮기기(ViewerInput.GrabMode, 고스트, 오른쪽 클릭 · Esc 취소), 빈 곳 끌기 = 상자(ViewerInput.BoxMode), Shift/Ctrl 더하기 · Alt 빼기, 클릭 하나, Delete · 화살표(화면 기준 축) · Shift+↑↓ 위아래 · R/Shift+R 90° · Ctrl+A 전부 · Ctrl+I 반전 · Ctrl+D 복제 · Esc 풀기, 아래 패널 = 개수 · 고르기(같은 부품/색) · 옮기기 · 돌리기 · 복제 · 칠하기 · 지우기, 좁으면 줄바꿈). Render/GhostRenderer: 고스트(겹치면 · 받침 없으면 빨강) · 지우기/칠하기 표시
    - Edit/FilePanel(M4 임시 IMGUI: 저장 · 열기 · 삭제 · 저장 안 한 변경 확인, PC 는 폴더 열기) · ExchangePanel(M8: 가져오기 · 내보내기 창, 교환 폴더 Windows 문서\LEGOBuilder · 그 밖 persistentDataPath/Exchange) · NewModelPanel(새로 만들기 창: 바닥판 크기 추천 버튼 · 가로/세로 입력 · 미리 보기, 마지막 크기는 PlayerPrefs) · AutoSaver(변경 2초 뒤 · 앱 멈춤/끝날 때 _autosave.json). 시작 모델 = 자동 저장 → 없으면 샘플. 보관함 = persistentDataPath/Models (Windows: %USERPROFILE%\AppData\LocalLow\LEGOBuilder\LEGOBuilder\Models)
    - 키 (M4): Ctrl+Z 되돌리기 (최근 10번) · Ctrl+Y/Ctrl+Shift+Z 다시 하기 · Ctrl+S 저장 · Ctrl+C 가리킨 블록 복사(부위 색 · 관절 각도 포함, 놓기 모드로) · Ctrl+V 복사한 블록 다시 · PageDown/PageUp 레이어. 오른쪽 세로 슬라이더 = 레이어
    - 짧게 누르고 뗀 것(6px 이하 이동)은 클릭(탭), 더 움직이면 카메라 끌기 (ViewerInput)
    - 명령줄: -lbView iso|front|back|left|right|top|bottom, -lbOrtho, -lbStress 블록수, -lbImport 파일.ldr, -lbExport ldr|gltf|stl[=경로],… , -lbExchange, -lbMode view|place|paint|erase|joint|select, -lbBox x0,y0,x1,y1 (상자 선택) → -lbMove dx,dy,dz · -lbTurnSel n (90° 횟수) · -lbDupSel · -lbDeleteSel, -lbFree on|off (이번 실행만), -lbJoint 관절=각도,… · -lbSlot 슬롯 (관절 모드 -lbClick 으로 고른 블록에), -lbSpin 각도, -lbPart 부품id, -lbRot 0~7, -lbColor 색 이름/번호, -lbAlpha 0.1~1, -lbPointer x,y (화면 좌표, 아래가 0), -lbClick, -lbLayer n, -lbSaveAs 이름, -lbLight day|studio|evening, -lbShadow off|low|medium|high, -lbShowcase, -lbSettings, -lbMenu (≡ 메뉴), -lbFilter 분류,시대,시리즈,검색어 (브릭 패널), -lbTurntable 속도, -lbNoBaseplate, -lbCapture 파일.png (UI 없는 스크린샷), -lbModel 이름, -lbFresh (자동 저장 무시), -lbNew [가로x세로] (새로 만들기 창, 크기를 주면 바로 새 모델), -lbShot 파일.png (프레임 시간 로그 후 종료, 자동 저장을 읽지도 쓰지도 않음), -lbFigure [id] (피규어 갤러리, id = preset_space 등), -lbFigureRandom n (랜덤 조합 n번)
  - Assets/LEGOBuilder/Resources: Colors/colors.json (LDConfig.ldr 2026-05-29 전체 320색, tools 로 생성), Parts/parts_ldraw.json · Parts/LDraw/ldraw_묶음.bytes (분류에서 고른 LDraw 부품 4,488개 · 메시 묶음 14개 17 MB, 듀플로 = ldraw_duplo, tools ldraw-pack 으로 생성, 메시는 그 묶음 부품을 처음 쓸 때 읽음, LDraw CC BY 4.0), Parts/parts_basic.json (부품 DB, doc/ 초안에서 복사) · parts_special.json (M6 특수: 슬로프 45°/33° · 역슬로프 · 힌지 · 턴테이블 · 바퀴 · 깃발기둥) · meshes_special.json (LDraw 에서 변환한 메시), Figures/figure_parts.json · Parts/LDraw/ldraw_minifig.bytes (피규어 선택지 63개 · 메시 145개, tools figure-pack 으로 생성) · Figures/figure_presets.json (기본 갤러리 4: 우주 탐험가 · 왕국 기사 · 스트릿 힙스터 · 시크릿 요원, 손으로 고침), Models/sample_house.json, Materials/Brick_Opaque · Brick_Transparent (URP Lit, 인스턴싱 켬; 메뉴 LEGOBuilder › Setup › Create Brick Materials 로 다시 만듦)
  - Assets/LEGOBuilder/Scenes/Main.unity: 시작 씬 (빌드 목록에 하나뿐)
  - Assets/LEGOBuilder/Editor/BuildMenu: 메뉴 LEGOBuilder › Build › Windows · Android (APK), 출력 unity/Builds/ (저장소에 넣지 않음)
  - Assets/LEGOBuilder/Icons: 앱 아이콘 (doc/logo.png 의 노란 타일을 잘라 만듦): app_icon (기본 · Windows, 둥근 모서리 투명) · android_background (크림) · android_foreground (타일, 108dp 층의 52%) · android_monochrome (테마 아이콘용 블록 실루엣). Editor/AppIconSetup: 메뉴 LEGOBuilder › Setup › Apply App Icons (명령줄 -executeMethod LEGOBuilder.App.EditorTools.AppIconSetup.Apply) → Player 설정. Unity 6.7 Android 는 적응형 3층만 (Round · Legacy 종류는 없어짐)
  - Assets/Settings: URP 설정 PC_RPAsset (MSAA 4x · 부드러운 그림자 4단) · Mobile_RPAsset (MSAA 2x · 렌더 배율 0.8), Volume 프로필. Unity 스플래시 끔
  - Player: 창 모드(크기 조절 가능, 기본 1280×800) · 회사 · 제품 LEGOBuilder, 앱 ID com.legobuilder.app, 버전 0.9 · Android 버전 코드 3 (Core 의 Version 과 함께 올림)
  - unity/Directory.Build.props: 루트 설정이 Unity 가 만드는 csproj 에 섞이지 않게 막음
  - .meta 와 Packages/manifest.json · packages-lock.json 은 저장소에 넣음 (.gitignore 예외), Library · Temp · Logs · Builds · UserSettings 는 넣지 않음

## 규칙

- 로직(부품 DB · 좌표 · 충돌/결합 · 모델 JSON · LDraw 파서)은 Core 에, Unity 쪽은 렌더링 · 입력 · UI 만
- Core 는 UnityEngine · Windows 전용 API 금지, 최신 C# 가능 (dotnet 이 컴파일)
- Unity 스크립트는 C# 9: 파일 범위 namespace · global using · ImplicitUsings 불가
- Unity 스크립트 폴더 이름에 Editor 를 쓰지 않음 (Unity 가 편집기 전용으로 빌드에서 뺌) → 런타임 편집기는 Scripts/Edit
- 버전 · 패키지 버전은 Directory.Build.props 한 곳에서 관리 (Unity 앱 버전은 Player Settings 에서 따로)
- 파일당 300줄 이하, UI와 로직 분리

## 빌드/검증

- 처음 한 번, Unity 를 열기 전에: dotnet build LEGOBuilder.sln (Core DLL 이 있어야 Unity 스크립트가 컴파일됨)
- dotnet test tests/LEGOBuilder.Core.Tests
- VS2022 (Unity 게임 개발 워크로드): Core 는 LEGOBuilder.sln, Unity 스크립트는 Unity 편집기에서 Open C# Project
- VSCode: Ctrl+Shift+B = Core 빌드 → Unity 복사
  - F5: LEGOBuilder (Windows) = Core 빌드 → Unity batchmode Windows 빌드 → exe 실행 (C/C++ 확장의 cppvsdbg 로 실행만), "빌드 없이" 판, Attach to Unity = 편집기 Play 중 C# 디버깅 (Unity 확장 vstuc)
  - 작업: unity: build windows · android, android: build → install → start, install → start (빌드 없이), android: log (logcat Unity)
  - Unity 에디터 · adb 경로는 .vscode/settings.json 의 legobuilder.unityEditor · legobuilder.adb (Unity 버전을 바꾸면 여기만)
  - batchmode 빌드는 Unity 편집기에서 프로젝트가 열려 있으면 실패 → 편집기에서는 메뉴 LEGOBuilder › Build. 로그 unity/Logs/build-*.log
- Unity 명령줄 (편집기가 열려 있지 않을 때): "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe" -batchmode -quit -nographics -projectPath unity -executeMethod LEGOBuilder.App.EditorTools.BuildMenu.BuildWindows -logFile <로그>
  - 확인: Builds/Windows/LEGOBuilder.exe -batchmode -nographics -logFile <로그> → 로그에 "LEGOBuilder v0.9 시작"
- Unity Hub 4 는 MSIX 앱 (C:\Program Files\WindowsApps) 일 때도 있고 일반 설치 (C:\Program Files\Unity Hub) 일 때도 있음. 명령줄로 에디터 목록을 못 봄 → 에디터 경로는 위 기본 경로
- Android 빌드는 URP 전역 설정(UniversalRenderPipelineGlobalSettings.asset)에서 SSAO 리소스 rid 두 줄을 지움 → 커밋하지 말고 되돌림 (없으면 PC 화면이 안 그려짐)
- Android: 에디터의 Android Build Support (OpenJDK · SDK & NDK 포함, Unity 내장 것을 씀). 명령줄은 위와 같고 -buildTarget Android -executeMethod ...BuildMenu.BuildAndroid → Builds/Android/LEGOBuilder.apk
  - 기기 설치: Unity 내장 adb (Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe) install -r unity\Builds\Android\LEGOBuilder.apk
  - 빌드 중 unity/.utmp/ 임시 폴더가 생김 (저장소에 넣지 않음)

## 새 PC 설치 순서

1. Git → git clone
2. .NET SDK 8 이상 (tests · tools 가 net8.0, Core 는 netstandard2.1). 확인: dotnet --list-sdks
3. Unity Hub → 에디터 6000.7.0f1 + 모듈 Android Build Support (OpenJDK · Android SDK & NDK Tools). 기본 경로 C:\Program Files\Unity\Hub\Editor\6000.7.0f1
4. VSCode 확장 (.vscode/extensions.json 추천): C# Dev Kit · C# · Unity (vstuc) · C/C++ (F5 실행용 cppvsdbg). VS2022 는 Unity 게임 개발 워크로드
5. 저장소 폴더에서: dotnet build LEGOBuilder.sln (Core DLL → unity/Assets/Plugins/LEGOBuilder/) → mkdir unity/Logs
6. Unity Hub 에 unity/ 폴더 추가 후 열기, 또는 VSCode 작업 unity: build windows. 첫 실행은 Library 임포트로 오래 걸림
7. 확인: Builds/Windows/LEGOBuilder.exe 로그에 "LEGOBuilder v0.9 시작"
- doc/ (기획 · LDraw · Rebrickable 원본) 은 저장소에 없음 → 앱 빌드에는 필요 없고 tools 로 자료를 다시 만들 때만 따로 복사

## 누락 · 오류 대응

- "Path to shell executable ...Unity.exe does not exist": 6000.7.0f1 미설치 → 3번. Hub 설치 목록에 안 보이면 주소 unityhub://6000.7.0f1/ea2b73bb28cf 를 열어 설치 창 띄움 (changeset 은 unity/ProjectSettings/ProjectVersion.txt), 또는 unity.com/releases/editor/archive. 다른 경로에 설치했으면 .vscode/settings.json 의 legobuilder.unityEditor · legobuilder.adb 만 고침. 다른 Unity 버전으로 열지 말 것 (URP 17.7 · Input System 6.7 이 6000.7 기준, 낮은 버전은 에셋 · 패키지가 바뀜)
- "The system cannot find the path specified" (Unity 작업): unity/Logs 없음 (.gitignore 대상, 새로 받은 저장소엔 없음) → mkdir unity/Logs
- Unity 스크립트 컴파일 오류 · LEGOBuilder.Core 를 못 찾음: Core DLL 없음 → dotnet build LEGOBuilder.sln 후 Unity 가 다시 읽음
- dotnet 명령 없음 · net8.0 대상 오류: .NET SDK 8 이상 설치
- adb 를 못 찾음 · Android 빌드 실패: 에디터에 Android Build Support 모듈 없음 → Hub › Installs › 6000.7.0f1 › Add modules
- batchmode 빌드가 바로 끝나며 실패: Unity 편집기에서 프로젝트가 열려 있음 → 편집기를 닫거나 메뉴 LEGOBuilder › Build
- F5 실행이 안 됨: C/C++ 확장 (cppvsdbg) 없음 · Attach to Unity 는 Unity 확장 (vstuc)
- 원인 확인은 unity/Logs/build-*.log 끝부분

## 주의

- 사용자 대화는 한국어
