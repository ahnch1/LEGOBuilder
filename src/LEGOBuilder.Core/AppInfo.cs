using System.Reflection;

namespace LEGOBuilder.Core;

/// <summary>프로그램 이름 · 버전 (버전은 Directory.Build.props의 InformationalVersion)</summary>
public static class AppInfo
{
    public const string Name = "LEGOBuilder";

    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

    /// <summary>예: "LEGOBuilder v0.1"</summary>
    public static string Title => $"{Name} v{Version}";
}
