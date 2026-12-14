using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Editing;

namespace LEGOBuilder.Core.Tests;

public class ColorTableTests
{
    const string Sample = """
        0 !LDRAW_ORG Configuration UPDATE 2026-05-29
        0 !COLOUR Black                 CODE   0   VALUE #1B2A34   EDGE #808080
        0 !COLOUR Main_Colour           CODE  16   VALUE #FFFF80   EDGE #333333
        0 !COLOUR Trans_Clear           CODE  47   VALUE #FCFCFC   EDGE #C9C9C9   ALPHA 128
        0 !COLOUR Chrome_Gold           CODE 334   VALUE #DFC176   EDGE #B98825   CHROME
        0 !COLOUR Pearl_Gold            CODE 297   VALUE #AA7F2E   EDGE #333333   PEARLESCENT
        0 !COLOUR Glitter_Trans_Clear   CODE 117   VALUE #EEEEEE   EDGE #BABABA   ALPHA 128   MATERIAL GLITTER VALUE #FFFFFF FRACTION 0.08
        0 !COLOUR Glow_In_Dark_Opaque   CODE  21   VALUE #E0FFB0   EDGE #B8FF4D   ALPHA 245   LUMINANCE 15
        0 // comment
        """;

    [Fact]
    public void LDConfig_ParsesFinishesAndAlpha()
    {
        var colors = LDConfigReader.Read(Sample).ToDictionary(c => c.Code);
        Assert.False(colors.ContainsKey(16)); // Main_Colour 는 뺌
        Assert.Equal(("black", ColorFinish.Solid, "#1B2A34"), (colors[0].Name, colors[0].Finish, colors[0].ToHex()));
        Assert.Equal(ColorFinish.Transparent, colors[47].Finish);
        Assert.Equal(128 / 255f, colors[47].A, 3);
        Assert.Equal(ColorFinish.Chrome, colors[334].Finish);
        Assert.Equal(ColorFinish.Pearl, colors[297].Finish);
        Assert.Equal("#EEEEEE", colors[117].ToHex()); // MATERIAL 뒤 VALUE 는 무늬 색이라 무시
        Assert.Equal(ColorFinish.Glitter, colors[117].Finish);
        Assert.True(colors[117].IsTransparent);
        Assert.Equal(ColorFinish.Glow, colors[21].Finish);
    }

    [Fact]
    public void Json_RoundTrip()
    {
        var table = new ColorTable(LDConfigReader.Read(Sample), new[] { 0, 47, 999 }, "test");
        var back = ColorTable.FromJson(table.ToJson());
        Assert.Equal(table.All, back.All);
        Assert.Equal(new[] { 0, 47 }, back.Common.Select(c => c.Code));
        Assert.Equal("test", back.Source);
    }

    [Fact]
    public void Resource_HasFullLDConfig()
    {
        var table = ColorTable.FromJson(TestData.Read(Path.Combine("Colors", "colors.json")));
        Assert.True(table.All.Count > 300);
        Assert.Equal(Palette.CommonCodes, table.Common.Select(c => c.Code));
        Assert.True(table.TryGet("trans_light_blue", out var c) && c.IsTransparent && c.Finish == ColorFinish.Transparent);
        Assert.NotEmpty(table.WithFinish(ColorFinish.Chrome, ColorFinish.Metal, ColorFinish.Pearl));
        // 내장 표와 값이 같음 (모델 파일 호환)
        foreach (var b in Palette.BuiltinTable.All)
            Assert.True(table.TryGet(b.Code, out var t) && t.Name == b.Name && t.ToHex() == b.ToHex() && Math.Abs(t.A - b.A) < 1e-3, b.Name);
    }

    [Fact]
    public void Install_ResolvesNewNames()
    {
        var before = Palette.Current;
        try
        {
            Palette.Install(ColorTable.FromJson(TestData.Read(Path.Combine("Colors", "colors.json"))));
            Assert.True(Palette.TryResolve("Chrome Gold", out var gold));
            Assert.Equal(ColorFinish.Chrome, gold.Finish);
            Assert.Equal(Palette.CommonCodes.Length, Palette.Common.Count);
        }
        finally { Palette.Install(before); }
    }

    [Fact]
    public void WithAlpha_Clamps()
    {
        Palette.TryResolve("red", out var red);
        Assert.Equal(0.05f, red.WithAlpha(0f).A);
        Assert.Equal(1f, red.WithAlpha(2f).A);
        Assert.True(red.WithAlpha(0.5f).IsTransparent);
        Assert.Equal("red", red.FileName);
        Assert.Equal("#123456", LegoColor.TryParseHex("#123456", out var hex) ? hex.FileName : "");
    }

    [Fact]
    public void Recent_MostRecentFirstWithoutDuplicates()
    {
        Palette.TryResolve("red", out var red);
        Palette.TryResolve("blue", out var blue);
        var recent = new RecentColors(capacity: 2);
        recent.Use(red);
        recent.Use(blue);
        recent.Use(red);
        Assert.Equal(new[] { red, blue }, recent.Items);
        recent.Use(red.WithAlpha(0.5f));
        Assert.Equal(new[] { red.WithAlpha(0.5f), red }, recent.Items);
    }
}
