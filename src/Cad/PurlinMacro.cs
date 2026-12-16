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
    /// Macro de terças: uma terça por vão entre os apoios selecionados (vigas, banzos ou tesouras), nas posições
    /// dadas ao longo da água. A face de cima de cada apoio define o plano onde a terça assenta.
    /// </summary>
    public static class PurlinMacro
    {
        public class Support
        {
            public MemberGeo G;
            public Point3d Low, High;            // pontas da face de cima: a de baixo (beiral) e a de cima (cumeeira)
            public double Len => Low.DistanceTo(High);
            public Vector3d Dir => (High - Low).GetNormal();
            public Point3d At(double s, bool fromHigh) => fromHigh ? High - Dir * s : Low + Dir * s;
        }

        public class Water
        {
            public List<Support> Sup = new List<Support>();
            public double Length;                // comprimento da água = o menor apoio
            public List<double> Spans = new List<double>();
            public double SlopePct;
            public string SpansText => string.Join(";", Spans.Select(v => v.ToString("0.#", CultureInfo.InvariantCulture)));
        }

        /// <summary>Ordena os apoios pela vizinhança (serve para cobertura reta ou em curva) e mede a água.</summary>
        public static Water Read(IEnumerable<MemberGeo> geos)
        {
            var w = new Water();
            var list = new List<Support>();
            foreach (var g in geos.Where(x => x != null && x.Profile != null && !x.IsVertical && x.Length > 10))
            {
                Point3d a = g.At(0, g.YTop, 0), b = g.At(0, g.YTop, g.Length);
                list.Add(new Support { G = g, Low = a, High = b });
            }
            if (list.Count == 0) return w;
            // cadeia pelo vizinho mais próximo, começando pelo apoio mais afastado do centro
            Point3d Mid(Support s) => s.Low + (s.High - s.Low) * 0.5;
            var c = new Point3d(list.Average(s => Mid(s).X), list.Average(s => Mid(s).Y), list.Average(s => Mid(s).Z));
            var cur = list.OrderByDescending(s => Mid(s).DistanceTo(c)).ThenBy(s => Mid(s).X).ThenBy(s => Mid(s).Y).First();
            var rest = new List<Support>(list); rest.Remove(cur); w.Sup.Add(cur);
            while (rest.Count > 0)
            {
                var nx = rest.OrderBy(s => Mid(s).DistanceTo(Mid(cur))).First();
                rest.Remove(nx); w.Sup.Add(nx); cur = nx;
            }
            // ponta de baixo: a mais baixa; em apoio horizontal, a do mesmo lado do apoio anterior
            for (int i = 0; i < w.Sup.Count; i++)
            {
                var s = w.Sup[i];
                bool troca;
                if (Math.Abs(s.High.Z - s.Low.Z) > 1) troca = s.High.Z < s.Low.Z;
                else if (i == 0) troca = false;
                else troca = s.High.DistanceTo(w.Sup[i - 1].Low) < s.Low.DistanceTo(w.Sup[i - 1].Low);
                if (troca) { var t = s.Low; s.Low = s.High; s.High = t; }
            }
            w.Length = w.Sup.Min(s => s.Len);
            for (int i = 0; i + 1 < w.Sup.Count; i++) w.Spans.Add(Math.Round(w.Sup[i].Low.DistanceTo(w.Sup[i + 1].Low), 1));
            var d0 = w.Sup[0].Dir; double h = Math.Sqrt(d0.X * d0.X + d0.Y * d0.Y);
            w.SlopePct = h > 1e-6 ? Math.Round(Math.Abs(d0.Z) / h * 100, 1) : 0;
            return w;
        }

        /// <summary>Cria as terças. Devolve as peças criadas; as mensagens explicam o que ficou de fora.</summary>
        public static List<ObjectId> Build(Database db, Transaction tr, Water w, ConnParams p, List<CheckItem> msgs)
        {
            var ids = new List<ObjectId>();
            msgs = msgs ?? new List<CheckItem>();
            var prof = Catalog.Find(p["perfil"]);
            if (prof == null) { msgs.Add(new CheckItem(CheckLevel.Erro, "Perfil da terça não está no catálogo.")); return ids; }
            if (w.Sup.Count < 2) { msgs.Add(new CheckItem(CheckLevel.Erro, "Selecione pelo menos dois apoios.")); return ids; }
            var sp = PurlinSpacing.Parse(p["esp"], w.Length);
            if (!sp.Ok) { msgs.Add(new CheckItem(CheckLevel.Erro, sp.Error ?? "Nenhuma terça.")); return ids; }
            bool fromHigh = (p["origem"] ?? "").StartsWith("Ponta de cima");
            bool abreCima = !(p["abertura"] ?? "").StartsWith("Para o beiral");
            bool prumo = (p["alma"] ?? "").StartsWith("No prumo");
            double folga = Math.Max(0, p.Num("folga", 5)), balE = p.Num("balEsq"), balD = p.Num("balDir");
            bool soCabe = p.Bool("soCabe"), suportes = p.Bool("suportes");
            int fora = 0, n = w.Sup.Count;
            var porApoio = new Dictionary<int, List<Tuple<MemberGeo, int>>>();      // apoio → (terça, lado) para os suportes

            foreach (double s in sp.Pos)
                for (int i = 0; i + 1 < n; i++)
                {
                    Support A = w.Sup[i], B = w.Sup[i + 1];
                    if (soCabe && (s > A.Len + 0.5 || s > B.Len + 0.5)) { fora++; continue; }
                    Point3d a = A.At(s, fromHigh), b = B.At(s, fromHigh);
                    if (a.DistanceTo(b) < 50) { fora++; continue; }
                    Vector3d u = (b - a).GetNormal();
                    // pontas: balanço nos apoios de fora, meia folga nos do meio
                    a = i == 0 ? a - u * balE : a + u * (folga / 2);
                    b = i + 1 == n - 1 ? b + u * balD : b - u * (folga / 2);
                    // sentido de subida da água neste vão e normal do telhado
                    Vector3d up = (A.Dir + B.Dir); up = up.Length < 1e-6 ? A.Dir : up.GetNormal();
                    Vector3d nrm = u.CrossProduct(up); if (nrm.Length < 1e-6) { fora++; continue; }
                    nrm = nrm.GetNormal(); if (nrm.Z < 0) nrm = -nrm;
                    // abertura: o X da peça (para onde abrem as abas) é "cima da seção" × eixo
                    Vector3d ysec = prumo ? Prumo(u) : nrm;
                    if (ysec.CrossProduct(u).DotProduct(up) * (abreCima ? 1 : -1) < 0) { var t = a; a = b; b = t; u = -u; }
                    double rot = prumo ? 0 : Angle(Prumo(u), nrm, u);
                    var m = new MemberData { Kind = MemberKind.Viga, Profile = prof.Name, Material = p["material"] ?? "", Role = Roles.Terca,
                                             Justify = Justify.Base, RotationDeg = Math.Round(rot, 4), Note = "Terças" };
                    ObjectId id = MemberFactory.Create(db, tr, m, a, b);
                    ids.Add(id);
                    if (suportes)
                    {
                        var g = MemberGeo.Read(tr, id);
                        foreach (int k in new[] { i, i + 1 })
                        {
                            if (!porApoio.TryGetValue(k, out var l)) porApoio[k] = l = new List<Tuple<MemberGeo, int>>();
                            l.Add(Tuple.Create(g, k == i ? 1 : -1));
                        }
                    }
                }

            if (suportes)
                foreach (var kv in porApoio)
                    foreach (var grp in kv.Value.GroupBy(t => Math.Round(w.Sup[kv.Key].G.Param(t.Item1.P1.DistanceTo(w.Sup[kv.Key].Low) < t.Item1.P2.DistanceTo(w.Sup[kv.Key].Low) ? t.Item1.P1 : t.Item1.P2) / 20.0)))
                    {
                        var first = grp.First(); int sides = grp.Count() >= 2 ? 2 : first.Item2;
                        try { Connections.PurlinCleat(db, tr, first.Item1, w.Sup[kv.Key].G, ConnectionDefs.DefaultsCleat(first.Item1.Profile), Connections.NewId(), sides); }
                        catch (Exception ex) { msgs.Add(new CheckItem(CheckLevel.Atencao, "Suporte de terça não criado num apoio: " + ex.Message)); }
                    }

            msgs.Add(new CheckItem(CheckLevel.Ok, sp.Summary()));
            msgs.Add(new CheckItem(CheckLevel.Ok, $"{ids.Count} terça(s) {prof.Name} em {n} apoios ({n - 1} vão(s))."));
            if (fora > 0) msgs.Add(new CheckItem(CheckLevel.Atencao, $"{fora} terça(s) não lançada(s): o apoio é mais curto que a posição pedida."));
            return ids;
        }

        /// <summary>"Cima" da seção com giro zero, igual ao MemberFactory.Frame.</summary>
        static Vector3d Prumo(Vector3d z) =>
            Math.Abs(z.DotProduct(Vector3d.ZAxis)) > 0.999 ? Vector3d.YAxis : (Vector3d.ZAxis - z * z.DotProduct(Vector3d.ZAxis)).GetNormal();

        /// <summary>Ângulo (graus) que leva "de" até "para" girando em torno do eixo, na regra da mão direita.</summary>
        static double Angle(Vector3d de, Vector3d para, Vector3d eixo)
        {
            para = (para - eixo * para.DotProduct(eixo)); if (para.Length < 1e-9) return 0; para = para.GetNormal();
            return Math.Atan2(de.CrossProduct(para).DotProduct(eixo), de.DotProduct(para)) * 180 / Math.PI;
        }
    }
}
