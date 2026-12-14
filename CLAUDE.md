# LEGOBuilder

레고 블록 모델러 & 3D 뷰어. Unity (URP) + C#, PC(Windows) · 안드로이드. 기획: doc/LEGO_모델러_계획서.md (doc/ 는 저장소에 넣지 않음, doc/README.md 만)

## 구조

- LEGOBuilder.sln (dotnet · VS2022 · VSCode): Unity 와 무관한 코드
  - src/LEGOBuilder.Core (netstandard2.1): 순수 C# 엔진, UnityEngine 비의존. AppInfo(이름 · 버전), Polyfills(init · required 등 최신 문법 보충)
    - Spec(규격: 스터드 1 · 플레이트 0.4 · 브릭 1.2), Colors(LDConfig 색 팔레트), Parts(부품 DB JSON 로더), Model(lego-model JSON · 배치 · 회전 45° 단위 · 성능용 StressModel), Geometry(box_studs 메시 생성), View(시점 프리셋 · 맞춤 거리 계산)
    - 좌표 · 회전 · 메시 앞면 방향은 Unity 규약과 같게 (좌수계, Quaternion.Euler(0, 각도, 0))
    - 빌드하면 DLL · PDB 를 unity/Assets/Plugins/LEGOBuilder/ 로 복사 (CopyToUnity, 저장소에 넣지 않음) → Unity 가 자동으로 다시 읽음
  - tests/LEGOBuilder.Core.Tests (net8.0, xUnit)
- unity/: Unity 6.7 LTS (6000.7.0f1) 프로젝트 (화면 · 렌더링 · 입력). URP 빈 템플릿(urp-blank)에서 시작
  - 패키지: URP 17.7.0 · Input System 6.7.0 · Newtonsoft.Json 3.2.2 · uGUI (Packages/manifest.json)
  - Assets/LEGOBuilder/Scripts: Unity 스크립트, 이름공간 LEGOBuilder.App (LEGOBuilder.Unity 는 Unity.* 를 가림)
    - ViewerApp: 시작점 (씬에 스스로 붙음, 시작 로그 "LEGOBuilder v버전 시작"). Resources 의 부품 DB · 샘플 모델을 읽어 렌더러 · 카메라 · 입력 · 버튼 · 조명을 붙임
    - Render/BrickRenderer: (부품, 색) 묶음별 RenderMeshInstanced (1023개씩), 반투명은 그림자 끔. MeshConvert: Core 메시 → Unity Mesh
    - View/CameraRig(궤도 · 이동 · 커서 쪽 확대 · 시점 전환 · 원근/직교) · ViewerInput(마우스 · 터치 · 키 1~7 · F · P) · ViewerHud(M1 임시 IMGUI 버튼) · SceneLighting(해 · 반구광 · 배경, 후처리 끔)
    - 명령줄: -lbView iso|front|back|left|right|top|bottom, -lbOrtho, -lbStress 블록수, -lbShot 파일.png (프레임 시간 로그 후 종료)
  - Assets/LEGOBuilder/Resources: Parts/parts_basic.json (부품 DB, doc/ 초안에서 복사), Models/sample_house.json, Materials/Brick_Opaque · Brick_Transparent (URP Lit, 인스턴싱 켬; 메뉴 LEGOBuilder › Setup › Create Brick Materials 로 다시 만듦)
  - Assets/LEGOBuilder/Scenes/Main.unity: 시작 씬 (빌드 목록에 하나뿐)
  - Assets/LEGOBuilder/Editor/BuildMenu: 메뉴 LEGOBuilder › Build › Windows · Android (APK), 출력 unity/Builds/ (저장소에 넣지 않음)
  - Assets/Settings: URP 설정 PC_RPAsset (MSAA 4x · 부드러운 그림자 4단) · Mobile_RPAsset (MSAA 2x · 렌더 배율 0.8), Volume 프로필. Unity 스플래시 끔
  - Player: 회사 · 제품 LEGOBuilder, 앱 ID com.legobuilder.app, 버전 0.1 · Android 버전 코드 1 (Core 의 Version 과 함께 올림)
  - unity/Directory.Build.props: 루트 설정이 Unity 가 만드는 csproj 에 섞이지 않게 막음
  - .meta 와 Packages/manifest.json · packages-lock.json 은 저장소에 넣음 (.gitignore 예외), Library · Temp · Logs · Builds · UserSettings 는 넣지 않음

## 규칙

- 로직(부품 DB · 좌표 · 충돌/결합 · 모델 JSON · LDraw 파서)은 Core 에, Unity 쪽은 렌더링 · 입력 · UI 만
- Core 는 UnityEngine · Windows 전용 API 금지, 최신 C# 가능 (dotnet 이 컴파일)
- Unity 스크립트는 C# 9: 파일 범위 namespace · global using · ImplicitUsings 불가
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
  - 확인: Builds/Windows/LEGOBuilder.exe -batchmode -nographics -logFile <로그> → 로그에 "LEGOBuilder v0.1 시작"
- Unity Hub 4 는 MSIX 앱 (C:\Program Files\WindowsApps), 명령줄로 에디터 목록을 못 봄 → 에디터 경로는 위 기본 경로
- Android: 에디터의 Android Build Support (OpenJDK · SDK & NDK 포함, Unity 내장 것을 씀). 명령줄은 위와 같고 -buildTarget Android -executeMethod ...BuildMenu.BuildAndroid → Builds/Android/LEGOBuilder.apk
  - 기기 설치: Unity 내장 adb (Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe) install -r unity\Builds\Android\LEGOBuilder.apk
  - 빌드 중 unity/.utmp/ 임시 폴더가 생김 (저장소에 넣지 않음)

## 주의

- 사용자 대화는 한국어
