using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnZwTeste.Teste))]

namespace HnZwTeste
{
    /// <summary>Passos 247 a 252 do roteiro rodados dentro do ZWCAD, com sólidos de verdade. Grava o relatório e termina.</summary>
    public partial class Teste
    {
        static StringBuilder R = new StringBuilder();
        static void L(string s) { R.AppendLine(s); }
        static string N(double v) => v.ToString("0.#", new System.Globalization.CultureInfo("pt-BR"));

        [CommandMethod("HN_TESTE_ROTEIRO", CommandFlags.Session)]
        public void Rodar()
        {
            R.Clear();
            string saida = Environment.GetEnvironmentVariable("HN_TESTE_SAIDA") ?? Path.Combine(Path.GetTempPath(), "hn_teste_roteiro.txt");
            L("HN_TESTE_ROTEIRO — " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + " — HN_METAL " + typeof(Connections).Assembly.GetName().Version);
            foreach (var passo in new Action[] { P247, P248, P250, P249e252 })
            {
                try { passo(); }
                catch (System.Exception ex) { L("  EXCEÇÃO: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace); }
            }
            File.WriteAllText(saida, R.ToString(), Encoding.UTF8);
            File.WriteAllText(saida + ".fim", "ok");
        }

        // ---------------------------------------------------------------- sólidos

        /// <summary>Sólidos do bloco da peça, já no lugar (coordenadas do modelo).</summary>
        static List<Solid3d> Solidos(Transaction tr, ObjectId id)
        {
            var r = new List<Solid3d>();
            var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
            if (br == null) { if (tr.GetObject(id, OpenMode.ForRead) is Solid3d s0) r.Add((Solid3d)s0.Clone()); return r; }
            var def = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
            foreach (ObjectId e in def)
                if (tr.GetObject(e, OpenMode.ForRead) is Solid3d s) { var c = (Solid3d)s.Clone(); c.TransformBy(br.BlockTransform); r.Add(c); }
            return r;
        }

        static Extents3d? UltimaInter;
        static double Volume(Solid3d s) { try { return s.MassProperties.Volume; } catch { return 0; } }

        /// <summary>Volume comum (mm³) entre duas peças.</summary>
        static double Comum(Transaction tr, ObjectId a, ObjectId b)
        {
            double v = 0; UltimaInter = null;
            var sa = Solidos(tr, a); var sb = Solidos(tr, b);
            foreach (var x in sa)
                foreach (var y in sb)
                {
                    try
                    {
                        var ex1 = x.GeometricExtents; var ex2 = y.GeometricExtents;
                        if (ex1.MinPoint.X > ex2.MaxPoint.X || ex2.MinPoint.X > ex1.MaxPoint.X || ex1.MinPoint.Y > ex2.MaxPoint.Y || ex2.MinPoint.Y > ex1.MaxPoint.Y ||
                            ex1.MinPoint.Z > ex2.MaxPoint.Z || ex2.MinPoint.Z > ex1.MaxPoint.Z) continue;
                        var c1 = (Solid3d)x.Clone(); var c2 = (Solid3d)y.Clone();
                        c1.BooleanOperation(BooleanOperationType.BoolIntersect, c2);
                        if (!c1.IsNull) { double vv = Volume(c1); v += vv; if (vv > 1) { var e = c1.GeometricExtents; if (UltimaInter == null) UltimaInter = e; else { var u = UltimaInter.Value; u.AddExtents(e); UltimaInter = u; } } }
                        c1.Dispose(); c2.Dispose();
                    }
                    catch (System.Exception ex) { L("    (interseção falhou: " + ex.Message + ")"); }
                }
            foreach (var s in sa.Concat(sb)) s.Dispose();
            return v;
        }

        static List<(ObjectId id, PartData d)> Pecas(Transaction tr, Database db, string connId = null)
        {
            var r = new List<(ObjectId, PartData)>();
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in ms)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e == null) continue;
                PartData d = null; try { d = DwgStore.ReadPart(e, tr); } catch { }
                if (d != null && (connId == null || d.ConnId == connId)) r.Add((id, d));
            }
            return r;
        }

