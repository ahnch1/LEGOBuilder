namespace LEGOBuilder.Core.Taxonomy;

/// <summary>
/// Rebrickable 내려받기 자료를 부품 기준으로 모은 색인: 부품 → 이름 · 분류, LDraw 번호 대응, 프린트 → 기본 몰드,
/// 부품 → 나온 세트 (세트 = 연도 · 대분류 테마). 미니피규어 인벤토리의 부품은 그 미니피규어가 든 세트로 셈.
/// 넣는 순서: 분류 · 부품 · 대응 · 관계 · 테마 → 세트 → 인벤토리 → 인벤토리 미니피규어 → 인벤토리 부품.
/// </summary>
public sealed class RebrickableIndex
{
    public sealed record PartRow(string Num, string Name, string Category);
    public sealed record SetRow(string Num, int Year, int RootTheme);

    readonly Dictionary<int, string> categories = new();
    readonly Dictionary<string, PartRow> parts = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, (string Rb, bool Import)> byLDraw = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string> printParent = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<string>> printChildren = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string> moldParent = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<string>> moldChildren = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int, (string Name, int? Parent)> themes = new();
    readonly Dictionary<string, int> setIndex = new(StringComparer.OrdinalIgnoreCase);
    readonly List<SetRow> sets = new();
    readonly Dictionary<int, string> inventorySet = new();
    readonly Dictionary<string, HashSet<int>> figSets = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int, int[]> inventoryCache = new();
    readonly Dictionary<string, HashSet<int>> partSets = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<PartRow> Parts => parts.Values;
    public IReadOnlyList<SetRow> Sets => sets;

    public void AddCategory(int id, string name) => categories[id] = name;

    public void AddPart(string num, string name, int categoryId) =>
        parts[num] = new PartRow(num, name, categories.TryGetValue(categoryId, out var c) ? c : "Other");

    /// <summary>part_mappings.csv 의 LD 행: Rebrickable 번호 ↔ LDraw 번호. 같은 LDraw 번호가 여럿이면 가져오기용(import)을 먼저</summary>
    public void AddLDrawMapping(string rbNum, string ldrawId, bool import)
    {
        var key = LDrawIds.Normalize(ldrawId);
        if (byLDraw.TryGetValue(key, out var old) && (old.Import || !import)) return;
        byLDraw[key] = (rbNum, import);
    }

    /// <summary>part_relationships.csv 의 P (프린트) 행: child 는 parent 몰드에 무늬를 넣은 것</summary>
    public void AddPrint(string child, string parent)
    {
        printParent[child] = parent;
        if (!printChildren.TryGetValue(parent, out var list)) printChildren[parent] = list = new List<string>();
        list.Add(child);
    }

    /// <summary>part_relationships.csv 의 M (몰드 변형) 행: child 는 parent 와 같은 부품의 다른 금형 (3001a · 3001b … → 3001)</summary>
    public void AddMoldVariant(string child, string parent)
    {
        if (string.Equals(child, parent, StringComparison.OrdinalIgnoreCase)) return;
        moldParent[child] = parent;
        if (!moldChildren.TryGetValue(parent, out var list)) moldChildren[parent] = list = new List<string>();
        list.Add(child);
    }

    public void AddTheme(int id, string name, int? parent) => themes[id] = (name, parent);

    /// <summary>대분류 (뿌리) 테마 번호</summary>
    public int RootTheme(int id)
    {
        for (var guard = 0; guard < 32 && themes.TryGetValue(id, out var t) && t.Parent is { } p; guard++) id = p;
        return id;
    }

    public string ThemeName(int id) => themes.TryGetValue(id, out var t) ? t.Name : $"theme {id}";

    public void AddSet(string num, int year, int themeId)
    {
        setIndex[num] = sets.Count;
        sets.Add(new SetRow(num, year, RootTheme(themeId)));
    }

    public void AddInventory(int id, string setNum) => inventorySet[id] = setNum;

    /// <summary>inventory_minifigs.csv: 세트 인벤토리 inventoryId 에 미니피규어 figNum 이 들어 있음</summary>
    public void AddInventoryMinifig(int inventoryId, string figNum)
    {
        if (!inventorySet.TryGetValue(inventoryId, out var setNum) || !setIndex.TryGetValue(setNum, out var s)) return;
        if (!figSets.TryGetValue(figNum, out var list)) figSets[figNum] = list = new HashSet<int>();
        list.Add(s);
    }

    public void AddInventoryPart(int inventoryId, string partNum)
    {
        var found = SetsOfInventory(inventoryId);
        if (found.Length == 0) return;
        if (!partSets.TryGetValue(partNum, out var list)) partSets[partNum] = list = new HashSet<int>();
        foreach (var s in found) list.Add(s);
    }

    int[] SetsOfInventory(int inventoryId)
    {
        if (inventoryCache.TryGetValue(inventoryId, out var cached)) return cached;
        int[] result;
        if (!inventorySet.TryGetValue(inventoryId, out var setNum)) result = Array.Empty<int>();
        else if (setIndex.TryGetValue(setNum, out var s)) result = new[] { s };
        else result = figSets.TryGetValue(setNum, out var figs) ? figs.ToArray() : Array.Empty<int>();
        return inventoryCache[inventoryId] = result;
    }

    public PartRow? Part(string num) => parts.TryGetValue(num, out var p) ? p : null;

    /// <summary>LDraw 번호 → part_mappings 의 Rebrickable 번호</summary>
    public string? ForLDraw(string ldrawId) => byLDraw.TryGetValue(ldrawId, out var m) ? m.Rb : null;

    /// <summary>기본 몰드: 프린트면 그 부모, 아니면 자신</summary>
    public string Mold(string num) => printParent.TryGetValue(num, out var p) ? p : num;

    /// <summary>부품 가족의 뿌리: 프린트 → 몰드 → 몰드 변형의 부모 (3001apr0001 → 3001a → 3001)</summary>
    public string Family(string num)
    {
        var id = Mold(num);
        for (var guard = 0; guard < 8 && moldParent.TryGetValue(id, out var p); guard++) id = p;
        return id;
    }

    /// <summary>가족 (뿌리 몰드 + 몰드 변형들 + 각각의 프린트) 이 나온 세트 (번호)</summary>
    public HashSet<int> MoldSets(string num)
    {
        var result = new HashSet<int>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();
        queue.Enqueue(Family(num));
        while (queue.Count > 0)
        {
            var mold = queue.Dequeue();
            if (!seen.Add(mold)) continue;
            if (partSets.TryGetValue(mold, out var own)) result.UnionWith(own);
            if (printChildren.TryGetValue(mold, out var prints))
                foreach (var c in prints)
                    if (partSets.TryGetValue(c, out var cs)) result.UnionWith(cs);
            if (moldChildren.TryGetValue(mold, out var variants))
                foreach (var v in variants) queue.Enqueue(v);
        }
        return result;
    }
}
