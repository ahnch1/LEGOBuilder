#nullable enable
using System.IO;
using LEGOBuilder.App.Edit;
using LEGOBuilder.Core.Figures;
using UnityEngine;

namespace LEGOBuilder.App
{
    /// <summary>ViewerApp: 피규어 갤러리 (Resources/Figures 의 부위 목록 · 기본 피규어 + persistentDataPath/Figures/figures.json 의 내 피규어)</summary>
    public sealed partial class ViewerApp
    {
        const string FigurePartsResource = "Figures/figure_parts";
        const string FigurePresetsResource = "Figures/figure_presets";

        FigureLibrary LoadFigures()
        {
            var catalog = FigureCatalog.FromJson(LoadText(FigurePartsResource));
            var file = Path.Combine(Application.persistentDataPath, "Figures", "figures.json");
            FigureGallery gallery;
            try { gallery = new FigureGallery(LoadText(FigurePresetsResource), file); }
            catch (System.Exception e)
            {
                Debug.LogWarning($"내 피규어를 읽지 못함 ({file}): {e.Message}");
                gallery = new FigureGallery(LoadText(FigurePresetsResource), null);
            }
            var library = new FigureLibrary(catalog, gallery, db);
            Debug.Log($"피규어: 부위 선택지 {catalog.Slots.Count}종 · 조합 {catalog.Combinations:N0}가지 · 갤러리 {gallery.Presets.Count} + {gallery.Mine.Count}");
            return library;
        }

        /// <summary>명령줄 -lbFigure [피규어id] (갤러리 열기), -lbFigureRandom n (랜덤 조합 n번)</summary>
        void ApplyFigureCommandLine()
        {
            if (!Flag("-lbFigure") || figurePanel == null) return;
            var id = Arg("-lbFigure");
            figurePanel.Show(id != null && !id.StartsWith("-") ? id : null);
            if (Arg("-lbFigureRandom") is { } n && int.TryParse(n, out var times))
                for (var i = 0; i < times; i++) figurePanel.Randomize();
        }
    }
}