        static Profile W(double dMin) => Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.I && x.D >= dMin && x.Bf >= 0.4 * x.D).OrderBy(x => x.D).First();

        // ---------------------------------------------------------------- 247 e 248

        static void Contravento(string titulo, Profile col, Action<ConnParams> ajuste)
        {
            L(""); L(titulo + " — pilar " + col.Name);
            var docA = ZwApp.DocumentManager.MdiActiveDocument; var db = docA.Database;
            using (docA.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                var cId = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Pilar, Profile = col.Name, Material = "ASTM A572 Gr.50" }, new Point3d(0, 0, 0), new Point3d(0, 0, 6000));
                var c = MemberGeo.Read(tr, cId);
                Vector3d lado = new Vector3d(c.X.X, c.X.Y, 0).GetNormal();
                var br = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.BR && x.D >= 15);
                Point3d c0 = c.At(0, c.YMid, 0); c0 = new Point3d(c0.X, c0.Y, 0);
                var rodId = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Barra, Profile = br.Name, Material = "SAE 1020" }, c0 + lado * 150 + Vector3d.ZAxis * 300, c0 + lado * 5000 + Vector3d.ZAxis * 5500);
                var rod = MemberGeo.Read(tr, rodId);
                var p = ConnectionDefs.DefaultsRodPlate(br); ajuste?.Invoke(p);
                var ck = Connections.RodPlate(db, tr, rod, 0, c, p, "C1");
                foreach (var k in ck) L("  [" + k.Level + "] " + k.Text);
                var g = MemberGeo.Read(tr, rodId);
                L("  Ponta da barra a " + N(Math.Sqrt(Math.Pow(g.P1.X - c0.X, 2) + Math.Pow(g.P1.Y - c0.Y, 2))) + " mm do centro da seção (mesa a " + N(col.Bf / 2) + "; alma tw/2 = " + N(col.Tw / 2) + ")");
                foreach (var (id, d) in Pecas(tr, db, "C1"))
                {
                    double v = Comum(tr, id, cId); var ei = UltimaInter; double vb = Comum(tr, id, rodId);
                    if (ei != null) { var e = ei.Value; var pts = new[] { e.MinPoint, e.MaxPoint }; L("    interseção com o pilar: na direção da normal da alma de " + N(Math.Min((pts[0] - c0).DotProduct(lado), (pts[1] - c0).DotProduct(lado))) + " a " + N(Math.Max((pts[0] - c0).DotProduct(lado), (pts[1] - c0).DotProduct(lado))) + " mm do centro; Z de " + N(e.MinPoint.Z) + " a " + N(e.MaxPoint.Z) + "; caixa " + N(e.MaxPoint.X - e.MinPoint.X) + " x " + N(e.MaxPoint.Y - e.MinPoint.Y) + " x " + N(e.MaxPoint.Z - e.MinPoint.Z)); }
                    L("  " + (d.Spec ?? d.Kind.ToString()) + ": comum com o pilar " + N(v) + " mm³; com a barra " + N(vb) + " mm³" + (v > 1 ? "  <-- CRUZA O PILAR" : ""));
                }
                tr.Abort();
            }
        }

        static void P247() => Contravento("PASSO 247 — chapa perpendicular pelo lado da alma", W(250), null);
        static void P248()
        {
            Contravento("PASSO 248 — cantoneira de esticamento pelo lado da alma", W(250), p => p["var"] = ConnectionDefs.RodPlateVars[2]);
            var w150 = W(150);
            Contravento("PASSO 248 — W150 com chapa maior que a altura do perfil", w150, p => p.Set("b", Math.Ceiling(w150.D / 10) * 10 + 20));
        }

        // ---------------------------------------------------------------- 250 e 251

        static void P250()
        {
            var lp = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.L && x.Bf >= 50 && x.T >= 4.7).OrderBy(x => x.Bf).ThenBy(x => x.T).First();
            var bz = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.I && x.Bf >= 140).OrderBy(x => x.Bf).First();
            foreach (var (nome, gira) in new[] { ("2CC " + lp.Name, 0.0), ("2CC " + lp.Name, 90.0) })
            {
                L(""); L("PASSO 250/251 — gusset nas peças, duas chapas por fora, " + nome + (gira != 0 ? " (montante girado 90°)" : ""));
                var docA = ZwApp.DocumentManager.MdiActiveDocument; var db = docA.Database;
                using (docA.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    ObjectId B(string perfil, Point3d a, Point3d b, double rot = 0) => MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = perfil, Material = "ASTM A36", Justify = Justify.Centro, RotationDeg = rot }, a, b);
                    var banzo = B(bz.Name, new Point3d(0, 0, 0), new Point3d(6000, 0, 0));
                    double z0 = bz.D / 2 + 60;
                    var ids = new[] { B(nome, new Point3d(3000, 0, z0), new Point3d(3000, 0, 1500), gira), B(nome, new Point3d(2880, 0, z0 + 40), new Point3d(1800, 0, 1500)), B(nome, new Point3d(4200, 0, 1500), new Point3d(3120, 0, z0 + 40)) };
                    var bars = ids.Select(i => MemberGeo.Read(tr, i)).ToList();
                    var p = ConnectionDefs.DefaultsGusset(bars[0].Profile); p["pos"] = ConnectionDefs.GussetPos[1]; p.Set("t", 6.3);
                    var ck = new List<CheckItem>();
                    int n = Connections.GussetNodes(db, tr, bars, p, ck);
                    L("  nós criados: " + n);
                    foreach (var k in ck) L("  [" + k.Level + "] " + k.Text);
                    string[] nomes = { "montante", "diagonal esquerda", "diagonal direita" };
                    foreach (var (id, d) in Pecas(tr, db).Where(q => (q.d.Spec ?? "").StartsWith("Chapa gusset")))
                    {
                        var sh = (d.Shape ?? "").Split('|');
                        L("  " + d.Spec + " z0=" + (sh.Length > 1 ? sh[1] : "?") + ": " + (sh.Length > 3 ? sh[3].Split(';').Length : 0) + " vértices, área " + N(d.AreaMm2) + " mm², " + N(d.WeightKg) + " kg");
                        for (int i = 0; i < ids.Length; i++)
                        {
                            double v = Comum(tr, id, ids[i]);
                            L("    comum com " + nomes[i] + ": " + N(v) + " mm³" + (v > 1 ? "  <-- CRUZA" : ""));
                        }
                    }
                    tr.Abort();
                }
            }
        }

        // ---------------------------------------------------------------- 249 e 252

        static void P249e252()
        {
            L(""); L("PASSO 249 — galpão padrão (HN_GALPAO com os valores iniciais) num desenho novo");
            var doc = ZwApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            using (doc.LockDocument())
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    var p = ShedDef.Defaults();
                    var b = new ShedBuilder(db, tr, p);
                    var proj = DwgStore.LoadProject(db, tr);
                    proj = b.UpdateProject(proj);
                    DwgStore.SaveProject(db, tr, proj);
                    b.Build();
                    try { MarkWriter.Apply(db, tr); } catch (System.Exception exM) { L("  marcas: " + exM.Message); }
                    tr.Commit();
                    L("  " + string.Join(", ", b.Count.Select(kv => kv.Value + " " + kv.Key)));
                    foreach (var pr in b.Problems) L("  ! " + pr);
                }
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pecas = Pecas(tr, db);
                    var chapas = pecas.Where(q => (q.d.Spec ?? "").StartsWith("Chapa de contravento") || (q.d.Spec ?? "").StartsWith("Cantoneira de esticamento") || (q.d.Spec ?? "").StartsWith("Contraporca") || (q.d.Spec ?? "").StartsWith("Porca sextavada") || (q.d.Spec ?? "").StartsWith("Arruela")).Where(q => q.d.ConnType == ConnectionDefs.RodPlate).ToList();
                    L("  chapas/cantoneiras de contravento: " + chapas.Count);
                    // membros (blocos com dados de peça linear)
                    var ms = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
                    var membros = new List<(ObjectId id, MemberData m)>();
                    foreach (ObjectId id in ms) { var e = tr.GetObject(id, OpenMode.ForRead) as Entity; MemberData m = null; try { m = e == null ? null : DwgStore.ReadMember(e, tr); } catch { } if (m != null) membros.Add((id, m)); }
                    int cruzaPeca = 0, cruzaChapa = 0; double pior = 0; string piorTxt = "";
                    foreach (var (id, d) in chapas)
                    {
                        var ext = ((Entity)tr.GetObject(id, OpenMode.ForRead)).GeometricExtents;
                        foreach (var (mid, m) in membros)
                        {
                            var em = ((Entity)tr.GetObject(mid, OpenMode.ForRead)).GeometricExtents;
                            if (ext.MinPoint.X > em.MaxPoint.X || em.MinPoint.X > ext.MaxPoint.X || ext.MinPoint.Y > em.MaxPoint.Y || em.MinPoint.Y > ext.MaxPoint.Y || ext.MinPoint.Z > em.MaxPoint.Z || em.MinPoint.Z > ext.MaxPoint.Z) continue;
                            double v = Comum(tr, id, mid);
                            if (v > 1 && m.Kind != MemberKind.Barra) { cruzaPeca++; if (v > pior) { pior = v; piorTxt = d.Spec + " × " + m.Profile; } if (cruzaPeca <= 3) { var e = UltimaInter.Value; L("    ex.: " + d.Spec + " × " + m.Profile + " (" + m.Kind + "): " + N(v) + " mm³, caixa " + N(e.MaxPoint.X - e.MinPoint.X) + " x " + N(e.MaxPoint.Y - e.MinPoint.Y) + " x " + N(e.MaxPoint.Z - e.MinPoint.Z) + " em (" + N(e.MinPoint.X) + "; " + N(e.MinPoint.Y) + "; " + N(e.MinPoint.Z) + ")"); } }
                        }
                    }
                    for (int i = 0; i < chapas.Count; i++)
                        for (int j = i + 1; j < chapas.Count; j++)
                            { double vc = Comum(tr, chapas[i].id, chapas[j].id); if (vc > 1) { cruzaChapa++; if (cruzaChapa <= 2) { var e = UltimaInter.Value; Hosts2(tr, db, chapas[i].d, chapas[j].d); L("    ex. chapa × chapa: " + N(vc) + " mm³, caixa " + N(e.MaxPoint.X - e.MinPoint.X) + " x " + N(e.MaxPoint.Y - e.MinPoint.Y) + " x " + N(e.MaxPoint.Z - e.MinPoint.Z) + " em (" + N(e.MinPoint.X) + "; " + N(e.MinPoint.Y) + "; " + N(e.MinPoint.Z) + ")"); } } }
                    L("  chapa × perfil (sem contar a barra dela): " + cruzaPeca + (cruzaPeca > 0 ? " (pior " + N(pior) + " mm³: " + piorTxt + ")" : ""));
                    L("  chapa × chapa: " + cruzaChapa);
                    tr.Commit();
                }
            }

            // ---------------- 252: pranchas
            L(""); L("PASSO 252 — pranchas do galpão padrão e textos sobrepostos");
            PlotConfig.Load();
            var snap = ModelReader.Snapshot(db);
            var set = SheetPlanner.Plan(snap, "A1");
            var cfg = PlotConfig.Load();
            string device = cfg.ResolveDevice(out bool found);
            List<string> log;
            using (doc.LockDocument()) log = Sheets.Generate(db, set, device, cfg.Ctb, cfg.Views);
            L("  pranchas planejadas: " + set.Pages.Count + (found ? "" : " (impressora PDF não achada: " + device + ")"));
            foreach (var l in log.Take(6)) L("  " + l);
            Sobrepostos(db);
        }

        static void Sobrepostos(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var grupos = new Dictionary<string, int>(); int total = 0;
                var exemplos = new List<string>();
                foreach (ObjectId bid in bt)
                {
                    var btr = (BlockTableRecord)tr.GetObject(bid, OpenMode.ForRead);
                    if (!btr.IsLayout) continue;
                    string nome = btr.IsLayout && btr.LayoutId.IsValid ? ((Layout)tr.GetObject(btr.LayoutId, OpenMode.ForRead)).LayoutName : btr.Name;
                    var txt = new List<(string s, Extents3d e)>();
                    foreach (ObjectId id in btr)
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        string s = e is DBText t ? t.TextString : e is MText m ? m.Text : null;
                        if (s == null || s.Trim().Length == 0) continue;
                        try { txt.Add((s.Trim(), e.GeometricExtents)); } catch { }
                    }
                    for (int i = 0; i < txt.Count; i++)
                        for (int j = i + 1; j < txt.Count; j++)
                        {
                            var a = txt[i].e; var b = txt[j].e;
                            double ox = Math.Min(a.MaxPoint.X, b.MaxPoint.X) - Math.Max(a.MinPoint.X, b.MinPoint.X);
                            double oy = Math.Min(a.MaxPoint.Y, b.MaxPoint.Y) - Math.Max(a.MinPoint.Y, b.MinPoint.Y);
                            double ha = a.MaxPoint.Y - a.MinPoint.Y, hb = b.MaxPoint.Y - b.MinPoint.Y;
                            if (ox <= 0.2 || oy <= 0.25 * Math.Min(ha, hb)) continue;
                            total++;
                            string k = Tipo(txt[i].s) + " × " + Tipo(txt[j].s);
                            grupos[k] = grupos.TryGetValue(k, out int c) ? c + 1 : 1;
                            if (exemplos.Count < 40) exemplos.Add("    " + nome + ": \"" + Curto(txt[i].s) + "\" × \"" + Curto(txt[j].s) + "\"");
                        }
                }
                L("  pares de textos sobrepostos (DBText/MText, sem cotas): " + total);
                foreach (var kv in grupos.OrderByDescending(q => q.Value)) L("    " + kv.Value + "  " + kv.Key);
                L("  exemplos:"); foreach (var e in exemplos) L(e);
                tr.Commit();
            }
        }

        static void Hosts2(Transaction tr, Database db, PartData a, PartData b)
        {
            foreach (var d in new[] { a, b })
            {
                var hs = (d.Hosts ?? "").Split(',');
                string txt = "    " + d.Spec + " [" + d.ConnId + "]";
                foreach (var h in hs)
                {
                    try
                    {
                        var id = db.GetObjectId(false, new Handle(Convert.ToInt64(h, 16)), 0);
                        var g = MemberGeo.Read(tr, id);
                        txt += " | " + g.Profile.Name + " P1(" + N(g.P1.X) + ";" + N(g.P1.Y) + ";" + N(g.P1.Z) + ") P2(" + N(g.P2.X) + ";" + N(g.P2.Y) + ";" + N(g.P2.Z) + ")";
                    }
                    catch { txt += " | ?" + h; }
                }
                L(txt);
            }
        }

        static string Curto(string s) { s = s.Replace("\n", " ").Replace("\r", ""); return s.Length > 40 ? s.Substring(0, 40) + "…" : s; }
        static string Tipo(string s)
        {
            if (s.Contains("E70XX")) return "E70XX";
            if (s.StartsWith("TOPO DO BLOCO") || s.StartsWith("BASE DA PLACA")) return s;
            if (System.Text.RegularExpressions.Regex.IsMatch(s, @"^[±+−-]\d")) return "cota de nível";
            if (System.Text.RegularExpressions.Regex.IsMatch(s, @"^\d+$")) return "número";
            return "texto";
        }
    }
}
