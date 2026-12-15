#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using LEGOBuilder.Core.Figures;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 피규어 갤러리 ↔ 부품 DB: 갤러리에 등록한 피규어만 부품 (fig_id) 으로 DB 에 넣어 부품 패널 · 모델에서 씀.
    /// 갤러리에서 지운 피규어는 DB 에 남기되 패널에는 내놓지 않음 (이미 모델에 놓인 블록은 그대로 그려짐).
    /// 모델 파일에만 있는 피규어는 PartDb.FigureFactory 로 만듦 (ModelLoader).
    /// </summary>
    public sealed class FigureLibrary
    {
        readonly PartDb db;

        public FigureCatalog Catalog { get; }
        public FigureGallery Gallery { get; }

        /// <summary>등록한 피규어가 바뀜 (부품 패널을 다시 거름)</summary>
        public event Action? Changed;

        public FigureLibrary(FigureCatalog catalog, FigureGallery gallery, PartDb db)
        {
            (Catalog, Gallery, this.db) = (catalog, gallery, db);
            db.FigureFactory = json => FigureBuilder.FromJson(json, catalog, db.Spec);
            Register();
            gallery.Changed += () =>
            {
                Register();
                Changed?.Invoke();
            };
        }

        /// <summary>피규어 정의 → 부품 (미리 보기용이면 id 를 바꿔서 부름)</summary>
        public PartDef ToPart(FigureDef figure) => FigureBuilder.ToPart(figure, Catalog, db.Spec);

        /// <summary>등록한 피규어의 부품 (DB 에 있는 것)</summary>
        public PartDef? PartOf(FigureDef figure) => db.TryGet(figure.PartId, out var p) ? p : null;

        public IEnumerable<PartDef> Registered => Gallery.All.Select(PartOf).Where(p => p != null).Select(p => p!);

        void Register()
        {
            var listed = new HashSet<string>(Gallery.All.Select(f => f.PartId));
            foreach (var f in Gallery.All)
                if (!db.TryGet(f.PartId, out var old) || old.Status == PartDef.Unlisted) db.AddPart(ToPart(f));
            foreach (var p in db.Parts.Where(p => p.Type == "figure" && p.Status != PartDef.Unlisted && !listed.Contains(p.Id)).ToList())
                db.AddPart(p with { Status = PartDef.Unlisted });
        }
    }
}
