using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

namespace HnZwTeste
{
    /// <summary>
    /// Regressão no ZWCAD: gera cada assistente com os valores iniciais (num desenho limpo), roda a auditoria do modelo e mede,
    /// com sólidos de verdade, chapas que entram em perfis e chapas de ligações diferentes que se cruzam. Só para teste.
    /// </summary>
    public partial class Teste
    {
        [CommandMethod("HN_TESTE_REGRESSAO", CommandFlags.Session)]
        public void Regressao()
        {
            R.Clear();
            string saida = Environment.GetEnvironmentVariable("HN_TESTE_SAIDA") ?? Path.Combine(Path.GetTempPath(), "hn_teste_regressao.txt");
            L("HN_TESTE_REGRESSAO — " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + " — HN_METAL " + typeof(Connections).Assembly.GetName().Version);
            var casos = new List<(string nome, Func<Database, Transaction, (Dictionary<string, int> cont, List<string> probs)> gera)>
            {
                ("Galpão padrão (alma cheia)", (db, tr) => Galpao(db, tr, p => { })),
                ("Galpão em treliça, 2 águas", (db, tr) => Galpao(db, tr, p => p["tipo"] = "Treliça (tesoura)")),
                ("Galpão em arco, banzo inferior reto", (db, tr) => Galpao(db, tr, p => { p["tipo"] = "Treliça (tesoura)"; p["aguas"] = RoofArc.StraightBottom; })),
                ("Galpão em arco, banzos paralelos", (db, tr) => Galpao(db, tr, p => { p["tipo"] = "Treliça (tesoura)"; p["aguas"] = RoofArc.ParallelBottom; })),
                ("Cobertura em treliça (HN_COBERTURA padrão)", (db, tr) => { var b = new CoverBuilder(db, tr, CoverDef.Defaults()); b.Place(Point3d.Origin, Vector3d.YAxis); var pj = DwgStore.LoadProject(db, tr); pj = b.UpdateProject(pj); DwgStore.SaveProject(db, tr, pj); b.Build(); return (b.Count, b.Problems); }),
                ("Mezanino (HN_MEZANINO padrão)", (db, tr) => { var b = new MezzBuilder(db, tr, MezzDef.Defaults(), Point3d.Origin); var pj = DwgStore.LoadProject(db, tr); pj = b.UpdateProject(pj); DwgStore.SaveProject(db, tr, pj); b.Build(); return (b.Count, b.Problems); }),
            };
            foreach (var (nome, gera) in casos)
            {
                var t0 = DateTime.Now;
                try { Caso(nome, gera); }
                catch (System.Exception ex) { L("  EXCEÇÃO: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace); }
                L("  (" + N((DateTime.Now - t0).TotalSeconds) + " s)");
                File.WriteAllText(saida, R.ToString(), Encoding.UTF8);
            }
            File.WriteAllText(saida, R.ToString(), Encoding.UTF8);
            File.WriteAllText(saida + ".fim", "ok");
        }

        static (Dictionary<string, int>, List<string>) Galpao(Database db, Transaction tr, Action<ConnParams> ajuste)
        {
            var p = ShedDef.Defaults(); ajuste(p);
            var b = new ShedBuilder(db, tr, p);
            var pj = DwgStore.LoadProject(db, tr); pj = b.UpdateProject(pj); DwgStore.SaveProject(db, tr, pj);
            b.Build();
            return (b.Count, b.Problems);
        }

        static void Caso(string nome, Func<Database, Transaction, (Dictionary<string, int> cont, List<string> probs)> gera)
        {
            L(""); L("== " + nome);
            var doc = ZwApp.DocumentManager.MdiActiveDocument; var db = doc.Database;
            using (doc.LockDocument())
            {
                // desenho limpo: apaga o modelo e zera os dados do projeto
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    foreach (ObjectId id in ms) { try { tr.GetObject(id, OpenMode.ForWrite).Erase(); } catch { } }
                    DwgStore.EnsureStandardLayers(db, tr);
                    DwgStore.SaveProject(db, tr, new ProjectData());
                    tr.Commit();
                }
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var (cont, probs) = gera(db, tr);
                    try { MarkWriter.Apply(db, tr); } catch (System.Exception exM) { L("  marcas: " + exM.Message); }
                    tr.Commit();
                    L("  " + string.Join(", ", cont.Select(kv => kv.Value + " " + kv.Key)));
                    foreach (var pr in probs) L("  ! " + pr);
                }
                // auditoria do modelo (a mesma do botão Verificar estrutura)
                var issues = AuditRunner.Run(db, out var membros, out _);
                L("  auditoria: " + membros.Count + " perfis, " + issues.Count + " apontamento(s)");
                foreach (var g in issues.GroupBy(i => i.Severity + " — " + i.Title).OrderBy(g => g.Key))
                    L("    " + g.Count() + "× " + g.Key + (g.First().Detail != null ? "  (ex.: " + Curto80(g.First().Detail) + ")" : ""));
                // chapas × perfis e chapas × chapas (de ligações diferentes), com sólidos
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var chapas = Pecas(tr, db).Where(q => q.d.Kind == PartKind.Chapa)
                        .Select(q => (q.id, q.d, ext: ((Entity)tr.GetObject(q.id, OpenMode.ForRead)).GeometricExtents)).ToList();
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    var perfis = new List<(ObjectId id, MemberData m, Extents3d ext)>();
                    foreach (ObjectId id in ms)
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity; MemberData m = null;
                        try { m = e == null ? null : DwgStore.ReadMember(e, tr); } catch { }
                        if (m != null && m.Kind != MemberKind.Barra) perfis.Add((id, m, e.GeometricExtents));
                    }
                    bool Toca(Extents3d a, Extents3d b) => !(a.MinPoint.X > b.MaxPoint.X || b.MinPoint.X > a.MaxPoint.X || a.MinPoint.Y > b.MaxPoint.Y || b.MinPoint.Y > a.MaxPoint.Y || a.MinPoint.Z > b.MaxPoint.Z || b.MinPoint.Z > a.MaxPoint.Z);
                    var porTipo = new Dictionary<string, (int n, double pior)>();
                    var exemplos = new Dictionary<string, List<(string chave, string txt)>>();
                    void Conta(string k, double v, string txt)
                    {
                        porTipo.TryGetValue(k, out var x); porTipo[k] = (x.n + 1, Math.Max(x.pior, v));
                        if (!exemplos.TryGetValue(k, out var lst)) exemplos[k] = lst = new List<(string, string)>();
                        // exemplos de lugares diferentes (Y e Z arredondados a 500 mm)
                        string ch = UltimaInter == null ? "" : Math.Round(UltimaInter.Value.MinPoint.Y / 500) + "|" + Math.Round(UltimaInter.Value.MinPoint.Z / 500);
                        if (lst.Count < 4 && lst.All(q => q.chave != ch)) lst.Add((ch, txt + ": " + N(v) + " mm³" + Onde()));
                    }
                    int nPP = 0, nCC = 0;
                    foreach (var c in chapas)
                        foreach (var m in perfis)
                        {
                            if (!Toca(c.ext, m.ext)) continue;
                            double v = Comum(tr, c.id, m.id);
                            if (v > 1) { nPP++; Conta("chapa de " + (c.d.ConnType ?? "?") + " × " + m.m.Kind, v, c.d.Spec + " × " + m.m.Profile + " " + m.m.Kind + " [" + m.m.Role + "]"); }
                        }
                    for (int i = 0; i < chapas.Count; i++)
                        for (int j = i + 1; j < chapas.Count; j++)
                        {
                            if (chapas[i].d.ConnId == chapas[j].d.ConnId || !Toca(chapas[i].ext, chapas[j].ext)) continue;
                            double v = Comum(tr, chapas[i].id, chapas[j].id);
                            if (v > 1) { nCC++; Conta("chapa × chapa: " + chapas[i].d.ConnType + " / " + chapas[j].d.ConnType, v, chapas[i].d.Spec + " × " + chapas[j].d.Spec); }
                        }
                    L("  sólidos: " + chapas.Count + " chapas, " + perfis.Count + " perfis; chapa × perfil: " + nPP + "; chapa × chapa (ligações diferentes): " + nCC);
                    foreach (var kv in porTipo.OrderByDescending(k => k.Value.n))
                    {
                        L("    " + kv.Value.n + "× " + kv.Key + " (pior " + N(kv.Value.pior) + " mm³)");
                        foreach (var ex in exemplos[kv.Key]) L("        " + ex.txt);
                    }
                    tr.Commit();
                }
            }
        }

        static string Onde()
        {
            if (UltimaInter == null) return "";
            var e = UltimaInter.Value;
            return ", caixa " + N(e.MaxPoint.X - e.MinPoint.X) + " x " + N(e.MaxPoint.Y - e.MinPoint.Y) + " x " + N(e.MaxPoint.Z - e.MinPoint.Z) + " em (" + N(e.MinPoint.X) + "; " + N(e.MinPoint.Y) + "; " + N(e.MinPoint.Z) + ")";
        }

        static string Curto80(string s) { s = (s ?? "").Replace("\n", " ").Replace("\r", ""); return s.Length > 80 ? s.Substring(0, 80) + "…" : s; }
    }
}
