using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Pranchas de peças (desenhos de fabricação): cada treliça, pilar e viga em três vistas 2D próprias —
    /// pano superior (planta), vista frontal e vista lateral —, com as chapas e parafusos que pertencem à peça,
    /// cotas gerais e de painéis e nome dos perfis. Peças iguais saem uma vez só, com a quantidade.
    /// </summary>
    public static partial class SheetPlanner
    {
        static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

        class Assembly
        {
            public string Kind, Name;
            public List<MemberSnap> Members = new List<MemberSnap>();
            public int Count = 1;
            public string Sig;
        }

        static V3 A(MemberSnap m) => new V3(m.X1, m.Y1, m.Z1);
        static V3 B(MemberSnap m) => new V3(m.X2, m.Y2, m.Z2);

        /// <summary>Menor distância entre dois segmentos.</summary>
        static double SegDist(V3 p1, V3 q1, V3 p2, V3 q2)
        {
            V3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            double a = d1.Dot(d1), e = d2.Dot(d2), f = d2.Dot(r), s, t;
            if (a < 1e-9 && e < 1e-9) return r.Len;
            if (a < 1e-9) { s = 0; t = Math.Max(0, Math.Min(1, f / e)); }
            else
            {
                double c = d1.Dot(r);
                if (e < 1e-9) { t = 0; s = Math.Max(0, Math.Min(1, -c / a)); }
                else
                {
                    double b = d1.Dot(d2), den = a * e - b * b;
                    s = den > 1e-12 ? Math.Max(0, Math.Min(1, (b * f - c * e) / den)) : 0;
                    t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Math.Max(0, Math.Min(1, -c / a)); }
                    else if (t > 1) { t = 1; s = Math.Max(0, Math.Min(1, (b - c) / a)); }
                }
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).Len;
        }

        /// <summary>Agrupa barras que se tocam (treliças, pilares treliçados).</summary>
        static List<List<MemberSnap>> Clusters(List<MemberSnap> ms, double tol)
        {
            int n = ms.Count;
            var parent = Enumerable.Range(0, n).ToArray();
            int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    if (Find(i) == Find(j)) continue;
                    if (SegDist(A(ms[i]), B(ms[i]), A(ms[j]), B(ms[j])) < tol) parent[Find(i)] = Find(j);
                }
            return Enumerable.Range(0, n).GroupBy(Find).Select(g => g.Select(i => ms[i]).ToList()).ToList();
        }

        /// <summary>Caixas das linhas de corte de ponta inclinado que aparecem inclinadas nesta vista (avanço de 2 mm ou mais).</summary>
        static List<double[]> CutBoxes(SheetView v)
        {
            var res = new List<double[]>();
            if (v.Prims == null) return res;
            var all = Draw2D.Bounds(v.Prims); double meio = (all[0] + all[2]) / 2;
            bool Diag(Prim2D p) => Math.Abs(p.Pts[2] - p.Pts[0]) > 1 && Math.Abs(p.Pts[3] - p.Pts[1]) > 1;
            foreach (var g in v.Prims.Where(p => p.Corte && p.Pts.Length >= 4).GroupBy(p => p.Src + "|" + (p.Pts[0] < meio ? "a" : "b")))
            {
                if (!g.Any(Diag)) continue;          // vista em que o corte aparece em verdadeira grandeza ou de topo: sem cota
                var bx = Draw2D.Bounds(g);
                if (bx[2] - bx[0] >= 2 && bx[3] - bx[1] >= 2) res.Add(bx);
            }
            return res;
        }

        /// <summary>
        /// Cota de ângulo do corte de ponta inclinado: medido a partir do esquadro (como no HN_CORTEPLANO), com o vértice
        /// no canto em que o corte encontra a ponta da peça. Só entra quando a vista mostra o corte inclinado.
        /// </summary>
        static void CutAngles(SheetView v)
        {
            if (v.Prims == null) return;
            var all = Draw2D.Bounds(v.Prims.Where(p => p.Elem != ViewBreak.RupturaElem));
            double meio = (all[0] + all[2]) / 2;
            foreach (var b in CutBoxes(v))
            {
                bool esq = (b[0] + b[2]) / 2 < meio;
                // a diagonal da caixa que é a linha do corte: a que tem prims com esse sentido
                var seg = v.Prims.Where(p => p.Corte && p.Pts.Length >= 4 && Math.Abs(p.Pts[2] - p.Pts[0]) > 1 && Math.Abs(p.Pts[3] - p.Pts[1]) > 1
                                             && p.Pts[0] >= b[0] - 0.5 && p.Pts[0] <= b[2] + 0.5).OrderByDescending(p => Math.Abs(p.Pts[3] - p.Pts[1])).FirstOrDefault();
                if (seg == null) continue;
                bool sobe = (seg.Pts[2] - seg.Pts[0]) * (seg.Pts[3] - seg.Pts[1]) > 0;      // a linha sobe para a direita
                double xp = esq ? b[0] : b[2];                                                // ponta da peça
                double yv = (esq ? !sobe : sobe) ? b[3] : b[1];                               // canto do corte que fica na ponta
                double yo = yv == b[3] ? b[1] : b[3], xo = esq ? b[2] : b[0];
                // o arco passa perto da borda oposta da peça, para o texto do ângulo cair do lado de fora. Com raio fixo ele
                // caía dentro da peça e sumia atrás do preenchimento (viga de 310 em 1:10, visto no ZWCAD). A prancha põe o
                // arco a 0,8 do lado (Sheets) e o ZWCAD escreve o texto uns 8 mm de papel além do arco.
                double rr = AngleLeg(b[3] - b[1], Math.Abs(xo - xp), v.Scale);
                double f = rr / Math.Sqrt((xo - xp) * (xo - xp) + (yo - yv) * (yo - yv));
                v.Angles.Add(new[] { xp, yv, xp, yv + (yo > yv ? rr : -rr), xp + (xo - xp) * f, yv + (yo - yv) * f });
            }
        }

        /// <summary>Comprimento dos lados da cota de ângulo do corte: o arco (a 0,8 do lado) fica 3,5 mm de papel antes da borda oposta.</summary>
        public static double AngleLeg(double altura, double avanco, double escala)
        {
            double meio = Math.Atan2(avanco, altura) / 2;                       // bissetriz entre o esquadro e o corte
            return Math.Max(altura * 0.5, (altura / Math.Cos(meio) - 3.5 * escala) / 0.8);
        }

        static string Signature(List<MemberSnap> ms) =>
            string.Join("|", ms.Select(m => (m.Data.Profile ?? "") + "@" + Math.Round(A(m).Dist(B(m)) / 5) + Machined(m.Data)).OrderBy(x => x));

        /// <summary>Furos, recortes e cortes de ponta: peça com usinagem diferente é outra peça, com desenho próprio.</summary>
        static string Machined(MemberData m) =>
            (string.IsNullOrEmpty(m.Holes) ? "" : "#F" + MemberHoles.Key(m.Holes)) + (string.IsNullOrEmpty(m.Cuts) ? "" : "#R" + MemberCuts.Key(m.Cuts))
            + (string.IsNullOrEmpty(m.EndCuts) ? "" : "#K" + EndCuts.Key(m.EndCuts));

        /// <summary>Maior afastamento lateral possível entre o eixo de uma barra de alma e o eixo do banzo: meia largura do maior banzo.</summary>
        public static double TrussTouchOffset(IEnumerable<MemberSnap> truss)
        {
            double w = 0;
            foreach (var m in truss)
            {
                string r = Roles.Of(m.Data);
                if (r != Roles.BanzoSup && r != Roles.BanzoInf) continue;
                var p = Catalog.Find(m.Data.Profile);
                if (p != null) w = Math.Max(w, Math.Max(p.D, p.Bf) / 2);
            }
            return w;
        }

        static List<Assembly> FindAssemblies(ModelSnapshot snap)
        {
            var res = new List<Assembly>();
            string R(MemberSnap m) => Roles.Of(m.Data);
            void AddUnique(string kind, string baseName, List<MemberSnap> ms, string forcedName = null)
            {
                string sig = kind + "#" + Signature(ms);
                var ex = res.FirstOrDefault(a => a.Sig == sig);
                if (ex != null) { ex.Count++; return; }
                int k = res.Count(a => a.Kind == kind) + 1;
                // peça de um perfil só: o título leva a marca da peça, a mesma do quadro e da lista de material
                string marca = ms.Count == 1 ? (ms[0].Data.Mark ?? "").Trim() : "";
                if (forcedName == null && marca.Length > 0)
                {
                    int iguais = res.Count(a => a.Members.Count == 1 && (a.Members[0].Data.Mark ?? "").Trim() == marca);
                    forcedName = iguais == 0 ? marca : $"{marca}-{iguais + 1}";      // marca gravada antes de a peça mudar: não repete o título
                }
                res.Add(new Assembly { Kind = kind, Name = forcedName ?? $"{baseName}{k}", Members = ms, Sig = sig });
            }
            // treliças
            var truss = snap.Members.Where(m => { var r = R(m); return r == Roles.BanzoSup || r == Roles.BanzoInf || r == Roles.Diagonal || r == Roles.Montante; }).ToList();
            // as cantoneiras duplas correm encostadas nas abas do banzo, afastadas do eixo dele de até meia largura do
            // banzo: a tolerância de "barras que se tocam" precisa cobrir esse afastamento, senão cada plano de
            // cantoneiras vira uma treliça e os banzos outra
            double tolT = 40 + TrussTouchOffset(truss);
            foreach (var c in Clusters(truss, tolT).Where(c => c.Count >= 3).OrderBy(c => c.Min(m => Math.Min(m.X1, m.X2))))
            {
                AddUnique("TRELIÇA", "TR", c);
            }
            // pilares treliçados
            var lat = snap.Members.Where(m => R(m) == Roles.PilarTrel).ToList();
            foreach (var c in Clusters(lat, 40).Where(c => c.Count >= 3)) AddUnique("PILAR TRELIÇADO", "PT", c);
            // pilares e vigas simples
            foreach (var m in snap.Members.Where(m => R(m) == Roles.Pilar || R(m) == Roles.PilarOitao).OrderBy(m => m.X1).ThenBy(m => m.Y1))
                AddUnique("PILAR", "P", new List<MemberSnap> { m });
            foreach (var m in snap.Members.Where(m => R(m) == Roles.Viga).OrderBy(m => m.Z1).ThenBy(m => m.X1))
                AddUnique("VIGA", "V", new List<MemberSnap> { m });
            foreach (var m in snap.Members.Where(m => R(m) == Roles.Frechal || R(m) == Roles.Terca || R(m) == Roles.Longarina).OrderBy(m => R(m)).ThenBy(m => m.Z1))
                AddUnique(R(m) == Roles.Terca ? "TERÇA" : R(m) == Roles.Frechal ? "FRECHAL" : "LONGARINA", R(m) == Roles.Terca ? "T" : R(m) == Roles.Frechal ? "F" : "L", new List<MemberSnap> { m });
            return res;
        }

        /// <summary>Linhas do quadro de peças: marca, quantidade, descrição, comprimento (mm), peso unitário e total (kg).</summary>
        static List<string[]> PieceRows(Assembly asm, ModelSnapshot snap, HashSet<string> parts)
        {
            var rows = new List<string[]>();
            string Kg(double v) => v > 0 ? v.ToString("0.0", PtBr) : "—";
            // barras: uma linha por MARCA (a mesma da lista de material)
            foreach (var r in MarkList.Build(asm.Members, snap.Parts))
            {
                int n = r.Count * asm.Count;
                string bars = string.IsNullOrEmpty(r.Bars) ? "" : " — " + r.Bars.ToUpperInvariant();
                rows.Add(new[] { r.Mark, n.ToString(), $"{(r.Profile ?? "").ToUpperInvariant()} ({(r.Role ?? "").ToUpperInvariant()}){bars}", r.LengthMm.ToString("0", PtBr), Kg(r.KgUnit), Kg(r.KgUnit * n) });
            }
            var ps = snap.Parts.Where(p => parts.Contains(p.Handle) && (p.Data.Kind == PartKind.Chapa || p.Data.Kind == PartKind.Parafuso || p.Data.Kind == PartKind.Chumbador || p.Data.Kind == PartKind.Esticador) && !string.IsNullOrEmpty(p.Data.Spec)).ToList();
            int k = 1;
            foreach (var g in ps.Where(x => x.Data.Kind == PartKind.Chapa).GroupBy(x => x.Data.Spec).OrderBy(x => x.Key))
            {
                int n = g.Count() * asm.Count; double kg = g.First().Data.WeightKg;
                rows.Add(new[] { $"{asm.Name}-CH{k++}", n.ToString(), g.Key.ToUpperInvariant(), "—", Kg(kg), Kg(kg * n) });
            }
            foreach (var g in ps.Where(x => x.Data.Kind != PartKind.Chapa).GroupBy(x => x.Data.Spec).OrderBy(x => x.Key))
            {
                int n = g.Count() * asm.Count; double kg = g.First().Data.WeightKg;
                rows.Add(new[] { "—", n.ToString(), g.Key.ToUpperInvariant(), g.First().Data.Length > 0 ? g.First().Data.Length.ToString("0", PtBr) : "—", Kg(kg), Kg(kg * n) });
            }
            return rows;
        }

        /// <summary>Três vistas (planta, frente, lateral) de cada peça distinta.</summary>
        static List<SheetPage> Pieces(ModelSnapshot snap, double[] usable, List<string> common)
        {
            var pages = new List<SheetPage>();
            double uw = usable[2] - usable[0], uh = usable[3] - usable[1];
            var groups = new Dictionary<string, List<SheetView>>();
            foreach (var asm in FindAssemblies(snap))
            {
                var hs = new HashSet<string>(asm.Members.Select(m => m.Handle));
                // caixa da peça
                var pts = asm.Members.SelectMany(m => new[] { A(m), B(m) }).ToList();
                V3 lo = new V3(pts.Min(p => p.X), pts.Min(p => p.Y), pts.Min(p => p.Z)), hi = new V3(pts.Max(p => p.X), pts.Max(p => p.Y), pts.Max(p => p.Z));
                V3 ctr = (lo + hi) * 0.5;
                double pad = 200;
                // chapas/parafusos da peça: hospedadas nela, ou soltas dentro da caixa
                var parts = new HashSet<string>(snap.Parts.Where(p =>
                {
                    var hostList = (p.Data.Hosts ?? "").Split(',');
                    if (hostList.Any(h => hs.Contains(h)))
                    {
                        // ligação de outra peça que só encosta nesta (ex.: placa de base do pilar não entra na treliça)
                        if (asm.Kind == "TRELIÇA" && (p.Data.ConnType == ConnectionDefs.BasePlate)) return false;
                        return true;
                    }
                    if (hostList.Length > 0 && hostList[0].Length > 0) return false;
                    return p.X >= lo.X - pad && p.X <= hi.X + pad && p.Y >= lo.Y - pad && p.Y <= hi.Y + pad && p.Z >= lo.Z - pad && p.Z <= hi.Z + pad;
                }).Select(p => p.Handle));
                // ligações inteiras (todas as peças do mesmo ConnId)
                var conns = new HashSet<string>(snap.Parts.Where(p => parts.Contains(p.Handle)).Select(p => p.Data.ConnId));
                foreach (var p in snap.Parts) if (conns.Contains(p.Data.ConnId)) parts.Add(p.Handle);

                // eixos da peça
                var main = asm.Members.OrderByDescending(m => A(m).Dist(B(m))).First();
                V3 ax = (B(main) - A(main)).Unit;
                V3 front, top, side; V3 rightTop;
                if (asm.Members.Count > 1)
                {
                    // plano da treliça: normal = eixo × a barra mais inclinada em relação a ele
                    V3 best = new V3(0, 0, 1); double bs = -1;
                    foreach (var m in asm.Members)
                    {
                        var d = (B(m) - A(m)).Unit;
                        double s = ax.Cross(d).Len;
                        if (s > bs) { bs = s; best = d; }
                    }
                    V3 n = ax.Cross(best).Unit;
                    if (n.X - 0.5 * n.Y + 0.1 * n.Z < 0) n = n * -1;
                    front = n;
                    top = n.Cross(ax).Unit; if (top.Z < 0) top = top * -1;
                    if (Math.Abs(top.Z) < 0.5) top = new V3(0, 0, 1);       // pilar treliçado: planta = de cima
                    side = ax; if (side.X + side.Y < 0) side = side * -1;
                    rightTop = Math.Abs(ax.Z) > 0.9 ? n.Cross(new V3(0, 0, 1)).Unit : ax;
                }
                else
                {
                    Draw2D.MemberFrame(A(main), B(main), main.Data.RotationDeg, out V3 x, out V3 y, out V3 z);
                    bool vertical = Math.Abs(z.Z) > 0.9;
                    front = x;                                              // olhando a alma
                    if (vertical) { top = new V3(0, 0, 1); side = y; rightTop = x.Cross(new V3(0, 0, 1)).Unit; if (rightTop.Len < 0.5) rightTop = new V3(1, 0, 0); }
                    else { top = y.Z >= 0 ? y : y * -1; side = z; rightTop = z; }
                    if (Math.Abs(front.Z) > 0.9) front = new V3(0, -1, 0);
                    // a mesma ponta da peça do mesmo lado nas duas vistas (o corte de ponta saía à esquerda numa e à direita na outra)
                    if (!vertical) { SheetView.Basis(front, out V3 dirFrente, out _); if (dirFrente.Dot(rightTop) < 0) rightTop = rightTop * -1; }
                    if (side.X + side.Y < 0) side = side * -1;
                }
                string qty = asm.Count > 1 ? $" — {asm.Count} UNID." : "";
                string nm = $"{asm.Kind} {asm.Name}";
                bool isTruss = asm.Members.Count > 1;
                SheetView Mk(string vtitle, V3 dir, bool right, V3 rv)
                {
                    var v = new SheetView { Title = $"{nm} — {vtitle}{qty}", Kind = ViewKind.Detalhe, Target = ctr, Dir = dir.Unit, OnlyMembers = hs, OnlyParts = parts };
                    if (right) { v.HasRight = true; v.RightOv = rv; }
                    v.Freeze.AddRange(common);
                    v.Freeze.Add("HN_TELHAS"); v.Freeze.Add(Roles.LyTelhasFech);
                    v.ModelW = 1e7; v.ModelH = 1e7;
                    v.Prims = Draw2D.Render(snap, v, null, null, Settings.HiddenLines2D);
                    var bb = Draw2D.Bounds(v.Prims);
                    double cx = (bb[0] + bb[2]) / 2, cy = (bb[1] + bb[3]) / 2;
                    v.BasisOf(out V3 r, out V3 u);
                    v.Target = v.Target + r * cx + u * cy;
                    foreach (var p in v.Prims) for (int i = 0; i + 1 < p.Pts.Length; i += 2) { p.Pts[i] -= cx; p.Pts[i + 1] -= cy; }
                    v.ModelW = bb[2] - bb[0]; v.ModelH = bb[3] - bb[1];
                    // nomes dos perfis: uma vez por perfil e função (treliça) ou ao longo da peça (perfil isolado)
                    var seen = new HashSet<string>();
                    foreach (var m in asm.Members.OrderByDescending(x => A(x).Dist(B(x))))
                    {
                        V3 a = A(m) - v.Target, b = B(m) - v.Target;
                        double axx = a.Dot(r), ay = a.Dot(u), bx = b.Dot(r), by = b.Dot(u);
                        double len = Math.Sqrt((bx - axx) * (bx - axx) + (by - ay) * (by - ay));
                        if (len < 400) continue;
                        double ang = Math.Atan2(by - ay, bx - axx);
                        if (ang > Math.PI / 2 + 1e-6) ang -= Math.PI; else if (ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
                        string key = isTruss ? m.Data.Profile + "|" + Roles.Of(m.Data) : m.Data.Profile + "|" + Math.Round(ang, 1);
                        if (!seen.Add(key)) continue;
                        v.Labels.Add(Tuple.Create((axx + bx) / 2, (ay + by) / 2, ang, m.Data.Profile.ToUpperInvariant().Replace(" ", "")));
                    }
                    return v;
                }
                var vf = Mk("VISTA FRONTAL", front, false, new V3(1, 0, 0));
                var vt = Mk(isTruss ? "PANO SUPERIOR (BANZO INFERIOR TRACEJADO)" : "VISTA SUPERIOR", top, true, rightTop);
                var vs = Mk("VISTA LATERAL", side, false, new V3(1, 0, 0));
                // frontal e pano superior na mesma escala, empilhados; a lateral em escala própria, maior (1/10 a 1/20)
                // peça longa de seção constante: vista interrompida (o trecho sem nada é cortado; a cota mostra o comprimento real)
                bool sideLong = false;
                if (!isTruss && Settings.BreakLongViews) { ViewBreak.Apply(vf); ViewBreak.Apply(vt); sideLong = ViewBreak.Apply(vs); }
                double sc = ScaleStd.Pick(DrawingKind.Peca, Math.Max(vf.ModelW, vt.ModelW), vf.ModelH + vt.ModelH, uw * 0.80, uh - 150);
                vf.Scale = vt.Scale = sc; vf.DKind = vt.DKind = DrawingKind.Peca;
                vs.DKind = sideLong || Math.Max(vs.ModelW, vs.ModelH) > 1500 ? DrawingKind.Peca : DrawingKind.CortePeca;
                vs.Scale = vs.DKind == DrawingKind.Peca ? sc : Math.Min(sc, ScaleStd.Pick(DrawingKind.CortePeca, vs.ModelW, vs.ModelH, uw * 0.22, uh * 0.55));

                // cadeias de cotas (NBR 10126): parciais por dentro, totais por fora
                List<Annot2D.Chain> Chains(SheetView v, bool panels)
                {
                    var ch = new List<Annot2D.Chain>();
                    v.BasisOf(out V3 r, out V3 u);
                    var bb = Draw2D.Bounds(v.Prims);
                    if (panels && isTruss)
                    {
                        // nós do banzo inferior (embaixo) e do banzo superior (em cima)
                        var webs = asm.Members.Where(m => { var ro = Roles.Of(m.Data); return ro == Roles.Diagonal || ro == Roles.Montante; }).ToList();
                        var lowX = new List<double> { bb[0], bb[2] }; var upX = new List<double> { bb[0], bb[2] };
                        foreach (var m in webs)
                        {
                            V3 a = A(m) - v.Target, b = B(m) - v.Target;
                            double ay = a.Dot(u), by = b.Dot(u);
                            (ay < by ? lowX : upX).Add(a.Dot(r));
                            (ay < by ? upX : lowX).Add(b.Dot(r));
                        }
                        if (lowX.Count > 2) ch.Add(new Annot2D.Chain(0, lowX, bb[1], false));
                        if (upX.Count > 2) ch.Add(new Annot2D.Chain(2, upX, bb[3], false));
                        // alturas nas extremidades e no meio
                        double yAt(double x, bool upper)
                        {
                            double best = upper ? bb[1] : bb[3];
                            foreach (var m in asm.Members)
                            {
                                V3 a = A(m) - v.Target, b = B(m) - v.Target;
                                double ax2 = a.Dot(r), bx2 = b.Dot(r);
                                if (Math.Abs(bx2 - ax2) < 1 || x < Math.Min(ax2, bx2) - 1 || x > Math.Max(ax2, bx2) + 1) continue;
                                double t = (x - ax2) / (bx2 - ax2), y = a.Dot(u) + t * (b.Dot(u) - a.Dot(u));
                                best = upper ? Math.Max(best, y) : Math.Min(best, y);
                            }
                            return best;
                        }
                        ch.Add(new Annot2D.Chain(1, new List<double> { yAt(bb[0] + 1, false), yAt(bb[0] + 1, true) }, bb[0], false));
                        ch.Add(new Annot2D.Chain(3, new List<double> { yAt(bb[2] - 1, false), yAt(bb[2] - 1, true) }, bb[2], false));
                    }
                    // a medida é a da peça: a linha de ruptura da vista interrompida passa dela dos dois lados
                    var bp = Draw2D.Bounds(v.Prims.Where(p => p.Elem != ViewBreak.RupturaElem));
                    // recortes e entalhes (2.14): posição e comprimento do lado em que estão, profundidade na ponta mais próxima
                    if (panels && !isTruss)
                    {
                        var us = v.Prims.Where(p => p.Usin && p.Pts.Length >= 4).Select(p => Draw2D.Bounds(new[] { p })).ToList();
                        // a vista interrompida divide o contorno em trechos soltos: os que se tocam voltam a ser um recorte só
                        for (int i = 0; i < us.Count; i++)
                            for (int j = i + 1; j < us.Count; j++)
                            {
                                double[] a = us[i], b = us[j];
                                if (a[0] > b[2] + 0.5 || b[0] > a[2] + 0.5 || a[1] > b[3] + 0.5 || b[1] > a[3] + 0.5) continue;
                                us[i] = new[] { Math.Min(a[0], b[0]), Math.Min(a[1], b[1]), Math.Max(a[2], b[2]), Math.Max(a[3], b[3]) };
                                us.RemoveAt(j); j = i;      // a caixa cresceu: confere de novo com as outras
                            }
                        foreach (bool cima in new[] { true, false })
                        {
                            var xs = new List<double> { bp[0], bp[2] };
                            foreach (var q in us.Where(q => ((q[1] + q[3]) / 2 > (bp[1] + bp[3]) / 2) == cima)) { xs.Add(q[0]); xs.Add(q[2]); }
                            xs = xs.OrderBy(x => x).Aggregate(new List<double>(), (l, x) => { if (l.Count == 0 || x - l[l.Count - 1] > 1) l.Add(x); return l; });
                            if (xs.Count > 2) ch.Add(new Annot2D.Chain(cima ? 2 : 0, xs, cima ? bb[3] : bb[1], false));
                        }
                        // altura: uma linha por recorte (primeiro os da própria ponta, depois os entalhes), na ponta mais próxima pela medida
                        // real (a vista pode estar interrompida). Numa linha só, 40 e 50 se juntavam e sumia uma das duas.
                        double Real(double x) => x + (v.BreakAxis == 0 && x > v.BreakAt ? v.BreakCut : 0);
                        double meio = (Real(bp[0]) + Real(bp[2])) / 2;
                        foreach (bool esq in new[] { true, false })
                        {
                            bool NaPonta(double[] q) => esq ? q[0] - bp[0] < 1 : bp[2] - q[2] < 1;
                            foreach (var l in us.Where(q => (Real((q[0] + q[2]) / 2) < meio) == esq).OrderBy(q => NaPonta(q) ? 0 : 1).GroupBy(q => Math.Round(q[1]) + ":" + Math.Round(q[3])))
                            {
                                var ys = new List<double> { bp[1], bp[3] };
                                foreach (var q in l) { ys.Add(q[1]); ys.Add(q[3]); }
                                ys = ys.OrderBy(y => y).Aggregate(new List<double>(), (o, y) => { if (o.Count == 0 || y - o[o.Count - 1] > 1) o.Add(y); return o; });
                                if (ys.Count > 2) ch.Add(new Annot2D.Chain(esq ? 1 : 3, ys, esq ? bb[0] : bb[2], false) { Espaco = true });
                            }
                        }
                    }
                    // cortes de ponta inclinados (2.15): avanço do corte, em cima, entre a ponta e onde o corte termina,
                    // na vista em que o corte aparece inclinado (a frontal para o corte em elevação, a superior para o corte em planta)
                    if (!isTruss)
                    {
                        var xs = new List<double> { bp[0], bp[2] };
                        foreach (var q in CutBoxes(v)) { xs.Add(q[0]); xs.Add(q[2]); }
                        xs = xs.OrderBy(x => x).Aggregate(new List<double>(), (l, x) => { if (l.Count == 0 || x - l[l.Count - 1] > 1) l.Add(x); return l; });
                        if (xs.Count > 2) ch.Add(new Annot2D.Chain(2, xs, bb[3], false) { Espaco = true });
                    }
                    ch.Add(new Annot2D.Chain(0, new List<double> { bp[0], bp[2] }, bb[1], true));
                    if (bp[3] - bp[1] > 40) ch.Add(new Annot2D.Chain(1, new List<double> { bp[1], bp[3] }, bb[0], true));
                    return ch;
                }
                foreach (var vv in new[] { vt, vf, vs })
                {
                    Annot2D.Tighten(vv);
                    Annot2D.Build(snap, vv, 40, Chains(vv, vv == vf)); if (!isTruss) CutAngles(vv);
                    var w = vv; bool isFront = vv == vf;
                    w.Reannotate = () => { Annot2D.Build(snap, w, 40, Chains(w, isFront)); if (!isTruss) CutAngles(w); };
                }
                // quadro de peças da peça (perfis, chapas e parafusos)
                vf.PieceTable = PieceRows(asm, snap, parts);

                string title = asm.Kind == "TRELIÇA" || asm.Kind == "PILAR TRELIÇADO" ? "PEÇAS — TRELIÇAS" : asm.Kind == "PILAR" ? "PEÇAS — PILARES" : asm.Kind == "VIGA" ? "PEÇAS — VIGAS" : "PEÇAS — TERÇAS, FRECHAIS E LONGARINAS";
                if (!groups.TryGetValue(title, out var list)) groups[title] = list = new List<SheetView>();
                list.Add(vt); list.Add(vs); list.Add(vf);
            }
            foreach (var g in groups) pages.AddRange(Pack(g.Key, g.Value, usable));
            return pages;
        }

        // ------------------------------------------------------------------ croquis de chapas (desenho de peça única)

        /// <summary>
        /// Um desenho por chapa diferente (mesma especificação e mesma forma = mesma marca CH1, CH2…): vista de face com
        /// contorno, furação cotada, espessura, aço, quantidade, peso e em que ligações entra.
        /// </summary>
        public static List<SheetView> PlateSketches(ModelSnapshot snap)
        {
            var list = new List<SheetView>();
            var plates = snap.Parts.Where(p => p.Data.Kind == PartKind.Chapa && (p.Data.Shape ?? "").StartsWith("PL|") && !(p.Data.Shape ?? "").Contains("&") && p.M != null && p.M.Length >= 16).ToList();
            // forma "PL|z0|espessura|contorno|furos": z0 é só de que lado do plano de referência a chapa foi criada
            string ShapeKey(string sh) { var f = (sh ?? "").Split('|'); if (f.Length > 2) f[1] = "0"; return string.Join("|", f); }
            var groups = plates.GroupBy(p => p.Data.Spec + "#" + p.Data.Material + "#" + ShapeKey(p.Data.Shape))
                               .OrderBy(g => g.First().Data.Thickness).ThenByDescending(g => g.First().Data.AreaMm2).ToList();
            int n = 0;
            foreach (var g in groups)
            {
                var p = g.First(); n++;
                var m = p.M;
                var ez = new V3(m[2], m[6], m[10]).Unit; var ex = new V3(m[0], m[4], m[8]).Unit;
                var o = new V3(m[3], m[7], m[11]);
                string mark = "CH" + n;
                var v = new SheetView
                {
                    Title = DrawStd.FitW($"{mark} — {p.Data.Spec.ToUpperInvariant()}", DrawStd.TxTitulo, 420) + (g.Count() > 1 ? $" — {g.Count()} UNID." : ""), Kind = ViewKind.Detalhe, DKind = DrawingKind.Chapa,
                    Target = o, Dir = ez, HasRight = true, RightOv = ex,
                    OnlyMembers = new HashSet<string>(), OnlyParts = new HashSet<string> { p.Handle }, ModelW = 1e7, ModelH = 1e7
                };
                v.Prims = Draw2D.Render(snap, v, null, null, false);
                if (v.Prims == null || v.Prims.Count == 0) continue;
                var bb = Draw2D.Bounds(v.Prims);
                double cx = (bb[0] + bb[2]) / 2, cy = (bb[1] + bb[3]) / 2;
                v.BasisOf(out V3 r, out V3 u);
                v.Target = v.Target + r * cx + u * cy;
                foreach (var q in v.Prims) for (int i = 0; i + 1 < q.Pts.Length; i += 2) { q.Pts[i] -= cx; q.Pts[i + 1] -= cy; }
                v.ModelW = bb[2] - bb[0]; v.ModelH = bb[3] - bb[1];
                v.Scale = ScaleStd.Pick(DrawingKind.Chapa, v.ModelW, v.ModelH, 220, 180, 50);
                // cotas: contorno e furação em cadeia (parciais por dentro, total por fora)
                var xs = new List<double> { bb[0] - cx, bb[2] - cx }; var ys = new List<double> { bb[1] - cy, bb[3] - cy };
                foreach (var q in v.Prims.Where(q => q.Kind == 2)) { xs.Add(q.Pts[0]); ys.Add(q.Pts[1]); }
                foreach (var q in v.Prims.Where(q => q.Kind == 0))
                    for (int i = 0; i + 1 < q.Pts.Length; i += 2) { xs.Add(q.Pts[i]); ys.Add(q.Pts[i + 1]); }
                var ch = new List<Annot2D.Chain>();
                var dx = AutoDim.Distinct(xs, 1.0); var dy = AutoDim.Distinct(ys, 1.0);
                if (dx.Count > 2) ch.Add(new Annot2D.Chain(0, dx, bb[1] - cy, false));
                ch.Add(new Annot2D.Chain(0, new List<double> { bb[0] - cx, bb[2] - cx }, bb[1] - cy, true));
                if (dy.Count > 2) ch.Add(new Annot2D.Chain(1, dy, bb[0] - cx, false));
                ch.Add(new Annot2D.Chain(1, new List<double> { bb[1] - cy, bb[3] - cy }, bb[0] - cx, true));
                var pv = v;
                pv.Reannotate = () =>
                {
                    Annot2D.Layout(pv, ch);
                    // furos: uma chamada por diâmetro
                    foreach (var hg in pv.Prims.Where(q => q.Kind == 2).GroupBy(q => Math.Round(q.R * 2, 1)))
                    {
                        var h = hg.OrderByDescending(q => q.Pts[0]).ThenByDescending(q => q.Pts[1]).First();
                        pv.Callouts.Add(Tuple.Create(h.Pts[0], h.Pts[1], $"{hg.Count()} FURO{(hg.Count() > 1 ? "S" : "")} Ø{hg.Key.ToString("0.#", PtBr)}"));
                    }
                    pv.CallW = pv.Callouts.Count > 0 ? pv.Callouts.Max(c => DrawStd.TextW(c.Item3, DrawStd.TxChamada)) + 14 : 0;
                };
                pv.Reannotate();
                double kg = p.Data.WeightKg;
                var uses = g.Select(q => ConnectionDefs.TitleOf(q.Data.ConnType)).Where(t => !string.IsNullOrEmpty(t)).Distinct().ToList();
                v.Info.Add($"Espessura: {p.Data.Thickness.ToString("0.##", PtBr)} mm");
                if (!string.IsNullOrEmpty(p.Data.Material)) v.Info.Add("Aço: " + p.Data.Material);
                v.Info.Add($"Quantidade: {g.Count()}");
                if (kg > 0) v.Info.Add($"Peso: {kg.ToString("0.0", PtBr)} kg · total {(kg * g.Count()).ToString("0.0", PtBr)} kg");
                if (uses.Count > 0) v.Info.Add("Usada em: " + string.Join(", ", uses));
                list.Add(v);
            }
            return list;
        }
    }
}
