using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HnMetal.Core
{
    // =====================================================================================
    // Fabricação (2.4): plano de corte de barras, lista de compras, NC1 (DSTV) e DXF de chapas.
    // Nada aqui muda o modelo: só lê a lista por marca e as chapas e escreve relatórios.
    // =====================================================================================

    /// <summary>Uma peça a cortar: marca, comprimento e quantidade, de um perfil e aço.</summary>
    public class CutPiece
    {
        public string Mark = "", Profile = "", Material = "";
        public double Length;       // mm
        public int Count = 1;
    }

    /// <summary>Uma barra de estoque com os cortes que saem dela.</summary>
    public class CutBar
    {
        public double Stock;                                    // comprimento da barra (mm)
        public List<CutPiece> Cuts = new List<CutPiece>();      // um item por corte (Count = 1)
        public double Used;                                     // soma dos cortes + perdas de serra + pontas
        public double Left => Math.Max(0, Stock - Used);        // sobra (retalho)
    }

    public class CutGroup
    {
        public string Profile = "", Material = "";
        public double Stock, KgM;
        public List<CutBar> Bars = new List<CutBar>();
        public List<CutPiece> TooLong = new List<CutPiece>();   // peças maiores que a barra: emendar ou barra especial
        public double CutLength => Bars.Sum(b => b.Cuts.Sum(c => c.Length));
        public double StockLength => Bars.Count * Stock;
        public double WastePct => StockLength > 0 ? 100 * (1 - CutLength / StockLength) : 0;
    }

    public static class CutPlan
    {
        /// <summary>
        /// Plano de corte por perfil e aço: as peças entram da maior para a menor, cada uma na barra em que sobra menos
        /// espaço depois dela (melhor encaixe). <paramref name="kerf"/> é a perda da serra por corte;
        /// <paramref name="trim"/> é o que se descarta em cada ponta da barra.
        /// </summary>
        public static List<CutGroup> Build(IEnumerable<CutPiece> pieces, Func<string, double> stockOf, double kerf, double trim)
        {
            kerf = Math.Max(0, kerf); trim = Math.Max(0, trim);
            var res = new List<CutGroup>();
            foreach (var g in pieces.Where(p => p.Length > 0 && p.Count > 0).GroupBy(p => p.Profile + "\u0001" + p.Material).OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                var f = g.First();
                var cg = new CutGroup { Profile = f.Profile, Material = f.Material, Stock = stockOf(f.Profile), KgM = Catalog.Find(f.Profile)?.KgM ?? 0 };
                double util = cg.Stock - 2 * trim;
                var unit = new List<CutPiece>();
                foreach (var p in g)
                    for (int i = 0; i < p.Count; i++) unit.Add(new CutPiece { Mark = p.Mark, Profile = p.Profile, Material = p.Material, Length = p.Length });
                foreach (var p in unit.OrderByDescending(x => x.Length).ThenBy(x => x.Mark, StringComparer.Ordinal))
                {
                    if (p.Length > util + 1e-6) { Merge(cg.TooLong, p); continue; }
                    CutBar best = null; double bestLeft = double.MaxValue;
                    foreach (var b in cg.Bars)
                    {
                        double left = cg.Stock - b.Used - p.Length - kerf;
                        if (left >= -kerf - 1e-6 && left < bestLeft) { best = b; bestLeft = left; }   // o último corte dispensa a perda da serra
                    }
                    if (best == null) { best = new CutBar { Stock = cg.Stock, Used = 2 * trim }; cg.Bars.Add(best); }
                    best.Cuts.Add(p); best.Used = Math.Min(cg.Stock, best.Used + p.Length + kerf);
                }
                res.Add(cg);
            }
            return res;
        }

        static void Merge(List<CutPiece> list, CutPiece p)
        {
            var e = list.FirstOrDefault(x => x.Mark == p.Mark && Math.Abs(x.Length - p.Length) < 0.5);
            if (e != null) e.Count++; else list.Add(new CutPiece { Mark = p.Mark, Profile = p.Profile, Material = p.Material, Length = p.Length, Count = 1 });
        }

        /// <summary>Peças a cortar a partir da lista por marca (uma linha por marca).</summary>
        public static List<CutPiece> FromMarks(IEnumerable<MarkRow> rows) =>
            rows.Where(r => !r.UnknownProfile && r.LengthMm > 0)
                .Select(r => new CutPiece { Mark = r.Mark, Profile = r.Profile, Material = r.Material, Length = r.LengthMm, Count = r.Count }).ToList();

        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        static string N(double v, string f = "0.#") => v.ToString(f, Br);

        /// <summary>Barras iguais (mesmos cortes) viram uma linha com a quantidade.</summary>
        public static string ToCsv(List<CutGroup> plan, string obra, double kerf, double trim)
        {
            var sb = new StringBuilder();
            sb.AppendLine("PLANO DE CORTE DE BARRAS;" + obra);
            sb.AppendLine($"Perda da serra por corte (mm);{N(kerf)};Descarte em cada ponta (mm);{N(trim)}");
            sb.AppendLine();
            sb.AppendLine("Perfil;Aço;Barra (mm);Qtd. de barras;Cortes (marca = comprimento);Sobra por barra (mm)");
            foreach (var g in plan)
            {
                foreach (var grp in g.Bars.GroupBy(b => Pattern(b)))
                    sb.AppendLine($"{g.Profile};{g.Material};{N(g.Stock)};{grp.Count()};{grp.Key};{N(grp.First().Left, "0")}");
                foreach (var t in g.TooLong)
                    sb.AppendLine($"{g.Profile};{g.Material};{N(g.Stock)};—;{t.Count} × {t.Mark} = {N(t.Length, "0")} MAIOR QUE A BARRA: emendar ou comprar barra especial;—");
            }
            sb.AppendLine();
            sb.AppendLine("RESUMO");
            sb.AppendLine("Perfil;Aço;Barra (mm);Barras;Cortado (m);Comprado (m);Perda (%);Peso comprado (kg)");
            foreach (var g in plan)
                sb.AppendLine($"{g.Profile};{g.Material};{N(g.Stock)};{g.Bars.Count};{N(g.CutLength / 1000, "0.00")};{N(g.StockLength / 1000, "0.00")};{N(g.WastePct, "0.0")};{N(g.StockLength / 1000 * g.KgM, "0.0")}");
            return sb.ToString();
        }

        public static string Pattern(CutBar b) =>
            string.Join(" + ", b.Cuts.GroupBy(c => c.Mark + "=" + N(c.Length, "0")).Select(x => (x.Count() > 1 ? x.Count() + " × " : "") + x.Key));
    }

    /// <summary>Lista de compras: barras por perfil (do plano de corte), chapas por espessura e fixadores por tipo.</summary>
    public class PurchaseRow
    {
        public string Class = "", Item = "", Material = "", Unit = "";
        public double Quantity, Kg;
        public string Note = "";
    }

    public static class Purchase
    {
        public static List<PurchaseRow> Build(List<CutGroup> plan, IEnumerable<PartData> parts)
        {
            var rows = new List<PurchaseRow>();
            foreach (var g in plan)
            {
                if (g.Bars.Count > 0)
                    rows.Add(new PurchaseRow { Class = "Perfil", Item = $"{g.Profile} — barra de {g.Stock / 1000:0.##} m".Replace('.', ','), Material = g.Material, Unit = "barra",
                        Quantity = g.Bars.Count, Kg = g.StockLength / 1000 * g.KgM, Note = $"perda {g.WastePct.ToString("0.0", CultureInfo.GetCultureInfo("pt-BR"))} %" });
                foreach (var t in g.TooLong)
                    rows.Add(new PurchaseRow { Class = "Perfil", Item = $"{g.Profile} — peça {t.Mark} de {t.Length:0} mm", Material = g.Material, Unit = "peça", Quantity = t.Count,
                        Kg = t.Count * t.Length / 1000 * g.KgM, Note = "maior que a barra: emendar ou barra especial" });
            }
            var ps = (parts ?? new PartData[0]).ToList();
            foreach (var g in ps.Where(p => p.Kind == PartKind.Chapa && p.Thickness > 0).GroupBy(p => p.Thickness.ToString("0.###", CultureInfo.InvariantCulture) + "\u0001" + p.Material).OrderBy(x => x.First().Thickness))
            {
                var f = g.First();
                rows.Add(new PurchaseRow { Class = "Chapa", Item = "CH " + f.Thickness.ToString("0.##", CultureInfo.GetCultureInfo("pt-BR")) + " mm", Material = f.Material, Unit = "m²",
                    Quantity = g.Sum(p => p.AreaMm2) / 1e6, Kg = g.Sum(p => p.WeightKg), Note = $"{g.Count()} peça(s); área líquida, sem perda de corte" });
            }
            foreach (var kind in new[] { PartKind.Parafuso, PartKind.Chumbador, PartKind.Esticador })
                foreach (var g in ps.Where(p => p.Kind == kind).GroupBy(p => (string.IsNullOrEmpty(p.Group) ? p.Spec : p.Group) + "\u0001" + p.Material).OrderBy(x => x.Key, StringComparer.Ordinal))
                {
                    var f = g.First();
                    rows.Add(new PurchaseRow { Class = kind == PartKind.Parafuso ? "Parafuso" : kind == PartKind.Chumbador ? "Chumbador" : "Esticador",
                        Item = string.IsNullOrEmpty(f.Group) ? f.Spec : f.Group, Material = f.Material, Unit = "un", Quantity = g.Count(), Kg = g.Sum(p => p.WeightKg) });
                }
            return rows;
        }

        public static string ToCsv(List<PurchaseRow> rows, string obra)
        {
            var br = CultureInfo.GetCultureInfo("pt-BR");
            var sb = new StringBuilder();
            sb.AppendLine("LISTA DE COMPRAS;" + obra);
            sb.AppendLine();
            sb.AppendLine("Classe;Item;Aço / material;Quantidade;Unidade;Peso (kg);Observação");
            foreach (var r in rows)
                sb.AppendLine($"{r.Class};{r.Item};{r.Material};{r.Quantity.ToString(r.Unit == "m²" ? "0.00" : "0", br)};{r.Unit};{r.Kg.ToString("0.0", br)};{r.Note}");
            sb.AppendLine();
            sb.AppendLine($"Peso total (kg);{rows.Sum(r => r.Kg).ToString("0.0", br)}");
            return sb.ToString();
        }
    }

    /// <summary>
    /// Arquivo NC1 (DSTV) de uma peça linear: cabeçalho (bloco ST: perfil, comprimento, quantidade e aço), contorno
    /// com recortes e entalhes (AK) e furos avulsos (BO). Os furos das ligações não vão.
    /// </summary>
    public static class Nc1
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) => v.ToString("0.00", Inv);

        public static string Code(ShapeKind s)
        {
            switch (s)
            {
                case ShapeKind.I: return "I";
                case ShapeKind.U: return "U";
                case ShapeKind.L: return "L";
                case ShapeKind.TR: return "M";
                case ShapeKind.TC: return "RO";
                case ShapeKind.BR: return "RU";
                case ShapeKind.FB: return "B";
                case ShapeKind.T: return "T";
                case ShapeKind.Z: case ShapeKind.ZE: return "Z";
                case ShapeKind.CA: case ShapeKind.COMP: return "SO";
                default: return "C";      // U e Ue dobrados
            }
        }

        public static string Build(string obra, string desenho, string mark, Profile p, string material, int count, double length, string holes = null, string cuts = null, string endCuts = null)
        {
            double tf = p.Shape == ShapeKind.I || p.Shape == ShapeKind.U || p.Shape == ShapeKind.T ? p.Tf : p.Shape == ShapeKind.FB ? p.D : p.T;
            double tw = p.Shape == ShapeKind.I || p.Shape == ShapeKind.U || p.Shape == ShapeKind.T ? p.Tw : p.Shape == ShapeKind.FB ? p.D : p.T;
            double h = p.Shape == ShapeKind.FB ? p.Bf : p.D;
            double b = p.Shape == ShapeKind.TC || p.Shape == ShapeKind.BR ? p.D : p.Bf;
            if (p.Shape == ShapeKind.BR) { tf = 0; tw = 0; }
            var sb = new StringBuilder();
            sb.Append("ST\r\n");
            sb.Append("** HN METAL DET - cabecalho para serra, furos avulsos, recortes e entalhes; furos das ligacoes nao incluidos\r\n");
            foreach (var s in new[]
            {
                Ascii(obra), Ascii(desenho), "1", Ascii(mark), Ascii(material), count.ToString(Inv), Ascii(p.Name), Code(p.Shape),
                F(length), F(h), F(b), F(tf), F(tw), F(0), p.KgM.ToString("0.000", Inv), (SectionGeometry.PaintPerimeter(p) / 1000).ToString("0.000", Inv),
                F(0), F(0), F(0), F(0), "", "", "", ""
            })
                sb.Append("  ").Append(s).Append("\r\n");
            sb.Append(EndCuts.Nc1Note(endCuts));         // cortes inclinados e boca de lobo: só o aviso (2.15)
            sb.Append(MemberCuts.Nc1Blocks(p, length, cuts));   // contorno com os recortes e entalhes (HN_RECORTE, HN_ENTALHE)
            sb.Append(MemberHoles.Nc1Block(p, holes));   // furos avulsos (HN_FURO); os das ligações não entram
            sb.Append("EN\r\n");
            return sb.ToString();
        }

        /// <summary>NC1 pede texto simples: tira acentos e caracteres fora do ASCII.</summary>
        public static string Ascii(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var d = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in d)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c < 128 ? c : '_');
            return sb.ToString().Trim();
        }

        public static string FileName(string mark, string profile) =>
            new string((string.IsNullOrWhiteSpace(mark) ? Ascii(profile) : Ascii(mark)).Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_').ToArray());
    }

    /// <summary>DXF (R12, texto) de uma chapa plana: contorno na camada CONTORNO e furos na camada FUROS, em mm, escala 1:1.</summary>
    public static class PlateDxf
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) => v.ToString("0.###", Inv);

        public class Plate
        {
            public List<double[]> Contour = new List<double[]>();   // x, y
            public List<double[]> Holes = new List<double[]>();     // cx, cy, diâmetro
            public double Thickness;
        }

        /// <summary>Lê a forma gravada "PL|z0|t|x,y;x,y;…|cx,cy,d;…". Devolve null se a peça não é uma chapa plana simples.</summary>
        public static Plate Parse(string shape)
        {
            if (string.IsNullOrEmpty(shape) || !shape.StartsWith("PL|") || shape.Contains("&")) return null;
            var f = shape.Split('|');
            if (f.Length < 4) return null;
            double D(string s) { double.TryParse(s, NumberStyles.Float, Inv, out double v); return v; }
            var pl = new Plate { Thickness = D(f[2]) };
            foreach (var x in f[3].Split(';').Where(s => s.Length > 0)) { var a = x.Split(','); if (a.Length >= 2) pl.Contour.Add(new[] { D(a[0]), D(a[1]) }); }
            if (f.Length > 4)
                foreach (var x in f[4].Split(';').Where(s => s.Length > 0)) { var a = x.Split(','); if (a.Length >= 3) pl.Holes.Add(new[] { D(a[0]), D(a[1]), D(a[2]) }); }
            if (pl.Contour.Count < 3) return null;
            double x0 = pl.Contour.Min(p => p[0]), y0 = pl.Contour.Min(p => p[1]);          // canto inferior esquerdo na origem
            foreach (var p in pl.Contour) { p[0] -= x0; p[1] -= y0; }
            foreach (var h in pl.Holes) { h[0] -= x0; h[1] -= y0; }
            return pl;
        }

        public static string Build(Plate pl)
        {
            var sb = new StringBuilder();
            void G(int code, string v) { sb.Append(code.ToString(Inv)).Append("\r\n").Append(v).Append("\r\n"); }
            G(0, "SECTION"); G(2, "ENTITIES");
            G(0, "POLYLINE"); G(8, "CONTORNO"); G(66, "1"); G(70, "1");
            foreach (var p in pl.Contour) { G(0, "VERTEX"); G(8, "CONTORNO"); G(10, F(p[0])); G(20, F(p[1])); G(30, "0"); }
            G(0, "SEQEND");
            foreach (var h in pl.Holes) { G(0, "CIRCLE"); G(8, "FUROS"); G(10, F(h[0])); G(20, F(h[1])); G(30, "0"); G(40, F(h[2] / 2)); }
            G(0, "ENDSEC"); G(0, "EOF");
            return sb.ToString();
        }
    }

    // =====================================================================================
    // Colisão entre peças lineares (2.4): caixas orientadas pela seção, teste por eixos separadores.
    // =====================================================================================

    public class ClashBox
    {
        public string Handle = "", Label = "";
        public V3 P1, P2;            // pontas da peça
        public V3 C;                 // centro
        public V3[] A = new V3[3];   // eixos unitários
        public bool Rod;             // barra redonda de até 25 mm (tirante, corrente)
        public double[] H = new double[3];   // meias-medidas
    }

    public class ClashHit
    {
        public ClashBox A, B;
        public double Depth;         // quanto uma entra na outra (mm), pela caixa envolvente da seção
        public bool AtEnd;           // a ponta de uma está dentro da outra: encontro de nó (normal em nó soldado ou antes da ligação)
        public bool RodCross => A.Rod && B.Rod;   // dois tirantes finos que se cruzam no meio: na obra um passa ao lado do outro
    }

    public static class Clash
    {
        /// <summary>Caixa envolvente da peça: comprimento × caixa da seção (com o alinhamento e o giro dela).</summary>
        public static ClashBox BoxOf(MemberSnap m)
        {
            var prof = Catalog.Find(m.Data.Profile);
            if (prof == null) return null;
            V3 p1 = new V3(m.X1, m.Y1, m.Z1), p2 = new V3(m.X2, m.Y2, m.Z2);
            double len = (p2 - p1).Len;
            if (len < 1) return null;
            Draw2D.MemberFrame(p1, p2, m.Data.RotationDeg, out V3 x, out V3 y, out V3 z);
            double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue;
            foreach (var l in SectionGeometry.Loops(prof, m.Data.Justify))
            {
                if (l.Hole) continue;
                if (l.IsCircle) { x0 = Math.Min(x0, l.Center.X - l.Radius); x1 = Math.Max(x1, l.Center.X + l.Radius); y0 = Math.Min(y0, l.Center.Y - l.Radius); y1 = Math.Max(y1, l.Center.Y + l.Radius); }
                else foreach (var p in l.Points) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y); }
            }
            if (x0 > x1) return null;
            return new ClashBox
            {
                Rod = prof.Shape == ShapeKind.BR && prof.D <= 25.4,
                P1 = p1, P2 = p2, Handle = m.Handle, Label = (string.IsNullOrEmpty(m.Data.Mark) ? "" : m.Data.Mark + " · ") + m.Data.Profile,
                C = p1 + z * (len / 2) + x * ((x0 + x1) / 2) + y * ((y0 + y1) / 2),
                A = new[] { x, y, z }, H = new[] { (x1 - x0) / 2, (y1 - y0) / 2, len / 2 }
            };
        }

        /// <summary>Pares "A|B" (nos dois sentidos) de peças unidas por uma ligação do programa: o encontro já foi tratado. Junta os hospedeiros de todas as partes da mesma ligação e os guardados nos parâmetros (a emenda de cumeeira guarda a segunda viga em _hostB).</summary>
        public static HashSet<string> Linked(IEnumerable<PartSnap> parts)
        {
            var res = new HashSet<string>(); int avulsa = 0;
            foreach (var g in parts.GroupBy(p => string.IsNullOrEmpty(p.Data.ConnId) ? "?" + avulsa++ : p.Data.ConnId))
            {
                var h = g.SelectMany(p => (p.Data.Hosts ?? "").Split(',')).ToList();
                foreach (var p in g.Where(p => !string.IsNullOrEmpty(p.Data.Params)))
                    h.AddRange(ConnParams.Parse(p.Data.Params).Values.Where(v => v.Key.StartsWith("_host")).SelectMany(v => (v.Value ?? "").Split(',')));
                var l = h.Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList();
                foreach (var a in l) foreach (var b in l) if (a != b) res.Add(a + "|" + b);
            }
            return res;
        }

        /// <summary>Quanto duas caixas se penetram (0 = não se tocam). Teste dos 15 eixos separadores.</summary>
        public static double Depth(ClashBox a, ClashBox b)
        {
            var axes = new List<V3>(15);
            axes.AddRange(a.A); axes.AddRange(b.A);
            foreach (var u in a.A) foreach (var v in b.A) { var c = u.Cross(v); if (c.Len > 1e-6) axes.Add(c.Unit); }
            V3 d = b.C - a.C; double min = double.MaxValue;
            foreach (var ax in axes)
            {
                double ra = 0, rb = 0;
                for (int i = 0; i < 3; i++) { ra += a.H[i] * Math.Abs(a.A[i].Dot(ax)); rb += b.H[i] * Math.Abs(b.A[i].Dot(ax)); }
                double ov = ra + rb - Math.Abs(d.Dot(ax));
                if (ov <= 0) return 0;
                if (ov < min) min = ov;
            }
            return min;
        }

        /// <summary>Pares de peças que entram uma na outra mais do que <paramref name="tol"/> mm, do pior para o melhor.</summary>
        public static List<ClashHit> Find(IList<ClashBox> boxes, double tol)
        {
            var hits = new List<ClashHit>();
            var rad = boxes.Select(b => Math.Sqrt(b.H[0] * b.H[0] + b.H[1] * b.H[1] + b.H[2] * b.H[2])).ToArray();
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    if (boxes[i].C.Dist(boxes[j].C) > rad[i] + rad[j]) continue;
                    double dp = Depth(boxes[i], boxes[j]);
                    if (dp > tol) hits.Add(new ClashHit { A = boxes[i], B = boxes[j], Depth = dp,
                        AtEnd = Inside(boxes[i], boxes[j].P1) || Inside(boxes[i], boxes[j].P2) || Inside(boxes[j], boxes[i].P1) || Inside(boxes[j], boxes[i].P2) });
                }
            return hits.OrderByDescending(h => h.Depth).ToList();
        }

        /// <summary>O ponto está dentro da caixa (com 25 mm de margem)?</summary>
        static bool Inside(ClashBox b, V3 p)
        {
            V3 d = p - b.C;
            for (int i = 0; i < 3; i++) if (Math.Abs(d.Dot(b.A[i])) > b.H[i] + 25) return false;
            return true;
        }

        /// <summary>Parafusos no mesmo lugar (ligações lançadas duas vezes): devolve os grupos de handles.</summary>
        public static List<List<string>> OverlappingBolts(IEnumerable<PartSnap> parts, double tol = 1.0)
        {
            var bolts = parts.Where(p => p.Data.Kind == PartKind.Parafuso || p.Data.Kind == PartKind.Chumbador).ToList();
            var res = new List<List<string>>();
            var used = new HashSet<int>();
            var all = bolts.Select((b, i) => new { b, i }).OrderBy(x => x.b.X).ToList();
            for (int a = 0; a < all.Count; a++)
            {
                if (used.Contains(all[a].i)) continue;
                var g = new List<string> { all[a].b.Handle };
                for (int c = a + 1; c < all.Count && all[c].b.X - all[a].b.X <= tol; c++)
                {
                    if (used.Contains(all[c].i)) continue;
                    if (Math.Abs(all[c].b.Y - all[a].b.Y) <= tol && Math.Abs(all[c].b.Z - all[a].b.Z) <= tol && SameAxis(all[a].b, all[c].b)) { g.Add(all[c].b.Handle); used.Add(all[c].i); }
                }
                if (g.Count > 1) res.Add(g);
            }
            return res;
        }

        static bool SameAxis(PartSnap a, PartSnap b)
        {
            if (a.M == null || b.M == null || a.M.Length < 16 || b.M.Length < 16) return true;
            var za = new V3(a.M[2], a.M[6], a.M[10]).Unit; var zb = new V3(b.M[2], b.M[6], b.M[10]).Unit;
            return Math.Abs(za.Dot(zb)) > 0.99;
        }
    }
}

