using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Model;

/// <summary>
/// 모델 보관함: 폴더 하나에 "이름.json" (앱은 persistentDataPath/Models). 자동 저장은 같은 폴더의 _autosave.json.
/// 쓰기는 임시 파일에 쓴 뒤 바꿔치기 (쓰다가 꺼져도 이전 파일이 남음).
/// </summary>
public sealed class ModelStore
{
    public const string AutosaveName = "_autosave";
    const string Ext = ".json";

    public string Folder { get; }

    public ModelStore(string folder) => Folder = folder;

    /// <summary>저장된 모델 이름 (최근 저장 순, 자동 저장 빼고)</summary>
    public IReadOnlyList<string> List()
    {
        if (!Directory.Exists(Folder)) return Array.Empty<string>();
        return new DirectoryInfo(Folder).GetFiles("*" + Ext)
            .Where(f => !f.Name.StartsWith(AutosaveName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Select(f => Path.GetFileNameWithoutExtension(f.Name))
            .ToList();
    }

    public bool Exists(string name) => File.Exists(PathFor(name));

    /// <summary>저장 (반환 = 실제 파일 이름에 쓴 이름, 파일 이름에 못 쓰는 글자는 _)</summary>
    public string Save(string name, BrickModel model)
    {
        var safe = SafeName(name);
        Directory.CreateDirectory(Folder);
        var path = PathFor(safe);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, ModelWriter.ToJson(model));
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
        return safe;
    }

    public BrickModel? Load(string name, PartDb db) =>
        Exists(name) ? ModelLoader.Parse(File.ReadAllText(PathFor(name)), db) : null;

    public bool Delete(string name)
    {
        var path = PathFor(name);
        if (!File.Exists(path)) return false;
        File.Delete(path);
        return true;
    }

    public void Autosave(BrickModel model) => Save(AutosaveName, model);
    public BrickModel? LoadAutosave(PartDb db) => Load(AutosaveName, db);

    public string PathFor(string name) => Path.Combine(Folder, SafeName(name) + Ext);

    /// <summary>파일 이름으로 쓸 수 있게 (모든 OS 공통으로 막힌 글자 · 앞뒤 공백 · 점 제거)</summary>
    public static string SafeName(string name)
    {
        var bad = new HashSet<char>(Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?*"));
        var s = new string(name.Trim().Select(ch => bad.Contains(ch) || ch < 32 ? '_' : ch).ToArray()).Trim('.', ' ');
        return s.Length == 0 ? "모델" : s.Length > 80 ? s.Substring(0, 80) : s;
    }
}
