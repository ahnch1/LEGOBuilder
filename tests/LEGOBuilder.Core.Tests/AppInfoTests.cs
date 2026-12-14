using LEGOBuilder.Core;

namespace LEGOBuilder.Core.Tests;

public class AppInfoTests
{
    [Fact]
    public void Title_HasNameAndVersion()
    {
        Assert.False(string.IsNullOrEmpty(AppInfo.Version));
        Assert.Equal($"LEGOBuilder v{AppInfo.Version}", AppInfo.Title);
    }
}
