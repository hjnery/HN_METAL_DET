using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    public class SheetIssue
    {
        public string Sheet = "", Title = "", Detail = "";
        public Severity Severity;
    }

    /// <summary>
    /// Auditoria das pranchas geradas: escala, janelas travadas e dentro da moldura, títulos, cotas,
    /// carimbo preenchido, notas, numeração, plotagem configurada, peças e ligações todas representadas.
    /// </summary>
    public static class SheetAudit
    {
        static readonly double[] Std = SheetPlanner.Scales;

        public static List<SheetIssue> Run(Database db, TitleBlock cb, PlotConfig cfg, out int sheets)
        {
            var res = new List<SheetIssue>();
            var layouts = Plotter.SheetLayouts(db, cb.Prefixo);
            sheets = layouts.Count;
            if (layouts.Count == 0)
            {
                res.Add(new SheetIssue { Severity = Severity.Erro, Title = "Nenhuma prancha encontrada", Detail = "Use Gerar pranchas." });
                return res;
            }
            // carimbo
            foreach (var f in new[] { ("Obra", cb.Obra), ("Cliente", cb.Cliente), ("Responsável técnico", cb.Responsavel), ("CREA", cb.Crea) })
                if (string.IsNullOrWhiteSpace(f.Item2))
                    res.Add(new SheetIssue { Sheet = "Carimbo", Severity = f.Item1 == "CREA" ? Severity.Atencao : Severity.Erro, Title = $"Campo {f.Item1} vazio", Detail = "Preencha na pré-visualização (aba Carimbo) e gere de novo." });

            cfg.ResolveDevice(out bool dev);
            if (!dev) res.Add(new SheetIssue { Sheet = "Plotagem", Severity = Severity.Erro, Title = "Impressora PDF não encontrada", Detail = "Ajuste a linha pdf= em catalogo\\plotagem.cfg com o nome do PC3 de PDF do seu ZWCAD." });

            // cobertura do modelo: cada peça precisa cair em pelo menos uma janela
            var snap = ModelReader.Snapshot(db);
            var covered = new HashSet<string>();
            bool any2D = false;
            var connTypes = new HashSet<string>(snap.Parts.Select(p => p.Data.ConnType).Where(t => !string.IsNullOrEmpty(t)));
            var detailed = new HashSet<string>();
            var numbers = new List<string>();

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                // as vistas 2D ficam no espaço do modelo (camadas HN2D_*) e aparecem pela janela: as cotas delas também estão lá
                var cotasModelo = new List<Point3d>();
                try
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var msr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    foreach (ObjectId id in msr)
                        if (tr.GetObject(id, OpenMode.ForRead) is Dimension dm) cotasModelo.Add(dm.TextPosition);
                }
                catch (System.Exception exD) { Diag.Note(exD); }
                foreach (var name in layouts)
                {
                    var lay = (Layout)tr.GetObject(dict.GetAt(name), OpenMode.ForRead);
                    var ps = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForRead);
                    var vps = new List<Viewport>();
                    var texts = new List<DBText>();
                    int dims = 0, n2d = 0; Extents3d? frame = null;
                    foreach (ObjectId id in ps)
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e == null) continue;
                        if (e.Layer.StartsWith("HN2D_")) n2d++;
                        if (e is Viewport vp && vp.Number != 1) vps.Add(vp);
                        else if (e is DBText t) texts.Add(t);
                        else if (e is Dimension) dims++;
                        else if (e is Polyline pl && pl.Layer == Sheets.LyMoldura && pl.Closed) { try { var ex = pl.GeometricExtents; if (frame == null || Area(ex) > Area(frame.Value)) frame = ex; } catch { } }
                    }
                    string num = name.Split(' ')[0];
                    numbers.Add(num);
                    void Add(Severity s, string ti, string d) => res.Add(new SheetIssue { Sheet = num, Severity = s, Title = ti, Detail = d });

                    if (vps.Count == 0 && n2d == 0) { Add(Severity.Erro, "Prancha sem desenho", "Nenhuma vista nesta prancha."); continue; }
                    if (n2d > 0 || HnMetal.Core.Settings.Views2D) any2D = true;
                    if (!texts.Any(t => DwgStore.GetTag(t) == Sheets.Tag + ":numero")) Add(Severity.Erro, "Carimbo ausente", "Não achei o número da prancha no carimbo.");
                    if (!texts.Any(t => DwgStore.GetTag(t) == Sheets.Tag + ":notas")) Add(Severity.Atencao, "Sem notas gerais", "A coluna de notas está vazia.");
                    if (lay.PlotConfigurationName == null || lay.PlotConfigurationName.Equals("None", StringComparison.OrdinalIgnoreCase) || lay.PlotConfigurationName.Length == 0)
                        Add(Severity.Erro, "Plotagem não configurada", "O layout não tem impressora PDF definida.");
                    if (!string.Equals(lay.CurrentStyleSheet, cfg.Ctb, StringComparison.OrdinalIgnoreCase))
                        Add(Severity.Atencao, "Tabela de penas diferente", $"Layout usa \"{lay.CurrentStyleSheet}\" em vez de {cfg.Ctb}.");

                    int titles = texts.Count(t => DwgStore.GetTag(t) == Sheets.Tag + ":titulo");
                    if (titles < vps.Count) Add(Severity.Atencao, "Vista sem título", $"{vps.Count} vistas e {titles} títulos.");
                    if (n2d > 0 && titles == 0) Add(Severity.Atencao, "Vista sem título", "Vistas 2D sem título.");

                    var boxes = new List<Extents2d>();
                    foreach (var vp in vps)
                    {
                        double sc = vp.CustomScale > 0 ? 1 / vp.CustomScale : 0;
                        if (!Std.Any(s => Math.Abs(s - sc) < 0.01)) Add(Severity.Erro, "Escala fora do padrão", $"Vista com escala 1:{sc:0.##}. Use 1:5 … 1:300.");
                        if (!vp.Locked) Add(Severity.Atencao, "Janela destravada", "Uma vista pode ser deslocada por engano com zoom. Trave (Display Locked = Sim).");
                        var c = vp.CenterPoint;
                        var b = new Extents2d(c.X - vp.Width / 2, c.Y - vp.Height / 2, c.X + vp.Width / 2, c.Y + vp.Height / 2);
                        if (frame != null)
                        {
                            var f = frame.Value;
                            double colX = f.MaxPoint.X - SheetFormats.RightColumn(Fmt(f));
                            if (b.MinPoint.X < f.MinPoint.X - 0.5 || b.MinPoint.Y < f.MinPoint.Y - 0.5 || b.MaxPoint.Y > f.MaxPoint.Y + 0.5)
                                Add(Severity.Erro, "Vista fora da moldura", "Mova a vista para dentro da área útil.");
                            else if (b.MaxPoint.X > colX + 0.5)
                                Add(Severity.Erro, "Vista sobre notas/carimbo", "A vista invade a coluna de notas e carimbo.");
                        }
                        foreach (var o in boxes)
                            if (b.MinPoint.X < o.MaxPoint.X - 1 && b.MaxPoint.X > o.MinPoint.X + 1 && b.MinPoint.Y < o.MaxPoint.Y - 1 && b.MaxPoint.Y > o.MinPoint.Y + 1)
                            { Add(Severity.Atencao, "Vistas sobrepostas", "Duas vistas se sobrepõem nesta prancha."); break; }
                        boxes.Add(b);
                        if (!HnMetal.Core.Settings.Views2D) Cover(vp, snap, covered, sc);
                    }
                    foreach (var vp in vps)
                    {
                        if (vp.CustomScale <= 0 || Math.Abs(vp.ViewDirection.GetNormal().Z) < 0.99) continue;
                        double mw = vp.Width / vp.CustomScale / 2, mh = vp.Height / vp.CustomScale / 2;
                        var vc = new Point2d(vp.ViewTarget.X + vp.ViewCenter.X, vp.ViewTarget.Y + vp.ViewCenter.Y);   // o centro é medido a partir do ponto de mira
                        dims += cotasModelo.Count(q => Math.Abs(q.X - vc.X) <= mw && Math.Abs(q.Y - vc.Y) <= mh);
                    }
                    bool isPlanOrElev = vps.Any(v => Math.Abs(v.ViewDirection.GetNormal().Z) > 0.99 || Math.Abs(v.ViewDirection.GetNormal().Z) < 0.01);
                    bool isIso = name.IndexOf("ISOM", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("DETALHE", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("PERSPECTIVA", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (isPlanOrElev && !isIso && dims == 0) Add(Severity.Atencao, "Sem cotas", "Planta/elevação sem cotas entre eixos. Confira a malha de eixos (HN_EIXOS).");
                    foreach (var t in texts.Where(t => DwgStore.GetTag(t) == Sheets.Tag + ":titulo"))
                        foreach (var ct in connTypes) if (t.TextString.IndexOf(ConnLabel(ct), StringComparison.OrdinalIgnoreCase) >= 0) detailed.Add(ct);
                }
                tr.Commit();
            }
            if (any2D) foreach (var m in snap.Members) covered.Add(m.Handle);   // vistas 2D próprias: peças desenhadas nas pranchas de peças
            if (numbers.Distinct().Count() != numbers.Count) res.Add(new SheetIssue { Sheet = "Conjunto", Severity = Severity.Erro, Title = "Numeração repetida", Detail = "Duas pranchas com o mesmo número." });

            var miss = snap.Members.Where(m => !covered.Contains(m.Handle)).ToList();
            if (miss.Count > 0)
                res.Add(new SheetIssue { Sheet = "Conjunto", Severity = Severity.Atencao, Title = $"{miss.Count} peça(s) sem aparecer em vista 2D", Detail = "Ex.: " + string.Join(", ", miss.Take(4).Select(m => m.Data.Profile + " (" + m.Data.KindLabel + ")")) + ". Elas estão só na isométrica; avalie uma vista extra." });
            foreach (var ct in connTypes.Where(c => !detailed.Contains(c) && c != ConnectionDefs.Turnbuckle && c != ConnectionDefs.Stiffener && c != ConnectionDefs.Stair && c != ConnectionDefs.Rail && ConnectionDefs.Get(c) != null))
                res.Add(new SheetIssue { Sheet = "Conjunto", Severity = Severity.Atencao, Title = "Ligação sem detalhe: " + ConnLabel(ct), Detail = "Esse tipo de ligação existe no modelo mas não tem vista de detalhe." });
            if (res.Count == 0) res.Add(new SheetIssue { Sheet = "Conjunto", Severity = Severity.Info, Title = "Tudo certo", Detail = $"{sheets} pranchas conferidas: escalas, títulos, cotas, carimbo, notas e plotagem." });
            return res;
        }

        static double Area(Extents3d e) => (e.MaxPoint.X - e.MinPoint.X) * (e.MaxPoint.Y - e.MinPoint.Y);
        static string Fmt(Extents3d f) => (f.MaxPoint.X - f.MinPoint.X) < 400 ? "A3" : "A1";

        public static string ConnLabel(string t)
        {
            return ConnectionDefs.TitleOf(t);
        }

        /// <summary>Marca as peças cujo ponto médio cai na janela (projeção pela direção da vista, respeitando o corte).</summary>
        static void Cover(Viewport vp, ModelSnapshot snap, HashSet<string> covered, double sc)
        {
            if (sc <= 0) return;
            var dir = vp.ViewDirection.GetNormal();
            var dv = new V3(dir.X, dir.Y, dir.Z);
            SheetView.Basis(dv, out V3 r, out V3 u);
            var tg = new V3(vp.ViewTarget.X, vp.ViewTarget.Y, vp.ViewTarget.Z);
            var cen = vp.ViewCenter;
            double hw = vp.Width * sc / 2, hh = vp.Height * sc / 2;
            foreach (var m in snap.Members)
            {
                var mid = new V3((m.X1 + m.X2) / 2, (m.Y1 + m.Y2) / 2, (m.Z1 + m.Z2) / 2) - tg;
                double x = mid.Dot(r) - cen.X, y = mid.Dot(u) - cen.Y, z = mid.Dot(dv);
                if (Math.Abs(x) > hw || Math.Abs(y) > hh) continue;
                if (vp.FrontClipOn && z > vp.FrontClipDistance) continue;
                if (vp.BackClipOn && z < vp.BackClipDistance) continue;
                // vista isométrica não conta como representação 2D
                if (Math.Abs(dir.Z) > 0.01 && Math.Abs(dir.Z) < 0.99) continue;
                covered.Add(m.Handle);
            }
        }
    }
}
