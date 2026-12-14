namespace LEGOBuilder.Windows.Shell;

/// <summary>
/// exe 옆 폴더 구성
///   setting\  공유 설정 (빌드 때 솔루션 루트의 setting 복사)
///   logs\     오류 기록
/// </summary>
public static class AppPaths
{
    public static string BaseDir => AppContext.BaseDirectory;
    public static string SettingDir => Path.Combine(BaseDir, "setting");
    public static string LogDir => Path.Combine(BaseDir, "logs");
}
