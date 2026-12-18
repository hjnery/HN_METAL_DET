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
    /// 2.20: telhas planas sobre terças selecionadas (HN_TELHAS).
    /// Terças paralelas: um pano por água. Terças em leque: um pano por vão, com a divisa a meio caminho entre as pontas
    /// das terças dos dois vãos (sobre o apoio). Só geometria.
    /// </summary>
    public static partial class Connections
    {
        /// <summary>Fileira de terças (peças alinhadas), nas coordenadas do grupo: a = ao longo da terça, s = atravessado, z = cota do topo.</summary>
        public class SheetRow
        {
            public double A0, A1, S, Z, V;
            public int Pecas;
        }

        /// <summary>Um pano de telha: plano pelo topo da primeira e da última fileira, contorno em (a, v).</summary>
        public class SheetPano
        {
            public Vector3d U, S, V;
            public List<SheetRow> Rows = new List<SheetRow>();
            public double VLen, Desvio;
            public double L0, L1, R0, R1;        // borda esquerda e direita (a) em v = 0 e em v = VLen, já com beiral ou divisa
            public bool DivL, DivR;              // a borda é divisa com o vão vizinho
            public Point3d At(double a, double v) => O + U * a + V * v;
            public Point3d O;                    // ponto a = 0 da primeira fileira
            public double Left(double v) => VLen < 1e-6 ? L0 : L0 + (L1 - L0) * v / VLen;
            public double Right(double v) => VLen < 1e-6 ? R0 : R0 + (R1 - R0) * v / VLen;
            public Point3d RowEnd(SheetRow r, bool right) => O + U * (right ? r.A1 : r.A0) + V * r.V;
        }

        public class SheetPlan
        {
            public List<SheetPano> Panos = new List<SheetPano>();
            public bool Leque;
            public int Fileiras, Ignoradas, Sozinhas;
            public string Erro;
        }

        const double SheetDirTol = 1.0;          // graus: terças do mesmo vão/água
        const double SheetSlopeTol = 1.0;        // graus: fileiras do mesmo plano
        const double SheetRowTol = 25;           // mm: peças da mesma fileira
        const double SheetNeighbor = 400;        // mm: ponta de terça do vão vizinho

        /// <summary>Separa as terças em panos e calcula as bordas. Não cria nada.</summary>
        public static SheetPlan PlanSheets(IList<MemberGeo> tercas, ConnParams p)
        {
            var plan = new SheetPlan();
            double lat = Math.Max(0, p.Num("lateral"));
            bool parar = p.Bool("pararPontas");
            var ok = new List<MemberGeo>();
            foreach (var g in tercas.Where(x => x != null && x.Profile != null))
            {
                if (g.Length < 10 || Math.Abs(g.Z.Z) > 0.05) { plan.Ignoradas++; continue; }
                ok.Add(g);
            }
            if (ok.Count < 2) { plan.Erro = "Selecione as terças de pelo menos duas fileiras."; return plan; }

            // 1) grupos de direção (em planta)
            double Ang(MemberGeo g)
            {
                double a = Math.Atan2(g.Z.Y, g.Z.X) * 180 / Math.PI;
                while (a < 0) a += 180;
                while (a >= 180) a -= 180;
                if (a > 180 - SheetDirTol / 2) a -= 180;
                return a;
            }
            var dirs = new List<List<MemberGeo>>();
            foreach (var g in ok.OrderBy(Ang))
            {
                var last = dirs.LastOrDefault();
                if (last != null && Ang(g) - Ang(last[0]) <= SheetDirTol) last.Add(g); else dirs.Add(new List<MemberGeo> { g });
            }
            plan.Leque = dirs.Count > 1;

            foreach (var grp in dirs)
            {
                double ang = Ang(grp[0]) * Math.PI / 180;
                var U = new Vector3d(Math.Cos(ang), Math.Sin(ang), 0);
                var S = Vector3d.ZAxis.CrossProduct(U).GetNormal();
                // 2) fileiras
                var rows = new List<SheetRow>();
                foreach (var g in grp)
                {
                    Point3d t1 = g.At(0, g.YTop, 0), t2 = g.At(0, g.YTop, g.Length);
                    double a1 = t1.X * U.X + t1.Y * U.Y, a2 = t2.X * U.X + t2.Y * U.Y;
                    double s = ((t1.X + t2.X) * S.X + (t1.Y + t2.Y) * S.Y) / 2, z = (t1.Z + t2.Z) / 2;
                    var row = rows.FirstOrDefault(r => Math.Abs(r.S - s) < SheetRowTol && Math.Abs(r.Z - z) < SheetRowTol);
                    if (row == null) rows.Add(row = new SheetRow { A0 = Math.Min(a1, a2), A1 = Math.Max(a1, a2), S = s, Z = z });
                    else { row.A0 = Math.Min(row.A0, Math.Min(a1, a2)); row.A1 = Math.Max(row.A1, Math.Max(a1, a2)); }
                    row.Pecas++;
                }
                rows = rows.OrderBy(r => r.S).ToList();
                plan.Fileiras += rows.Count;
                // 3) águas: fileiras seguidas com a mesma inclinação
                double Slope(int i) => Math.Atan2(rows[i + 1].Z - rows[i].Z, rows[i + 1].S - rows[i].S) * 180 / Math.PI;
                int k = 0;
                while (k < rows.Count)
                {
                    int j = k;
                    if (k + 1 < rows.Count)
                    {
                        double a0 = Slope(k); j = k + 1;
                        while (j + 1 < rows.Count && Math.Abs(Slope(j) - a0) <= SheetSlopeTol) j++;
                    }
                    if (j == k) { plan.Sozinhas++; k++; continue; }
                    var w = rows.GetRange(k, j - k + 1);
                    if (w[w.Count - 1].Z < w[0].Z - 1) w.Reverse();
                    var pano = new SheetPano { U = U, S = S, Rows = w };
                    Point3d P(SheetRow r) => Point3d.Origin + U * 0 + S * r.S + Vector3d.ZAxis * r.Z;
                    pano.O = P(w[0]);
                    Vector3d d = P(w[w.Count - 1]) - pano.O;
                    pano.VLen = d.Length; pano.V = d.GetNormal();
                    Vector3d n = U.CrossProduct(pano.V).GetNormal();
                    foreach (var r in w) { r.V = (P(r) - pano.O).DotProduct(pano.V); pano.Desvio = Math.Max(pano.Desvio, Math.Abs((P(r) - pano.O).DotProduct(n))); }
                    plan.Panos.Add(pano);
                    k = j + 1;
                }
            }
            if (plan.Panos.Count == 0) { plan.Erro = "Não achei duas fileiras de terças paralelas no mesmo plano."; return plan; }

            // 4) bordas laterais
            foreach (var pano in plan.Panos)
            {
                var f = pano.Rows[0]; var l = pano.Rows[pano.Rows.Count - 1];
                for (int side = 0; side < 2; side++)
                {
                    bool right = side == 1; double sg = right ? 1 : -1;
                    double e0 = right ? f.A1 : f.A0, e1 = right ? l.A1 : l.A0;
                    double b0, b1; bool div = false;
                    if (plan.Leque)
                    {
                        // divisa: a meio caminho da ponta da terça do vão vizinho, na primeira e na última fileira
                        Point3d? v0 = NearEnd(plan, pano, pano.RowEnd(f, right)), v1 = NearEnd(plan, pano, pano.RowEnd(l, right));
                        if (v0.HasValue && v1.HasValue)
                        {
                            div = true;
                            b0 = (e0 + v0.Value.X * pano.U.X + v0.Value.Y * pano.U.Y) / 2;
                            b1 = (e1 + v1.Value.X * pano.U.X + v1.Value.Y * pano.U.Y) / 2;
                        }
                        else { b0 = e0 + sg * lat; b1 = e1 + sg * lat; }
                    }
                    else if (parar) { b0 = e0 + sg * lat; b1 = e1 + sg * lat; }
                    else
                    {
                        double ext = right ? pano.Rows.Max(r => r.A1) : pano.Rows.Min(r => r.A0);
                        b0 = b1 = ext + sg * lat;
                    }
                    if (right) { pano.R0 = b0; pano.R1 = b1; pano.DivR = div; } else { pano.L0 = b0; pano.L1 = b1; pano.DivL = div; }
                }
            }
            return plan;
        }

        /// <summary>Ponta de fileira de outro pano (de outra direção) mais próxima do ponto, dentro do alcance de vizinho.</summary>
        static Point3d? NearEnd(SheetPlan plan, SheetPano self, Point3d e)
        {
            Point3d? best = null; double bd = SheetNeighbor;
            foreach (var o in plan.Panos)
            {
                if (o == self || Math.Abs(o.U.DotProduct(self.U)) > Math.Cos(SheetDirTol * Math.PI / 180)) continue;
                foreach (var r in o.Rows)
                    foreach (bool right in new[] { false, true })
                    {
                        Point3d q = o.RowEnd(r, right);
                        double dd = q.DistanceTo(e);
                        if (dd < bd) { bd = dd; best = q; }
                    }
            }
            return best;
        }

        /// <summary>Cria os panos de telha sobre as terças selecionadas.</summary>
        public static List<CheckItem> FlatSheets(Database db, Transaction tr, IList<MemberGeo> tercas, ConnParams p)
        {
            var r = new List<CheckItem>();
            List<CheckItem> Falha(string s) => new List<CheckItem> { new CheckItem(CheckLevel.Erro, s) { Block = true } };
            var br = new CultureInfo("pt-BR");
            var sheet = Catalog.RoofSheets.FirstOrDefault(x => x.Name == p["telha"]);
            if (sheet == null) return Falha("Telha não está na tabela.");
            double max = p.Num("compMax", 12000), lap = Math.Max(0, p.Num("transp", 200));
            double bb = Math.Max(0, p.Num("beiralBaixo")), bc = Math.Max(0, p.Num("beiralCima"));
            if (max < 500 || lap >= max / 2) return Falha("Comprimento máximo e transpasse incompatíveis.");
            var plan = PlanSheets(tercas, p);
            if (plan.Erro != null) return Falha(plan.Erro);
            double h = Math.Max(sheet.Height, 1);
            string connId = NewId();
            double area = 0; int pecas = 0, feitos = 0, divisas = 0;
            foreach (var pano in plan.Panos)
            {
                double ls = pano.VLen + bb + bc;
                if (pano.Right(-bb) - pano.Left(-bb) < 50 || pano.Right(pano.VLen + bc) - pano.Left(pano.VLen + bc) < 50)
                {
                    r.Add(new CheckItem(CheckLevel.Atencao, "Um pano ficou sem largura (as bordas se cruzam): não foi criado. Confira as pontas das terças desse vão."));
                    continue;
                }
                int n = ConnectionDefs.CurvedPieces(ls, max, lap, out double each);
                // sistema da peça: X ao longo da terça, Y subindo a água, Z para cima
                Vector3d ux = pano.U; double sx = 1;
                if (ux.CrossProduct(pano.V).Z < 0) { ux = -ux; sx = -1; }
                var frame = PartFactory.FrameOf(pano.O, ux, pano.V);
                for (int k = 0; k < n; k++)
                {
                    double v0 = -bb + k * (each - lap), v1 = v0 + each;
                    double l0 = pano.Left(v0), r0 = pano.Right(v0), l1 = pano.Left(v1), r1 = pano.Right(v1);
                    var outline = sx > 0
                        ? new List<P2> { new P2(l0, v0), new P2(r0, v0), new P2(r1, v1), new P2(l1, v1) }
                        : new List<P2> { new P2(-r0, v0), new P2(-l0, v0), new P2(-l1, v1), new P2(-r1, v1) };
                    double larg = ((r0 - l0) + (r1 - l1)) / 2;
                    var pd = Part(PartKind.Telha, connId, "TELHA", $"Telha {sheet.Name}", $"Telha {sheet.Name} · L {each.ToString("0", br)} mm", sheet.Type);
                    pd.AreaMm2 = larg * each;
                    pd.WeightKg = pd.AreaMm2 * 1e-6 * sheet.KgM2;
                    pd.Thickness = sheet.Thickness;
                    pd.Params = new ConnParams().Serialize();
                    PartFactory.Create(db, tr, pd, PartFactory.Plate(outline, h), frame);
                    area += pd.AreaMm2; pecas++;
                }
                feitos++;
                if (pano.DivL) divisas++;
                if (pano.DivR) divisas++;
                if (pano.Desvio > 5) r.Add(new CheckItem(CheckLevel.Atencao, $"As fileiras de um pano não estão num plano só: desvio de até {pano.Desvio.ToString("0", br)} mm. A telha segue o plano da primeira e da última fileira."));
            }
            if (feitos == 0) return Falha("Nenhum pano de telha pôde ser criado.");
            r.Insert(0, new CheckItem(CheckLevel.Ok, plan.Leque
                ? $"Terças em leque: {feitos} pano(s), um por vão, com {divisas / 2} divisa(s) em chanfro sobre o apoio."
                : (feitos == 1 ? "Um pano de telha (uma água)." : $"{feitos} panos de telha, um por água.")));
            r.Insert(1, new CheckItem(CheckLevel.Ok, $"{pecas} peça(s) de telha {sheet.Name}; área: {(area * 1e-6).ToString("0.0", br)} m² ({(area * 1e-6 * sheet.KgM2).ToString("0", br)} kg)."));
            if (!plan.Leque && feitos > 2) r.Add(new CheckItem(CheckLevel.Atencao, "As terças formam mais de dois planos. Se a cobertura é em arco, use HN_TELHASCURVAS."));
            if (plan.Sozinhas > 0) r.Add(new CheckItem(CheckLevel.Atencao, $"{plan.Sozinhas} fileira(s) de terça sem outra fileira no mesmo plano: ficaram sem telha."));
            if (plan.Ignoradas > 0) r.Add(new CheckItem(CheckLevel.Atencao, $"{plan.Ignoradas} peça(s) selecionada(s) não são terças na horizontal: foram ignoradas."));
            return r;
        }
    }
}
