using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.Taxonomy;
using Newtonsoft.Json;

namespace LEGOBuilder.Core.Figures;

/// <summary>
/// 피규어 정의 → 부품 (모델에 놓고 · 그리고 · 저장하는 단위). 본체 하나에 고른 선택지들의 메시 조각을 모두 붙임 (위치 0, 메시가 이미 조립 위치).
/// 색 슬롯 = 부위 색 (머리 · 피부 · 몸통 · 팔 · 손 · 엉덩이 · 다리 · 왼손 · 오른손 물건, 관절 모드에서 블록마다 바꿀 수 있음)
///   + 무늬 색 "c번호" (고정). 기본 색은 부품의 SlotDefaults (피규어 정의의 색).
/// 크기: 2×1 칸 (다리 구멍 두 개), 높이 = 고른 선택지 중 가장 높은 꼭대기. 위에 스터드 없음 (머리 위에 블록을 쌓지 않음).
/// </summary>
public static class FigureBuilder
{
    public const int W = 2, D = 1;

    /// <summary>모자 · 머리가 없어도 이만큼 (발 ~ 머리 꼭대기, 4 LDU ≈ 머리 스터드 포함)</summary>
    public const float MinHeight = 4.4f;

    public static PartDef ToPart(FigureDef f, FigureCatalog catalog, Spec spec)
    {
        var meshes = new List<MeshRef>();
        var roles = new List<string>();
        var fixedColors = new SortedSet<int>();
        var top = MinHeight;
        foreach (var slot in catalog.Slots)
        {
            var option = slot.Find(f.Part(slot.Id));
            top = Math.Max(top, option.Top);
            foreach (var piece in option.Pieces)
            {
                meshes.Add(new MeshRef(piece.Mesh, piece.Slot, Vector3.Zero));
                if (piece.Role == null) fixedColors.Add(piece.Color);
                else if (!roles.Contains(piece.Role)) roles.Add(piece.Role);
            }
        }
        if (roles.Count == 0) roles.Add("torso");

        var defaults = new Dictionary<string, LegoColor>(StringComparer.Ordinal);
        foreach (var role in FigureCatalog.AllRoles)
        {
            Palette.TryResolve(f.Color(role), out var c);
            defaults[role] = c;
        }
        foreach (var code in fixedColors)
            defaults[$"c{code}"] = Palette.Current.TryGet(code, out var c) ? c : Palette.Fallback;

        var height = (float)Math.Round(top, 3);
        return new PartDef
        {
            Id = f.PartId,
            Type = "figure",
            Group = PartGroups.Figure.Id,
            Name = f.Name.Length > 0 ? f.Name : "피규어",
            W = W,
            D = D,
            HPlates = Math.Max(1, (int)Math.Ceiling(height / spec.PlateH - 0.01f)),
            Height = height,
            Bodies = new[] { new BodyDef(PartDef.MainBody, null, meshes, Array.Empty<(int, int)>(), Array.Empty<(int, int)>(), roles[0]) },
            ColorSlots = roles,
            SlotDefaults = defaults,
            Figure = f.ToJson().ToString(Formatting.None),
        };
    }

    /// <summary>모델 파일의 피규어 정의 (JSON) → 부품 (PartDb.FigureFactory 에 씀)</summary>
    public static PartDef? FromJson(string json, FigureCatalog catalog, Spec spec)
    {
        try { return ToPart(FigureDef.FromJson(Newtonsoft.Json.Linq.JObject.Parse(json)), catalog, spec); }
        catch (JsonException) { return null; }
    }

    /// <summary>랜덤 조합 (doc/Figure gallery.md 3.3): 부위마다 선택지 하나 + 그 기본 색, 색이 없는 부위는 자주 쓰는 색에서</summary>
    public static FigureDef Random(FigureDef current, FigureCatalog catalog, Random rng)
    {
        var f = current with { Parts = new Dictionary<string, string>(StringComparer.Ordinal), Colors = new Dictionary<string, string>(StringComparer.Ordinal) };
        var solid = Palette.Common.Where(c => c.A >= 1f).Select(c => c.FileName).ToList();
        foreach (var slot in catalog.Slots)
        {
            // 손 물건은 절반쯤 빈손
            var empty = slot.Options.Where(o => o.IsEmpty).ToList();
            var option = (slot.Id is "left" or "right") && empty.Count > 0 && rng.Next(2) == 0
                ? empty[0] : slot.Options[rng.Next(slot.Options.Count)];
            f = f.Choose(slot, option);
        }
        foreach (var role in new[] { "torso", "hips" })
            if (!f.Colors.ContainsKey(role) && solid.Count > 0) f = f.WithColor(role, solid[rng.Next(solid.Count)]);
        if (!f.Colors.ContainsKey("arms")) f = f.WithColor("arms", f.Color("torso"));
        if (!f.Colors.ContainsKey("legs")) f = f.WithColor("legs", f.Color("hips"));
        return f;
    }
}
