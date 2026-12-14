using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Tests;

/// <summary>Unity Resources 의 실제 데이터 (테스트 출력 폴더 Data\ 로 복사됨)</summary>
static class TestData
{
    public static string Read(string relative) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", relative));

    public static PartDb BasicDb() => PartDb.FromJson(Read(Path.Combine("Parts", "parts_basic.json")));
}
