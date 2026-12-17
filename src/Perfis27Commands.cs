using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.Perfis27Commands))]

namespace HnMetal
{
    /// <summary>2.7: perfil dobrado sob medida, perfil composto, espelhar, furos avulsos, chapa por contorno, viga de alma variável e planificação.</summary>
    public class Perfis27Commands
    {
        const string P = "\n[HN METAL DET] ";
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        static string Ask(Editor ed, string prompt, string padrao, bool espacos = false)
        {
            var r = ed.GetString(new PromptStringOptions(prompt) { AllowSpaces = espacos });
            if (r.Status != PromptStatus.OK) return null;
            return string.IsNullOrWhiteSpace(r.StringResult) ? padrao : r.StringResult.Trim();
        }

        static double? AskNum(Editor ed, string prompt, double padrao, bool negativo = false)
        {
            var r = ed.GetDouble(new PromptDoubleOptions(prompt) { AllowNone = true, AllowNegative = negativo, DefaultValue = padrao });
            if (r.Status == PromptStatus.Cancel || r.Status == PromptStatus.Error) return null;
            return r.Status == PromptStatus.OK ? r.Value : padrao;
        }

        /// <summary>Troca o perfil das peças; devolve quantas mudaram.</summary>
        static int Apply(Database db, List<MemberGeo> geos, Func<MemberGeo, string> nome, List<string> avisos)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var g in geos)
                {
                    string novo = nome(g);
                    if (novo == null || Catalog.Find(novo) == null) continue;
                    g.Data.Profile = novo;
                    if (!string.IsNullOrEmpty(g.Data.Holes)) { g.Data.Holes = ""; avisos.Add("Os furos avulsos de uma peça foram apagados porque o perfil mudou."); }
                    if (!string.IsNullOrEmpty(g.Data.Cuts)) { g.Data.Cuts = ""; avisos.Add("Os recortes de uma peça foram apagados porque o perfil mudou."); }
                    if (!string.IsNullOrEmpty(g.Data.EndCuts)) avisos.Add("Uma peça tem corte de ponta feito para o perfil antigo: refaça o corte (HN_CORTEPLANO, HN_MEIAESQUADRIA ou HN_BOCADELOBO).");
                    MemberFactory.Rebuild(db, tr, (BlockReference)tr.GetObject(g.Id, OpenMode.ForWrite), g.Data);
                    n++;
                }
                tr.Commit();
            }
            return n;
        }

        [CommandMethod("HN_PERFILDOBRADO", CommandFlags.UsePickSet)]
        public void FoldedCmd() => Guard.Run("HN_PERFILDOBRADO", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            string forma = Ask(ed, "\nForma da chapa dobrada: L, U, UE (U enrijecido), Z, ZE (Z enrijecido) ou CA (cartola) <U>: ", "U");
            if (forma == null) return;
            forma = forma.ToUpperInvariant();
            if (!new[] { "L", "U", "UE", "Z", "ZE", "CA" }.Contains(forma)) { Msg(ed, "Forma não reconhecida. Use L, U, UE, Z, ZE ou CA."); return; }
            bool lip = forma == "UE" || forma == "ZE" || forma == "CA";
            string dims = Ask(ed, lip ? "\nMedidas em mm, altura x aba x enrijecedor x espessura (ex.: 200x75x25x3): " : "\nMedidas em mm, altura x aba x espessura (ex.: 150x60x3): ", "", true);
            if (string.IsNullOrEmpty(dims)) return;
            var p = CustomProfiles.Folded("DOB " + forma + " " + dims, out string erro);
            if (p == null) { Msg(ed, "Perfil não criado: " + (erro ?? "medidas inválidas") + "."); return; }
            Msg(ed, $"{p.Name}: {p.Summary()} · tira de {SectionExtra.Developed(p).ToString("0.#", Br)} mm antes de dobrar (linha média, sem raio de dobra).");
            var geos = ConnCommands.SelectGeos(doc, "\nSelecione as peças que recebem este perfil (Enter = só deixar como perfil ativo de Barra): ");
            if (geos.Count == 0)
            {
                Settings.BarProfile = p.Name; Settings.Save();
                Msg(ed, $"Perfil ativo de Barra: {p.Name}. Lance com HN_BARRA.");
                return;
            }
            var avisos = new List<string>();
            int n = Apply(doc.Database, geos, g => p.Name, avisos);
            foreach (var a in avisos.Distinct()) Msg(ed, a);
            Msg(ed, $"{n} peça(s) passaram para {p.Name}. Ligações já lançadas nelas não acompanham: refaça com HN_EDITARLIGACAO.");
        });

        [CommandMethod("HN_COMPOSTO", CommandFlags.UsePickSet)]
        public void CompositeCmd() => Guard.Run("HN_COMPOSTO", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            string tipo = Ask(ed, "\nComposto de dois perfis iguais: CC = costas com costas, CX = caixão <CC>: ", "CC");
            if (tipo == null) return;
            tipo = tipo.ToUpperInvariant();
            if (tipo != "CC" && tipo != "CX") { Msg(ed, "Use CC ou CX."); return; }
            double afast = 0;
            if (tipo == "CC")
            {
                var a = AskNum(ed, "\nAfastamento entre as costas, igual à chapa de ligação (mm): ", 0);
                if (a == null) return;
                afast = a.Value;
            }
            string NomeDe(string baseName)
            {
                var b = Catalog.Find(baseName);
                if (b == null) return null;
                if (b.Shape == ShapeKind.COMP) b = b.BaseProfile;
                return b == null ? null : CustomProfiles.CompositeName(tipo, b.Name, afast);
            }
            var geos = ConnCommands.SelectGeos(doc, "\nSelecione as peças que viram compostas (Enter = usar o perfil ativo de Barra): ");
            if (geos.Count == 0)
            {
                string nome = NomeDe(Settings.BarProfile);
                if (nome == null || Catalog.Find(nome) == null) { Msg(ed, $"O perfil ativo de Barra ({Settings.BarProfile}) não entra em composto: vale para cantoneira, U e Ue."); return; }
                Settings.BarProfile = nome; Settings.Save();
                Msg(ed, $"Perfil ativo de Barra: {nome} ({Catalog.Find(nome).Summary()}). Lance com HN_BARRA.");
                return;
            }
            var avisos = new List<string>();
            int n = Apply(doc.Database, geos, g => NomeDe(g.Data.Profile), avisos);
            foreach (var a in avisos.Distinct()) Msg(ed, a);
            Msg(ed, $"{n} de {geos.Count} peça(s) viraram compostas" + (n < geos.Count ? " (o composto vale para cantoneira, U e Ue)" : "") + ". As presilhas e chapas espaçadoras não são criadas: detalhe à parte. Para voltar ao perfil simples: HN_PROPRIEDADES.");
        });

        [CommandMethod("HN_ESPELHAR", CommandFlags.UsePickSet)]
        public void MirrorCmd() => Guard.Run("HN_ESPELHAR", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var geos = ConnCommands.SelectGeos(doc, "\nSelecione as peças a espelhar: ");
            if (geos.Count == 0) { Msg(ed, "Nenhuma peça na seleção."); return; }
            var p1 = ed.GetPoint(new PromptPointOptions("\nPrimeiro ponto da linha de espelho (em planta): "));
            if (p1.Status != PromptStatus.OK) return;
            var p2 = ed.GetPoint(new PromptPointOptions("\nSegundo ponto da linha de espelho: ") { UseBasePoint = true, BasePoint = p1.Value });
            if (p2.Status != PromptStatus.OK) return;
            var ko = HnMetal.Ask.Options("Apagar as peças originais?", "Sim Nao", "Nao");
            var kr = ed.GetKeywords(ko);
            if (kr.Status == PromptStatus.Cancel) return;
            bool apagar = kr.Status == PromptStatus.OK && kr.StringResult == "Sim";
            var ucs = ed.CurrentUserCoordinateSystem;
            Point3d a = p1.Value.TransformBy(ucs), b = p2.Value.TransformBy(ucs);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                foreach (var g in geos) Connections.MirrorMember(db, tr, g, a, b, !apagar);
                tr.Commit();
            }
            Msg(ed, $"{geos.Count} peça(s) espelhada(s)" + (apagar ? "" : " (cópias)") + ". O espelho é sempre em planta (plano vertical). As ligações não são espelhadas: lance uma e use HN_PROPAGARLIGACAO.");
        });

        [CommandMethod("HN_FURO")]
        public void HoleCmd() => Guard.Run("HN_FURO", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var g = ConnCommands.PickGeo(doc, "\nClique a peça, perto de onde vai o primeiro furo: ", out Point3d pick);
            if (g == null || g.Profile == null) return;
            string faces = MemberHoles.Faces(g.Profile.Shape);
            if (faces.Length == 0) { Msg(ed, "Este tipo de perfil não aceita furo avulso."); return; }
            char face = faces[0];
            if (faces.Length > 1)
            {
                string lista = string.Join(", ", faces.Select(f => f + " = " + MemberHoles.FaceName(f, g.Profile.Shape)));
                string s = Ask(ed, $"\nFace do furo ({lista}) <{faces[0]}>: ", faces[0].ToString());
                if (s == null) return;
                face = char.ToUpperInvariant(s[0]);
                if (faces.IndexOf(face) < 0) { Msg(ed, "Face não reconhecida."); return; }
            }
            int end = Connections.NearEnd(g, pick);
            double dist0 = Math.Round(end == 1 ? g.Param(pick) : g.Length - g.Param(pick));
            dist0 = Math.Max(0, Math.Min(g.Length, dist0));
            var dist = AskNum(ed, $"\nDistância do centro do furo à ponta mais próxima do clique (mm): ", dist0);
            if (dist == null) return;
            var y = AskNum(ed, $"\nAfastamento do meio da {MemberHoles.FaceName(face, g.Profile.Shape)} (mm; negativo = para o outro lado): ", 0, true);
            if (y == null) return;
            double d0 = Catalog.FindBolt(Settings.LastBolt)?.Hole ?? 18;
            var d = AskNum(ed, $"\nDiâmetro do furo (mm): ", d0);
            if (d == null) return;
            // 2.14: furo oblongo (rasgo) — comprimento total e sentido
            double oblongo = 0; bool transversal = false;
            var kf = ed.GetKeywords(HnMetal.Ask.Options("Forma do furo", "Redondo Oblongo", "Redondo"));
            if (kf.Status == PromptStatus.Cancel) return;
            if (kf.Status == PromptStatus.OK && kf.StringResult == "Oblongo")
            {
                var lo = AskNum(ed, "\nComprimento total do furo oblongo (mm): ", Math.Round(d.Value * 2.5));
                if (lo == null) return;
                if (lo.Value <= d.Value) { Msg(ed, "O comprimento do oblongo tem de ser maior que o diâmetro."); return; }
                oblongo = lo.Value;
                var ks = ed.GetKeywords(HnMetal.Ask.Options("Sentido do rasgo", "Longitudinal Transversal", "Longitudinal"));
                if (ks.Status == PromptStatus.Cancel) return;
                transversal = ks.Status == PromptStatus.OK && ks.StringResult == "Transversal";
            }
            var nr = ed.GetInteger(new PromptIntegerOptions("\nQuantos furos em série ao longo da peça: ") { AllowNone = true, DefaultValue = 1, LowerLimit = 1, UpperLimit = 500 });
            if (nr.Status == PromptStatus.Cancel) return;
            int n = nr.Status == PromptStatus.OK ? nr.Value : 1;
            double passo = 0;
            if (n > 1)
            {
                var ps = AskNum(ed, "\nPasso entre os furos (mm): ", 75);
                if (ps == null) return;
                passo = ps.Value;
            }
            double x0 = end == 1 ? dist.Value : g.Length - dist.Value;
            var novos = MemberHoles.Series(face, x0, y.Value, d.Value, n, end == 1 ? passo : -passo, oblongo, transversal);
            List<string> erros;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                erros = Connections.SetHoles(db, tr, g, novos, false);
                tr.Commit();
            }
            foreach (var e in erros.Take(10)) Msg(ed, "Furo recusado, " + e);
            Msg(ed, $"{novos.Count - erros.Count} furo(s) Ø {novos[0].SizeText(Br)} na {MemberHoles.FaceName(face, g.Profile.Shape)}. Peças com furação diferente ganham marca diferente (rode HN_MARCAS de novo). Os furos saem no NC1.");
        });

        [CommandMethod("HN_COPIARFUROS")]
        public void CopyHolesCmd() => Guard.Run("HN_COPIARFUROS", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var src = ConnCommands.PickGeo(doc, "\nClique a peça que já tem os furos: ", out _);
            if (src == null) return;
            var hs = MemberHoles.Parse(src.Data.Holes);
            if (hs.Count == 0) { Msg(ed, "Essa peça não tem furos avulsos (HN_FURO)."); return; }
            ed.SetImpliedSelection(new ObjectId[0]);
            var geos = ConnCommands.SelectGeos(doc, $"\nSelecione as peças que recebem os {hs.Count} furo(s), nas mesmas distâncias a partir da ponta 1: ").Where(g => g.Handle != src.Handle).ToList();
            if (geos.Count == 0) return;
            int ok = 0, rec = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var g in geos)
                {
                    int r = Connections.SetHoles(db, tr, g, hs.Select(h => new MemberHole { Face = h.Face, X = h.X, Y = h.Y, D = h.D, L = h.L, T = h.T }), false).Count;
                    rec += r; if (r < hs.Count) ok++;
                }
                tr.Commit();
            }
            Msg(ed, $"Furação copiada para {ok} de {geos.Count} peça(s)" + (rec > 0 ? $"; {rec} furo(s) não couberam e ficaram de fora" : "") + ". Se a peça de destino foi desenhada no sentido contrário, use HN_INVERTER nela antes.");
        });

        [CommandMethod("HN_APAGARFUROS", CommandFlags.UsePickSet)]
        public void ClearHolesCmd() => Guard.Run("HN_APAGARFUROS", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var geos = ConnCommands.SelectGeos(doc, "\nSelecione as peças para apagar os furos avulsos: ").Where(g => !string.IsNullOrEmpty(g.Data.Holes)).ToList();
            if (geos.Count == 0) { Msg(ed, "Nenhuma peça da seleção tem furos avulsos."); return; }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var g in geos) Connections.SetHoles(db, tr, g, new MemberHole[0], true);
                tr.Commit();
            }
            Msg(ed, $"Furos avulsos apagados de {geos.Count} peça(s). Os furos das ligações não são mexidos.");
        });

        [CommandMethod("HN_CHAPACONTORNO")]
        public void ContourPlateCmd() => Guard.Run("HN_CHAPACONTORNO", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var eo = new PromptEntityOptions("\nClique a polilinha fechada que é o contorno da chapa: ");
            eo.SetRejectMessage("\nPrecisa ser uma polilinha.");
            eo.AddAllowedClass(typeof(Polyline), true);
            var er = ed.GetEntity(eo);
            if (er.Status != PromptStatus.OK) return;
            var pts3 = new List<Point3d>(); Vector3d normal; bool arcos = false, fechada;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var pl = (Polyline)tr.GetObject(er.ObjectId, OpenMode.ForRead);
                normal = pl.Normal; fechada = pl.Closed;
                for (int i = 0; i < pl.NumberOfVertices; i++)
                {
                    pts3.Add(pl.GetPoint3dAt(i));
                    if (Math.Abs(pl.GetBulgeAt(i)) > 1e-9) arcos = true;
                }
                tr.Commit();
            }
            if (pts3.Count > 2 && pts3[0].DistanceTo(pts3[pts3.Count - 1]) < 0.01) { pts3.RemoveAt(pts3.Count - 1); fechada = true; }
            if (pts3.Count < 3 || !fechada) { Msg(ed, "A polilinha precisa ser fechada e ter pelo menos 3 vértices."); return; }
            Vector3d x = (pts3[1] - pts3[0]).GetNormal(), yv = normal.CrossProduct(x).GetNormal();
            var pts = pts3.Select(q => new P2((q - pts3[0]).DotProduct(x), (q - pts3[0]).DotProduct(yv))).ToList();
            if (ConnectionDefs.PtsArea(pts) < 100) { Msg(ed, "Contorno sem área."); return; }
            var start = ConnectionDefs.DefaultsContourPlate(); start["_pts"] = ConnectionDefs.PtsText(pts);
            var p = ConnCommands.AskConn(ConnectionDefs.ContourPlate, start);
            if (p == null) return;
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                checks = Connections.ContourPlate(db, tr, pts3[0], x, yv, pts, p, Connections.NewId());
                tr.Commit();
            }
            ConnCommands.Report(ed, "Chapa por contorno", checks);
            if (arcos) Msg(ed, "Atenção: os trechos em arco da polilinha viraram retas entre os vértices.");
            Msg(ed, "A polilinha continua no desenho. Para trocar a espessura: HN_EDITARLIGACAO.");
        });

        [CommandMethod("HN_VIGAVARIAVEL")]
        public void TaperCmd() => Guard.Run("HN_VIGAVARIAVEL", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var p = ConnCommands.AskConn(ConnectionDefs.TaperBeam, ConnectionDefs.DefaultsTaperBeam());
            if (p == null) return;
            int n = 0;
            while (true)
            {
                var p1 = ed.GetPoint(new PromptPointOptions("\nInício da viga, no topo da mesa superior (Enter termina): ") { AllowNone = true });
                if (p1.Status != PromptStatus.OK) break;
                var p2 = ed.GetPoint(new PromptPointOptions("\nFim da viga: ") { UseBasePoint = true, BasePoint = p1.Value });
                if (p2.Status != PromptStatus.OK) break;
                var ucs = ed.CurrentUserCoordinateSystem;
                Point3d a = p1.Value.TransformBy(ucs), b = p2.Value.TransformBy(ucs);
                Vector3d u = b - a;
                if (u.Length < 100) { Msg(ed, "Os dois pontos estão muito perto."); continue; }
                Vector3d up = Math.Abs(u.GetNormal().DotProduct(Vector3d.ZAxis)) < 0.99 ? Vector3d.ZAxis : Vector3d.YAxis.TransformBy(ucs);
                List<CheckItem> checks;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    checks = Connections.TaperBeam(db, tr, a, b, up, p.Clone(), Connections.NewId());
                    tr.Commit();
                }
                ConnCommands.Report(ed, "Viga soldada de alma variável", checks);
                if (!checks.Any(c => c.Level == CheckLevel.Erro)) n++;
            }
            if (n > 0) Msg(ed, $"{n} viga(s) criada(s) como conjunto de três chapas (entram na lista de chapas, não na de perfis). Para mudar medidas: HN_EDITARLIGACAO; ligações nas pontas: detalhe à parte.");
        });

        [CommandMethod("HN_PLANIFICAR")]
        public void UnfoldCmd() => Guard.Run("HN_PLANIFICAR", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var rows = FoldedReport.Rows(ModelReader.Snapshot(doc.Database).Members.Select(m => m.Data));
            if (rows.Count == 0) { Msg(ed, "O modelo não tem perfis de chapa dobrada (U, Ue, Z, cartola ou L dobrada)."); return; }
            foreach (var r in rows.Take(30))
                Msg(ed, $"{r.Profile}: tira de {r.Width.ToString("0.#", Br)} mm × {r.TotalM.ToString("0.00", Br)} m ({r.Count} peça(s))");
            Msg(ed, "Largura pela linha média com cantos vivos: não desconta o raio de dobra. Confirme com a dobradeira.");
            FabCommands.SaveCsv(doc, "Planificação dos perfis dobrados", "Planificacao", FoldedReport.Csv(rows));
        });
    }
}
