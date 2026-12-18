using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using HnMetal.UI;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.ConnCommands))]

namespace HnMetal
{
    /// <summary>Comandos de ligações, assistente de galpão, bibliotecas e verificação.</summary>
    public class ConnCommands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        // ------------------------------------------------------------------ utilidades

        /// <summary>
        /// Janela da ligação em dois passos: (1) galeria das soluções, com o croqui de cada uma; (2) parâmetros da solução
        /// escolhida, todos editáveis, com a figura acompanhando. Quando a opção escolhida é de outro tipo de ligação
        /// (ex.: gusset no lugar da chapa de contravento), devolve em <paramref name="otherType"/> o tipo para o chamador desviar.
        /// </summary>
        internal static ConnParams AskConn(string type, ConnParams start, out string otherType)
        {
            otherType = null;
            var def = ConnectionDefs.Get(type);
            var vars = ConnSketch.Variants(type);
            string key = type == ConnectionDefs.KneeBrace ? "tipo" : "var";
            if (vars.Count > 1)
            {
                using (var g = new VariantForm(def.Title, "Escolha a solução. Na próxima janela você ajusta as medidas, parafusos e soldas.", vars, start[key]))
                {
                    if (ZwApp.ShowModalDialog(g) != System.Windows.Forms.DialogResult.OK) return null;
                    var v = g.Chosen as ConnVariant;
                    if (v != null && v.Type != type) { otherType = v.Type; start = new ConnParams(); start["var"] = v.Var; return start; }
                    if (v != null) { start[key] = v.Var; ConnectionDefs.VariantDefaults(type, start); }
                }
            }
            using (var f = new SchemaForm(def.Title, def.Subtitle, def.Tip, def.Fields, start, def.Check, Previews.For(type)))
                return ZwApp.ShowModalDialog(f) == System.Windows.Forms.DialogResult.OK ? f.Result : null;
        }
        internal static ConnParams AskConn(string type, ConnParams start)
        {
            var p = AskConn(type, start, out string other);
            return other == null ? p : null;      // opção de outro tipo de ligação: quem sabe desviar usa a versão com "out"
        }

