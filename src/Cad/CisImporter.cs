using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>
    /// Cria no desenho a estrutura lida do Cype3D (CIS/2): cada barra vira peça do HN METAL DET
    /// no eixo analítico (alinhamento Centro). A auditoria depois sugere as posições físicas
    /// (terças sobre as vigas etc.), as ligações e os travamentos que faltam.
    /// </summary>
    public static class CisImporter
    {
        public class Options
        {
            public bool CreateGrid = true;
            public double OffsetX, OffsetY, OffsetZ;
        }

        public static string Import(Database db, CisModel model, Options opt, out int created)
        {
            created = 0;
            var log = new List<string>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                var off = new Vector3d(opt.OffsetX, opt.OffsetY, opt.OffsetZ);
                foreach (var b in model.Bars)
                {
                    string prof = b.Section?.Mapped;
                    if (string.IsNullOrEmpty(prof) || Catalog.Find(prof) == null) { log.Add($"Barra {b.Name}: seção \"{b.Section?.Name}\" sem perfil HN — pulada."); continue; }
                    var p1 = new Point3d(b.N1.X, b.N1.Y, b.N1.Z) + off;
                    var p2 = new Point3d(b.N2.X, b.N2.Y, b.N2.Z) + off;
                    var dir = (p2 - p1).GetNormal();
                    var pr = Catalog.Find(prof);
                    MemberKind kind = Math.Abs(dir.Z) > 0.99 && b.Role != Roles.Montante ? MemberKind.Pilar
                        : (pr.Shape == ShapeKind.BR || pr.Shape == ShapeKind.L || pr.Shape == ShapeKind.FB) ? MemberKind.Barra : MemberKind.Viga;
                    if (Math.Abs(dir.Z) > 0.99 && p1.Z > p2.Z) { var t = p1; p1 = p2; p2 = t; }
                    string mat = string.IsNullOrEmpty(b.Material) || Catalog.FindMaterial(b.Material) == null ? DefaultMaterial(pr) : b.Material;
                    if (pr.Shape == ShapeKind.BR && mat.Contains("A572")) mat = DefaultMaterial(pr);
                    // perfil duplo (2xL): duas peças, costas com costas, afastadas da chapa/banzo que passa entre elas
                    int n = Math.Max(1, b.Multiple);
                    for (int i = 0; i < n; i++)
                    {
                        var q1 = p1; var q2 = p2; double rot = b.RotationDeg;
                        if (n == 2)
                        {
                            Vector3d z = (q2 - q1).GetNormal();
                            Vector3d up = Math.Abs(z.DotProduct(Vector3d.ZAxis)) > 0.999 ? Vector3d.YAxis : (Vector3d.ZAxis - z * z.DotProduct(Vector3d.ZAxis)).GetNormal();
                            Vector3d side = up.CrossProduct(z).GetNormal();              // mesmo eixo X local do MemberFactory.Frame
                            double d = b.Gap / 2 + pr.Bf / 2;
                            var mv = side * (i == 0 ? d : -d);
                            q1 += mv; q2 += mv;
                            if (i == 1) rot += 90;                                       // cantoneira de abas iguais: girar 90° espelha
                        }
                        var m = new MemberData
                        {
                            Kind = kind, Profile = prof, Justify = Justify.Centro, RotationDeg = rot, Material = mat,
                            Role = b.Role ?? "", Note = "Cype3D " + b.Name + (n == 2 ? (i == 0 ? " (a)" : " (b)") : "")
                        };
                        try { MemberFactory.Create(db, tr, m, q1, q2); created++; }
                        catch (Exception ex) { log.Add($"Barra {b.Name}: {ex.Message}"); }
                    }
                }

                if (opt.CreateGrid)
                {
                    var proj = DwgStore.LoadProject(db, tr);
                    InferGrid(model, opt, proj, log);
                    if (model.Reactions.Count > 0)
                    {
                        proj.Reactions = model.Reactions.Select(r => new SupportReaction { Node = r.Node, Combo = r.Combo, Min = r.Min, Max = r.Max, X = r.X + opt.OffsetX, Y = r.Y + opt.OffsetY, Z = r.Z + opt.OffsetZ }).ToList();
                        log.Add($"{proj.Reactions.Count} reações de apoio guardadas no projeto (saem em HN_LEGENDAS › Notas).");
                    }
                    DwgStore.SaveProject(db, tr, proj);
                    GridDrawer.Redraw(db, tr, proj);
                }
                tr.Commit();
            }
            log.Insert(0, $"{created} peças criadas a partir de {model.Bars.Count} barras do modelo.");
            return string.Join("\n", log.Take(40));
        }

        static string DefaultMaterial(Profile p) =>
            p.Shape == ShapeKind.UE || p.Shape == ShapeKind.UD ? "ZAR 345 (NBR 7008)" :
            p.Shape == ShapeKind.BR ? "SAE 1020" :
            p.Shape == ShapeKind.TR || p.Shape == ShapeKind.TC ? "ASTM A500 Gr.B" :
            p.Shape == ShapeKind.L || p.Shape == ShapeKind.U ? "ASTM A36" : "ASTM A572 Gr.50";

        /// <summary>Eixos pelas posições dos pilares (coordenadas repetidas) e níveis pelas cotas dos nós.</summary>
        static void InferGrid(CisModel model, Options opt, ProjectData proj, List<string> log)
        {
            var cols = model.Bars.Where(b => Math.Abs(b.N1.X - b.N2.X) < 1 && Math.Abs(b.N1.Y - b.N2.Y) < 1).ToList();
            if (cols.Count < 2) { log.Add("Poucos pilares para deduzir os eixos."); return; }
            List<double> Cluster(IEnumerable<double> vals)
            {
                var sorted = vals.OrderBy(v => v).ToList();
                var res = new List<double>();
                foreach (var v in sorted) if (res.Count == 0 || v - res.Last() > 50) res.Add(v);
                return res;
            }
            var xs = Cluster(cols.Select(c => c.N1.X + opt.OffsetX));
            var ys = Cluster(cols.Select(c => c.N1.Y + opt.OffsetY));
            string Spacing(List<double> v) => string.Join(" ", v.Zip(v.Skip(1), (a, b) => Math.Round(b - a).ToString(CultureInfo.InvariantCulture)));
            proj.Grid = new AxisGrid
            {
                OriginX = xs.First(), OriginY = ys.First(),
                SpacingX = xs.Count > 1 ? Spacing(xs) : "", SpacingY = ys.Count > 1 ? Spacing(ys) : "",
                FirstLabelX = "1", FirstLabelY = "A"
            };
            string err = proj.Grid.Rebuild();
            if (err != null) log.Add("Eixos: " + err);
            else log.Add($"Eixos deduzidos: {proj.Grid.AxesX.Count} numerados × {proj.Grid.AxesY.Count} com letra.");

            // níveis: base dos pilares, topo dos pilares e cota mais alta
            var zs = Cluster(model.Nodes.Select(n => n.Z + opt.OffsetZ));
            double zb = cols.Min(c => Math.Min(c.N1.Z, c.N2.Z)) + opt.OffsetZ;
            double zt = cols.Max(c => Math.Max(c.N1.Z, c.N2.Z)) + opt.OffsetZ;
            double zmax = zs.Count > 0 ? zs.Max() : zt;
            var lv = new List<Level> { new Level { Name = "Base", Elevation = Math.Round(zb) } };
            if (zt - zb > 100) lv.Add(new Level { Name = "Topo dos pilares", Elevation = Math.Round(zt) });
            if (zmax - zt > 100) lv.Add(new Level { Name = "Cumeeira", Elevation = Math.Round(zmax) });
            // níveis intermediários com muitos nós (mezaninos)
            foreach (var z in zs.Where(z => z - zb > 1500 && zt - z > 1500))
                if (model.Nodes.Count(n => Math.Abs(n.Z + opt.OffsetZ - z) < 50) >= 4)
                    lv.Add(new Level { Name = $"Nível {z / 1000:0.00}", Elevation = Math.Round(z) });
            proj.Levels = lv.OrderBy(l => l.Elevation).ToList();
        }
    }
}
