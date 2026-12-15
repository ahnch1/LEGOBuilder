namespace LEGOBuilder.Core.Taxonomy;

/// <summary>
/// 앱 부품 묶음: Rebrickable 분류 (part_categories.csv 이름) → 브릭 패널용 묶음 + 쌓기 모델러에 넣을지 (Build).
/// 스티커 · 쿼트로 · 프리모 · 모듈렉스 · 미니돌 · 비시스템 부품 등은 Build = false (스터드 쌓기와 맞지 않음).
/// 듀플로는 따로 묶음 (이름이 "Duplo" 로 시작하면 분류와 상관없이 듀플로). 피규어 = 갤러리에 등록한 미니피규어 (Core.Figures, 부품 DB 팩에는 없음).
/// Rebrickable 에 없는 LDraw 부품은 .dat 의 !CATEGORY (또는 설명 첫 낱말) 를 Rebrickable 분류로 바꿔서 씀.
/// </summary>
public static class PartGroups
{
    public sealed record Group(string Id, string Label, bool Build);

    public static readonly Group Brick = new("brick", "브릭", true);
    public static readonly Group Slope = new("slope", "슬로프", true);
    public static readonly Group Plate = new("plate", "플레이트", true);
    public static readonly Group Tile = new("tile", "타일", true);
    public static readonly Group Baseplate = new("baseplate", "바닥판", true);
    public static readonly Group WindowDoor = new("window_door", "창문 · 문", true);
    public static readonly Group Panel = new("panel", "패널 · 울타리", true);
    public static readonly Group Hinge = new("hinge", "힌지 · 턴테이블", true);
    public static readonly Group Technic = new("technic", "테크닉", true);
    public static readonly Group Wheel = new("wheel", "바퀴", true);
    public static readonly Group Vehicle = new("vehicle", "탈것", true);
    public static readonly Group Nature = new("nature", "동물 · 자연", true);
    public static readonly Group Decor = new("decor", "소품 · 기타", true);
    public static readonly Group Duplo = new("duplo", "듀플로", true);
    public static readonly Group Figure = new("figure", "피규어", true);
    public static readonly Group Minifig = new("minifig", "미니피규어", false);
    public static readonly Group Excluded = new("excluded", "제외", false);

    public static IReadOnlyList<Group> All { get; } = new[]
        { Brick, Slope, Plate, Tile, Baseplate, WindowDoor, Panel, Hinge, Technic, Wheel, Vehicle, Nature, Decor, Duplo, Figure, Minifig, Excluded };