        internal static List<MemberGeo> SelectGeos(Document doc, string prompt, Func<MemberGeo, bool> filter = null)
        {
            var ed = doc.Editor;
            var ids = new List<ObjectId>();
            var implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null) ids.AddRange(implied.Value.GetObjectIds());
            else
            {
                var r = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = prompt },
                    new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "INSERT") }));
                if (r.Status != PromptStatus.OK) return new List<MemberGeo>();
                ids.AddRange(r.Value.GetObjectIds());
            }
            var list = new List<MemberGeo>();
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    var g = MemberGeo.Read(tr, id);
                    if (g != null && (filter == null || filter(g))) list.Add(g);
                }
                tr.Commit();
            }
            return list;
        }

        internal static MemberGeo PickGeo(Document doc, string prompt, out Point3d pickedWcs, bool allowNone = false)
        {
            pickedWcs = Point3d.Origin;
            var ed = doc.Editor;
            var o = new PromptEntityOptions(prompt) { AllowNone = allowNone };
            o.SetRejectMessage("\nPrecisa ser uma peça do HN METAL DET.");
            o.AddAllowedClass(typeof(BlockReference), true);
            var r = ed.GetEntity(o);
            if (r.Status != PromptStatus.OK) return null;
            pickedWcs = r.PickedPoint.TransformBy(ed.CurrentUserCoordinateSystem);
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var g = MemberGeo.Read(tr, r.ObjectId);
                tr.Commit();
                if (g == null) Msg(ed, "Essa não é uma peça linear do HN METAL DET (pilar, viga ou barra).");
                return g;
            }
        }

        internal static void Report(Editor ed, string what, List<CheckItem> checks)
        {
            int e = checks.Count(c => c.Level == CheckLevel.Erro), a = checks.Count(c => c.Level == CheckLevel.Atencao);
            Msg(ed, $"{what}: " + (e + a == 0 ? "verificações OK." : $"{e} erro(s), {a} atenção."));
            foreach (var c in checks.Where(c => c.Level != CheckLevel.Ok)) ed.WriteMessage("\n    " + c);
        }

        static bool IsI(MemberGeo g) => g.Profile != null && g.Profile.Shape == ShapeKind.I;

        // ------------------------------------------------------------------ assistente de galpão

        [CommandMethod("HN_GALPAO")]
        public void Shed()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            if (Catalog.Families.Count == 0) { Msg(ed, "Catálogo vazio."); return; }
            ConnParams p;
            using (var f = new SchemaForm("Assistente de galpão", "Pórticos, terças, correntes, contraventos, telhas e ligações de uma vez",
                    "Tudo o que o assistente cria vira peça comum: depois dá para editar, copiar ou apagar livremente. Ctrl+Z desfaz o galpão inteiro.",
                    ShedDef.Fields(), ShedDef.Defaults(), ShedDef.Check, Previews.ShedTabbed, "Gerar galpão", 1040, 720))
            {
                if (ZwApp.ShowModalDialog(f) != System.Windows.Forms.DialogResult.OK) return;
                p = f.Result;
            }
            var b = new ShedBuilder(db, null, p);
            try
            {
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var builder = new ShedBuilder(db, tr, p);
                    var proj = DwgStore.LoadProject(db, tr);
                    proj = builder.UpdateProject(proj);
                    DwgStore.SaveProject(db, tr, proj);
                    if (p.Bool("eixos")) GridDrawer.Redraw(db, tr, proj);
                    builder.Build();
                    try { MarkWriter.Apply(db, tr); } catch (System.Exception exM) { builder.Problems.Add("Marcas não gravadas: " + exM.Message); }
                    tr.Commit();
                    b = builder;
                }
            }
            catch (System.Exception ex) { Msg(ed, "Não consegui gerar o galpão: " + ex.Message); return; }

            Msg(ed, "Galpão gerado:");
            foreach (var kv in b.Count) ed.WriteMessage($"\n    {kv.Value,4} {kv.Key}");
            foreach (var pr in b.Problems.Take(10)) ed.WriteMessage("\n    ! " + pr);
            ed.WriteMessage("\n    Dica: abra a Lista de material e os Avisos na paleta. Para mudar um perfil em todo o galpão, selecione as peças e use Propriedades.");
            WorkPlanes.View3D(doc);
        }

        // ------------------------------------------------------------------ bibliotecas

        [CommandMethod("HN_BIBLIOTECAS")]
        public void Libraries()
        {
            using (var f = new LibraryForm())
            {
                ZwApp.ShowModalDialog(f);
                if (f.Changed)
                {
                    Msg(Doc.Editor, $"Bibliotecas ativas: {string.Join(", ", Catalog.Libraries.Where(l => l.Active).Select(l => l.Name))} — {Catalog.AllProfiles.Count()} perfis.");
                    PaletteHost.RefreshSoon();
                }
            }
        }

        // ------------------------------------------------------------------ ligações

        [CommandMethod("HN_PLACABASE", CommandFlags.UsePickSet)]
        public void BasePlateCmd() => Guard.Run("HN_PLACABASE", BasePlateCmdCore);

        void BasePlateCmdCore()
        {
            var doc = Doc; var ed = doc.Editor;
            var cols = SelectGeos(doc, "\nSelecione os pilares que recebem placa de base: ", g => g.IsVertical);
            if (cols.Count == 0) { Msg(ed, "Nenhum pilar (peça vertical) na seleção."); return; }
            var p = AskConn(ConnectionDefs.BasePlate, ConnectionDefs.DefaultsBasePlate(cols[0].Profile));
            if (p == null) return;
            Settings.LastAnchor = p["chumb"]; Settings.Save();
            List<CheckItem> last = null;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(doc.Database, tr);
                foreach (var c in cols)
                {
                    var pc = p.Clone();
                    if (c.Profile != null && c.Profile.Name != p["_perfil"]) ConnectionDefs.PutHost(pc, c.Profile);
                    last = Connections.BasePlate(doc.Database, tr, c, pc, Connections.NewId());
                }
                tr.Commit();
            }
            Report(ed, $"{cols.Count} placa(s) de base", last ?? new List<CheckItem>());
        }

        [CommandMethod("HN_CHAPATOPO", CommandFlags.UsePickSet)]
        public void CapPlateCmd() => Guard.Run("HN_CHAPATOPO", CapPlateCmdCore);

        void CapPlateCmdCore()
        {
            var doc = Doc; var ed = doc.Editor;
            var cols = SelectGeos(doc, "\nSelecione os pilares que recebem chapa de topo (apoio de treliça/viga): ", g => g.IsVertical);
            if (cols.Count == 0) { Msg(ed, "Nenhum pilar na seleção."); return; }
            var p = AskConn(ConnectionDefs.CapPlate, ConnectionDefs.DefaultsCapPlate(cols[0].Profile));
            if (p == null) return;
            Settings.LastBolt = p["paraf"]; Settings.Save();
            List<CheckItem> last = null;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(doc.Database, tr);
                foreach (var c in cols) last = Connections.CapPlate(doc.Database, tr, c, p.Clone(), Connections.NewId());
                tr.Commit();
            }
            Report(ed, $"{cols.Count} chapa(s) de topo", last ?? new List<CheckItem>());
        }

        [CommandMethod("HN_LIGVIGAPILAR")]
        public void EndPlateCmd() => Guard.Run("HN_LIGVIGAPILAR", EndPlateCmdCore);

        void EndPlateCmdCore()
        {
            var doc = Doc; var ed = doc.Editor;
            var beam = PickGeo(doc, "\nClique a VIGA perto da ponta que será ligada: ", out var pick);
            if (beam == null) return;
            if (!IsI(beam)) { Msg(ed, "A chapa de extremidade é para vigas de perfil I/H."); return; }
            int end = pick.DistanceTo(beam.P1) <= pick.DistanceTo(beam.P2) ? 1 : 2;
            var col = PickGeo(doc, "\nClique o PILAR (ou Enter para só a chapa na ponta da viga): ", out _, allowNone: true);
            bool sloped = Math.Abs(beam.Z.Z) > 0.02;
            var p = AskConn(ConnectionDefs.EndPlate, ConnectionDefs.DefaultsEndPlate(beam.Profile, col?.Profile, false, sloped || col != null));
            if (p == null) return;
            p["_ponta"] = end.ToString();
            Settings.LastBolt = p["paraf"]; Settings.Save();
            List<CheckItem> checks;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(doc.Database, tr);
                checks = Connections.EndPlate(doc.Database, tr, beam, end, p, Connections.NewId(), col);
                tr.Commit();
            }
            Report(ed, "Ligação viga × pilar", checks);
        }

        // ------------------------------------------------------------------ viga × viga

        [CommandMethod("HN_LIGVIGAVIGA")]
        public void BeamBeamCmd() => Guard.Run("HN_LIGVIGAVIGA", BeamBeamCmdCore);

        void BeamBeamCmdCore()
        {
            var doc = Doc; var ed = doc.Editor;
            var beam = PickGeo(doc, "\nClique a viga SECUNDÁRIA perto da ponta que chega na principal: ", out var pick);
            if (beam == null) return;
            if (!IsI(beam)) { Msg(ed, "A ligação viga × viga é para vigas de perfil I/H."); return; }
            int end = pick.DistanceTo(beam.P1) <= pick.DistanceTo(beam.P2) ? 1 : 2;
            var main = PickGeo(doc, "\nClique a viga PRINCIPAL (a que recebe): ", out _);
            if (main == null) return;
            if (Math.Abs(main.Z.DotProduct(beam.Z)) > 0.9) { Msg(ed, "As duas vigas estão quase paralelas: para emendar use a emenda de topo."); return; }
            var start = ConnectionDefs.DefaultsBeamBeam(beam.Profile, main.Profile);
            // topos no mesmo nível → recorte da mesa superior; secundária mais baixa → sem recorte
            Point3d e0 = end == 1 ? beam.P1 : beam.P2;
            double topSec = (e0 + beam.Y * beam.YTop).Z, topMain = (main.P1 + main.Y * main.YTop).Z + main.Z.Z * main.Param(e0);
            double tfm = main.Profile.Tf > 0 ? main.Profile.Tf : 10;
            start["recorte"] = topSec > topMain - tfm - 15 ? (beam.D >= main.D - 2 * tfm ? ConnectionDefs.Copes[2] : ConnectionDefs.Copes[0]) : ConnectionDefs.Copes[1];
            var p = AskConn(ConnectionDefs.BeamBeam, start);
            if (p == null) return;
            p["_ponta"] = end.ToString();
            Settings.LastBolt = p["paraf"]; Settings.Save();
            List<CheckItem> checks;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(doc.Database, tr);
                checks = Connections.EndPlate(doc.Database, tr, beam, end, p, Connections.NewId(), main, false, true, ConnectionDefs.BeamBeam);
                tr.Commit();
            }
            Report(ed, "Ligação viga × viga", checks);
        }

        // ------------------------------------------------------------------ gusset (cantoneira, U, barra chata)

        [CommandMethod("HN_GUSSET", CommandFlags.UsePickSet)]
        public void GussetCmd() => GussetFlow(Doc, null);

        static void GussetFlow(Document doc, string presetVar)
        {
            var ed = doc.Editor;
            var bars = SelectGeos(doc, "\nSelecione as barras (cantoneira, U ou barra chata) que recebem gusset nas pontas (para \"Nas peças\", todas as barras do nó, montante inclusive): ", g => g.Profile != null && g.Profile.Shape != ShapeKind.BR);
            if (bars.Count == 0) { Msg(ed, "Nenhuma barra selecionada (barra redonda usa a Chapa de contravento)."); return; }
            var start = ConnectionDefs.DefaultsGusset(bars[0].Profile);
            if (!string.IsNullOrEmpty(presetVar)) start["var"] = presetVar;
            var p = AskConn(ConnectionDefs.Gusset, start);
            if (p == null) return;
            if (!string.IsNullOrEmpty(p["paraf"])) { Settings.LastBolt = p["paraf"]; Settings.Save(); }
            int n = 0; var last = new List<CheckItem>();
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(doc.Database, tr);
                if (ConnectionDefs.GussetAtBars(p)) n = Connections.GussetNodes(doc.Database, tr, bars, p, last);
                else foreach (var bar in bars.Where(x => !x.IsVertical))      // "No apoio": como sempre, só barras não verticais
                {
                    var pc = p.Clone();
                    if (bar.Profile != null && bar.Profile.Name != p["_perfil"]) ConnectionDefs.PutHost(pc, bar.Profile);
                    n += Connections.GussetAuto(doc.Database, tr, bar, pc, last);
                }
                tr.Commit();
            }
            if (ConnectionDefs.GussetAtBars(p))
            {
                Report(ed, $"{n} chapa(s) gusset de nó para {bars.Count} barra(s); nenhuma barra foi alterada", last);
                if (n == 0) Msg(ed, "Nenhum nó encontrado: não há pilar, viga ou banzo (fora da seleção) a menos de 600 mm das pontas das barras.");
                return;
            }
            Report(ed, $"{n} chapa(s) gusset em {bars.Count} barra(s)", last);
            if (n < 2 * bars.Count) Msg(ed, "Algumas pontas ficaram sem chapa: não há pilar, viga ou banzo a menos de 600 mm da ponta.");
        }

        // ------------------------------------------------------------------ galeria geral

        [CommandMethod("HN_LIGACAO")]
        public void ConnGalleryCmd()
        {
            var doc = Doc;
            string cmd;
            using (var g = new VariantForm("Ligações", "Escolha o que quer ligar. Cada opção abre as soluções dela, com figura e medidas editáveis.", ConnSketch.Families))
            {
                if (ZwApp.ShowModalDialog(g) != System.Windows.Forms.DialogResult.OK) return;
                cmd = (g.Chosen as string[])?[3];
            }
            if (!string.IsNullOrEmpty(cmd)) doc.SendStringToExecute(cmd + " ", true, false, false);
        }

        [CommandMethod("HN_CUMEEIRA")]
        public void RidgeCmd() => Guard.Run("HN_CUMEEIRA", RidgeCmdCore);

        void RidgeCmdCore()
        {
            var doc = Doc; var ed = doc.Editor;
            var a = PickGeo(doc, "\nClique a primeira viga perto da cumeeira: ", out var pa);
            if (a == null) return;
            var b = PickGeo(doc, "\nClique a segunda viga perto da cumeeira: ", out var pb);
            if (b == null) return;
            if (!IsI(a) || !IsI(b)) { Msg(ed, "A emenda é para vigas de perfil I/H."); return; }
            int ea = pa.DistanceTo(a.P1) <= pa.DistanceTo(a.P2) ? 1 : 2, eb = pb.DistanceTo(b.P1) <= pb.DistanceTo(b.P2) ? 1 : 2;
            var start = ConnectionDefs.DefaultsEndPlate(a.Profile, null, true, true);
            start.Set("encurtar", true);
            var p = AskConn(ConnectionDefs.Ridge, start);
            if (p == null) return;
            p["_pontaA"] = ea.ToString(); p["_pontaB"] = eb.ToString();
            List<CheckItem> checks;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(doc.Database, tr);
                checks = Connections.Ridge(doc.Database, tr, a, ea, b, eb, p, Connections.NewId());
                tr.Commit();
            }
            Report(ed, "Emenda de cumeeira", checks);
        }

        [CommandMethod("HN_SUPORTETERCA", CommandFlags.UsePickSet)]
        public void CleatCmd() => Guard.Run("HN_SUPORTETERCA", CleatCmdCore);

        void CleatCmdCore()
        {
            var doc = Doc; var ed = doc.Editor;
            var purlins = SelectGeos(doc, "\nSelecione as TERÇAS: ", g => !g.IsVertical);
            if (purlins.Count == 0) return;
            ed.SetImpliedSelection(new ObjectId[0]);
            var sups = SelectGeos(doc, "\nSelecione as VIGAS/BANZOS onde as terças apoiam: ", g => !g.IsVertical);
            if (sups.Count == 0) return;
            var p = AskConn(ConnectionDefs.PurlinCleat, ConnectionDefs.DefaultsCleat(purlins[0].Profile));
            if (p == null) return;
            int n = 0; List<CheckItem> last = null;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(doc.Database, tr);
                n = Connections.PurlinCleats(doc.Database, tr, purlins, sups, p, out last);
                tr.Commit();
            }
            if (n == 0) Msg(ed, "Nenhum cruzamento terça × viga encontrado. Confira se as terças passam sobre as vigas selecionadas.");
            else Report(ed, $"{n} suporte(s) de terça", last);
        }

        [CommandMethod("HN_ENRIJECEDOR")]
        public void StiffenerCmd() => Guard.Run("HN_ENRIJECEDOR", StiffenerCmdCore);

        void StiffenerCmdCore()
        {
            var doc = Doc; var ed = doc.Editor;
            var m = PickGeo(doc, "\nClique o perfil I no ponto onde vão os enrijecedores: ", out var pick);
            if (m == null) return;
            if (!IsI(m)) { Msg(ed, "Enrijecedores são para perfis I/H."); return; }
            double z = Math.Max(0, Math.Min(m.Length, m.Param(pick)));
            var p = AskConn(ConnectionDefs.Stiffener, ConnectionDefs.DefaultsStiffener(m.Profile));
            if (p == null) return;
            List<CheckItem> checks;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(doc.Database, tr);
                checks = Connections.Stiffener(doc.Database, tr, m, z, p, Connections.NewId());
                tr.Commit();
            }
            Report(ed, $"Enrijecedores a {z / 1000:0.000} m da ponta inicial", checks);
        }

        [CommandMethod("HN_ESTICADOR", CommandFlags.UsePickSet)]
        public void TurnbuckleCmd() => Guard.Run("HN_ESTICADOR", TurnbuckleCmdCore);

        void TurnbuckleCmdCore()
        {
            var doc = Doc; var ed = doc.Editor;
            var rods = SelectGeos(doc, "\nSelecione as barras redondas (contraventos, tirantes): ", g => g.Profile?.Shape == ShapeKind.BR);
            if (rods.Count == 0) { Msg(ed, "Nenhuma barra redonda na seleção."); return; }
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(doc.Database, tr);
                foreach (var r in rods) Connections.Turnbuckle(doc.Database, tr, r, Connections.NewId());
                tr.Commit();
            }
            Msg(ed, $"{rods.Count} esticador(es) no meio das barras.");
        }

        static string AskProfileKw(Editor ed, string what, string def)
        {
            var o = new PromptKeywordOptions($"\nPerfil das {what}: {def} — [Manter/Trocar]", "Manter Trocar") { AllowNone = true };
            o.Keywords.Default = "Manter";
            var r = ed.GetKeywords(o);
            if (r.Status == PromptStatus.OK && r.StringResult == "Trocar") return ProfilePicker.Pick(def, MemberKind.Barra) ?? def;
            return r.Status == PromptStatus.Cancel ? null : def;
        }

        [CommandMethod("HN_CORRENTES", CommandFlags.UsePickSet)]
        public void SagRodsCmd()
        {
            var doc = Doc; var ed = doc.Editor;
            var purlins = SelectGeos(doc, "\nSelecione as terças de UMA água (paralelas): ", g => !g.IsVertical);
            if (purlins.Count < 2) { Msg(ed, "Selecione pelo menos 2 terças paralelas."); return; }
            var dir = purlins[0].Z;
            purlins = purlins.Where(g => Math.Abs(g.Z.DotProduct(dir)) > 0.99).ToList();
            double span = purlins.Max(g => g.Length);
            int auto = span < 3500 ? 1 : span <= 6500 ? 1 : 2;
            var io = new PromptIntegerOptions($"\nLinhas de correntes por vão (terças de {span / 1000:0.0} m)") { DefaultValue = auto, UseDefaultValue = true, LowerLimit = 1, UpperLimit = 4, AllowNone = true };
            var ir = ed.GetInteger(io);
            if (ir.Status != PromptStatus.OK && ir.Status != PromptStatus.None) return;
            int lines = ir.Status == PromptStatus.None ? auto : ir.Value;
            string prof = AskProfileKw(ed, "correntes", "BR 3/8\"");
            if (prof == null) return;

            // ordena as terças pela posição transversal
            Point3d o0 = purlins[0].P1;
            Vector3d trans = (purlins.Last().P1 - o0); trans -= dir * trans.DotProduct(dir);
            if (trans.Length < 1) trans = dir.GetPerpendicularVector();
            trans = trans.GetNormal();
            var sorted = purlins.OrderBy(g => (g.P1 - o0).DotProduct(trans)).ToList();
            int n = 0;
            ConnParams wp = null;
            if (Catalog.Find(prof)?.Shape == ShapeKind.BR)
                wp = AskConn(ConnectionDefs.RodWeb, ConnectionDefs.DefaultsRodWeb(Catalog.Find(prof)));   // Cancelar = sem ligação
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(doc.Database, tr);
                for (int i = 0; i + 1 < sorted.Count; i++)
                {
                    var a = sorted[i]; var b = sorted[i + 1];
                    for (int k = 1; k <= lines; k++)
                    {
                        double z = a.Length * k / (lines + 1) + SagRods.Offset(i) * (a.Z.DotProduct(dir) < 0 ? -1 : 1);
                        Point3d pa = a.At(0, a.YMid, z);
                        double zb = (pa - b.P1).DotProduct(b.Z);
                        if (zb < 0 || zb > b.Length) continue;
                        Point3d pb = b.At(0, b.YMid, zb);
                        var m = new MemberData { Kind = MemberKind.Barra, Profile = prof, Material = "SAE 1020", Justify = Justify.Centro, Note = "Correntes", Role = Roles.Corrente };
                        try
                        {
                            var id = MemberFactory.Create(doc.Database, tr, m, pa, pb); n++;
                            if (wp != null)
                            {
                                var g = MemberGeo.Read(tr, id);
                                Connections.RodThroughWeb(doc.Database, tr, g, 0, a, wp.Clone(), Connections.NewId());
                                Connections.RodThroughWeb(doc.Database, tr, g, 1, b, wp.Clone(), Connections.NewId());
                            }
                        }
                        catch { }
                    }
                }
                tr.Commit();
            }
            Msg(ed, $"{n} corrente(s) {prof}. Dica: ligue a última terça de cada água com um tirante na cumeeira.");
        }

        [CommandMethod("HN_CONTRAVENTO")]
        public void BracingCmd() => Guard.Run("HN_CONTRAVENTO", BracingCmdCore);

        void BracingCmdCore()
        {
            var doc = Doc; var ed = doc.Editor;
            // 2.13: além do X de sempre, uma barra só — tirante (barra redonda) ou escora de compressão (tubo ou cantoneira)
            var kt = ed.GetKeywords(Ask.Options("Tipo de contravento", "X Tirante Escora", "X"));
            if (kt.Status == PromptStatus.Cancel) return;
            string tipo = kt.Status == PromptStatus.OK ? kt.StringResult : "X";
            if (tipo != "X") { BraceSingleFlow(doc, tipo == "Escora"); return; }
            string prof = AskProfileKw(ed, "barras do contravento", "BR 5/8\"");
            if (prof == null) return;
            var ko = new PromptKeywordOptions("\nColocar esticadores nas barras [Sim/Nao]", "Sim Nao") { AllowNone = true };
            ko.Keywords.Default = "Sim";
            var kr = ed.GetKeywords(ko);
            bool estic = kr.Status != PromptStatus.OK || kr.StringResult == "Sim";
            bool rodShape = Catalog.Find(prof)?.Shape == ShapeKind.BR;
            ConnParams plate = null;
            if (rodShape)
            {
                var ko2 = new PromptKeywordOptions("\nChapas de contravento nos apoios (chapa soldada + porca) [Sim/Nao]", "Sim Nao") { AllowNone = true };
                ko2.Keywords.Default = "Sim";
                var kr2 = ed.GetKeywords(ko2);
                if (kr2.Status != PromptStatus.OK || kr2.StringResult == "Sim")
                {
                    plate = AskConn(ConnectionDefs.RodPlate, ConnectionDefs.DefaultsRodPlate(Catalog.Find(prof)));
                    if (plate == null) return;
                }
            }
            int panels = 0;
            while (true)
            {
                var pts = new List<Point3d>();
                string[] names = { "primeiro canto", "segundo canto", "terceiro canto (oposto ao primeiro)", "quarto canto" };
                for (int i = 0; i < 4; i++)
                {
                    var po = new PromptPointOptions($"\nPainel {panels + 1} — {names[i]}" + (i == 0 ? " (Enter termina)" : "") + ": ") { AllowNone = i == 0 };
                    if (i > 0) { po.UseBasePoint = true; po.BasePoint = pts[i - 1].TransformBy(ed.CurrentUserCoordinateSystem.Inverse()); }
                    var r = ed.GetPoint(po);
                    if (r.Status != PromptStatus.OK) { if (panels > 0 || i == 0) Msg(ed, $"{panels} painel(éis) contraventado(s)."); return; }
                    pts.Add(r.Value.TransformBy(ed.CurrentUserCoordinateSystem));
                }
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(doc.Database, tr);
                    foreach (var pair in new[] { new[] { 0, 2 }, new[] { 1, 3 } })
                    {
                        var m = new MemberData { Kind = MemberKind.Barra, Profile = prof, Material = "SAE 1020", Justify = Justify.Centro, Note = "Contraventos" };
                        var id = MemberFactory.Create(doc.Database, tr, m, pts[pair[0]], pts[pair[1]]);
                        if (plate != null) Connections.RodPlatesAuto(doc.Database, tr, MemberGeo.Read(tr, id), plate);
                        if (estic && rodShape)
                            Connections.Turnbuckle(doc.Database, tr, MemberGeo.Read(tr, id), Connections.NewId());
                    }
                    tr.Commit();
                }
                panels++;
            }
        }

        /// <summary>Contravento de uma barra por vez: dois cliques por barra, Enter termina.</summary>
        void BraceSingleFlow(Document doc, bool escora)
        {
            var ed = doc.Editor;
            string def = "BR 5/8\"";
            if (escora)
                def = (Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.TC && x.D >= 75 && x.T >= 3) ?? Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.TC))?.Name ?? def;
            string prof = AskProfileKw(ed, escora ? "escoras de compressão" : "barras do tirante", def);
            if (prof == null) return;
            bool rod = Catalog.Find(prof)?.Shape == ShapeKind.BR;
            if (escora && rod) Msg(ed, "Barra redonda não trabalha comprimida: para escora escolha tubo ou cantoneira. Segue como tirante.");
            if (rod) escora = false;
            bool estic = false; ConnParams plate = null;
            if (rod)
            {
                var kr = ed.GetKeywords(Ask.Options("Colocar esticador na barra", "Sim Nao", "Sim"));
                if (kr.Status == PromptStatus.Cancel) return;
                estic = kr.Status != PromptStatus.OK || kr.StringResult == "Sim";
                var kr2 = ed.GetKeywords(Ask.Options("Chapas de contravento nos apoios (chapa soldada + porca)", "Sim Nao", "Sim"));
                if (kr2.Status == PromptStatus.Cancel) return;
                if (kr2.Status != PromptStatus.OK || kr2.StringResult == "Sim")
                {
                    plate = AskConn(ConnectionDefs.RodPlate, ConnectionDefs.DefaultsRodPlate(Catalog.Find(prof)));
                    if (plate == null) return;
                }
            }
            int n = 0; var avisos = new List<CheckItem>();
            while (true)
            {
                var p1 = ed.GetPoint(new PromptPointOptions($"\nBarra {n + 1} — primeiro nó (Enter termina): ") { AllowNone = true });
                if (p1.Status != PromptStatus.OK) break;
                var p2 = ed.GetPoint(new PromptPointOptions($"\nBarra {n + 1} — segundo nó: ") { UseBasePoint = true, BasePoint = p1.Value });
                if (p2.Status != PromptStatus.OK) break;
                Point3d a = p1.Value.TransformBy(ed.CurrentUserCoordinateSystem), b = p2.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(doc.Database, tr);
                    var antes = avisos.Count;
                    var id = Connections.BraceBar(doc.Database, tr, a, b, prof, escora, estic, plate, avisos);
                    tr.Commit();
                    if (!id.IsNull) n++;
                    for (int i = antes; i < avisos.Count; i++) Msg(ed, avisos[i].Text);
                }
            }
            Msg(ed, escora
                ? $"{n} escora(s) {prof} criada(s). As pontas saem sem ligação: use HN_TUBOCHAPA (tubo) ou HN_GUSSET (cantoneira)."
                : $"{n} tirante(s) {prof} criado(s)." + (plate != null ? " Pontas sem pilar/viga a menos de 600 mm ficaram sem chapa." : ""));
        }

        [CommandMethod("HN_CHAPACONTRAVENTO", CommandFlags.UsePickSet)]
        public void RodPlateCmd() => Guard.Run("HN_CHAPACONTRAVENTO", RodPlateCmdCore);

        void RodPlateCmdCore()
        {
            var doc = Doc; var ed = doc.Editor;
            var rods = SelectGeos(doc, "\nSelecione as barras redondas dos contraventos: ", g => g.Profile?.Shape == ShapeKind.BR);
            if (rods.Count == 0) { Msg(ed, "Nenhuma barra redonda selecionada."); return; }
            var p = AskConn(ConnectionDefs.RodPlate, ConnectionDefs.DefaultsRodPlate(rods[0].Profile), out string other);
            if (other == ConnectionDefs.Gusset) { Msg(ed, "Gusset é para cantoneira, U ou barra chata: selecione essas barras."); GussetFlow(doc, p?["var"]); return; }
            if (p == null) return;
            int n = 0;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                foreach (var r in rods)
                {
                    var g = MemberGeo.Read(tr, r.Id);
                    if (g != null) n += Connections.RodPlatesAuto(doc.Database, tr, g, p);
                }
                tr.Commit();
            }
            Msg(ed, $"{n} chapa(s) de contravento criada(s). Pontas sem pilar/viga a menos de 600 mm ficaram sem chapa.");
        }

        /// <summary>
        /// Mão-francesa: escolha o banzo inferior (ou a viga) e depois as terças — uma cantoneira de cada lado do
        /// banzo até a alma da terça, com chapa soldada no banzo e um parafuso em cada ponta (janela pré-preenchida).
        /// </summary>
        [CommandMethod("HN_MAOFRANCESA")]
        public void KneeBraceCmd() => Guard.Run("HN_MAOFRANCESA", KneeBraceCmdCore);

        void KneeBraceCmdCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            string prof = AskProfileKw(ed, "mãos-francesas", "L 1 1/2\" x 3/16\"");
            if (prof == null) return;
            var ko = new PromptKeywordOptions("\nLados [Ambos/Esquerdo/Direito]", "Ambos Esquerdo Direito") { AllowNone = true };
            ko.Keywords.Default = "Ambos";
            var kr = ed.GetKeywords(ko);
            string sides = kr.Status == PromptStatus.OK ? kr.StringResult : "Ambos";
            ConnParams kp = null;
            int n = 0;
            while (true)
            {
                var chord = PickGeo(doc, "\nClique o BANZO INFERIOR da treliça ou a VIGA do pórtico (Enter termina): ", out _, allowNone: true);
                if (chord == null) break;
                var purlins = SelectGeos(doc, "\nSelecione as TERÇAS a travar (janela vale; só terças são usadas): ",
                    g => g.Handle != chord.Handle && Roles.Of(g.Data) == Roles.Terca);
                if (purlins.Count == 0) { Msg(ed, "Nenhuma terça selecionada."); continue; }
                if (kp == null)
                {
                    kp = AskConn(ConnectionDefs.KneeBrace, ConnectionDefs.DefaultsKneeBrace(Catalog.Find(prof)), out string otherK);
                    if (otherK == ConnectionDefs.Gusset) { Msg(ed, "Gusset no plano: selecione as mãos-francesas já lançadas (cantoneira, U ou barra chata)."); GussetFlow(doc, kp?["var"]); return; }
                    if (kp == null) return;
                }
                bool truss = Roles.Of(chord.Data) == Roles.BanzoInf || TrussKit.IsChannel(chord.Profile);
                double chordDepth = TrussKit.ChordDepthInPlane(chord.Profile);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    foreach (var pu in purlins)
                    {
                        double zr = Connections.ClosestParam(chord.P1, chord.Z, pu.P1, pu.Z);
                        double zc = Connections.ClosestParam(pu.P1, pu.Z, chord.P1, chord.Z);
                        Point3d axisPt = chord.At(0, chord.YMid, zr);
                        double zBottom = truss ? axisPt.Z - chordDepth / 2 : chord.At(0, chord.YBottom, zr).Z;
                        Point3d topRef = pu.At(-pu.Bf / 2 - 15, pu.YMid, zc);
                        double rise = topRef.Z - zBottom;
                        double a = Math.Max(300, Math.Min(rise, pu.Length / 2 - 100));
                        var pairs = new List<Tuple<MemberGeo, MemberGeo>>();
                        foreach (int sg in new[] { -1, 1 })
                        {
                            if (sides == "Esquerdo" && sg > 0) continue;
                            if (sides == "Direito" && sg < 0) continue;
                            double z = zc + sg * a;
                            if (z < 50 || z > pu.Length - 50) continue;
                            Point3d top = pu.At(-pu.Bf / 2 - 15, pu.YMid, z);
                            Point3d bot = new Point3d(axisPt.X, top.Y, zBottom - 45);   // no plano vertical da alma da terça
                            var m = new MemberData { Kind = MemberKind.Barra, Profile = prof, Material = ShedMaterials.For(prof), Justify = Justify.Centro, Note = "Mãos-francesas", Role = Roles.MaoFrancesa };
                            var id = MemberFactory.Create(db, tr, m, bot, top);
                            var mf = MemberGeo.Read(tr, id);
                            if (mf != null) pairs.Add(Tuple.Create(mf, pu));
                            n++;
                        }
                        if (pairs.Count > 0) Connections.KneeBrace(db, tr, chord, pairs, kp.Clone(), Connections.NewId());
                    }
                    tr.Commit();
                }
            }
            if (n > 0) Msg(ed, $"{n} mão(s)-francesa(s) {prof}: aba encostada na alma da terça, chapa sob o banzo e 1 parafuso em cada ponta.");
        }

        // ------------------------------------------------------------------ editar / apagar / verificar

        internal static PartData PickPart(Document doc, string prompt, out string connId)
        {
            connId = null;
            var ed = doc.Editor;
            var o = new PromptEntityOptions(prompt);
            o.SetRejectMessage("\nClique uma peça de ligação (chapa, parafuso, chumbador...).");
            o.AddAllowedClass(typeof(BlockReference), true);
            var r = ed.GetEntity(o);
            if (r.Status != PromptStatus.OK) return null;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var pd = DwgStore.ReadPart((Entity)tr.GetObject(r.ObjectId, OpenMode.ForRead), tr);
                if (pd == null) { Msg(ed, "Essa não é uma peça de ligação do HN METAL DET."); return null; }
                connId = pd.ConnId;
                // procura a peça principal (a que guarda os parâmetros)
                foreach (var id in Connections.PartsOf(doc.Database, tr, pd.ConnId))
                {
                    var q = DwgStore.ReadPart((Entity)tr.GetObject(id, OpenMode.ForRead), tr);
                    if (q != null && q.Params.Length > 3 && q.Hosts.Length > 0) { pd = q; break; }
                }
                tr.Commit();
                return pd;
            }
        }

        static MemberGeo GeoByHandle(Database db, Transaction tr, string h)
        {
            try
            {
                var id = db.GetObjectId(false, new Handle(Convert.ToInt64(h, 16)), 0);
                return id.IsNull || id.IsErased ? null : MemberGeo.Read(tr, id);
            }
            catch { return null; }
        }

        [CommandMethod("HN_EDITARLIGACAO")]
        public void EditConnCmd() => Guard.Run("HN_EDITARLIGACAO", EditConnCmdCore);

        void EditConnCmdCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var pd = PickPart(doc, "\nClique uma peça da ligação a editar: ", out string connId);
            if (pd == null) return;
            var def = ConnectionDefs.Get(pd.ConnType);
            if (def == null) { Msg(ed, $"A ligação \"{ConnectionDefs.TitleOf(pd.ConnType)}\" não tem janela de edição; apague e lance de novo."); return; }
            var orig = ConnParams.Parse(pd.Params);
            string key = Groups.PublicKey(orig);
            var p = AskConn(pd.ConnType, orig.Clone());
            if (p == null) return;
            // ligações iguais (mesmo tipo e mesmos parâmetros públicos): editar em lote. Procuradas antes de refazer, senão a própria ligação se conta
            var same = new List<Tuple<PartData, string>>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
                {
                    var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                    var q = br == null ? null : DwgStore.ReadPart(br, tr);
                    if (q == null || q.ConnId == connId || q.ConnType != pd.ConnType || q.Hosts.Length == 0 || q.Params.Length < 3) continue;
                    if (Groups.PublicKey(ConnParams.Parse(q.Params)) == key && same.All(t => t.Item2 != q.ConnId)) same.Add(Tuple.Create(q, q.ConnId));
                }
                tr.Commit();
            }

            p.Set("encurtar", false);   // a viga já foi ajustada na primeira vez
            var checks = RebuildConn(db, ed, pd, connId, p);
            if (checks != null) Report(ed, ConnectionDefs.TitleOf(pd.ConnType) + " refeita", checks);
            if (same.Count == 0) return;
            if (System.Windows.Forms.MessageBox.Show($"Há outras {same.Count} ligação(ões) \"{ConnectionDefs.TitleOf(pd.ConnType)}\" iguais a esta (mesmos parâmetros).\n\nAplicar a alteração a todas?",
                    "HN METAL DET — ligações iguais", System.Windows.Forms.MessageBoxButtons.YesNo, System.Windows.Forms.MessageBoxIcon.Question) != System.Windows.Forms.DialogResult.Yes) return;
            int ok = 0;
            foreach (var t in same)
            {
                var mine = ConnParams.Parse(t.Item1.Params);
                foreach (var kv in p.Values) if (!kv.Key.StartsWith("_")) mine[kv.Key] = kv.Value;
                mine.Set("encurtar", false);
                if (RebuildConn(db, null, t.Item1, t.Item2, mine) != null) ok++;
            }
            Msg(ed, $"{ok} ligação(ões) iguais atualizada(s).");
        }

        /// <summary>
        /// Pilar da placa de base / chapa de topo. Em pilar treliçado a ligação pertence aos DOIS banzos: refaz o mesmo
        /// "pilar envolvente" usado na criação, para a placa continuar centrada e na mesma orientação ao editar.
        /// </summary>
        internal static MemberGeo ColumnHost(MemberGeo g0, MemberGeo g1)
        {
            if (g0 == null || g1 == null || g0.Profile == null || g1.Profile == null) return g0;
            if (!g0.IsVertical || !g1.IsVertical) return g0;
            if (!TrussKit.IsChannel(g0.Profile) || !TrussKit.IsChannel(g1.Profile)) return Connections.TwinColumn(g0, g1, out _) ?? g0;   // placa de base dupla (2.5)
            var c0 = new ChordInfo { Geo = g0, Prof = g0.Profile, OpenInward = true };
            var c1 = new ChordInfo { Geo = g1, Prof = g1.Profile, OpenInward = true };
            return TrussKit.Envelope(c0, c1);
        }

        /// <summary>
        /// Apaga e refaz uma ligação com novos parâmetros. Retorna as verificações (null se não deu).
        /// A ligação refeita ganha número (ConnId) novo. Se <paramref name="aceitar"/> devolver false, nada é gravado:
        /// a transação é descartada e a ligação original fica intacta.
        /// </summary>
        internal static List<CheckItem> RebuildConn(Database db, Editor ed, PartData pd, string connId, ConnParams p, Func<List<CheckItem>, bool> aceitar = null)
        {
            bool Aceita(List<CheckItem> c) => c == null || aceitar == null || aceitar(c);
            var hosts = pd.Hosts.Split(',');
            List<CheckItem> checks = null;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var g0 = hosts.Length > 0 ? GeoByHandle(db, tr, hosts[0]) : null;
                var g1 = hosts.Length > 1 ? GeoByHandle(db, tr, hosts[1]) : null;
                if (pd.ConnType == ConnectionDefs.LoosePlate)      // chapa avulsa: não tem peça hospedeira, a posição fica nos parâmetros
                {
                    var ckp = Connections.RebuildLoosePlate(db, tr, connId, p, Connections.NewId());
                    if (ckp == null) { if (ed != null) Msg(ed, "A posição da chapa não está gravada. Apague e lance de novo."); return null; }
                    if (Aceita(ckp)) tr.Commit();
                    return ckp;
                }
                if (pd.ConnType == ConnectionDefs.Stair || pd.ConnType == ConnectionDefs.Rail)   // escada e guarda-corpo: refaz perfis e chapas
                {
                    var cka = Connections.RebuildFree212(db, tr, pd.ConnType, connId, p, Connections.NewId());
                    if (cka == null) { if (ed != null) Msg(ed, "A posição não está gravada. Apague e lance de novo."); return null; }
                    if (Aceita(cka)) tr.Commit();
                    return cka;
                }
                if (pd.ConnType == ConnectionDefs.ContourPlate || pd.ConnType == ConnectionDefs.TaperBeam)   // também sem hospedeira
                {
                    var ckf = Connections.RebuildFree27(db, tr, pd.ConnType, connId, p, Connections.NewId());
                    if (ckf == null) { if (ed != null) Msg(ed, "A posição não está gravada. Apague e lance de novo."); return null; }
                    if (Aceita(ckf)) tr.Commit();
                    return ckf;
                }
                if (g0 == null) { if (ed != null) Msg(ed, "A peça onde a ligação estava não existe mais. Apague a ligação."); return null; }
                string nid = Connections.NewId();
                switch (pd.ConnType)
                {
                    case ConnectionDefs.BasePlate: Connections.Erase(db, tr, connId); checks = Connections.BasePlate(db, tr, ColumnHost(g0, g1), p, nid); break;
                    case ConnectionDefs.CapPlate: Connections.Erase(db, tr, connId); checks = Connections.CapPlate(db, tr, ColumnHost(g0, g1), p, nid); break;
                    case ConnectionDefs.EndPlate: Connections.Erase(db, tr, connId); checks = Connections.EndPlate(db, tr, g0, p.Int("_ponta", 1), p, nid, g1); break;
                    case ConnectionDefs.Ridge:
                        var gb = GeoByHandle(db, tr, p["_hostB"]);
                        if (gb == null) { if (ed != null) Msg(ed, "Não achei a segunda viga da cumeeira."); return null; }
                        Connections.Erase(db, tr, connId);
                        checks = Connections.Ridge(db, tr, g0, p.Int("_pontaA", 2), gb, p.Int("_pontaB", 2), p, nid); break;
                    case ConnectionDefs.PurlinCleat:
                        if (!string.IsNullOrEmpty(p["_apoioTopo"])) g1 = Connections.CapSupportFrom(p, g1?.Handle ?? "") ?? g1;   // frechal sobre a chapa de topo
                        if (g1 == null) { if (ed != null) Msg(ed, "Não achei a viga de apoio."); return null; }
                        Connections.Erase(db, tr, connId);
                        checks = Connections.PurlinCleat(db, tr, g0, g1, p, nid, p.Int("_lados", 99), string.IsNullOrEmpty(p["_hostB"]) ? null : GeoByHandle(db, tr, p["_hostB"])); break;
                    case ConnectionDefs.Stiffener: Connections.Erase(db, tr, connId); checks = Connections.Stiffener(db, tr, g0, p.Num("_z"), p, nid); break;
                    case ConnectionDefs.RodPlate:
                        if (g1 == null) return null;
                        Connections.Erase(db, tr, connId);
                        checks = Connections.RodPlate(db, tr, g0, p.Int("_ponta", 0), g1, p, nid); break;
                    case ConnectionDefs.GirtCleat:
                        if (g1 == null) return null;
                        Connections.Erase(db, tr, connId);
                        checks = Connections.GirtCleat(db, tr, g0, g1, p, nid); break;
                    case ConnectionDefs.KneeBrace:
                        if (g1 == null) return null;
                        Connections.Erase(db, tr, connId);
                        if (hosts.Length >= 3)
                        {
                            // v0.6: banzo, (cantoneira, terça), (cantoneira, terça)
                            var pairs = new List<Tuple<MemberGeo, MemberGeo>>();
                            for (int k = 1; k + 1 < hosts.Length; k += 2)
                            {
                                var bq = GeoByHandle(db, tr, hosts[k]); var pq = GeoByHandle(db, tr, hosts[k + 1]);
                                if (bq != null && pq != null) pairs.Add(Tuple.Create(bq, pq));
                            }
                            checks = Connections.KneeBrace(db, tr, g0, pairs, p, nid);
                        }
                        else checks = Connections.KneeBraceEnds(db, tr, g0, g1, p, nid);   // desenho da v0.5
                        break;
                    case ConnectionDefs.RodWeb:
                        if (g1 == null) return null;
                        Connections.Erase(db, tr, connId);
                        checks = Connections.RodThroughWeb(db, tr, g0, p.Int("_ponta", 0), g1, p, nid); break;
                    case ConnectionDefs.BeamBeam:
                        if (g1 == null) return null;
                        Connections.Erase(db, tr, connId);
                        checks = Connections.EndPlate(db, tr, g0, p.Int("_ponta", 1), p, nid, g1, false, true, ConnectionDefs.BeamBeam); break;
                    case ConnectionDefs.Gusset:
                        if (g1 == null) return null;
                        Connections.Erase(db, tr, connId);
                        if (p["_no"] == "1")
                        {
                            // gusset "Nas peças": refaz com as mesmas barras e pontas do nó
                            var hs = (p["_barras"] ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                            var es = (p["_pontas"] ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                            var gs = new List<MemberGeo>(); var ps = new List<int>();
                            for (int k = 0; k < hs.Length; k++) { var gk = GeoByHandle(db, tr, hs[k]); if (gk != null) { gs.Add(gk); ps.Add(k < es.Length && es[k] == "1" ? 1 : 0); } }
                            if (gs.Count == 0) return null;
                            checks = Connections.GussetNode(db, tr, gs, ps, g1, p, nid); break;
                        }
                        checks = Connections.Gusset(db, tr, g0, p.Int("_ponta", 0), g1, p, nid); break;
                    case ConnectionDefs.Strut:
                        Connections.Erase(db, tr, connId);
                        checks = Connections.StrutEnds(db, tr, g0, p, nid); break;
                    default:
                        checks = Connections.RebuildNew(db, tr, pd.ConnType, connId, g0, g1, p, nid, hosts.Length > 2 ? GeoByHandle(db, tr, hosts[2]) : null);      // ligações da 2.2 e 2.3
                        if (checks == null) return null;
                        break;
                }
                if (Aceita(checks)) tr.Commit();
            }
            return checks;
        }

        [CommandMethod("HN_APAGARLIGACAO")]
        public void EraseConnCmd() => Guard.Run("HN_APAGARLIGACAO", EraseConnCmdCore);

        void EraseConnCmdCore()
        {
            var doc = Doc; var ed = doc.Editor;
            var pd = PickPart(doc, "\nClique uma peça da ligação a apagar: ", out string connId);
            if (pd == null) return;
            int n;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                n = Connections.Erase(doc.Database, tr, connId);
                tr.Commit();
            }
            Msg(ed, $"{ConnectionDefs.TitleOf(pd.ConnType)} apagada ({n} peças). Se a viga tinha sido encurtada, ela continua encurtada.");
        }

        [CommandMethod("HN_VERIFICAR")]
        public void VerifyCmd() => Guard.Run("HN_VERIFICAR", VerifyCmdCore);

        void VerifyCmdCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            int conns = 0, err = 0, warn = 0;
            var lines = new List<string>();
            var geo = new SortedDictionary<string, Tuple<int, int, int, string>>(StringComparer.Ordinal);   // tipo → ligações, erros, atenções, peça de exemplo
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
                {
                    var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (br == null) continue;
                    var pd = DwgStore.ReadPart(br, tr);
                    if (pd != null)
                    {
                        if (pd.Hosts.Length == 0 || pd.Params.Length < 3) continue;
                        var def = ConnectionDefs.Get(pd.ConnType);
                        if (def?.Check == null) continue;
                        conns++;
                        var cs = def.Check(ConnParams.Parse(pd.Params));
                        foreach (var c in cs.Where(c => c.Level != CheckLevel.Ok))
                        {
                            if (c.Level == CheckLevel.Erro) err++; else warn++;
                            lines.Add($"{ConnectionDefs.TitleOf(pd.ConnType)} ({pd.Hosts.Split(',')[0]}): {c}");
                        }
                        // avisos de geometria (interferência, apoio, aba) ficam gravados na ligação e não saem dos parâmetros: o galpão
                        // dizia "28 pontos de atenção, veja HN_VERIFICAR" e aqui apareciam 0 (visto no ZWCAD em 18/12/2026)
                        ConnectionDefs.GeometryOnly(pd.Checks, cs, out int ge, out int ga);
                        if (ge + ga > 0)
                        {
                            err += ge; warn += ga;
                            string tit = ConnectionDefs.TitleOf(pd.ConnType);
                            geo.TryGetValue(tit, out var g0);
                            geo[tit] = Tuple.Create((g0?.Item1 ?? 0) + 1, (g0?.Item2 ?? 0) + ge, (g0?.Item3 ?? 0) + ga, g0?.Item4 ?? pd.Hosts.Split(',')[0]);
                        }
                        continue;
                    }
                    var m = DwgStore.ReadMember(br, tr);
                    if (m == null) continue;
                    var sl = Nbr8800.Slenderness(m, Catalog.Find(m.Profile));
                    if (sl != null) { if (sl.Level == CheckLevel.Erro) err++; else warn++; lines.Add($"Peça {br.Handle}: {sl}"); }
                }
                tr.Commit();
            }
            // uma linha por tipo de ligação (no galpão padrão são dezenas de suportes iguais)
            foreach (var g in geo)
                lines.Add($"{g.Key}: {g.Value.Item1} ligação(ões) com aviso de geometria registrado ao criar ({g.Value.Item2} erro(s), {g.Value.Item3} atenção), por exemplo na peça {g.Value.Item4}: selecione a peça e use HN_EDITARLIGACAO para ler o texto.");
            Msg(ed, $"Verificação NBR 8800: {conns} ligação(ões) conferidas — {err} erro(s), {warn} atenção.");
            foreach (var l in lines.Take(60)) ed.WriteMessage("\n    " + l);
            if (lines.Count > 60) ed.WriteMessage($"\n    ... e mais {lines.Count - 60}.");
            ed.WriteMessage("\n    Lembrete: o HN METAL DET confere detalhamento (bordas, espaçamentos, esbeltez). Esforços e dimensionamento vêm do programa de cálculo.");
        }
    }
}
