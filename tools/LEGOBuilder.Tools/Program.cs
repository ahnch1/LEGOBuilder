using LEGOBuilder.Core.Colors;

// LEGOBuilder 개발 도구. 명령:
//   colors <LDConfig.ldr> <colors.json>   LDraw 색상표 → 앱 색상표 (Resources/Colors/colors.json)
return args switch
{
    ["colors", var input, var output] => Colors(input, output),
    _ => Usage(),
};

static int Colors(string input, string output)
{
    var text = File.ReadAllText(input);
    var update = text.Split('\n').FirstOrDefault(l => l.Contains("!LDRAW_ORG"))?.Trim().Split(' ').LastOrDefault() ?? "";
    var table = new ColorTable(LDConfigReader.Read(text), Palette.CommonCodes, $"LDConfig.ldr {update}".Trim());
    var missing = Palette.CommonCodes.Where(c => !table.TryGet(c, out _)).ToList();
    if (missing.Count > 0) Console.Error.WriteLine($"경고: 자주 쓰는 색 중 없는 번호 {string.Join(", ", missing)}");
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
    File.WriteAllText(output, table.ToJson(
        "Colour definitions from the LDraw Parts Library LDConfig.ldr (ldraw.org), CC BY 4.0. " +
        "LEGO is a trademark of the LEGO Group, which does not sponsor or endorse this project."));
    Console.WriteLine($"{output}: {table.All.Count}색 ({table.Source})");
    return 0;
}

static int Usage()
{
    Console.Error.WriteLine("사용법: LEGOBuilder.Tools colors <LDConfig.ldr> <colors.json>");
    return 1;
}
