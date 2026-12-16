using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HnMetal.Core
{
    /// <summary>2.6: chapa avulsa (retangular, com malha de furos opcional) e comparação de conjuntos.</summary>
    public static partial class ConnectionDefs
    {
        public const string LoosePlate = "CHAPA_AVULSA";

        static ConnDef LoosePlateDef()
        {
            var d = new ConnDef
            {
                Type = LoosePlate, Title = "Chapa avulsa", Subtitle = "Chapa retangular com malha de furos opcional, posta num ponto do desenho",
                Tip = "A chapa nasce no plano de trabalho atual (UCS), com o canto no ponto clicado. Entra na lista de material e no DXF de chapas."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Num("Chapa", "B", "Largura (X)", "mm", ""),
                FieldDef.Num("Chapa", "L", "Comprimento (Y)", "mm", ""),
                FieldDef.Pick("Chapa", "t", "Espessura", Thick, ""),
                FieldDef.Check("Furos", "furos", "Com furos", "Malha de furos centrada na chapa."),
                FieldDef.Pick("Furos", "paraf", "Parafuso", BoltNames, "O furo sai com a folga padrão (diâmetro + 1,5 mm)."),
                FieldDef.Num("Furos", "nx", "Furos em X", "", ""),
                FieldDef.Num("Furos", "sx", "Passo em X", "mm", ""),
                FieldDef.Num("Furos", "ny", "Furos em Y", "", ""),
                FieldDef.Num("Furos", "sy", "Passo em Y", "mm", ""),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                double B = p.Num("B"), L = p.Num("L"), t = p.Num("t");
                if (B <= 0 || L <= 0 || t <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Informe largura, comprimento e espessura.")); return r; }
                var br = CultureInfo.GetCultureInfo("pt-BR");
                r.Add(new CheckItem(CheckLevel.Ok, $"CH {t.ToString("0.##", br)} × {B.ToString("0.#", br)} × {L.ToString("0.#", br)} · {(B * L * t * 7.85e-6).ToString("0.0", br)} kg (sem descontar furos)"));
                if (!p.Bool("furos")) return r;
                var b = Catalog.FindBolt(p["paraf"]);
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha o parafuso dos furos.")); return r; }
                int nx = Math.Max(1, p.Int("nx", 1)), ny = Math.Max(1, p.Int("ny", 1));
                double ex = (B - (nx - 1) * p.Num("sx")) / 2, ey = (L - (ny - 1) * p.Num("sy")) / 2;
                Nbr8800.CheckEdge(r, "Borda em X", ex, b.D, t);
                Nbr8800.CheckEdge(r, "Borda em Y", ey, b.D, t);
                if (nx > 1) Nbr8800.CheckSpacing(r, "Furos em X", p.Num("sx"), b.D, t);
                if (ny > 1) Nbr8800.CheckSpacing(r, "Furos em Y", p.Num("sy"), b.D, t);
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsLoosePlate()
        {
            var p = new ConnParams();
            var b = Catalog.FindBolt(Settings.LastBolt) ?? Catalog.Bolts.FirstOrDefault();
            p.Set("B", 200); p.Set("L", 300); p.Set("t", CommercialOr(9.5));
            p.Set("furos", false); p["paraf"] = b?.Name ?? "";
            p.Set("nx", 2); p.Set("sx", 100); p.Set("ny", 2); p.Set("sy", 200);
            return p;
        }

        /// <summary>Centros dos furos no sistema da chapa (origem no canto).</summary>
        public static List<P2> LoosePlateHoles(ConnParams p)
        {
            var r = new List<P2>();
            if (!p.Bool("furos")) return r;
            int nx = Math.Max(1, p.Int("nx", 1)), ny = Math.Max(1, p.Int("ny", 1));
            double sx = p.Num("sx"), sy = p.Num("sy"), x0 = (p.Num("B") - (nx - 1) * sx) / 2, y0 = (p.Num("L") - (ny - 1) * sy) / 2;
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) r.Add(new P2(x0 + i * sx, y0 + j * sy));
            return r;
        }
    }

    /// <summary>Uma linha da comparação de dois conjuntos de peças.</summary>
    public class SetDiffRow
    {
        public string Item = "";
        public int A, B;
        public bool Equal => A == B;
    }

    public static class SetCompare
    {
        /// <summary>Chave de uma peça linear: perfil, aço e comprimento (arredondado ao mm).</summary>
        public static string Key(MemberData m) => $"{m.Profile} · {m.Material} · {Math.Round(m.Length).ToString("0", CultureInfo.InvariantCulture)} mm";
        public static string Key(PartData p) => (p.Kind == PartKind.Chapa ? "" : p.Kind + " ") + p.Spec + (string.IsNullOrEmpty(p.Material) ? "" : " · " + p.Material);

        /// <summary>Compara as quantidades de cada item nos dois conjuntos; devolve todas as linhas (iguais e diferentes).</summary>
        public static List<SetDiffRow> Diff(IEnumerable<MemberData> ma, IEnumerable<PartData> pa, IEnumerable<MemberData> mb, IEnumerable<PartData> pb)
        {
            Dictionary<string, int> Count(IEnumerable<MemberData> m, IEnumerable<PartData> p)
            {
                var d = new Dictionary<string, int>();
                foreach (var k in m.Select(Key).Concat((p ?? new PartData[0]).Select(Key))) d[k] = d.TryGetValue(k, out int n) ? n + 1 : 1;
                return d;
            }
            var a = Count(ma, pa); var b = Count(mb, pb);
            return a.Keys.Union(b.Keys).OrderBy(k => k, StringComparer.Ordinal)
                .Select(k => new SetDiffRow { Item = k, A = a.TryGetValue(k, out int x) ? x : 0, B = b.TryGetValue(k, out int y) ? y : 0 }).ToList();
        }
    }
}

namespace HnMetal.Core
{
    /// <summary>Tabela de furação (pelos critérios que o programa já usa da NBR 8800) e auditoria de chapas.</summary>
    public static class ShopTables
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        /// <summary>Uma linha por parafuso do catálogo: furo padrão, borda mínima (cortada e laminada) e passo mínimo.</summary>
        public static string HoleTableCsv()
        {
            var sb = new StringBuilder();
            sb.AppendLine("TABELA DE FURAÇÃO (NBR 8800: furo padrão Tabela 12; borda Tabela 14; passo 6.3.9)");
            sb.AppendLine();
            sb.AppendLine("Parafuso;Diâmetro (mm);Furo padrão (mm);Borda mín. cortada (mm);Borda mín. laminada (mm);Passo mín. 3 d (mm);Passo mín. absoluto 2,7 d (mm)");
            foreach (var b in Catalog.Bolts.OrderBy(x => x.Standard, StringComparer.Ordinal).ThenBy(x => x.D))
                sb.AppendLine(string.Join(";", b.Name, b.D.ToString("0.##", Br), b.Hole.ToString("0.##", Br), Nbr8800.MinEdge(b.D).ToString("0.#", Br),
                    Nbr8800.MinEdge(b.D, false).ToString("0.#", Br), Nbr8800.MinSpacing(b.D).ToString("0.#", Br), Nbr8800.MinSpacingAbs(b.D).ToString("0.#", Br)));
            return sb.ToString();
        }

        public class PlateAuditRow { public double Thickness; public int Count; public double Kg; public bool Commercial; }

        /// <summary>Chapas do modelo por espessura; marca as que não estão na tabela de espessuras comerciais do catálogo.</summary>
        public static List<PlateAuditRow> PlateAudit(IEnumerable<PartData> parts) =>
            parts.Where(p => p.Kind == PartKind.Chapa && p.Thickness > 0).GroupBy(p => Math.Round(p.Thickness, 2)).OrderBy(g => g.Key)
                 .Select(g => new PlateAuditRow { Thickness = g.Key, Count = g.Count(), Kg = g.Sum(p => p.WeightKg),
                     Commercial = Catalog.PlateThicknesses.Any(t => Math.Abs(t - g.Key) < 0.06) }).ToList();
    }
}
