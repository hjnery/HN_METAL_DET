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
            /// <summary>Reconstruir as treliças como peças de fabricação (banzo contínuo, U deitado, L dupla nas abas, folga no nó).</summary>
            public bool RebuildTrusses = true;
            /// <summary>Terças sobre o banzo superior / a viga (o modelo de cálculo traz todas no mesmo eixo).</summary>
            public bool PurlinsOnTop = true;
            /// <summary>Barra comercial dos banzos para a emenda de fábrica (0 = não emendar).</summary>
            public double BarLength = 6000;
            public bool Marks = true;
        }

        /// <summary>Resumo do que foi feito, para testes e para a mensagem ao usuário.</summary>
        public class Result { public int Created, Trusses, TrussBars, PurlinsLifted, ColumnsTrimmed, BeamsLowered, RawBars, Plates, Anchors; public List<string> Log = new List<string>(); }

        public static string Import(Database db, CisModel model, Options opt, out int created)
        {
            var r = ImportEx(db, model, opt);
            created = r.Created;
            return string.Join("\n", r.Log.Take(40));
        }

        public static Result ImportEx(Database db, CisModel model, Options opt)
        {
            var res = new Result();
            var log = res.Log;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                var off = new Vector3d(opt.OffsetX, opt.OffsetY, opt.OffsetZ);
                Point3d Pt(V3 v) => new Point3d(v.X, v.Y, v.Z) + off;
                Vector3d Vc(V3 v) => new Vector3d(v.X, v.Y, v.Z);
                V3 Nd(CisNode n) => new V3(n.X, n.Y, n.Z);
                var done = new HashSet<CisBar>();

                // ---------------------------------------------------------------- 1) treliças reconstruídas
                var chordRuns = new List<Tuple<RecRun, ChordInfo, RecTruss>>();
                if (opt.RebuildTrusses)
                {
                    var trusses = TrussRecognizer.Find(model);
                    int ti = 0;
                    foreach (var t in trusses)
                    {
                        // só com banzo em U/Ue (a solução de nó do HN METAL DET); outros banzos entram como barras simples
                        if (t.Chords.Any(c => !TrussKit.IsChannel(Catalog.Find(c.Profile)))) { log.Add($"Treliça no plano {t.Plane:0}: banzo que não é U/Ue — importada como barras simples."); continue; }
                        ti++;
                        int n0 = res.Created;
                        MemberGeo Add(MemberData md, Point3d a, Point3d b)
                        {
                            if (a.DistanceTo(b) < 10) return null;
                            if (string.IsNullOrEmpty(md.Material)) md.Material = DefaultMaterial(Catalog.Find(md.Profile));
                            try { var id = MemberFactory.Create(db, tr, md, a, b); res.Created++; return MemberGeo.Read(tr, id); }
                            catch (Exception ex) { log.Add($"{md.Role} {md.Profile}: {ex.Message}"); return null; }
                        }
                        var kit = new TrussKit(db, tr, Vc(t.N), Add) { Group = "TR" + ti, BarLength = opt.BarLength };
                        // aço do cálculo: a peça reconstruída herda o material da barra importada (T-18), com a mesma regra das barras simples
                        string Aco(string material, string perfil)
                        {
                            var pr0 = Catalog.Find(perfil);
                            if (string.IsNullOrEmpty(material) || Catalog.FindMaterial(material) == null || pr0 == null) return null;
                            return pr0.Shape == ShapeKind.BR && material.Contains("A572") ? null : material;
                        }
                        V3 mid = new V3(0, 0, 0); int nm = 0;
                        foreach (var w in t.Monts.Concat(t.Diags)) { mid = mid + (Nd(w.N1) + Nd(w.N2)) * 0.5; nm++; }
                        mid = mid * (1.0 / Math.Max(1, nm));
                        var infos = new List<Tuple<RecRun, ChordInfo>>();
                        foreach (var c in t.Chords)
                        {
                            V3 d = (c.B - c.A).Unit, toMid = mid - (c.A + c.B) * 0.5;
                            V3 inw = (toMid - d * toMid.Dot(d)).Unit;
                            kit.MaterialOverride = Aco(c.Bars.Select(x => x.Material).FirstOrDefault(m => !string.IsNullOrEmpty(m)), c.Profile);
                            var ci = kit.Chord(c.Profile, Pt(c.A), Pt(c.B), Vc(inw), c.Role, c.Role == Roles.BanzoSup ? "Banzos superiores" : "Banzos inferiores");
                            if (ci != null) { infos.Add(Tuple.Create(c, ci)); chordRuns.Add(Tuple.Create(c, ci, t)); }
                        }
                        double Seg(V3 p, V3 a, V3 b) { V3 d = b - a; double l2 = d.Dot(d); double u = l2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, (p - a).Dot(d) / l2)); return p.Dist(a + d * u); }
                        ChordInfo ChordAt(V3 p, out RecRun run)
                        {
                            run = null; ChordInfo best = null; double bd = 45;
                            foreach (var x in infos) { double dd = Seg(p, x.Item1.A, x.Item1.B); if (dd < bd) { bd = dd; best = x.Item2; run = x.Item1; } }
                            return best;
                        }
                        // nó de trabalho: onde o eixo da barra de alma cruza o EIXO do banzo. No modelo de cálculo o nó pode
                        // estar fora dele (banzo desenhado deslocado do nó): sem isso a folga do nó sai errada.
                        V3 OnChord(V3 p, V3 other, RecRun run)
                        {
                            if (run == null) return p;
                            V3 w = (other - p).Unit, d = (run.B - run.A).Unit, r0 = p - run.A;
                            double a11 = w.Dot(w), a12 = -w.Dot(d), a22 = d.Dot(d), b1 = -r0.Dot(w), b2 = r0.Dot(d);
                            double det = a11 * a22 - a12 * a12;
                            if (Math.Abs(det) < 1e-6) return p;
                            double sw = (b1 * a22 - a12 * b2) / det;
                            return Math.Abs(sw) > 120 ? p : p + w * sw;
                        }
                        // montantes: fechamento (perfil de banzo na ponta da treliça) ou montante comum
                        var postAt = new List<Tuple<V3, double>>();           // nó → largura a vencer pela diagonal
                        foreach (var mb in t.Monts)
                        {
                            V3 a = Nd(mb.N1), b = Nd(mb.N2);
                            if (a.Z > b.Z) { var x = a; a = b; b = x; }
                            var ca = ChordAt(a, out var ra); var cb = ChordAt(b, out var rb);
                            { V3 a2 = OnChord(a, b, ra), b2 = OnChord(b, a, rb); a = a2; b = b2; }
                            string prof = mb.Section?.Mapped;
                            var pr = Catalog.Find(prof);
                            if (ca == null || cb == null || pr == null) continue;
                            kit.MaterialOverride = Aco(mb.Material, prof);
                            double s = a.Dot(t.Along);
                            bool chordLike = pr.Shape == ShapeKind.U || pr.Shape == ShapeKind.UD;
                            // fechamento = o montante mais de fora de cada ponta (os banzos podem passar dele até a chapa de apoio)
                            double w0 = t.Monts.Concat(t.Diags).Min(w => Math.Min(Nd(w.N1).Dot(t.Along), Nd(w.N2).Dot(t.Along)));
                            double w1 = t.Monts.Concat(t.Diags).Max(w => Math.Max(Nd(w.N1).Dot(t.Along), Nd(w.N2).Dot(t.Along)));
                            bool atStart = Math.Abs(s - w0) < 30, atEnd = atStart || Math.Abs(s - w1) < 30;
                            double wFull = TrussKit.WidthInPlane(pr);
                            if (chordLike && atEnd)
                            {
                                V3 inw = t.Along * (atStart ? 1 : -1);
                                // modelo de malha: o eixo lido é o centro do perfil; o fechamento é criado pela face de fora
                                V3 shift = model.Source.Contains("DXF") ? inw * (-wFull / 2) : new V3(0, 0, 0);
                                var post = kit.EndPost(prof, Pt(a + shift), ca, Pt(b + shift), cb, Vc(inw), Roles.Montante, "Fechamentos de extremidade da treliça");
                                if (post != null) { postAt.Add(Tuple.Create(a + shift, wFull)); postAt.Add(Tuple.Create(b + shift, wFull)); done.Add(mb); continue; }
                            }
                            var made = kit.Web(prof, Pt(a), ca, Pt(b), cb, Roles.Montante, chordLike ? "Montantes sobre os apoios" : "Montantes");
                            if (made.Count > 0) { postAt.Add(Tuple.Create(a, wFull / 2)); postAt.Add(Tuple.Create(b, wFull / 2)); done.Add(mb); }
                        }
                        // montante do nó: o mais próximo, até 120 mm (em modelo de malha o eixo desenhado da cantoneira não passa pelo nó)
                        double MontAt(V3 p, out V3 at) { double w = 0, bd = 120; at = p; foreach (var x in postAt) { double dd = x.Item1.Dist(p); if (dd < bd) { bd = dd; w = x.Item2; at = x.Item1; } } return w; }
                        foreach (var dg in t.Diags)
                        {
                            V3 a = Nd(dg.N1), b = Nd(dg.N2);
                            var ca = ChordAt(a, out var ra); var cb = ChordAt(b, out var rb);
                            { V3 a2 = OnChord(a, b, ra), b2 = OnChord(b, a, rb); a = a2; b = b2; }
                            string prof = dg.Section?.Mapped;
                            if (ca == null || cb == null || Catalog.Find(prof) == null) continue;
                            // a folga é medida a partir do eixo do montante daquele nó: a diagonal parte de lá
                            double ma = MontAt(a, out V3 pa), mb2 = MontAt(b, out V3 pb);
                            V3 da = ra != null ? (ra.B - ra.A).Unit : new V3(0, 0, 0), dbv = rb != null ? (rb.B - rb.A).Unit : new V3(0, 0, 0);
                            if (ma > 0) a = a + da * (pa - a).Dot(da);
                            if (mb2 > 0) b = b + dbv * (pb - b).Dot(dbv);
                            kit.MaterialOverride = Aco(dg.Material, prof);
                            Point3d na = Pt(a), nb = Pt(b);
                            kit.DiagonalNodes(prof, ref na, ca, ma, ref nb, cb, mb2);
                            if (kit.Web(prof, na, ca, nb, cb, Roles.Diagonal, "Diagonais").Count > 0) done.Add(dg);
                        }
                        // emendas de fábrica dos banzos (desencontradas: inferior conta pela outra ponta)
                        if (opt.BarLength > 0)
                            foreach (var x in infos)
                            {
                                var nodes = t.Monts.Concat(t.Diags).SelectMany(w => new[] { Nd(w.N1), Nd(w.N2) }).Where(q => Seg(q, x.Item1.A, x.Item1.B) < 45).Select(Pt).ToList();
                                kit.SpliceChord(x.Item2, nodes, x.Item1.Role == Roles.BanzoInf);
                            }
                        foreach (var c in t.Chords) foreach (var cbar in c.Bars) done.Add(cbar);
                        foreach (var w in kit.Warnings.Distinct()) if (!log.Contains("TR: " + w)) log.Add("TR: " + w);
                        res.Trusses++; res.TrussBars += res.Created - n0;
                    }
                    if (res.Trusses > 0)
                        log.Add($"{res.Trusses} treliça(s) reconstruída(s) para fabricação: banzos contínuos em U deitado (abas para dentro), diagonais e montantes entre as abas (cantoneira dupla ou Ue), folga no nó, presilhas e emendas.");
                }

                // ---------------------------------------------------------------- 2) demais barras
                // apoio de uma terça: o banzo superior reconstruído ou uma viga inclinada/horizontal que passa pelo nó
                bool Support(V3 p, V3 purlinDir, out V3 up, out double half)
                {
                    up = new V3(0, 0, 1); half = 0;
                    double Seg(V3 q, V3 a, V3 b) { V3 d = b - a; double l2 = d.Dot(d); double u = l2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, (q - a).Dot(d) / l2)); return q.Dist(a + d * u); }
                    foreach (var x in chordRuns.Where(c => c.Item1.Role == Roles.BanzoSup))
                        if (Seg(p, x.Item1.A, x.Item1.B) < 60)
                        {
                            V3 d = (x.Item1.B - x.Item1.A).Unit; up = x.Item3.N.Cross(d).Unit; if (up.Z < 0) up = up * -1;
                            half = TrussKit.ChordDepthInPlane(Catalog.Find(x.Item1.Profile)) / 2; return true;
                        }
                    foreach (var o in model.Bars.Where(o => (o.Role == Roles.Viga || o.Role == Roles.BanzoSup) && !done.Contains(o)))
                    {
                        V3 a = Nd(o.N1), b = Nd(o.N2); V3 d = (b - a).Unit;
                        if (Math.Abs(d.Dot(purlinDir)) > 0.3 || Math.Abs(d.Z) > 0.7 || Seg(p, a, b) > 60) continue;
                        V3 side = new V3(0, 0, 1).Cross(d).Unit; up = d.Cross(side).Unit; if (up.Z < 0) up = up * -1;
                        half = (Catalog.Find(o.Section?.Mapped)?.D ?? 0) / 2; return half > 0;
                    }
                    return false;
                }
                foreach (var b in model.Bars)
                {
                    if (done.Contains(b)) continue;
                    string prof = b.Section?.Mapped;
                    if (string.IsNullOrEmpty(prof) || Catalog.Find(prof) == null) { log.Add($"Barra {b.Name}: seção \"{b.Section?.Name}\" sem perfil HN — pulada."); continue; }
                    V3 v1 = Nd(b.N1), v2 = Nd(b.N2);
                    var pr = Catalog.Find(prof);
                    double rotBase = b.RotationDeg;
                    bool vertical = Math.Abs((v2 - v1).Unit.Z) > 0.99;
                    if (vertical && v1.Z > v2.Z) { var t0 = v1; v1 = v2; v2 = t0; }
                    Vector3d? wantX = null;

                    // terça / longarina de cobertura: sobe para cima do apoio e gira com a água
                    if (opt.PurlinsOnTop && b.Role == Roles.Terca && !vertical)
                    {
                        V3 d = (v2 - v1).Unit;
                        bool s1 = Support(v1, d, out V3 up1, out double h1), s2 = Support(v2, d, out V3 up2, out double h2);
                        if (s1 || s2)
                        {
                            V3 up = s1 ? up1 : up2; double half = s1 ? h1 : h2;
                            double lift = half + pr.D / 2;
                            v1 = v1 + up * lift; v2 = v2 + up * lift;
                            wantX = Vc(up).CrossProduct(Vc(d));               // Y da seção (alma) = normal da água
                            res.PurlinsLifted++;
                        }
                    }
                    // pilar que morre no banzo inferior de uma treliça reconstruída: para na face de baixo do banzo
                    if (vertical && (b.Role == Roles.Pilar || b.Role == Roles.PilarOitao))
                    {
                        foreach (var x in chordRuns.Where(c => c.Item1.Role == Roles.BanzoInf))
                        {
                            V3 d = x.Item1.B - x.Item1.A; double l2 = d.Dot(d);
                            double u = Math.Max(0, Math.Min(1, (v2 - x.Item1.A).Dot(d) / l2));
                            if (v2.Dist(x.Item1.A + d * u) > 45) continue;
                            v2 = new V3(v2.X, v2.Y, v2.Z - TrussKit.ChordDepthInPlane(Catalog.Find(x.Item1.Profile)) / 2);
                            res.ColumnsTrimmed++; break;
                        }
                        // alma do pilar no plano do pórtico (direção do vão); pilar de oitão a 90°
                        bool webAlongY = model.SpanAlongY ^ (b.Role == Roles.PilarOitao);
                        if (Math.Abs(rotBase) < 0.01 && pr.Shape != ShapeKind.TR && pr.Shape != ShapeKind.TC) rotBase = webAlongY ? 0 : 90;
                    }
                    // viga de travamento que chega no nó do banzo inferior (topo do pilar): desce para baixo do banzo,
                    // com o topo na cota do topo do pilar
                    if (!vertical && b.Role == Roles.Viga && Math.Abs((v2 - v1).Unit.Z) < 0.05)
                    {
                        double drop = 0;
                        foreach (var x in chordRuns.Where(c => c.Item1.Role == Roles.BanzoInf))
                        {
                            V3 d = x.Item1.B - x.Item1.A; double l2 = d.Dot(d);
                            if (Math.Abs((v2 - v1).Unit.Dot(d.Unit)) > 0.3) continue;      // paralela ao banzo: não é travamento
                            foreach (var q in new[] { v1, v2 })
                            {
                                double u = Math.Max(0, Math.Min(1, (q - x.Item1.A).Dot(d) / l2));
                                if (q.Dist(x.Item1.A + d * u) < 45) drop = Math.Max(drop, TrussKit.ChordDepthInPlane(Catalog.Find(x.Item1.Profile)) / 2 + pr.D / 2);
                            }
                        }
                        if (drop > 0) { v1 = new V3(v1.X, v1.Y, v1.Z - drop); v2 = new V3(v2.X, v2.Y, v2.Z - drop); res.BeamsLowered++; }
                    }
                    var p1 = Pt(v1); var p2 = Pt(v2);
                    var dir = (p2 - p1).GetNormal();
                    MemberKind kind = vertical && b.Role != Roles.Montante ? MemberKind.Pilar
                        : (pr.Shape == ShapeKind.BR || pr.Shape == ShapeKind.L || pr.Shape == ShapeKind.FB) ? MemberKind.Barra : MemberKind.Viga;
                    string mat = string.IsNullOrEmpty(b.Material) || Catalog.FindMaterial(b.Material) == null ? DefaultMaterial(pr) : b.Material;
                    if (pr.Shape == ShapeKind.BR && mat.Contains("A572")) mat = DefaultMaterial(pr);
                    if (wantX.HasValue) rotBase = TrussKit.RotationFor(p1, p2, wantX.Value);
                    // perfil duplo (2xL) fora de treliça reconhecida: duas peças, costas com costas
                    int n = Math.Max(1, b.Multiple);
                    for (int i = 0; i < n; i++)
                    {
                        var q1 = p1; var q2 = p2; double rot = rotBase;
                        if (n == 2)
                        {
                            Vector3d z = (q2 - q1).GetNormal();
                            Vector3d up = Math.Abs(z.DotProduct(Vector3d.ZAxis)) > 0.999 ? Vector3d.YAxis : (Vector3d.ZAxis - z * z.DotProduct(Vector3d.ZAxis)).GetNormal();
                            Vector3d side = up.CrossProduct(z).GetNormal();
                            double d = b.Gap / 2 + pr.Bf / 2;
                            var mv = side * (i == 0 ? d : -d);
                            q1 += mv; q2 += mv;
                            if (i == 1) rot += 90;
                        }
                        var m = new MemberData
                        {
                            Kind = kind, Profile = prof, Justify = Justify.Centro, RotationDeg = rot, Material = mat,
                            Role = b.Role ?? "", Note = "Cype3D " + b.Name + (n == 2 ? (i == 0 ? " (a)" : " (b)") : "")
                        };
                        try { MemberFactory.Create(db, tr, m, q1, q2); res.Created++; res.RawBars++; }
                        catch (Exception ex) { log.Add($"Barra {b.Name}: {ex.Message}"); }
                    }
                }
                // padrão HN: terça dupla na cumeeira. O cálculo costuma trazer uma só, no nó da cumeeira.
                bool AtRidge(V3 q) => chordRuns.Where(c => c.Item1.Role == Roles.BanzoSup && (c.Item1.A.Dist(q) < 30 || c.Item1.B.Dist(q) < 30))
                                               .GroupBy(c => c.Item3).Any(g => g.Count() >= 2);          // duas águas da MESMA treliça no nó
                int ridge = model.Bars.Count(b => b.Role == Roles.Terca && (AtRidge(Nd(b.N1)) || AtRidge(Nd(b.N2))));
                if (ridge > 0) log.Add($"{ridge} terça(s) exatamente na cumeeira (uma só, como no cálculo). O padrão HN é terça dupla na cumeeira: troque por duas, uma de cada lado.");
                if (res.PurlinsLifted > 0) log.Add($"{res.PurlinsLifted} terça(s) posicionada(s) sobre o banzo/viga, com a alma perpendicular à água.");
                if (res.ColumnsTrimmed > 0) log.Add($"{res.ColumnsTrimmed} pilar(es) cortado(s) na face de baixo do banzo inferior (falta a chapa de topo: HN_CHAPATOPO).");
                if (res.BeamsLowered > 0) log.Add($"{res.BeamsLowered} viga(s) de travamento rebaixada(s) para baixo do banzo inferior (topo na cota do topo do pilar).");
                int webLeft = model.Bars.Count(b => !done.Contains(b) && (b.Role == Roles.Diagonal || b.Role == Roles.Montante || b.Role == Roles.BanzoSup || b.Role == Roles.BanzoInf));
                if (webLeft > 0) log.Add($"{webLeft} barra(s) de treliça ficaram como barra simples no eixo (não liguei a um banzo): confira.");

                // ---------------------------------------------------------------- 3) ligações de apoio do cálculo
                var foraCat = new HashSet<string>(); bool cruza = false; var espTroca = new HashSet<string>();
                foreach (var pl in model.Plates)
                {
                    try
                    {
                        string id = Connections.NewId();
                        bool lateral = Math.Abs(pl.Normal.Z) < 0.5;
                        string type = lateral ? "APOIO_LATERAL" : "APOIO_TRELICA";
                        double t = Catalog.CommercialThickness(pl.T);
                        if (Math.Abs(t - pl.T) > 0.3 && espTroca.Add($"{pl.T:0.#}")) log.Add($"Chapa de ancoragem de {pl.T:0.#} mm no CYPE: adotada a espessura comercial {t:0.##} mm (igual ou acima da calculada).");
                        // face do lado do concreto e eixos da chapa (z local = do concreto para o aço)
                        V3 n = pl.Normal.Unit, u = pl.U, v = n.Cross(u).Unit;
                        V3 back = pl.Center - n * (pl.T / 2);
                        var holes = pl.Anchors.Select(a => Tuple.Create(new P2((a.At - back).Dot(u) + pl.W / 2, (a.At - back).Dot(v) + pl.H / 2), a.D + 1.5)).ToList();
                        var pd = new PartData
                        {
                            Kind = PartKind.Chapa, ConnId = id, ConnType = type, Material = "ASTM A36", Thickness = t,
                            Spec = $"Chapa de ancoragem CH {t:0.##} x {pl.W:0} x {pl.H:0} (do cálculo, CYPE 3D)", Group = $"CH {t:0.##}", AreaMm2 = pl.W * pl.H
                        };
                        pd.WeightKg = pd.AreaMm2 * t * 7.85e-6;
                        PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(0, 0, pl.W, pl.H), t, holes), PartFactory.FrameOf(Pt(back - u * (pl.W / 2) - v * (pl.H / 2)), Vc(u), Vc(v)));
                        res.Plates++;
                        foreach (var a in pl.Anchors)
                        {
                            // bitola do cálculo: a do catálogo se bater (±1 mm); senão a comercial em polegada mais próxima, sem engrossar nem afinar
                            var spec = Catalog.Anchors.OrderBy(x => Math.Abs(x.D - a.D)).FirstOrDefault();
                            if (spec == null || Math.Abs(spec.D - a.D) > 1.0)
                            {
                                int n8 = Math.Max(2, (int)Math.Round(a.D / 3.175));
                                double dc = n8 * 3.175; int num = n8, den = 8; while (num % 2 == 0 && den > 1) { num /= 2; den /= 2; }
                                string nm = (den == 1 ? num.ToString() : (num > den ? (num / den) + " " + (num % den) + "/" + den : num + "/" + den)) + "\"";
                                spec = new AnchorSpec { Name = nm, Inch = nm.TrimEnd('"'), D = dc, HoleInPlate = dc + 1.5, WasherSide = 40, WasherT = 6.3, Thread = 75, MinEmbed = 12 * dc };
                                if (foraCat.Add(nm)) log.Add($"Chumbador Ø {nm} do cálculo não está no catálogo de chumbadores (catalogo\\fixacao\\chumbadores.csv): mantida a bitola do CYPE.");
                            }
                            string kind = a.Hook ? "L" : "Reto";
                            Vector3d hook = a.Hook ? Vc(a.HookDir) : Vc(u);
                            Connections.InsertAnchor(db, tr, id, type, spec, Math.Round(a.Length), kind, Pt(a.At), Vc(n * -1), hook, t + spec.D + 12, a.Hook ? Math.Round(a.Leg) : 0);
                            res.Anchors++;
                        }
                        // ganchos de um mesmo chumbador que se cruzam (dobras viradas uma para a outra na mesma linha)
                        var hk = pl.Anchors.Where(a => a.Hook).ToList();
                        for (int i = 0; i < hk.Count && !cruza; i++) for (int j = i + 1; j < hk.Count; j++)
                        {
                            V3 dd = hk[j].At - hk[i].At; double along = dd.Dot(hk[i].HookDir), dist = dd.Len;
                            if (hk[i].HookDir.Dot(hk[j].HookDir) < -0.9 && along > 0 && Math.Abs(dist - along) < hk[i].D && hk[i].Leg + hk[j].Leg > dist - hk[i].D) { cruza = true; break; }
                        }
                    }
                    catch (Exception ex) { log.Add("Chapa de ancoragem: " + ex.Message); }
                }
                if (cruza) log.Add("ATENÇÃO: no modelo do CYPE os ganchos dos chumbadores de uma mesma chapa apontam um para o outro e se cruzam (pernas somadas maiores que a distância entre eles). Trazidos como estão; gire os ganchos ou confirme com o calculista antes de fabricar.");
                if (res.Plates > 0) log.Add($"{res.Plates} chapa(s) de ancoragem e {res.Anchors} chumbador(es) trazidos do cálculo, na posição e com as medidas do CYPE 3D.");

                if (opt.Marks) { try { int nm = MarkWriter.Apply(db, tr); log.Add($"{nm} peças marcadas (BS, BI, MT, DG, P, V, T…)."); } catch (Exception ex) { log.Add("Marcas não gravadas: " + ex.Message); } }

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
            log.Insert(0, $"{res.Created} peças criadas a partir de {model.Bars.Count} barras do modelo.");
            return res;
        }

        static string DefaultMaterial(Profile p) =>
            p.Shape == ShapeKind.UE || p.Shape == ShapeKind.UD ? "ZAR 345 (NBR 7008)" :
            p.Shape == ShapeKind.BR ? "SAE 1020" :
            p.Shape == ShapeKind.TR || p.Shape == ShapeKind.TC ? "ASTM A500 Gr.B" :
            p.Shape == ShapeKind.L || p.Shape == ShapeKind.U ? "ASTM A36" : "ASTM A572 Gr.50";

        /// <summary>Eixos pelas posições dos pilares (coordenadas repetidas) e níveis pelas cotas dos nós.</summary>
        static void InferGrid(CisModel model, Options opt, ProjectData proj, List<string> log)
        {
            // montante de treliça é vertical mas não é pilar: sem isto saía um eixo em cada nó da treliça (T-19)
            var deTrelica = new HashSet<CisBar>();
            try { foreach (var t in TrussRecognizer.Find(model)) foreach (var w in t.Monts.Concat(t.Diags)) deTrelica.Add(w); } catch { }
            bool Alma(CisBar b) => deTrelica.Contains(b) || b.Role == Roles.Montante || b.Role == Roles.Diagonal;
            var cols = model.Bars.Where(b => Math.Abs(b.N1.X - b.N2.X) < 1 && Math.Abs(b.N1.Y - b.N2.Y) < 1 && !Alma(b)).ToList();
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