    static readonly Dictionary<string, Group> ByRebrickable = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bricks"] = Brick, ["Bricks Special"] = Brick, ["Bricks Round and Cones"] = Brick, ["Bricks Curved"] = Brick, ["Bricks Wedged"] = Brick,
        ["Bricks Sloped"] = Slope,
        ["Plates"] = Plate, ["Plates Special"] = Plate, ["Plates Round Curved and Dishes"] = Plate, ["Plates Wedged"] = Plate,
        ["Tiles"] = Tile, ["Tiles Special"] = Tile, ["Tiles Round and Curved"] = Tile,
        ["Baseplates"] = Baseplate,
        ["Windows and Doors"] = WindowDoor, ["Windscreens and Fuselage"] = WindowDoor,
        ["Panels"] = Panel, ["Bars, Ladders and Fences"] = Panel, ["Supports, Girders and Cranes"] = Panel,
        ["Hinges, Arms and Turntables"] = Hinge,
        ["Technic Bricks"] = Technic, ["Technic Connectors"] = Technic, ["Gear Parts"] = Technic, ["Pneumatics"] = Technic,
        ["Technic Steering, Suspension and Engine"] = Technic, ["Technic Special"] = Technic, ["Technic Panels"] = Technic,
        ["Technic Axles"] = Technic, ["Technic Beams"] = Technic, ["Technic Gears"] = Technic, ["Technic Pins"] = Technic,
        ["Technic Bushes"] = Technic, ["Technic Beams Special"] = Technic, ["Mechanical"] = Technic, ["Tubes and Hoses"] = Technic,
        ["Wheels and Tyres"] = Wheel,
        ["Transportation - Sea and Air"] = Vehicle, ["Transportation - Land"] = Vehicle,
        ["Animals / Creatures"] = Nature, ["Animal / Creature Accessories"] = Nature, ["Animal / Creature Body Parts"] = Nature,
        ["Plants & Trees"] = Nature, ["Rock"] = Nature,
        ["Containers"] = Decor, ["Flags, Banners and Signs"] = Decor, ["Other"] = Decor, ["Projectiles / Launchers"] = Decor,
        ["Energy Effects"] = Decor, ["Tools"] = Decor, ["Magnets and Holders"] = Decor, ["Electronics"] = Decor,
        ["String, Bands and Reels"] = Decor,
        ["Minifigs"] = Minifig, ["Minifig Accessories"] = Minifig, ["Minifig Heads"] = Minifig, ["Minifig Upper Body"] = Minifig,
        ["Minifig Lower Body"] = Minifig, ["Minifig Headwear"] = Minifig, ["Minifig Hipwear"] = Minifig, ["Minifig Neckwear"] = Minifig,
        ["Minifig Headwear Accessories"] = Minifig, ["Minifig Shields, Weapons, & Tools"] = Minifig,
        ["Stickers"] = Excluded, ["Duplo, Quatro and Primo"] = Duplo, ["Large Buildable Figures"] = Excluded,
        ["Belville, Scala and Fabuland"] = Excluded, ["Znap"] = Excluded, ["Clikits"] = Excluded, ["HO Scale"] = Excluded,
        ["Non-Buildable Figures (Duplo, Fabuland, etc)"] = Excluded, ["Minidoll Heads"] = Excluded, ["Minidoll Upper Body"] = Excluded,
        ["Minidoll Lower Body"] = Excluded, ["Modulex"] = Excluded, ["Non-System Parts"] = Excluded, ["Pen & Watch"] = Excluded,
    };

    /// <summary>LDraw !CATEGORY → Rebrickable 분류 이름 (Rebrickable 에 없는 부품의 임시 분류)</summary>
    static readonly Dictionary<string, string> LDrawToRebrickable = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Brick"] = "Bricks", ["Bracket"] = "Bricks Special", ["Cylinder"] = "Bricks Round and Cones", ["Cone"] = "Bricks Round and Cones",
        ["Arch"] = "Bricks Curved", ["Wedge"] = "Bricks Wedged", ["Slope"] = "Bricks Sloped",
        ["Plate"] = "Plates", ["Dish"] = "Plates Round Curved and Dishes", ["Tile"] = "Tiles", ["Baseplate"] = "Baseplates",
        ["Window"] = "Windows and Doors", ["Door"] = "Windows and Doors", ["Glass"] = "Windows and Doors", ["Windscreen"] = "Windscreens and Fuselage",
        ["Panel"] = "Panels", ["Bar"] = "Bars, Ladders and Fences", ["Fence"] = "Bars, Ladders and Fences", ["Ladder"] = "Bars, Ladders and Fences",
        ["Support"] = "Supports, Girders and Cranes", ["Crane"] = "Supports, Girders and Cranes",
        ["Hinge"] = "Hinges, Arms and Turntables", ["Turntable"] = "Hinges, Arms and Turntables",
        ["Technic"] = "Technic Special", ["Hose"] = "Tubes and Hoses", ["Electric"] = "Electronics", ["Magnet"] = "Magnets and Holders",
        ["Wheel"] = "Wheels and Tyres", ["Tyre"] = "Wheels and Tyres",
        ["Car"] = "Transportation - Land", ["Vehicle"] = "Transportation - Land", ["Train"] = "Transportation - Land",
        ["Boat"] = "Transportation - Sea and Air", ["Wing"] = "Transportation - Sea and Air", ["Propellor"] = "Transportation - Sea and Air",
        ["Animal"] = "Animals / Creatures", ["Plant"] = "Plants & Trees", ["Rock"] = "Rock",
        ["Container"] = "Containers", ["Flag"] = "Flags, Banners and Signs", ["Roadsign"] = "Flags, Banners and Signs",
        ["Minifig"] = "Minifigs", ["Minifig Accessory"] = "Minifig Accessories", ["Minifig Headwear"] = "Minifig Headwear",
        ["Minifig Neckwear"] = "Minifig Neckwear", ["Minifig Hipwear"] = "Minifig Hipwear", ["Minifig Footwear"] = "Minifig Accessories",
        ["Figure"] = "Belville, Scala and Fabuland", ["Figure Accessory"] = "Belville, Scala and Fabuland",
        ["Sticker"] = "Stickers", ["Sticker Shortcut"] = "Stickers", ["Duplo"] = "Duplo, Quatro and Primo", ["Primo"] = "Duplo, Quatro and Primo",
        ["Quatro"] = "Duplo, Quatro and Primo", ["Modulex"] = "Modulex", ["Znap"] = "Znap", ["Constraction"] = "Large Buildable Figures",
        ["Constraction Accessory"] = "Large Buildable Figures", ["Sheet Fabric"] = "Non-System Parts", ["Sheet Plastic"] = "Non-System Parts",
        ["Sheet Cardboard"] = "Non-System Parts", ["String"] = "String, Bands and Reels", ["Belville"] = "Belville, Scala and Fabuland",
        ["Scala"] = "Belville, Scala and Fabuland", ["Fabuland"] = "Belville, Scala and Fabuland", ["Homemaker"] = "Other",
    };

    /// <summary>Rebrickable 분류 → 앱 묶음 (모르는 분류 = 소품 · 기타)</summary>
    public static Group ForRebrickable(string? category) =>
        category != null && ByRebrickable.TryGetValue(category, out var g) ? g : Decor;

    /// <summary>
    /// 이름까지 보고 정함: "Duplo …" = 듀플로 (탈것 · 바닥판으로 분류된 듀플로 부품도), 듀플로 분류 안의 쿼트로 · 프리모 = 제외
    /// </summary>
    public static Group For(string? category, string? name)
    {
        var n = name?.TrimStart('~', '_', ' ') ?? "";
        if (n.StartsWith("Duplo", StringComparison.OrdinalIgnoreCase)) return Duplo;
        var g = ForRebrickable(category);
        return g == Duplo ? Excluded : g;
    }

    /// <summary>LDraw 분류 (!CATEGORY 또는 설명 첫 낱말) → Rebrickable 분류 이름 (모르면 "Other")</summary>
    public static string RebrickableForLDraw(string? ldrawCategory) =>
        ldrawCategory != null && LDrawToRebrickable.TryGetValue(ldrawCategory.Trim(), out var c) ? c : "Other";

    public static Group? Find(string id) => All.FirstOrDefault(g => g.Id == id);
}
