using LEGOBuilder.Core;

namespace LEGOBuilder.Gui;

/// <summary>프로그램 이름 · 버전 · 아이콘: 모든 창의 제목 표시줄에 같게 (아이콘은 셸이 시작할 때 넣어 줌)</summary>
public static class AppBranding
{
    /// <summary>예: "LEGOBuilder v0.1"</summary>
    public static string Title => AppInfo.Title;

    /// <summary>프로그램 아이콘 (셸이 설정. 없으면 기본 아이콘)</summary>
    public static Icon? Icon { get; set; }

    /// <summary>창에 아이콘과 제목 ("창 이름 - LEGOBuilder v0.1", name이 없으면 프로그램 제목만)</summary>
    public static void Apply(Form form, string? name = null)
    {
        if (Icon is { } icon) form.Icon = icon;
        form.Text = string.IsNullOrEmpty(name) ? Title : $"{name} - {Title}";
    }
}
