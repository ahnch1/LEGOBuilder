using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Figures;

/// <summary>
/// 피규어 갤러리 (doc/Figure gallery.md 3.4): 기본 피규어 (앱에 들어 있음, Resources/Figures/figure_presets.json)
/// + 내가 저장한 피규어 (파일 하나, 앱은 persistentDataPath/Figures/figures.json). 형식 "lego-figures".
/// 갤러리에 있는 피규어 = "등록한" 피규어 → 부품 패널의 피규어 분류에는 이것만 나옴.
/// </summary>
public sealed class FigureGallery
{
    public const string Format = "lego-figures";

    readonly List<FigureDef> presets;
    readonly List<FigureDef> mine;
    readonly string? file;

    /// <summary>갤러리가 바뀜 (저장 · 지우기)</summary>
    public event Action? Changed;

    /// <param name="presetsJson">기본 피규어 (null = 없음)</param>
    /// <param name="file">내 피규어 파일 (null = 저장하지 않음, 테스트)</param>
    public FigureGallery(string? presetsJson, string? file)
    {
        presets = presetsJson != null ? Parse(presetsJson, true) : new List<FigureDef>();
        this.file = file;
        mine = file != null && File.Exists(file) ? Parse(File.ReadAllText(file), false) : new List<FigureDef>();
    }

    public IReadOnlyList<FigureDef> Presets => presets;
    public IReadOnlyList<FigureDef> Mine => mine;

    /// <summary>기본 → 내 것 순서</summary>
    public IEnumerable<FigureDef> All => presets.Concat(mine);

    public FigureDef? Find(string id) => All.FirstOrDefault(f => f.Id == id);

    public static List<FigureDef> Parse(string json, bool preset)
    {
        var root = JObject.Parse(json);
        return (root["figures"] as JArray ?? new JArray()).OfType<JObject>()
            .Select(o => FigureDef.FromJson(o, preset)).Where(f => f.Id.Length > 0).ToList();
    }

    /// <summary>파일 내용: 피규어 한 줄에 하나</summary>
    public static string ToJson(IEnumerable<FigureDef> figures)
    {
        var lines = figures.Select(f => "    " + f.ToJson().ToString(Newtonsoft.Json.Formatting.None)).ToList();
        return $"{{\n  \"format\": \"{Format}\",\n  \"version\": 1,\n  \"figures\": [\n{string.Join(",\n", lines)}{(lines.Count > 0 ? "\n" : "")}  ]\n}}\n";
    }

    /// <summary>새 피규어로 저장 (언제나 새 id, 이미 모델에 놓인 피규어는 그대로). 이름이 비면 "피규어 n"</summary>
    public FigureDef Add(FigureDef figure, string name)
    {
        var trimmed = name.Trim();
        var saved = figure with
        {
            Id = NewId(),
            Name = trimmed.Length > 0 ? trimmed : $"피규어 {mine.Count + 1}",
            Preset = false,
        };
        mine.Add(saved);
        Save();
        return saved;
    }

    /// <summary>내 피규어 지우기 (기본 피규어는 못 지움)</summary>
    public bool Remove(string id)
    {
        var i = mine.FindIndex(f => f.Id == id);
        if (i < 0) return false;
        mine.RemoveAt(i);
        Save();
        return true;
    }

    string NewId()
    {
        string id;
        do id = "u" + Guid.NewGuid().ToString("N").Substring(0, 10);
        while (Find(id) != null);
        return id;
    }

    void Save()
    {
        if (file != null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            var temp = file + ".tmp";
            File.WriteAllText(temp, ToJson(mine));
            if (File.Exists(file)) File.Delete(file);
            File.Move(temp, file);
        }
        Changed?.Invoke();
    }
}