namespace HnMetal.Core
{
    /// <summary>Monta os relatórios de fabricação a partir do modelo lido (usado pelos comandos e pelos testes).</summary>
    public static class FabReports
    {
        /// <summary>"Misto": 12 m para perfis I/H e 6 m para os demais; ou um comprimento único.</summary>
        public static Func<string, double> StockRule(string choice)
        {
            if (choice == "6000") return _ => 6000;
            if (choice == "12000") return _ => 12000;
            return name => Catalog.Find(name)?.Shape == ShapeKind.I ? 12000 : 6000;
        }

        public static List<CutGroup> Plan(ModelSnapshot snap, string stock, double kerf, double trim) =>
            CutPlan.Build(CutPlan.FromMarks(MarkList.Build(snap.Members.Select(m => m.Data))), StockRule(stock), kerf, trim);

        /// <summary>Um NC1 por marca de peça linear e um DXF por chapa diferente. Devolve nome do arquivo → conteúdo.</summary>
        public static Dictionary<string, string> NcFiles(ModelSnapshot snap, out int nc, out int dxf, out int semForma)
        {
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string obra = snap.Project?.Info?.Obra ?? "", num = snap.Project?.Info?.Numero ?? "";
            nc = 0; dxf = 0; semForma = 0;
            foreach (var r in MarkList.Build(snap.Members.Select(m => m.Data)))
            {
                var p = Catalog.Find(r.Profile);
                if (p == null || r.LengthMm <= 0) continue;
                string name = Unique(files, Nc1.FileName(r.Mark, r.Profile), ".nc1");
                var dono = snap.Members.FirstOrDefault(m => (m.Data.Mark ?? "").Trim() == r.Mark)?.Data;
                files[name] = Nc1.Build(obra, num, r.Mark, p, r.Material, r.Count, r.LengthMm, dono?.Holes, dono?.Cuts, dono?.EndCuts); nc++;
            }
            string Key(string sh) { var f = (sh ?? "").Split('|'); if (f.Length > 2) f[1] = "0"; return string.Join("|", f); }
            int n = 0;
            var chapas = snap.Parts.Where(x => x.Data.Kind == PartKind.Chapa).ToList();
            foreach (var g in chapas.Where(x => PlateDxf.Parse(x.Data.Shape) != null).GroupBy(x => x.Data.Spec + "#" + x.Data.Material + "#" + Key(x.Data.Shape))
                                    .OrderBy(x => x.First().Data.Thickness).ThenByDescending(x => x.First().Data.AreaMm2))
            {
                n++;
                var pl = PlateDxf.Parse(g.First().Data.Shape);
                string t = pl.Thickness.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', '_');
                files[Unique(files, $"CH{n}_esp{t}_qtd{g.Count()}", ".dxf")] = PlateDxf.Build(pl); dxf++;
            }
            semForma = chapas.Count(x => PlateDxf.Parse(x.Data.Shape) == null);
            return files;
        }

        static string Unique(Dictionary<string, string> files, string baseName, string ext)
        {
            if (string.IsNullOrEmpty(baseName)) baseName = "peca";
            string n = baseName + ext; int k = 2;
            while (files.ContainsKey(n)) n = baseName + "_" + (k++) + ext;
            return n;
        }
    }
}
