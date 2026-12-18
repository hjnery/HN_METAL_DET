using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Anotação automática das vistas 2D: chamadas (linha de chamada + texto) para chapas, parafusos e chumbadores,
    /// símbolo de solda (fio de solda AWS/NBR: seta, linha de referência, triângulo de filete, perna) nas chapas
    /// soldadas, e cotas das chapas vistas de frente (largura, altura e furação).
    /// </summary>
    /// <summary>Padrão de desenho técnico das pranchas (NBR 8402 / NBR 10126), em mm de papel.</summary>
    public static class DrawStd
    {
        // tamanhos padrão (pedido do usuário): cotas/chamadas 5 mm, título 10 mm, notas 3,5 mm.
        // Ajustável em catalogo\plotagem.cfg (texto=5, titulo=10).
        public static double TxCota = 5.0, TxChamada = 5.0, TxTitulo = 10.0, TxEscala = 5.0, TxNota = 3.5, TxPerfil = 5.0;
        public const double DimOff1 = 10, DimExtGap = 1.5, DimExtOver = 2, DimTick = 2.5, DimTxtGap = 1;
        public static double DimStep = 8;          // linhas sucessivas (≥ texto + 2 mm)
        public const double CallRise = 6;          // a chamada sempre sobe um pouco: o trecho inclinado fica visível
        // Largura média antiga (subestimava maiúsculas em 27%: no ZWCAD as notas passavam da borda). Fica só como referência;
        // toda conta de largura usa TextW, com a métrica real da Arial.
        public const double CharW = 0.84;

        // Arial: avanço de cada caractere em milésimos do corpo. A altura do texto no CAD é a da maiúscula (0,716 do corpo)
        // e o estilo HN_TEXTO usa fator de largura 0,9.
        /// <summary>Fator de largura dos textos das pranchas. O DBText não herda o do estilo: é gravado em cada texto.</summary>
        public const double TxFator = 0.9;
        const double CapH = 0.716, XScale = TxFator;
        static readonly Dictionary<char, int> Adv = BuildAdv();
        static Dictionary<char, int> BuildAdv()
        {
            var d = new Dictionary<char, int>();
            void Put(string cs, int w) { foreach (char ch in cs) d[ch] = w; }
            Put(" .,:;/\\!|Iijl·'`", 278); Put("ijl", 222); Put("'", 191); Put("\"", 355);
            Put("0123456789$#?_abdeghnopquLß–", 556); Put("ckstvxyzJ", 500); Put("ft", 278); Put("r-()[]°²³ªº", 333); Put("mM", 833);
            Put("ABEKPSVXY&", 667); Put("CDHNRUw", 722); Put("FTZ", 611); Put("GOQØ", 778); Put("W", 944); Put("+=<>×÷±≤≥~", 584);
            Put("%", 889); Put("•", 350); Put("½¼¾", 834); Put("@", 1015); Put("—…", 1000); Put("*", 389); Put("°", 400); Put("−", 584);
            return d;
        }

        /// <summary>Largura de um texto de altura h (mm), como o ZWCAD desenha com o estilo HN_TEXTO (Arial, fator 0,9), com 3% de folga.</summary>
        public static double TextW(string s, double h)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            double w = 0;
            foreach (char raw in s.Normalize(System.Text.NormalizationForm.FormD))
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(raw) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;   // acento: não avança
                w += Adv.TryGetValue(raw, out int a) ? a : char.IsUpper(raw) ? 722 : 584;
            }
            return w / 1000.0 / CapH * XScale * h * 1.03;
        }

        /// <summary>Quebra o texto em linhas que cabem em maxW (mm) com altura h. Palavra maior que a linha fica sozinha.</summary>
        public static List<string> WrapW(string s, double h, double maxW)
        {
            var lines = new List<string>(); string cur = "";
            foreach (var w in (s ?? "").Split(' '))
            {
                string t = (cur + " " + w).Trim();
                if (cur.Length > 0 && TextW(t, h) > maxW) { lines.Add(cur); cur = w; }
                else cur = t;
            }
            if (cur.Length > 0) lines.Add(cur);
            return lines;
        }

        /// <summary>Corta o texto com reticências para caber em maxW.</summary>
        public static string FitW(string s, double h, double maxW)
        {
            if (TextW(s, h) <= maxW) return s;
            while (s.Length > 1 && TextW(s + "…", h) > maxW) s = s.Substring(0, s.Length - 1);
            return s.TrimEnd() + "…";
        }
        public static double CallStep = 10;       // espaçamento vertical entre chamadas empilhadas

        public static void SetTitle(double h) { if (h >= 3.5 && h <= 14) TxTitulo = h; }

        /// <summary>Define a altura base dos textos (cotas e chamadas); título, notas e espaçamentos acompanham.</summary>
        public static void SetText(double h)
        {
            if (h < 2.5 || h > 10) return;
            TxCota = TxChamada = TxEscala = TxPerfil = h;
            TxNota = Math.Max(2.5, Math.Min(3.5, Math.Round(h * 0.7, 1)));   // notas cabem na coluna do carimbo
            DimStep = Math.Max(7, h + 3);
            CallStep = Math.Max(7, h * 2);
        }
    }

    public static class Annot2D
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        static string N(double v) => v.ToString("0.#", Br);

        // ligações cuja chapa principal é soldada no perfil de apoio
        static readonly HashSet<string> Welded = new HashSet<string>
        {
            ConnectionDefs.BasePlate, ConnectionDefs.CapPlate, ConnectionDefs.EndPlate, ConnectionDefs.Ridge, ConnectionDefs.PurlinCleat,
            ConnectionDefs.GirtCleat, ConnectionDefs.RodPlate, ConnectionDefs.KneeBrace, ConnectionDefs.Stiffener, "APOIO_TRELICA", "APOIO_LATERAL", "APOIO_MONTANTE", "PRESILHA"
        };

        class G
        {
            public string Src; public PartData Part; public MemberSnap Mem;
            public List<double[]> Pts = new List<double[]>();
            public List<Prim2D> Circles = new List<Prim2D>();
            public bool FaceOn;
            public double Area;
        }

        static double PolyArea(double[] p)
        {
            double a = 0; int n = p.Length / 2;
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; a += p[2 * i] * p[2 * j + 1] - p[2 * j] * p[2 * i + 1]; }
            return Math.Abs(a) / 2;
        }

        /// <summary>
        /// Texto da chamada: a especificação sem a explicação entre parênteses nem a observação depois do travessão
        /// (essas ficam no quadro de peças e no croqui da chapa). Evita chamada que não cabe na folha.
        /// </summary>
        public static string ShortSpec(string spec)
        {
            string t = (spec ?? "").Trim();
            int i = t.IndexOf(" — ", StringComparison.Ordinal); if (i > 12) t = t.Substring(0, i);
            int j = t.IndexOf(" (", StringComparison.Ordinal); if (j > 12) t = t.Substring(0, j);
            return t.Trim();
        }

        public static void Build(ModelSnapshot snap, SheetView v, int maxCallouts = 40, List<Chain> extra = null)
        {
            if (v.Prims == null || v.Prims.Count == 0) return;
            double S = v.Scale;
            var groups = new Dictionary<string, G>();
            foreach (var p in v.Prims)
            {
                if (string.IsNullOrEmpty(p.Src)) continue;
                if (!groups.TryGetValue(p.Src, out var g)) groups[p.Src] = g = new G { Src = p.Src, Part = p.Part, Mem = p.Mem };
                if (p.Kind == 2) { g.Circles.Add(p); continue; }
                if (p.Kind == 0)
                {
                    for (int i = 0; i + 1 < p.Pts.Length; i += 2) g.Pts.Add(new[] { p.Pts[i], p.Pts[i + 1] });
                    g.Area += PolyArea(p.Pts);
                    g.FaceOn |= p.FaceOn;
                }
            }
            v.BasisOf(out V3 r, out V3 u);
            double[] Pv(V3 w) { var d = w - v.Target; return new[] { d.Dot(r), d.Dot(u) }; }
            var members = snap.Members.ToDictionary(m => m.Handle);
            double minArea = Math.Pow(2.5 * S, 2);                 // menor que ~2,5 mm na folha: não anota

            // ---------------- chamadas: chapas (uma por especificação) e parafusos (agrupados por ligação + especificação)
            var seenSpec = new HashSet<string>();
            int nCall = 0;
            foreach (var g in groups.Values.Where(x => x.Part != null && x.Pts.Count > 0).OrderByDescending(x => x.Area))
            {
                if (nCall >= maxCallouts) break;
                var pd = g.Part;
                if (pd.Kind == PartKind.Telha) continue;
                if (pd.Kind == PartKind.Chapa && g.Area < minArea) continue;
                string spec = (pd.Spec ?? "").Trim();
                if (spec.Length == 0) continue;
                // uma chamada por especificação na vista: fixadores iguais de ligações vizinhas somam na mesma chamada
                if (!seenSpec.Add(spec)) continue;
                string text = ShortSpec(spec);
                if (pd.Kind == PartKind.Parafuso || pd.Kind == PartKind.Chumbador)
                {
                    int count = groups.Values.Count(x => x.Part != null && x.Part.Kind == pd.Kind && x.Part.Spec == pd.Spec);
                    text = (count > 1 ? $"{count} × " : "") + text;
                }
                var c = Centroid(g.Pts);
                v.Callouts.Add(Tuple.Create(c[0], c[1], text.ToUpperInvariant()));
                nCall++;
            }

            // ---------------- solda nas chapas soldadas: ponto da chapa mais perto do eixo do perfil de apoio
            int nW = 0;
            var weldSeen = new HashSet<string>();
            foreach (var g in groups.Values.Where(x => x.Part != null && x.Part.Kind == PartKind.Chapa && x.Pts.Count >= 3))
            {
                if (nW >= maxCallouts / 2) break;
                var pd = g.Part;
                if (!Welded.Contains(pd.ConnType ?? "")) continue;
                if (g.Area < minArea) continue;
                if ((pd.Spec ?? "").StartsWith("Solda")) continue;
                string host = (pd.Hosts ?? "").Split(',').Select(h => h.Trim()).LastOrDefault(h => members.ContainsKey(h));
                if (pd.ConnType == ConnectionDefs.RodPlate || pd.ConnType == ConnectionDefs.KneeBrace || pd.ConnType == ConnectionDefs.PurlinCleat || pd.ConnType == ConnectionDefs.GirtCleat)
                    host = (pd.Hosts ?? "").Split(',').Select(h => h.Trim()).Skip(1).FirstOrDefault(h => members.ContainsKey(h)) ?? host;
                double[] best = null;
                if (host != null)
                {
                    var m = members[host];
                    var a = Pv(new V3(m.X1, m.Y1, m.Z1)); var b = Pv(new V3(m.X2, m.Y2, m.Z2));
                    double bd = double.MaxValue;
                    foreach (var q in g.Pts) { double d = SegDist(q, a, b); if (d < bd) { bd = d; best = q; } }
                }
                if (best == null) best = g.Pts.OrderBy(q => q[1]).First();
                string wk = Math.Round(best[0] / (3 * S)) + "|" + Math.Round(best[1] / (3 * S));
                if (!weldSeen.Add(wk)) continue;
                double leg = Nbr8800.MinFillet(Math.Max(pd.Thickness, 3));
                bool around = pd.ConnType == ConnectionDefs.BasePlate || pd.ConnType == ConnectionDefs.CapPlate || pd.ConnType == ConnectionDefs.EndPlate;
                v.Welds.Add(new[] { best[0], best[1], leg, around ? 1.0 : 0.0 });
                nW++;
            }

            // ---------------- cotas das chapas vistas de frente: a maior com furação (parcial dentro, total fora); as outras só o total
            var chains = new List<Chain>();
            int nD = 0;
            foreach (var g in groups.Values.Where(x => x.Part != null && x.Part.Kind == PartKind.Chapa && x.FaceOn && x.Pts.Count >= 3).OrderByDescending(x => x.Area))
            {
                if (nD >= 3) break;
                double x0 = g.Pts.Min(q => q[0]), x1 = g.Pts.Max(q => q[0]), y0 = g.Pts.Min(q => q[1]), y1 = g.Pts.Max(q => q[1]);
                if ((x1 - x0) / S < 6 || (y1 - y0) / S < 6) continue;
                var holes = nD == 0 ? g.Circles.Select(c => new[] { c.Pts[0], c.Pts[1] }).ToList() : new List<double[]>();
                if (holes.Count > 0)
                {
                    var xs = new List<double> { x0, x1 }; xs.AddRange(holes.Select(h => h[0]));
                    var ys = new List<double> { y0, y1 }; ys.AddRange(holes.Select(h => h[1]));
                    chains.Add(new Chain(0, xs, y0, false));
                    chains.Add(new Chain(1, ys, x0, false));
                }
                chains.Add(new Chain(0, new List<double> { x0, x1 }, y0, true));
                chains.Add(new Chain(1, new List<double> { y0, y1 }, x0, true));
                nD++;
            }

            // ---------------- mãos-francesas e barras inclinadas da ligação: comprimento de corte e ângulo com o apoio
            var memGroups = groups.Values.Where(x => x.Mem != null && x.Pts.Count > 0).GroupBy(x => x.Mem.Handle).Select(x => x.First().Mem).ToList();
            var angSeen = new HashSet<string>();
            foreach (var m in memGroups.Where(x => Roles.Of(x.Data) == Roles.MaoFrancesa))
            {
                V3 A = new V3(m.X1, m.Y1, m.Z1), B = new V3(m.X2, m.Y2, m.Z2);
                double L3 = A.Dist(B);
                var a = Pv(A); var b = Pv(B);
                double L2 = Math.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1]));
                if (L3 < 1 || L2 / L3 < 0.85) continue;                 // não está no plano da vista
                // apoio: a barra (banzo, terça, viga) mais próxima de uma das pontas
                MemberSnap host = null; double hd = double.MaxValue; bool atA = true;
                foreach (var o in memGroups)
                {
                    if (o.Handle == m.Handle || Roles.Of(o.Data) == Roles.MaoFrancesa) continue;
                    var oa = Pv(new V3(o.X1, o.Y1, o.Z1)); var ob = Pv(new V3(o.X2, o.Y2, o.Z2));
                    double da = SegDist(a, oa, ob), db = SegDist(b, oa, ob);
                    if (Math.Min(da, db) < hd) { hd = Math.Min(da, db); host = o; atA = da <= db; }
                }
                var near = atA ? a : b; var far = atA ? b : a;
                string ang = "";
                if (host != null)
                {
                    var oa = Pv(new V3(host.X1, host.Y1, host.Z1)); var ob = Pv(new V3(host.X2, host.Y2, host.Z2));
                    double ox = ob[0] - oa[0], oy = ob[1] - oa[1], ol = Math.Sqrt(ox * ox + oy * oy);
                    if (ol > 1)
                    {
                        ox /= ol; oy /= ol;
                        // vértice: interseção da mão-francesa com o eixo do apoio
                        double dx = far[0] - near[0], dy = far[1] - near[1];
                        double den = dx * oy - dy * ox;
                        double[] vtx = near;
                        if (Math.Abs(den) > 1e-6)
                        {
                            double t = ((oa[0] - near[0]) * oy - (oa[1] - near[1]) * ox) / den;
                            vtx = new[] { near[0] + dx * t, near[1] + dy * t };
                        }
                        // lado do apoio que fica do lado da mão-francesa
                        double sgn = (far[0] - vtx[0]) * ox + (far[1] - vtx[1]) * oy >= 0 ? 1 : -1;
                        double rr = Math.Min(L2 * 0.6, 25 * S);
                        var p2 = new[] { vtx[0] + ox * sgn * rr, vtx[1] + oy * sgn * rr };
                        double fl = Math.Sqrt((far[0] - vtx[0]) * (far[0] - vtx[0]) + (far[1] - vtx[1]) * (far[1] - vtx[1]));
                        var p1 = new[] { vtx[0] + (far[0] - vtx[0]) / fl * rr, vtx[1] + (far[1] - vtx[1]) / fl * rr };
                        double deg = Math.Acos(Math.Max(-1, Math.Min(1, ((p1[0] - vtx[0]) * (p2[0] - vtx[0]) + (p1[1] - vtx[1]) * (p2[1] - vtx[1])) / (rr * rr)))) * 180 / Math.PI;
                        ang = deg.ToString("0", Br) + "°";
                        if (angSeen.Add(Math.Round(deg) + "|" + Math.Round(vtx[0] / (20 * S)) + "|" + Math.Round(vtx[1] / (20 * S))))
                            v.Angles.Add(new[] { vtx[0], vtx[1], p1[0], p1[1], p2[0], p2[1] });
                    }
                }
                // comprimento de corte ao longo da barra
                double la = Math.Atan2(b[1] - a[1], b[0] - a[0]);
                if (la > Math.PI / 2 + 1e-6) la -= Math.PI; else if (la <= -Math.PI / 2 + 1e-6) la += Math.PI;
                v.Labels.Add(Tuple.Create((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, la, $"{(m.Data.Profile ?? "").ToUpperInvariant().Replace(" ", "")} C={N(Math.Round(L3))}"));
            }

            if (extra != null) chains.AddRange(extra);
            Layout(v, chains);
        }

        /// <summary>Cadeia de cotas: lado (0 embaixo, 1 esquerda, 2 em cima, 3 direita), coordenadas ao longo do lado, onde começam as linhas de chamada, parcial/total.</summary>
        public class Chain
        {
            public int Side; public List<double> Coords; public double Edge; public bool Total;
            /// <summary>Deixa um passo livre antes da linha seguinte: o texto de uma medida pequena sai para fora da linha de cota.</summary>
            public bool Espaco;
            public Chain(int side, List<double> coords, double edge, bool total) { Side = side; Coords = coords; Edge = edge; Total = total; }
        }

        /// <summary>
        /// Distribui as cadeias de cotas em volta do desenho no padrão NBR 10126: primeira linha a 10 mm do objeto,
        /// as seguintes a cada 7 mm; cotas parciais por dentro e a total por fora. Guarda o espaço ocupado em cada lado.
        /// </summary>
        public static void Layout(SheetView v, List<Chain> chains)
        {
            double S = v.Scale;
            var bb = v.Prims != null && v.Prims.Count > 0 ? Draw2D.Bounds(v.Prims) : new[] { -v.ModelW / 2, -v.ModelH / 2, v.ModelW / 2, v.ModelH / 2 };
            var lv = new int[4]; var livre = new bool[4];
            var seen = new HashSet<string>();
            foreach (var ch in chains.OrderBy(c => c.Total ? 1 : 0))
            {
                var cs = ch.Coords.Select(x => Math.Round(x, 1)).Distinct().OrderBy(x => x).ToList();
                var merged = new List<double>();
                foreach (var x in cs) if (merged.Count == 0 || x - merged.Last() > Math.Max(1, 0.5 * S)) merged.Add(x);
                if (merged.Count < 2) continue;
                string key = ch.Side + ":" + string.Join(",", merged.Select(x => Math.Round(x)));
                if (!seen.Add(key)) continue;
                if (livre[ch.Side]) lv[ch.Side]++;
                livre[ch.Side] = ch.Espaco;
                double off = (DrawStd.DimOff1 + DrawStd.DimStep * lv[ch.Side]) * S;
                lv[ch.Side]++;
                for (int i = 0; i + 1 < merged.Count; i++)
                {
                    double c1 = merged[i], c2 = merged[i + 1];
                    switch (ch.Side)
                    {
                        case 0: v.Dims.Add(new[] { c1, ch.Edge, c2, ch.Edge, bb[1] - off, 0 }); break;
                        case 2: v.Dims.Add(new[] { c1, ch.Edge, c2, ch.Edge, bb[3] + off, 0 }); break;
                        case 1: v.Dims.Add(new[] { ch.Edge, c1, ch.Edge, c2, bb[0] - off, 1 }); break;
                        case 3: v.Dims.Add(new[] { ch.Edge, c1, ch.Edge, c2, bb[2] + off, 1 }); break;
                    }
                }
            }
            // espaço ocupado além da janela (o desenho fica a "folga" da borda da janela)
            double Need(int n) => n == 0 ? 0 : DrawStd.DimOff1 + DrawStd.DimStep * (n - 1) + DrawStd.TxCota + 3;
            for (int k = 0; k < 4; k++) if (livre[k]) lv[k]++;      // o texto que sai da última linha também ocupa espaço
            v.DimB = Math.Max(v.DimB, Need(lv[0]) - (bb[1] + v.ModelH / 2) / S);
            v.DimL = Math.Max(v.DimL, Need(lv[1]) - (bb[0] + v.ModelW / 2) / S);
            v.DimT = Math.Max(v.DimT, Need(lv[2]) - (v.ModelH / 2 - bb[3]) / S);
            v.DimR = Math.Max(v.DimR, Need(lv[3]) - (v.ModelW / 2 - bb[2]) / S);
            v.DimB = Math.Max(0, v.DimB); v.DimL = Math.Max(0, v.DimL); v.DimT = Math.Max(0, v.DimT); v.DimR = Math.Max(0, v.DimR);
            if (v.Kind == ViewKind.Detalhe && v.Levels.Count > 0) v.DimL += 12 + v.Levels.Count * 22 + 4 * DrawStd.TxCota;
            v.CallW = v.Callouts.Count == 0 ? 0 : 14 + v.Callouts.Max(c => DrawStd.TextW(c.Item3, DrawStd.TxChamada));
        }

        /// <summary>Ajusta a janela da vista ao desenho (folga de poucos mm de papel), já que as anotações ficam fora dela.</summary>
        public static void Tighten(SheetView v, double marginPaper = 4)
        {
            if (v.Prims == null || v.Prims.Count == 0) return;
            var bb = Draw2D.Bounds(v.Prims);
            double cx = (bb[0] + bb[2]) / 2, cy = (bb[1] + bb[3]) / 2;
            v.BasisOf(out V3 r, out V3 u);
            v.Target = v.Target + r * cx + u * cy;
            foreach (var p in v.Prims) for (int i = 0; i + 1 < p.Pts.Length; i += 2) { p.Pts[i] -= cx; p.Pts[i + 1] -= cy; }
            v.ModelW = bb[2] - bb[0] + 2 * marginPaper * v.Scale;
            v.ModelH = bb[3] - bb[1] + 2 * marginPaper * v.Scale;
        }

        static double[] Centroid(List<double[]> pts) => new[] { pts.Average(q => q[0]), pts.Average(q => q[1]) };

        static double SegDist(double[] p, double[] a, double[] b)
        {
            double dx = b[0] - a[0], dy = b[1] - a[1], l2 = dx * dx + dy * dy;
            double t = l2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / l2));
            double ex = a[0] + t * dx - p[0], ey = a[1] + t * dy - p[1];
            return Math.Sqrt(ex * ex + ey * ey);
        }
    }
}
