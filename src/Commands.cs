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

[assembly: CommandClass(typeof(HnMetal.Commands))]

namespace HnMetal
{
    public class Commands
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        const string P = "\n[HN METAL DET] ";

        // =====================================================================
        //  Utilidades
        // =====================================================================

        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;

        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        /// <summary>Confere o básico antes de modelar. Não bloqueia por unidades, só avisa.</summary>
        static bool Guard(Document doc)
        {
            var ed = doc.Editor;
            if (Catalog.Families.Count == 0)
            {
                Msg(ed, "Catálogo de perfis vazio. Confira a pasta " + (Catalog.Folder ?? "catalogo") + "\\perfis.");
                return false;
            }
            var u = doc.Database.Insunits;
            if (u != UnitsValue.Millimeters && u != UnitsValue.Undefined)
                Msg(ed, $"ATENÇÃO: as unidades do desenho estão em {u}. O HN METAL DET trabalha em milímetros (comando UNITS).");
            return true;
        }

        internal static ProjectData LoadProject(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var p = DwgStore.LoadProject(db, tr);
                tr.Commit();
                return p;
            }
        }

        internal static void SaveProject(Database db, ProjectData p, bool redrawGrid)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.SaveProject(db, tr, p);
                if (redrawGrid) GridDrawer.Redraw(db, tr, p);
                tr.Commit();
            }
        }

        static Point3d ToWcs(Editor ed, Point3d ucsPt) => ucsPt.TransformBy(ed.CurrentUserCoordinateSystem);
        static Point3d ToUcs(Editor ed, Point3d wcsPt) => wcsPt.TransformBy(ed.CurrentUserCoordinateSystem.Inverse());

        static string F0(double v) => v.ToString("+0;-0;0", Br);

        /// <summary>Seleção de peças do HN METAL DET (usa a seleção prévia, se houver).</summary>
        static List<ObjectId> SelectMembers(Document doc, string prompt)
        {
            var ed = doc.Editor;
            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "INSERT") });
            var implied = ed.SelectImplied();
            ObjectId[] ids = null;
            if (implied.Status == PromptStatus.OK && implied.Value != null) ids = implied.Value.GetObjectIds();
            else
            {
                var so = new PromptSelectionOptions { MessageForAdding = prompt };
                var r = ed.GetSelection(so, filter);
                if (r.Status != PromptStatus.OK) return new List<ObjectId>();
                ids = r.Value.GetObjectIds();
            }
            var members = ModelReader.MembersIn(doc.Database, ids);
            if (members.Count == 0) Msg(ed, "Nenhuma peça do HN METAL DET na seleção (só pilares, vigas e barras lançados pelo HN METAL DET).");
            return members;
        }

        static bool AskProfile(Editor ed, MemberKind kind)
        {
            string current = Settings.ProfileFor(kind);
            string chosen = ProfilePicker.Pick(current, kind);
            if (chosen == null) return false;
            Settings.SetProfileFor(kind, chosen);
            PaletteHost.RefreshSoon();
            Msg(ed, $"Perfil de {kind.ToString().ToLower()}: {chosen}");
            return true;
        }

        static bool AskRotation(Editor ed, ref double rot)
        {
            var o = new PromptDoubleOptions("\nGiro da seção em torno do eixo da peça, em graus (ex.: 0, 90)")
            { AllowNone = true, DefaultValue = rot, UseDefaultValue = true };
            var r = ed.GetDouble(o);
            if (r.Status == PromptStatus.None) return true;
            if (r.Status != PromptStatus.OK) return false;
            rot = ((r.Value % 360) + 360) % 360;
            return true;
        }

        // =====================================================================
        //  Paleta, ajuda, configuração
        // =====================================================================

        [CommandMethod("HN_METAL")]
        public void ShowPalette() => PaletteHost.Show();

        [CommandMethod("HN_AJUDA")]
        public void Help()
        {
            string path = System.IO.Path.Combine(Plugin.InstallFolder, "ajuda", "index.html");
            if (System.IO.File.Exists(path)) System.Diagnostics.Process.Start(path);
            else Msg(Doc.Editor, "Arquivo de ajuda não encontrado: " + path);
        }

        [CommandMethod("HN_AUTOCARREGAR")]
        public void AutoLoad()
        {
            var ed = Doc.Editor;
            var o = new PromptKeywordOptions("\nCarregar o HN METAL DET sozinho ao abrir o ZWCAD [Ligar/Desligar]", "Ligar Desligar")
            { AllowNone = true };
            o.Keywords.Default = "Ligar";
            var r = ed.GetKeywords(o);
            if (r.Status != PromptStatus.OK && r.Status != PromptStatus.None) return;
            bool on = r.Status == PromptStatus.None || r.StringResult == "Ligar";
            Msg(ed, AutoLoader.Set(on));
        }

        [CommandMethod("HN_RECARREGARCATALOGO")]
        public void ReloadCatalog()
        {
            Catalog.Load(Plugin.CatalogFolder);
            var ed = Doc.Editor;
            Msg(ed, $"Catálogo recarregado: {Catalog.Families.Count} famílias, {Catalog.AllProfiles.Count()} perfis, {Catalog.Materials.Count} materiais.");
            foreach (var w in Catalog.LoadWarnings.Take(10)) Msg(ed, "  aviso: " + w);
            PaletteHost.RefreshSoon();
        }

        // =====================================================================
        //  Projeto: obra, eixos, níveis
        // =====================================================================

        [CommandMethod("HN_OBRA")]
        public void ProjectInfoCmd()
        {
            var doc = Doc;
            var p = LoadProject(doc.Database);
            using (var f = new ProjectForm(p.Info))
            {
                if (ZwApp.ShowModalDialog(f) != System.Windows.Forms.DialogResult.OK) return;
                p.Info = f.Result;
            }
            SaveProject(doc.Database, p, false);
            Msg(doc.Editor, "Dados da obra gravados no desenho.");
        }

        [CommandMethod("HN_EIXOS")]
        public void GridCmd()
        {
            var doc = Doc;
            if (!Guard(doc)) return;
            var p = LoadProject(doc.Database);
            using (var f = new GridForm(p.Grid))
            {
                if (ZwApp.ShowModalDialog(f) != System.Windows.Forms.DialogResult.OK) return;
                p.Grid = f.Result;
            }
            SaveProject(doc.Database, p, true);
            var ed = doc.Editor;
            Msg(ed, $"Malha criada: {p.Grid.AxesX.Count} eixos numerados × {p.Grid.AxesY.Count} eixos com letra.");
            if (p.Levels.Count < 2) Msg(ed, "Próximo passo: defina os níveis (HN_NIVEIS). Com eles aparece a malha 3D de referência.");
            if (p.Levels.Count == 0) WorkPlanes.Plan(doc, p, null);
            else WorkPlanes.Plan(doc, p, p.LevelsSorted.First());
        }

        [CommandMethod("HN_NIVEIS")]
        public void LevelsCmd()
        {
            var doc = Doc;
            if (!Guard(doc)) return;
            var p = LoadProject(doc.Database);
            using (var f = new LevelsForm(p.Levels, p.ShowReference3D))
            {
                if (ZwApp.ShowModalDialog(f) != System.Windows.Forms.DialogResult.OK) return;
                var mudou = ColumnLevels.Changes(p.Levels, f.Result);
                p.Levels = f.Result;
                p.ShowReference3D = f.ShowReference;
                if (mudou.Count > 0)
                {
                    int presos;
                    using (var tr = doc.Database.TransactionManager.StartTransaction()) { presos = ColumnLevelOps.CountAttached(doc.Database, tr, mudou.Keys); tr.Commit(); }
                    if (presos > 0 && System.Windows.Forms.MessageBox.Show(
                            $"{presos} pilar(es) estão presos a nível que mudou de cota ({string.Join(", ", mudou.Keys)}).\n\nMover a base/topo desses pilares junto com o nível, mantendo o deslocamento de cada um?\n\n(Ligações desses pilares não acompanham.)",
                            "HN METAL DET — níveis", System.Windows.Forms.MessageBoxButtons.YesNo, System.Windows.Forms.MessageBoxIcon.Question) == System.Windows.Forms.DialogResult.Yes)
                    {
                        var avisos = new List<string>(); int n;
                        using (doc.LockDocument())
                        using (var tr = doc.Database.TransactionManager.StartTransaction()) { n = ColumnLevelOps.FollowLevels(doc.Database, tr, mudou, avisos); tr.Commit(); }
                        Msg(doc.Editor, $"{n} pilar(es) acompanharam o nível.");
                        foreach (var a in avisos.Distinct().Take(5)) Msg(doc.Editor, "Atenção: " + a);
                    }
                }
            }
            SaveProject(doc.Database, p, true);
            Msg(doc.Editor, $"{p.Levels.Count} nível(is) gravado(s). " +
                (p.Grid.IsEmpty ? "Crie os eixos (HN_EIXOS) para ver a malha de referência." : "Malha 3D de referência atualizada."));
        }

        [CommandMethod("HN_REF3D")]
        public void ToggleReference()
        {
            var doc = Doc;
            var p = LoadProject(doc.Database);
            p.ShowReference3D = !p.ShowReference3D;
            SaveProject(doc.Database, p, true);
            Msg(doc.Editor, p.ShowReference3D ? "Malha 3D de referência ligada." : "Malha 3D de referência desligada (os eixos em planta continuam).");
        }

        // =====================================================================
        //  Vistas de trabalho
        // =====================================================================

        [CommandMethod("HN_PLANTA")]
        public void PlanCmd()
        {
            var doc = Doc; var ed = doc.Editor;
            var p = LoadProject(doc.Database);
            var levels = p.LevelsSorted;
            if (levels.Count == 0)
            {
                Msg(ed, "Sem níveis definidos: abrindo a planta em Z = 0. Defina os níveis com HN_NIVEIS.");
                WorkPlanes.Plan(doc, p, null);
                return;
            }
            Level lv = PickLevel(ed, levels, "Planta em qual nível", levels.First());
            if (lv == null) return;
            WorkPlanes.Plan(doc, p, lv);
            Msg(ed, $"Vista de trabalho: planta no nível {lv.Name} (cota {F0(lv.Elevation)}). Cliques caem nessa cota.");
        }

        [CommandMethod("HN_ELEVACAO")]
        public void ElevationCmd()
        {
            var doc = Doc; var ed = doc.Editor;
            var p = LoadProject(doc.Database);
            if (p.Grid.IsEmpty) { Msg(ed, "Crie os eixos primeiro (HN_EIXOS): a elevação é feita num eixo."); return; }
            string all = string.Join(", ", p.Grid.AxesY.Select(a => a.Label).Concat(p.Grid.AxesX.Select(a => a.Label)));
            var o = new PromptStringOptions($"\nElevação em qual eixo? ({all}): ") { AllowSpaces = false };
            var r = ed.GetString(o);
            if (r.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(r.StringResult)) return;
            if (!WorkPlanes.Elevation(doc, p, r.StringResult.Trim()))
                Msg(ed, $"Eixo \"{r.StringResult}\" não existe. Eixos: {all}.");
            else
                Msg(ed, "Vista de trabalho: elevação. Clique nos cruzamentos nível × eixo da malha de referência (OSNAP Interseção).");
        }

        [CommandMethod("HN_3D")]
        public void View3DCmd() => WorkPlanes.View3D(Doc);

        static Level PickLevel(Editor ed, List<Level> levels, string question, Level def)
        {
            for (int i = 0; i < levels.Count; i++)
                ed.WriteMessage($"\n   {i + 1} = {levels[i].Name} ({F0(levels[i].Elevation)})");
            var o = new PromptIntegerOptions($"\n{question}? (número da lista)")
            {
                AllowNone = true, LowerLimit = 1, UpperLimit = levels.Count,
                DefaultValue = levels.IndexOf(def) + 1, UseDefaultValue = true
            };
            var r = ed.GetInteger(o);
            if (r.Status == PromptStatus.None) return def;
            if (r.Status != PromptStatus.OK) return null;
            return levels[r.Value - 1];
        }

        // =====================================================================
        //  Lançamento: pilar, viga, barra
        // =====================================================================

        [CommandMethod("HN_PILAR")]
        public void ColumnCmd()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            if (!Guard(doc)) return;
            var p = LoadProject(db);
            var levels = p.LevelsSorted;
            Level lvBase = levels.FirstOrDefault(), lvTop = levels.LastOrDefault();
            double zb = 0, zt = 6000;
            if (levels.Count >= 2) { zb = lvBase.Elevation; zt = lvTop.Elevation; }
            else Msg(ed, "Sem 2 níveis definidos: pilares de 0 a +6000 mm. Dica: use HN_NIVEIS para lançar entre níveis.");

            int created = 0;
            while (true)
            {
                string range = levels.Count >= 2 ? $"{lvBase.Name} → {lvTop.Name}" : $"{F0(zb)} → {F0(zt)}";
                var o = new PromptPointOptions($"\nPilar {Settings.ColumnProfile} ({range}, giro {Settings.ColumnRotation:0}°) — clique a posição ou")
                { AllowNone = true, AppendKeywordsToMessage = true };
                o.Keywords.Add("Perfil"); o.Keywords.Add("Niveis"); o.Keywords.Add("Giro"); o.Keywords.Add("Intersecoes");
                var r = ed.GetPoint(o);

                if (r.Status == PromptStatus.Keyword)
                {
                    switch (r.StringResult)
                    {
                        case "Perfil": AskProfile(ed, MemberKind.Pilar); break;
                        case "Giro":
                            double rot = Settings.ColumnRotation;
                            if (AskRotation(ed, ref rot)) { Settings.ColumnRotation = rot; Settings.Save(); }
                            break;
                        case "Niveis":
                            if (levels.Count < 2) { Msg(ed, "Defina pelo menos 2 níveis em HN_NIVEIS."); break; }
                            var b = PickLevel(ed, levels, "Nível da BASE", lvBase); if (b == null) break;
                            var t = PickLevel(ed, levels, "Nível do TOPO", lvTop); if (t == null) break;
                            if (t.Elevation <= b.Elevation) { Msg(ed, "O topo precisa estar acima da base."); break; }
                            lvBase = b; lvTop = t; zb = b.Elevation; zt = t.Elevation;
                            break;
                        case "Intersecoes":
                            created += ColumnsAtIntersections(doc, p, zb, zt, levels.Count >= 2 ? lvBase.Name : null, levels.Count >= 2 ? lvTop.Name : null);
                            break;
                    }
                    continue;
                }
                if (r.Status != PromptStatus.OK) break;

                Point3d w = ToWcs(ed, r.Value);
                if (CreateMember(doc, MemberKind.Pilar, new Point3d(w.X, w.Y, zb), new Point3d(w.X, w.Y, zt),
                                 Settings.ColumnProfile, Settings.ColumnRotation, Justify.Centro, false,
                                 levels.Count >= 2 ? lvBase.Name : null, levels.Count >= 2 ? lvTop.Name : null))
                    created++;
            }
            if (created > 0) Msg(ed, $"{created} pilar(es) lançado(s). Para mudar perfil depois: selecione e use HN_PROPRIEDADES.");
        }

        int ColumnsAtIntersections(Document doc, ProjectData p, double zb, double zt, string nivelBase = null, string nivelTopo = null)
        {
            var ed = doc.Editor;
            if (p.Grid.IsEmpty) { Msg(ed, "Crie os eixos primeiro (HN_EIXOS)."); return 0; }
            var r1 = ed.GetPoint("\nPrimeiro canto da janela (em planta): ");
            if (r1.Status != PromptStatus.OK) return 0;
            var r2 = ed.GetCorner("\nSegundo canto: ", r1.Value);
            if (r2.Status != PromptStatus.OK) return 0;
            double x0 = Math.Min(r1.Value.X, r2.Value.X), x1 = Math.Max(r1.Value.X, r2.Value.X);
            double y0 = Math.Min(r1.Value.Y, r2.Value.Y), y1 = Math.Max(r1.Value.Y, r2.Value.Y);

            var existing = ModelReader.Snapshot(doc.Database).Members
                .Where(m => m.Data.Kind == MemberKind.Pilar).ToList();
            int made = 0, skipped = 0;
            foreach (var it in GridDrawer.Intersections(p.Grid))
            {
                Point3d u = ToUcs(ed, it.Item2);
                if (u.X < x0 || u.X > x1 || u.Y < y0 || u.Y > y1) continue;
                Point3d w = it.Item2;
                bool has = existing.Any(m => Math.Abs(m.X1 - w.X) < 10 && Math.Abs(m.Y1 - w.Y) < 10);
                if (has) { skipped++; continue; }
                if (CreateMember(doc, MemberKind.Pilar, new Point3d(w.X, w.Y, zb), new Point3d(w.X, w.Y, zt),
                                 Settings.ColumnProfile, Settings.ColumnRotation, Justify.Centro, true, nivelBase, nivelTopo))
                    made++;
            }
            Msg(ed, $"{made} pilar(es) nos cruzamentos" + (skipped > 0 ? $"; {skipped} cruzamento(s) já tinham pilar e foram pulados." : "."));
            if (made == 0 && skipped == 0) Msg(ed, "Nenhum cruzamento dentro da janela. Dica: faça a janela numa vista em planta (HN_PLANTA).");
            return made;
        }

        [CommandMethod("HN_VIGA")]
        public void BeamCmd() => LinearCmd(MemberKind.Viga);

        [CommandMethod("HN_BARRA")]
        public void BarCmd() => LinearCmd(MemberKind.Barra);

        void LinearCmd(MemberKind kind)
        {
            var doc = Doc; var ed = doc.Editor;
            if (!Guard(doc)) return;
            string name = kind == MemberKind.Viga ? "Viga" : "Barra";
            Point3d? prevUcs = null;
            int created = 0;

            while (true)
            {
                string prof = Settings.ProfileFor(kind);
                double rot = kind == MemberKind.Viga ? Settings.BeamRotation : 0;
                Justify just = kind == MemberKind.Viga ? Settings.BeamJustify : Justify.Centro;
                string head = $"\n{name} {prof} (alinh. {just}, giro {rot:0}°) — ";

                var o = new PromptPointOptions(head + (prevUcs == null ? "ponto inicial ou" : "próximo ponto (Enter termina) ou"))
                { AllowNone = true, AppendKeywordsToMessage = true };
                o.Keywords.Add("Perfil");
                if (kind == MemberKind.Viga) { o.Keywords.Add("Alinhamento"); o.Keywords.Add("Giro"); }
                if (prevUcs != null) { o.Keywords.Add("Nova"); o.UseBasePoint = true; o.BasePoint = prevUcs.Value; }

                var r = ed.GetPoint(o);
                if (r.Status == PromptStatus.Keyword)
                {
                    switch (r.StringResult)
                    {
                        case "Perfil": AskProfile(ed, kind); break;
                        case "Giro":
                            if (AskRotation(ed, ref rot)) { Settings.BeamRotation = rot; Settings.Save(); }
                            break;
                        case "Alinhamento":
                            var ko = new PromptKeywordOptions("\nLinha clicada fica no [Topo/Centro/Base] da viga", "Topo Centro Base") { AllowNone = true };
                            var kr = ed.GetKeywords(ko);
                            if (kr.Status == PromptStatus.OK && Enum.TryParse(kr.StringResult, out Justify j))
                            { Settings.BeamJustify = j; Settings.Save(); }
                            break;
                        case "Nova": prevUcs = null; break;
                    }
                    continue;
                }
                if (r.Status != PromptStatus.OK) break;

                if (prevUcs == null) { prevUcs = r.Value; continue; }

                Point3d a = ToWcs(ed, prevUcs.Value), b = ToWcs(ed, r.Value);
                if (a.DistanceTo(b) < 1) { Msg(ed, "Mesmo ponto clicado duas vezes — clique outro ponto."); continue; }

                Vector3d dir = (b - a).GetNormal();
                if (kind == MemberKind.Viga && Math.Abs(dir.Z) > 0.99)
                    Msg(ed, "Essa peça está na vertical. Para pilares use HN_PILAR (posição certa da seção e da base).");

                if (CreateMember(doc, kind, a, b, prof, rot, just)) created++;
                prevUcs = r.Value;   // continua a partir da ponta
            }
            if (created > 0) Msg(ed, $"{created} {name.ToLower()}(s) lançada(s).");
        }

        static bool CreateMember(Document doc, MemberKind kind, Point3d a, Point3d b, string profile, double rot, Justify just, bool quiet = false, string nivelBase = null, string nivelTopo = null)
        {
            var db = doc.Database;
            var m = new MemberData
            {
                Kind = kind, Profile = profile, Material = Settings.Material,
                RotationDeg = rot, Justify = just, LevelBase = nivelBase, LevelTop = nivelTopo
            };
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    MemberFactory.Create(db, tr, m, a, b);
                    tr.Commit();
                }
                if (!quiet)
                    doc.Editor.WriteMessage($"  → {m.KindLabel} {profile}, {m.Length / 1000.0:0.000} m, {m.WeightKg:0.0} kg".Replace('.', ','));
                return true;
            }
            catch (System.Exception ex)
            {
                Msg(doc.Editor, "Não foi possível criar a peça: " + ex.Message);
                return false;
            }
        }

        // =====================================================================
        //  Edição
        // =====================================================================

        [CommandMethod("HN_PROPRIEDADES", CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void PropertiesCmd() => HnMetal.Guard.Run("HN_PROPRIEDADES", PropertiesCmdCore);

        void PropertiesCmdCore()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var ids = SelectMembers(doc, "\nSelecione as peças para editar: ");
            if (ids.Count == 0) return;

            var datas = new List<MemberData>();
            var cotas = new List<double[]>();   // base e topo de cada pilar em pé; null se alguma peça não é pilar em pé
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    var d = DwgStore.ReadMember((Entity)tr.GetObject(id, OpenMode.ForRead), tr); datas.Add(d);
                    if (cotas == null) continue;
                    if (d == null || d.Kind != MemberKind.Pilar) { cotas = null; continue; }
                    var g = MemberGeo.Read(tr, id);
                    if (g == null || ColumnLevelOps.Vertical(g, out double zb, out double zt) == 0) cotas = null; else cotas.Add(new[] { zb, zt });
                }
                tr.Commit();
            }
            var niveis = LoadProject(db).LevelsSorted;

            MemberEdit edit;
            using (var f = new MemberPropsForm(datas, niveis, cotas))
            {
                if (ZwApp.ShowModalDialog(f) != System.Windows.Forms.DialogResult.OK) return;
                edit = f.Result;
            }
            ids = Groups.Expand(db, ids, AskGroup);
            int n = ApplyEdit(db, ids, edit, out string err, niveis);
            Msg(ed, $"{n} peça(s) atualizada(s)." + (err != null ? " Problema: " + err : ""));
        }

        /// <summary>Pergunta (Sim é o padrão) se a alteração vale para o grupo inteiro.</summary>
        public static bool AskGroup(string msg) =>
            System.Windows.Forms.MessageBox.Show(msg, "HN METAL DET — grupo de peças iguais", System.Windows.Forms.MessageBoxButtons.YesNo,
                System.Windows.Forms.MessageBoxIcon.Question, System.Windows.Forms.MessageBoxDefaultButton.Button1) == System.Windows.Forms.DialogResult.Yes;

        static int ApplyEdit(Database db, List<ObjectId> ids, MemberEdit e, out string error, List<Level> niveis = null)
        {
            error = null; int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    var br = (BlockReference)tr.GetObject(id, OpenMode.ForWrite);
                    var m = DwgStore.ReadMember(br, tr);
                    if (e.Profile != null) m.Profile = e.Profile;
                    if (e.Material != null) m.Material = e.Material;
                    if (e.Rotation.HasValue) m.RotationDeg = e.Rotation.Value;
                    if (e.Justify.HasValue) m.Justify = e.Justify.Value;
                    if (e.Kind.HasValue) m.Kind = e.Kind.Value;
                    if (e.Note != null) m.Note = e.Note;
                    if (e.Role != null) m.Role = e.Role;
                    if (e.Group != null) m.Group = e.Group;
                    try { MemberFactory.Rebuild(db, tr, br, m); n++; }
                    catch (System.Exception ex) { error = ex.Message; }
                    if (e.HasLevels && niveis != null && m.Kind == MemberKind.Pilar)
                    {
                        var er = ColumnLevelOps.SetColumnLevels(db, tr, MemberGeo.Read(tr, id), niveis, e.LevelBase, e.BaseOff, e.LevelTop, e.TopOff);
                        if (er != null) error = er;
                    }
                }
                tr.Commit();
            }
            return n;
        }

        [CommandMethod("HN_COPIARPROP")]
        public void MatchCmd() => HnMetal.Guard.Run("HN_COPIARPROP", MatchCmdCore);

        void MatchCmdCore()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var peo = new PromptEntityOptions("\nClique a peça MODELO (de onde copiar perfil, material, giro e alinhamento): ");
            peo.SetRejectMessage("\nPrecisa ser uma peça do HN METAL DET.");
            peo.AddAllowedClass(typeof(BlockReference), true);
            var pr = ed.GetEntity(peo);
            if (pr.Status != PromptStatus.OK) return;
            MemberData src;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var e = (Entity)tr.GetObject(pr.ObjectId, OpenMode.ForRead);
                src = DwgStore.ReadMember(e, tr);
                tr.Commit();
            }
            if (src == null) { Msg(ed, "Essa não é uma peça do HN METAL DET."); return; }
            Msg(ed, $"Modelo: {src.KindLabel} {src.Profile}, {src.Material}, giro {src.RotationDeg:0}°, alinh. {src.Justify}.");

            var ids = SelectMembers(doc, "\nSelecione as peças que vão receber: ");
            ids.Remove(pr.ObjectId);
            if (ids.Count == 0) return;
            var ko = new PromptKeywordOptions("\nCopiar também a função (camada) da peça modelo [Sim/Nao]", "Sim Nao") { AllowNone = true };
            ko.Keywords.Default = "Sim";
            var kr = ed.GetKeywords(ko);
            bool role = kr.Status != PromptStatus.OK || kr.StringResult == "Sim";
            ids = Groups.Expand(db, ids, AskGroup);
            int n = ApplyEdit(db, ids, new MemberEdit
            {
                Profile = src.Profile, Material = src.Material,
                Rotation = src.RotationDeg, Justify = src.Justify,
                Role = role ? Roles.Of(src) : null, Kind = role ? src.Kind : (MemberKind?)null
            }, out string err);
            Msg(ed, $"{n} peça(s) receberam as propriedades." + (err != null ? " Problema: " + err : ""));
        }

        [CommandMethod("HN_ATUALIZAR", CommandFlags.UsePickSet)]
        public void RebuildCmd() => HnMetal.Guard.Run("HN_ATUALIZAR", RebuildCmdCore);

        void RebuildCmdCore()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var o = new PromptKeywordOptions("\nRefazer [Todas/Selecao] as peças", "Todas Selecao") { AllowNone = true };
            o.Keywords.Default = "Todas";
            var r = ed.GetKeywords(o);
            if (r.Status != PromptStatus.OK && r.Status != PromptStatus.None) return;
            List<ObjectId> ids;
            if (r.Status == PromptStatus.OK && r.StringResult == "Selecao") ids = SelectMembers(doc, "\nSelecione as peças: ");
            else
            {
                ids = new List<ObjectId>();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e != null && DwgStore.IsMember(e, tr)) ids.Add(id);
                    }
                    tr.Commit();
                }
            }
            if (ids.Count == 0) return;
            int n = ApplyEdit(db, ids, new MemberEdit(), out string err);
            Msg(ed, $"{n} peça(s) refeitas com a seção do catálogo." + (err != null ? " Problema: " + err : ""));
        }

        // =====================================================================
        //  Conferência e listas
        // =====================================================================

        [CommandMethod("HN_LISTA")]
        public void BomCmd()
        {
            var doc = Doc;
            var snap = ModelReader.Snapshot(doc.Database);
            if (snap.Members.Count == 0) { Msg(doc.Editor, "Nenhuma peça lançada ainda."); return; }
            using (var f = new BomForm(snap, doc.Name))
                ZwApp.ShowModalDialog(f);
        }

        [CommandMethod("HN_AVISOS")]
        public void WarningsCmd()
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            var ws = Advice.Check(snap);
            if (ws.Count == 0) { Msg(ed, "Nenhum aviso. Modelo em ordem."); return; }
            Msg(ed, $"{ws.Count} aviso(s):");
            foreach (var w in ws)
                ed.WriteMessage($"\n  [{(w.Severity == Severity.Erro ? "ERRO" : w.Severity == Severity.Atencao ? "ATENÇÃO" : "info")}] {w.Title} — {w.Action}");
            PaletteHost.Show();
        }

        [CommandMethod("HN_SELECIONAR")]
        public void SelectHandlesCmd()
        {
            // usado pela paleta: seleciona as peças do último aviso clicado
            var doc = Doc;
            var handles = PaletteHost.PendingSelection;
            if (handles == null || handles.Count == 0) return;
            var ids = new List<ObjectId>();
            foreach (var h in handles)
            {
                try
                {
                    var id = doc.Database.GetObjectId(false, new Handle(Convert.ToInt64(h, 16)), 0);
                    if (!id.IsNull && !id.IsErased) ids.Add(id);
                }
                catch { }
            }
            doc.Editor.SetImpliedSelection(ids.ToArray());
            Msg(doc.Editor, $"{ids.Count} peça(s) selecionada(s).");
        }
    }
}
