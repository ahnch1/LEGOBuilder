#nullable enable
using System.Collections.Generic;
using LEGOBuilder.Core.Parts;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>브릭 패널 기억 (PlayerPrefs): 즐겨찾기 부품 · 부품별 놓은 횟수 (자주 쓰는 순). 형식은 Core PartCatalog</summary>
    public static class PartPrefs
    {
        const string FavoritesKey = "lb.favoriteParts", UsageKey = "lb.partUsage";
        static readonly string[] DefaultFavorites = { "brick_1x2", "brick_2x2", "brick_2x4" };

        static HashSet<string>? favorites;
        static Dictionary<string, int>? usage;

        public static HashSet<string> Favorites => favorites ??=
            PlayerPrefs.HasKey(FavoritesKey) ? PartCatalog.ParseIds(PlayerPrefs.GetString(FavoritesKey)) : new HashSet<string>(DefaultFavorites);

        public static Dictionary<string, int> Usage => usage ??= PartCatalog.ParseUsage(PlayerPrefs.GetString(UsageKey, ""));

        public static void ToggleFavorite(string id)
        {
            if (!Favorites.Remove(id)) Favorites.Add(id);
            PlayerPrefs.SetString(FavoritesKey, PartCatalog.FormatIds(Favorites));
        }

        public static void Used(string id)
        {
            Usage[id] = Usage.TryGetValue(id, out var n) ? n + 1 : 1;
            PlayerPrefs.SetString(UsageKey, PartCatalog.FormatUsage(Usage));
        }
    }
}
