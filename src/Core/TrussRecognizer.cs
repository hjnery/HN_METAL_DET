using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>Trecho reto de banzo: várias barras do modelo de cálculo, alinhadas, viram UMA peça.</summary>
    public class RecRun
    {
        public string Role, Profile, Material;
        public V3 A, B;
        public List<CisBar> Bars = new List<CisBar>();
        public double Length => A.Dist(B);
    }

    /// <summary>Treliça reconhecida no modelo importado: banzos (em trechos retos), montantes e diagonais de um plano.</summary>
    public class RecTruss
    {
        public V3 N;                    // normal horizontal do plano
        public V3 Along;                // direção do vão
        public double Plane;            // posição do plano ao longo de N
        public List<RecRun> Chords = new List<RecRun>();
        public List<CisBar> Monts = new List<CisBar>(), Diags = new List<CisBar>();
        public double S0, S1;           // extensão ao longo do vão
        public IEnumerable<CisBar> Bars => Chords.SelectMany(c => c.Bars).Concat(Monts).Concat(Diags);
    }

    /// <summary>
    /// Reconhece as treliças num modelo de barras vindo do cálculo (CYPE 3D). O modelo de cálculo tem só eixos: barras
    /// de nó a nó, banzos picados a cada nó. Para detalhar é preciso saber o que é cada coisa: aqui as barras com função
    /// de banzo, diagonal e montante são agrupadas por plano vertical e por ligação entre si, e os banzos são
    /// emendados em trechos retos contínuos.
    /// </summary>
    public static class TrussRecognizer
    {
        static V3 P(CisNode n) => new V3(n.X, n.Y, n.Z);
        static bool IsWeb(CisBar b) => b.Role == Roles.Diagonal || b.Role == Roles.Montante;
        static bool IsChord(CisBar b) => b.Role == Roles.BanzoSup || b.Role == Roles.BanzoInf;

        public static List<RecTruss> Find(CisModel m)
        {
            var res = new List<RecTruss>();
            var tb = m.Bars.Where(b => (IsWeb(b) || IsChord(b)) && b.N1 != null && b.N2 != null).ToList();
            if (tb.Count < 4) return res;
            // dois sentidos possíveis de plano (X = const ou Y = const): cada barra vai para o plano em que está contida
            foreach (var n in new[] { new V3(1, 0, 0), new V3(0, 1, 0) })
            {
                var inPlane = tb.Where(b => Math.Abs((P(b.N2) - P(b.N1)).Dot(n)) < 5 && Math.Abs((P(b.N2) - P(b.N1)).Dot(new V3(n.Y, n.X, 0))) + Math.Abs(b.N2.Z - b.N1.Z) > 50).ToList();
                foreach (var g in inPlane.GroupBy(b => Math.Round(P(b.N1).Dot(n) / 20)))
                {
                    var bars = g.ToList();
                    if (!bars.Any(IsWeb) || bars.Count(IsChord) < 2) continue;
                    // componentes ligados: a ponta de uma barra encosta (até 60 mm) no eixo de outra. Não exige nó comum:
                    // em modelo vindo de malha 3D o eixo do banzo não passa exatamente pelo nó das diagonais.
                    double SegD(V3 q, V3 a, V3 c) { V3 d = c - a; double l2 = d.Dot(d); double u = l2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, (q - a).Dot(d) / l2)); return q.Dist(a + d * u); }
                    bool Touch(CisBar x, CisBar y)
                    {
                        V3 a = P(x.N1), b = P(x.N2), c = P(y.N1), d = P(y.N2);
                        return Math.Min(Math.Min(SegD(a, c, d), SegD(b, c, d)), Math.Min(SegD(c, a, b), SegD(d, a, b))) < 60;
                    }
                    var left = new List<CisBar>(bars);
                    while (left.Count > 0)
                    {
                        var comp = new List<CisBar> { left[0] }; left.RemoveAt(0);
                        bool grew = true;
                        while (grew)
                        {
                            grew = false;
                            for (int i = left.Count - 1; i >= 0; i--)
                                if (comp.Any(c => Touch(c, left[i]))) { comp.Add(left[i]); left.RemoveAt(i); grew = true; }
                        }
                        if (!comp.Any(b => b.Role == Roles.BanzoSup) || !comp.Any(b => b.Role == Roles.BanzoInf) || comp.Count(IsWeb) < 2) continue;
                        V3 along = new V3(n.Y, n.X, 0);
                        var t = new RecTruss { N = n, Along = along, Plane = P(comp[0].N1).Dot(n) };
                        t.Monts = comp.Where(b => b.Role == Roles.Montante).ToList();
                        t.Diags = comp.Where(b => b.Role == Roles.Diagonal).ToList();
                        foreach (string role in new[] { Roles.BanzoInf, Roles.BanzoSup })
                            t.Chords.AddRange(Runs(comp.Where(b => b.Role == role).ToList(), along, role));
                        var all = comp.SelectMany(b => new[] { P(b.N1).Dot(along), P(b.N2).Dot(along) }).ToList();
                        t.S0 = all.Min(); t.S1 = all.Max();
                        res.Add(t);
                    }
                }
            }
            // uma barra só pode pertencer a uma treliça (o plano com mais barras fica com ela)
            var seen = new HashSet<CisBar>(); var final = new List<RecTruss>();
            foreach (var t in res.OrderByDescending(t => t.Bars.Count()))
            {
                if (t.Bars.Any(seen.Contains)) continue;
                foreach (var b in t.Bars) seen.Add(b);
                final.Add(t);
            }
            return final.OrderBy(t => t.N.X > 0.5 ? 0 : 1).ThenBy(t => t.Plane).ThenBy(t => t.S0).ToList();
        }

        /// <summary>Emenda as barras de um banzo em trechos retos: mesma seção, encostadas e alinhadas (desvio até 0,3°).</summary>
        static List<RecRun> Runs(List<CisBar> bars, V3 along, string role)
        {
            var res = new List<RecRun>();
            var segs = bars.Select(b => { V3 a = P(b.N1), c = P(b.N2); return a.Dot(along) <= c.Dot(along) ? new { b, a, c } : new { b, a = c, c = a }; })
                           .OrderBy(x => x.a.Dot(along)).ThenBy(x => x.a.Z).ToList();
            var used = new HashSet<CisBar>();
            foreach (var s0 in segs)
            {
                if (used.Contains(s0.b)) continue;
                var run = new RecRun { Role = role, Profile = s0.b.Section?.Mapped ?? "", Material = s0.b.Material ?? "", A = s0.a, B = s0.c };
                run.Bars.Add(s0.b); used.Add(s0.b);
                bool grew = true;
                while (grew)
                {
                    grew = false;
                    foreach (var s in segs)
                    {
                        if (used.Contains(s.b) || (s.b.Section?.Mapped ?? "") != run.Profile) continue;
                        if (s.a.Dist(run.B) > 2) continue;
                        V3 d0 = (run.B - run.A).Unit, d1 = (s.c - s.a).Unit;
                        if (d0.Cross(d1).Len > 0.005) continue;                 // quebra de direção (cumeeira): outro trecho
                        run.B = s.c; run.Bars.Add(s.b); used.Add(s.b); grew = true; break;
                    }
                }
                res.Add(run);
            }
            return res;
        }
    }
}
