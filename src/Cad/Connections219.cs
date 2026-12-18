using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>2.19 (sugestões do dono): gusset "Nas peças" (chapa de nó, sem mexer no comprimento das barras).</summary>
    public static partial class Connections
    {
        /// <summary>Casco convexo (sentido anti-horário) de pontos 2D.</summary>
        public static List<P2> Hull(IEnumerable<P2> pts)
        {
            var p = pts.OrderBy(q => q.X).ThenBy(q => q.Y).ToList();
            if (p.Count < 3) return p;
            double Cr(P2 o, P2 a, P2 b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
            var h = new List<P2>();
            foreach (var q in p) { while (h.Count >= 2 && Cr(h[h.Count - 2], h[h.Count - 1], q) <= 1e-9) h.RemoveAt(h.Count - 1); h.Add(q); }
            int lower = h.Count + 1;
            for (int i = p.Count - 2; i >= 0; i--) { var q = p[i]; while (h.Count >= lower && Cr(h[h.Count - 2], h[h.Count - 1], q) <= 1e-9) h.RemoveAt(h.Count - 1); h.Add(q); }
            h.RemoveAt(h.Count - 1);
            return h;
        }

        static double PolyArea(IList<P2> o)
        {
            double a = 0;
            for (int i = 0; i < o.Count; i++) { var p = o[i]; var q = o[(i + 1) % o.Count]; a += p.X * q.Y - q.X * p.Y; }
            return Math.Abs(a) / 2;
        }

        /// <summary>Vão livre entre os dois perfis de um composto costas com costas (0 se não for esse tipo).</summary>
        public static double CompGap(Profile pr)
        {
            if (pr == null || pr.Shape != ShapeKind.COMP || pr.BaseProfile == null) return 0;
            if (!(pr.Name ?? "").StartsWith("2CC")) return 0;
            return Math.Max(0, pr.Bf - 2 * pr.BaseProfile.Bf);
        }

        /// <summary>
        /// Gusset "Nas peças": uma chapa soldada no apoio (banzo, viga ou pilar) que pega as pontas das barras do nó como elas estão.
        /// Nenhuma barra muda de comprimento. Em perfil composto costas com costas: uma chapa no centro quando o vão entre os
        /// perfis é pelo menos a espessura da chapa; senão, duas chapas por fora (ou o que o campo "comp2" mandar).
        /// </summary>
        public static List<CheckItem> GussetNode(Database db, Transaction tr, IList<MemberGeo> bars, IList<int> ends, MemberGeo sup, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.Gusset;
            var checks = ConnectionDefs.Get(T).Check(p);
            if (bars == null || bars.Count == 0 || sup?.Profile == null || bars.Any(x => x.Profile == null)) return checks;
            bool welded = (p["var"] ?? "").Contains("soldada");
            var b = Catalog.FindBolt(p["paraf"]);
            if (!welded && b == null) return checks;
            double t = p.Num("t");
            int n = welded ? 0 : Math.Max(1, p.Int("n", 2));
            double s = p.Num("s"), e = p.Num("e"), lw = p.Num("lsolda", 60);
            double borda = Math.Max(e, 20);
            double grip = welded ? lw : 2 * e + (n - 1) * s;

            var dirIn = new List<Vector3d>(); var E = new List<Point3d>();
            for (int i = 0; i < bars.Count; i++) { dirIn.Add(ends[i] == 0 ? bars[i].Z : -bars[i].Z); E.Add(ends[i] == 0 ? bars[i].P1 : bars[i].P2); }

            // normal da chapa: no composto, a direção que atravessa o vão; senão, a normal do plano apoio × barra
            var comp = bars.FirstOrDefault(x => x.Profile.Shape == ShapeKind.COMP);
            Vector3d e2 = comp != null ? comp.X : sup.Z.CrossProduct(dirIn[0]);
            e2 = e2 - sup.Z * e2.DotProduct(sup.Z);
            if (e2.Length < 0.05) { checks.Add(new CheckItem(CheckLevel.Erro, "Barra alinhada com o eixo do apoio: não há plano para a chapa.") { Block = true }); return checks; }
            e2 = e2.GetNormal();
            Vector3d ex = sup.Z, nf = e2.CrossProduct(ex).GetNormal();
            if (dirIn.Sum(d => d.DotProduct(nf)) < 0) { nf = -nf; e2 = -e2; }          // nf aponta do apoio para as barras; ex × nf = e2

            // face do apoio voltada para as barras
            var Em = new Point3d(E.Average(q => q.X), E.Average(q => q.Y), E.Average(q => q.Z));
            double zs = Math.Max(0, Math.Min(sup.Length, sup.Param(Em)));
            Point3d C = sup.At(0, sup.YMid, zs);
            double hx = Math.Abs(nf.DotProduct(sup.X)) * sup.Bf / 2 + Math.Abs(nf.DotProduct(sup.Y)) * sup.D / 2;
            Point3d O = C + nf * hx; O = O + e2 * (E[0] - O).DotProduct(e2);              // origem na face, no plano do eixo das barras
            P2 To2(Point3d q) => new P2((q - O).DotProduct(ex), (q - O).DotProduct(nf));

            var pts = new List<P2>(); var holes = new List<Tuple<P2, double>>(); var furos3 = new List<Tuple<Point3d, MemberGeo>>();
            for (int i = 0; i < bars.Count; i++)
            {
                var g = bars[i];
                if (Math.Abs(dirIn[i].DotProduct(e2)) > 0.1) checks.Add(new CheckItem(CheckLevel.Atencao, $"Barra {g.Profile.Name} fora do plano da chapa: confira a posição."));
                if (grip > g.Length - 100) { checks.Add(new CheckItem(CheckLevel.Erro, $"Barra {g.Profile.Name} curta demais para a chapa.") { Block = true }); return checks; }
                Vector3d pv = e2.CrossProduct(dirIn[i]).GetNormal();
                var offs = SectionOffsets(g);
                double lo = offs.Count > 0 ? offs.Min(o => o.DotProduct(pv)) : -g.D / 2, hi = offs.Count > 0 ? offs.Max(o => o.DotProduct(pv)) : g.D / 2;
                foreach (double a in new[] { 0.0, grip })
                    foreach (double w in new[] { lo - borda, hi + borda })
                        pts.Add(To2(E[i] + dirIn[i] * a + pv * w));
                double yPonta = To2(E[i]).Y;
                if (yPonta < -1) checks.Add(new CheckItem(CheckLevel.Atencao, $"A ponta da barra {g.Profile.Name} entra {N(-yPonta)} mm no apoio: a chapa não corrige o comprimento da barra."));
                for (int k = 0; k < n; k++)
                {
                    Point3d h3 = E[i] + dirIn[i] * (e + k * s) + pv * ((lo + hi) / 2);
                    h3 = h3 - e2 * (h3 - O).DotProduct(e2);
                    holes.Add(Tuple.Create(To2(h3), b.Hole)); furos3.Add(Tuple.Create(h3, g));
                }
            }
            for (int i = 0; i < pts.Count; i++) if (pts[i].Y < 0) pts[i] = new P2(pts[i].X, 0);
            double x0 = pts.Min(q => q.X), x1 = pts.Max(q => q.X);
            pts.Add(new P2(x0, 0)); pts.Add(new P2(x1, 0));
            var outline = Hull(pts);
            if (outline.Count < 3 || PolyArea(outline) < 100) { checks.Add(new CheckItem(CheckLevel.Erro, "Não consegui montar o contorno da chapa: as barras estão sobre a face do apoio.") { Block = true }); return checks; }
            double wCh = x1 - x0, hCh = outline.Max(q => q.Y);

            // camadas da chapa ao longo da normal
            var z0s = new List<double>(); double tb0 = bars[0].Profile.T > 0 ? bars[0].Profile.T : bars[0].Profile.Tw; if (tb0 <= 0) tb0 = 4.75;
            double pegada = t + tb0, inicio = -tb0 / 2;                                    // comprimento de aperto e onde o parafuso começa
            string modo = p["comp2"] ?? "";
            double foraRec = -1;                                                         // 2.20.6: > 0 = duas chapas por fora, recortadas nas abas deitadas
            if (comp != null)
            {
                double gap = CompGap(comp.Profile), tl = comp.Profile.BaseProfile?.T > 0 ? comp.Profile.BaseProfile.T : Math.Max(comp.Profile.T, 3);
                bool caixa = !(comp.Profile.Name ?? "").StartsWith("2CC");
                bool centro = modo.StartsWith("Uma") || (!modo.StartsWith("Duas") && !caixa && gap + 0.01 >= t);
                if (centro && (caixa || gap + 0.01 < t))
                    checks.Add(new CheckItem(CheckLevel.Atencao, caixa ? "Perfil composto em caixa: não há vão para a chapa no centro." : $"Vão entre os perfis ({N(gap)} mm) menor que a chapa ({N(t)} mm): a chapa no centro não entra."));
                if (centro)
                {
                    z0s.Add(-t / 2); pegada = t + 2 * tl; inicio = -(t / 2 + tl);
                    checks.Add(new CheckItem(CheckLevel.Ok, $"Perfil composto: UMA chapa no centro (vão de {N(gap)} mm entre os perfis)."));
                }
                else
                {
                    double fora = caixa ? comp.Profile.Bf / 2 : gap / 2 + tl;
                    z0s.Add(fora); z0s.Add(-fora - t); pegada = 2 * fora + 2 * t; inicio = -(fora + t);
                    if (!caixa) foraRec = fora;
                    checks.Add(new CheckItem(CheckLevel.Ok, $"Perfil composto: DUAS chapas por fora (vão de {N(gap)} mm entre os perfis)."));
                }
            }
            else
            {
                // cantoneira: a chapa encosta na face de fora da aba que fica no plano dela. Antes ficava a meia espessura do
                // eixo da barra, longe da aba e cortando a aba deitada (visto no ZWCAD, passo 228)
                int iRef = -1; double fRef = 0; int sRef = 0;
                for (int i = 0; i < bars.Count; i++)
                {
                    if (!LegFace(bars[i], e2, out double f, out int sd)) continue;
                    f += (E[i] - O).DotProduct(e2);
                    if (iRef < 0) { iRef = i; fRef = f; sRef = sd; }
                    else if (sd != sRef || Math.Abs(f - fRef) > 1)
                        checks.Add(new CheckItem(CheckLevel.Atencao, $"A aba da barra {bars[i].Profile.Name} não encosta na chapa (aba do outro lado ou em outro plano): inverta a barra ou confira o nó."));
                }
                if (iRef < 0) z0s.Add(tb0 / 2);
                else
                {
                    double tr0 = bars[iRef].Profile.T > 0 ? bars[iRef].Profile.T : tb0;
                    pegada = t + tr0;
                    if (sRef > 0) { z0s.Add(fRef); inicio = fRef - tr0; }
                    else { z0s.Add(fRef - t); inicio = fRef - t; }
                }
            }

            p["_no"] = "1"; p["_ponta"] = ends[0].ToString();
            p["_barras"] = string.Join(";", bars.Select(x => x.Handle)); p["_pontas"] = string.Join(";", ends);
            string hosts = bars[0].Handle + "," + sup.Handle + string.Concat(bars.Skip(1).Select(x => "," + x.Handle));
            double weld = wCh;
            checks.Add(new CheckItem(CheckLevel.Ok, $"Gusset nas peças: {bars.Count} barra(s) no nó; nenhuma barra foi alterada."));
            checks.Add(new CheckItem(CheckLevel.Ok, $"Solda gusset × apoio: {N(weld)} mm de cada lado, filete mínimo {Nbr8800.MinFillet(t):0} mm", "NBR 8800 Tab. 10"));
            if (welded) checks.Add(new CheckItem(CheckLevel.Ok, $"Barras × gusset: filete {Nbr8800.MinFillet(Math.Min(t, tb0)):0} mm, {N(lw)} mm de cada lado da aba (solda de campo)", "NBR 8800 Tab. 10"));

            // 2.20.6: duas chapas por fora num 2CC: cada chapa é recortada onde passa a aba deitada das cantoneiras do lado dela
            // (decisão do dono em 18/12/2026, depois do passo 230 no ZWCAD: as chapas cruzavam as abas). A faixa vai da borda da
            // chapa até 3 mm além da ponta da barra, com 2 mm de folga de cada lado da aba.
            var contornos = z0s.Select(_ => (IList<P2>)outline).ToList();
            if (foraRec > 0)
            {
                int recortes = 0; bool falhou = false, girada = false; double bordaMin = double.MaxValue;
                for (int k = 0; k < z0s.Count; k++)
                {
                    int sg = z0s[k] > 0 ? 1 : -1;
                    var cont = (IList<P2>)outline;
                    for (int i = 0; i < bars.Count; i++)
                    {
                        if (bars[i].Profile.Shape != ShapeKind.COMP) continue;
                        Vector3d pv = e2.CrossProduct(dirIn[i]).GetNormal();
                        double ez0 = (E[i] - O).DotProduct(e2);
                        var offs = SectionOffsets(bars[i]);
                        double mid = (offs.Min(o => o.DotProduct(pv)) + offs.Max(o => o.DotProduct(pv))) / 2;       // linha dos furos da barra
                        foreach (var aba in AbasAlem(bars[i], e2, pv, ez0, sg, foraRec + 0.5))
                        {
                            double w0 = aba.Item1 - 2, w1 = aba.Item2 + 2, longe = grip + borda + 1000;
                            if (!welded && mid > w0 && mid < w1) { girada = true; continue; }                    // a aba cruza a linha de furos: perfil girado
                            var faixa = new List<P2> { To2(E[i] + dirIn[i] * -3 + pv * w0), To2(E[i] + dirIn[i] * longe + pv * w0), To2(E[i] + dirIn[i] * longe + pv * w1), To2(E[i] + dirIn[i] * -3 + pv * w1) };
                            var novo = PolyCut.Notch(cont, faixa);
                            if (novo == null) { falhou = true; continue; }
                            cont = novo; recortes++;
                            if (!welded) bordaMin = Math.Min(bordaMin, Math.Min(Math.Abs(mid - w0), Math.Abs(mid - w1)));
                        }
                    }
                    contornos[k] = cont;
                }
                if (recortes > 0) checks.Add(new CheckItem(CheckLevel.Ok, $"Chapas recortadas onde passam as abas deitadas ({recortes} recorte(s), 2 mm de folga de cada lado da aba)."));
                if (girada) checks.Add(new CheckItem(CheckLevel.Atencao, "Uma barra composta está girada: a aba que cruza a chapa passa na linha dos furos. Não recortei essa aba; gire o perfil (as costas das cantoneiras devem ficar paralelas à chapa)."));
                if (falhou) checks.Add(new CheckItem(CheckLevel.Atencao, "Não consegui recortar a chapa numa das abas deitadas: confira a interferência."));
                if (!welded && b != null && bordaMin < double.MaxValue && bordaMin < Nbr8800.MinEdge(b.D))
                    checks.Add(new CheckItem(CheckLevel.Atencao, $"Furo a {N(bordaMin)} mm do recorte da aba, menor que a borda mínima ({N(Nbr8800.MinEdge(b.D))} mm).", "NBR 8800 Tab. 14"));
            }

            var frame = PartFactory.FrameOf(O, ex, nf);                                      // Z local = ex × nf = e2
            for (int k = 0; k < z0s.Count; k++)
            {
                var pd = PlatePart(connId, T, t, Math.Min(wCh, hCh), Math.Max(wCh, hCh), HolesArea(holes.Count, b?.Hole ?? 0));
                pd.AreaMm2 = PolyArea(contornos[k]) - HolesArea(holes.Count, b?.Hole ?? 0); pd.WeightKg = pd.AreaMm2 * t * Rho;
                pd.Spec = (k == 0 ? "Chapa gusset de nó " : "Chapa gusset de nó (2ª chapa) ") + pd.Spec;
                if (k == 0) Main(pd, p, hosts, checks);
                PartFactory.Create(db, tr, pd, PartFactory.Plate(contornos[k], t, holes.Count > 0 ? holes : null, z0s[k]), frame);
            }
            foreach (var f in furos3)
                AddBolt(db, tr, connId, T, b, pegada, f.Item1 + e2 * inicio, e2, ex);
            return checks;
        }

        /// <summary>
        /// Cantoneira com uma aba paralela ao plano de normal <paramref name="e2"/>: posição da face de fora dessa aba ao longo de
        /// e2, medida do eixo da barra, e o lado para onde a chapa fica (+1 = sentido de e2).
        /// </summary>
        public static bool LegFace(MemberGeo g, Vector3d e2, out double face, out int side)
        {
            face = 0; side = 0;
            if (g?.Profile == null || g.Profile.Shape != ShapeKind.L) return false;
            if (Math.Max(Math.Abs(g.X.DotProduct(e2)), Math.Abs(g.Y.DotProduct(e2))) < 0.9) return false;      // seção girada em relação ao plano
            var pr = SectionOffsets(g).Select(o => o.DotProduct(e2)).ToList();
            if (pr.Count < 3) return false;
            double lo = pr.Min(), hi = pr.Max();
            side = pr.Average() < (lo + hi) / 2 ? -1 : 1;                // o canto (e a aba no plano) fica do lado para onde pende a média dos vértices
            face = side < 0 ? lo : hi;
            return true;
        }

        /// <summary>
        /// Gusset "Nas peças" para as barras selecionadas: junta as pontas que chegam ao mesmo ponto de um mesmo apoio
        /// (até 400 mm uma da outra, ao longo do apoio) numa chapa só. Devolve quantas chapas de nó criou.
        /// </summary>
        public static int GussetNodes(Database db, Transaction tr, IList<MemberGeo> bars, ConnParams p, List<CheckItem> last = null)
        {
            var sel = new HashSet<string>(bars.Select(x => x.Handle));
            var pontas = new List<Tuple<MemberGeo, int, MemberGeo, double>>();       // barra, ponta, apoio, posição no apoio
            foreach (var bar in bars)
                for (int end = 0; end < 2; end++)
                {
                    Point3d q = end == 0 ? bar.P1 : bar.P2;
                    var sup = NearestSupport(db, tr, q, bar.Handle, 600, g => !sel.Contains(g.Handle));
                    if (sup != null) pontas.Add(Tuple.Create(bar, end, sup, sup.Param(q)));
                }
            int n = 0;
            foreach (var porApoio in pontas.GroupBy(x => x.Item3.Handle))
            {
                var ord = porApoio.OrderBy(x => x.Item4).ToList();
                int i = 0;
                while (i < ord.Count)
                {
                    int j = i;
                    while (j + 1 < ord.Count && ord[j + 1].Item4 - ord[j].Item4 <= 400) j++;
                    var grupo = ord.GetRange(i, j - i + 1);
                    var pc = p.Clone();
                    var r = GussetNode(db, tr, grupo.Select(x => x.Item1).ToList(), grupo.Select(x => x.Item2).ToList(), grupo[0].Item3, pc, NewId());
                    if (pc["_no"] == "1") n++;
                    if (last != null) { last.Clear(); last.AddRange(r); }
                    i = j + 1;
                }
            }
            return n;
        }
    
        /// <summary>2.20.6: faixas (na direção pv) de cada perfil do composto que passam do plano da face interna da chapa (sg·e2 &gt; lim).
        /// Cada contorno da seção é cortado pelo plano; a faixa é o intervalo em pv da parte que sobra.</summary>
        static List<Tuple<double, double>> AbasAlem(MemberGeo g, Vector3d e2, Vector3d pv, double ez0, int sg, double lim)
        {
            var r = new List<Tuple<double, double>>();
            foreach (var l in HnMetal.Core.SectionGeometry.Loops(g.Profile, g.Data.Justify))
            {
                if (l.Hole || l.IsCircle || l.Points == null || l.Points.Count < 3) continue;
                var pts = l.Points.Select(p => g.X * p.X + g.Y * p.Y).ToList();
                var ws = new List<double>();
                for (int j = 0; j < pts.Count; j++)
                {
                    var a = pts[j]; var b = pts[(j + 1) % pts.Count];
                    double da = sg * (ez0 + a.DotProduct(e2)) - lim, db = sg * (ez0 + b.DotProduct(e2)) - lim;
                    if (da > 0) ws.Add(a.DotProduct(pv));
                    if ((da > 0) != (db > 0)) { double t = da / (da - db); ws.Add((a + (b - a) * t).DotProduct(pv)); }
                }
                if (ws.Count > 0 && ws.Max() - ws.Min() > 0.1) r.Add(Tuple.Create(ws.Min(), ws.Max()));
            }
            return r;
        }
    }
}
