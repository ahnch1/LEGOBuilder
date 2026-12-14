# LEGOBuilder

C#, .NET 8, WinForms (Windows) + .NET for Android. 기획: doc/

## 구조

- LEGOBuilder.Core (net8.0): 공용 엔진, UI 무관. AppInfo(이름 · 버전)
- LEGOBuilder.Gui (net8.0-windows, WinForms): 공용 화면 부품. AppBranding(창 제목 "이름 - LEGOBuilder v버전" · 아이콘), Theme(색 · 글꼴)
- LEGOBuilder.Windows (WinExe, legobuilder.exe): 셸. Program(처리되지 않은 오류 → exe 옆 logs\error.log), Shell/MainForm, Shell/AppPaths
  - exe 옆 setting\ (솔루션 루트 setting 폴더를 빌드 때 복사, build/AppFiles.targets)
- LEGOBuilder.Android (net10.0-android, 솔루션 LEGOBuilder.Android.sln): Core 를 그대로 쓰고 화면만 안드로이드 뷰로
  - 이름공간 LEGOBuilder.Droid (LEGOBuilder.Android 로 하면 Android.* 를 가림). MainActivity = 첫 화면
  - 앱 아이콘: Resources/drawable/appicon.xml (임시 벡터 아이콘)
  - 버전: Directory.Build.props 의 Version → 표시 버전, AndroidVersionCode → 버전 코드 (올릴 때 함께)
  - .NET 8 Android 워크로드는 지원 종료 → 설치된 android 워크로드(SDK 10) 기준 net10.0-android. Core(net8.0)는 그대로 참조
- tests/LEGOBuilder.Core.Tests: xUnit

## 규칙

- *.Core 는 net8.0 (Windows 전용 API·System.Drawing 금지) → Windows · Android 에서 그대로 재사용
- *.Gui 는 net8.0-windows. UI 프레임워크가 바뀌어도 Gui 층만 교체
- 버전 · 패키지 버전은 Directory.Build.props 한 곳에서 관리
- 파일당 300줄 이하, UI와 로직 분리

## 빌드/검증

- dotnet build LEGOBuilder.sln (구성: Debug · Release · Build, 예: dotnet build -c Build → bin\Build\)
- dotnet test tests/LEGOBuilder.Core.Tests
- VS2022: LEGOBuilder.sln 열고 시작 프로젝트 LEGOBuilder.Windows / 안드로이드는 LEGOBuilder.Android.sln
- VSCode: F5 (LEGOBuilder (Debug) / LEGOBuilder (Build)), 빌드 Ctrl+Shift+B
- Android: dotnet build src/LEGOBuilder.Android (APK: bin/Debug/net10.0-android/com.legobuilder.app-Signed.apk), 기기 실행 -t:Run, 출시 dotnet publish -c Release (aab)
  - 필요: dotnet workload android, JDK 17 (Microsoft OpenJDK), Android SDK (%LOCALAPPDATA%\Android\Sdk). VSCode 작업 android: build · run · release
  - Windows 솔루션(LEGOBuilder.sln)에는 넣지 않음 → Windows 빌드에 Android 도구가 필요 없음

## 주의

- 사용자 대화는 한국어
