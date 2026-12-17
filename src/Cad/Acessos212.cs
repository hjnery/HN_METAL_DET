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
    /// Macros da 2.12: escada (reta, em L e em U) e guarda-corpo. Criam perfis (longarinas, vigas e pilaretes do patamar,
    /// montantes, corrimão e travessas) e chapas (degraus, piso, rodapé, chapas de base, de topo e de pé). A primeira chapa
    /// guarda os parâmetros, a posição e a lista dos perfis criados, para o HN_EDITARLIGACAO refazer o conjunto.
    /// </summary>
    public static partial class Connections
    {
        /// <summary>Junta o que a macro cria: os perfis entram na hora; as chapas só no fim, para a primeira levar a lista dos perfis.</summary>
        sealed class Acessos
        {
            public Database Db; public Transaction Tr; public string ConnId, Type;
            public readonly List<string> Membros = new List<string>();
            public readonly List<Tuple<PartData, Solid3d, Matrix3d>> Chapas = new List<Tuple<PartData, Solid3d, Matrix3d>>();
            public readonly List<CheckItem> Avisos = new List<CheckItem>();

            public void Perfil(MemberKind k, string role, string prof, Point3d a, Point3d b, double rot, string nota)
            {
                if (a.DistanceTo(b) < 10) return;
                var m = new MemberData { Kind = k, Profile = prof, Material = ShedMaterials.For(prof), RotationDeg = rot, Justify = Justify.Centro, Note = nota, Role = role };
                var id = MemberFactory.Create(Db, Tr, m, a, b);
                Membros.Add(((BlockReference)Tr.GetObject(id, OpenMode.ForRead)).Handle.ToString());
            }

            /// <summary>Perfil U com as abas viradas para <paramref name="abas"/>.</summary>
            public void PerfilU(MemberKind k, string role, string prof, Point3d a, Point3d b, Vector3d abas, string nota)
            {
                if (a.DistanceTo(b) < 10) return;
                Vector3d fx = Vector3d.XAxis.TransformBy(MemberFactory.Frame(a, b, 0));
                Perfil(k, role, prof, a, b, fx.DotProduct(abas) >= 0 ? 0 : 180, nota);
            }

            public void Chapa(PartData pd, Solid3d s, Matrix3d frame) => Chapas.Add(Tuple.Create(pd, s, frame));

            /// <summary>Chapa retangular no plano (x, y), centrada em <paramref name="c"/>, com a espessura saindo no sentido de <paramref name="z"/>.</summary>
            public void Ret(string nome, Point3d c, Vector3d x, double lx, Vector3d y, double ly, Vector3d z, double t, IList<Point3d> furos = null, double dia = 0)
            {
                var pl = new Pl(c, x, y, z);
                var cs = RectPts(c, pl.X, -lx / 2, lx / 2, pl.Y, -ly / 2, ly / 2);
                int nf = furos?.Count ?? 0;
                var pd = PolyPart(ConnId, Type, t, pl, cs, nf, dia, nome);
                if (nf > 0) pd.Spec += $" ({nf} furos Ø {N(dia)})";
                Chapa(pd, PartFactory.Plate(cs.Select(pl.To).ToList(), t, furos?.Select(f => Tuple.Create(pl.To(f), dia)).ToList()), pl.Frame);
            }

            /// <summary>Grava as chapas; a primeira guarda os parâmetros e a lista dos perfis.</summary>
            public void Fecha(ConnParams p, List<CheckItem> checks)
            {
                p["_membros"] = string.Join(",", Membros);
                checks.AddRange(Avisos);
                bool first = true;
                foreach (var c in Chapas)
                {
                    if (first) { Main(c.Item1, p, "", checks); first = false; }
                    PartFactory.Create(Db, Tr, c.Item1, c.Item2, c.Item3);
                }
                if (first) checks.Add(new CheckItem(CheckLevel.Atencao, "Sem nenhuma chapa (rodapé ou chapa de pé), o conjunto não guarda os parâmetros: não dá para editar depois, só apagar e refazer."));
            }
        }

        static double LadoDe(Profile pr) => Math.Max(pr.D, pr.Bf);

        static string PtsS(IEnumerable<IList<Point3d>> paths) =>
            string.Join("/", paths.Select(c => string.Join("|", c.Select(q => V3s(q.GetAsVector())))));

        static List<List<Point3d>> PtsP(string s)
        {
            var r = new List<List<Point3d>>();
            foreach (var c in (s ?? "").Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var l = new List<Point3d>();
                foreach (var q in c.Split('|')) if (V3p(q, out double x, out double y, out double z)) l.Add(new Point3d(x, y, z));
                if (l.Count >= 2) r.Add(l);
            }
            return r;
        }

        // ================================================================ GUARDA-CORPO

        /// <summary>
        /// Guarda-corpo ao longo de um caminho. O caminho passa no piso (ou na linha dos degraus); <paramref name="sobe"/> levanta
        /// só o pé do montante (na escada ele nasce no topo da longarina). <paramref name="ext0"/> e <paramref name="ext1"/> esticam
        /// o corrimão além do primeiro e do último montante. O rodapé fica à esquerda do sentido do caminho, só em trecho horizontal.
        /// </summary>
        static void RailPath(Acessos a, IList<Point3d> pts, ConnParams p, double sobe, double ext0, double ext1, bool rodape)
        {
            var mont = Catalog.Find(p["gcMont"]); var corr = Catalog.Find(p["gcCorr"]);
            var hs = ConnectionDefs.RailMidHeights(p);
            var trav = hs.Count > 0 ? Catalog.Find(p["gcTrav"]) : null;
            if (mont == null || corr == null || (hs.Count > 0 && trav == null) || pts.Count < 2) return;
            double H = p.Num("gcH"), dc = corr.D, wm = LadoDe(mont), vao = Math.Max(200, p.Num("gcVao", 1500)), modulo = Math.Max(1000, p.Num("gcModulo", 6000));
            bool pe = (p["gcPe"] ?? "").StartsWith("Chapa"); double tpe = pe ? p.Num("gcTpe", 6.3) : 0;
            bool rod = rodape && p.Bool("gcRodape"); double hrod = p.Num("gcHrod", 200), trod = p.Num("gcTrod", 3);
            Vector3d Z = Vector3d.ZAxis;
            bool fechado = pts.Count > 3 && pts[0].DistanceTo(pts[pts.Count - 1]) < 1;
            const string Nota = "Guarda-corpo";

            double Cos(int i)
            {
                if (i < 0 || i >= pts.Count - 1) return 1;
                Vector3d v = pts[i + 1] - pts[i]; double lh = Math.Sqrt(v.X * v.X + v.Y * v.Y);
                return v.Length > 1 ? Math.Max(0.2, lh / v.Length) : 1;
            }

            bool anterior = false;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Point3d A = pts[i], B = pts[i + 1];
                Vector3d v = B - A; var hv = new Vector3d(v.X, v.Y, 0);
                double lh = hv.Length, L = v.Length;
                if (lh < 50) { a.Avisos.Add(new CheckItem(CheckLevel.Atencao, "Guarda-corpo: trecho vertical ou muito curto ignorado.")); anterior = false; continue; }
                Vector3d u = hv / lh, dir = v / L, esq = Z.CrossProduct(u);
                double cos = lh / L, rot = Math.Atan2(u.Y, u.X) * 180 / Math.PI;
                bool ultimo = i == pts.Count - 2;
                int n = Math.Max(1, (int)Math.Ceiling(lh / vao - 1e-6));

                // montantes
                for (int k = anterior ? 1 : 0; k <= n; k++)
                {
                    if (fechado && ultimo && k == n) break;                     // o primeiro montante já fecha a volta
                    Point3d q = A + v * ((double)k / n);
                    double c2 = k == n ? Math.Min(cos, Cos(i + 1)) : k == 0 ? Math.Min(cos, Cos(i - 1)) : cos;
                    a.Perfil(MemberKind.Barra, Roles.GuardaCorpo, mont.Name, q + Z * (sobe + tpe), q + Z * (H - dc / 2 - dc / 2 / c2), rot, Nota + ": montante");
                    if (pe)
                    {
                        double lado = Math.Max(100, wm + 60), fo = lado / 2 - 18;
                        a.Ret("Chapa de pé", q + Z * sobe, u, lado, esq, lado, Z, tpe, new[] { q + Z * sobe + esq * fo, q + Z * sobe - esq * fo }, 14);
                    }
                }

                // corrimão, em peças até o módulo, sempre emendando sobre um montante
                double vaoReal = L / n;
                int porPeca = Math.Max(1, (int)Math.Floor(modulo / vaoReal + 1e-6));
                for (int k = 0; k < n; k += porPeca)
                {
                    int k1 = Math.Min(n, k + porPeca);
                    Point3d c0 = A + v * ((double)k / n) + Z * (H - dc / 2), c1 = A + v * ((double)k1 / n) + Z * (H - dc / 2);
                    if (k == 0 && i == 0 && !fechado) c0 -= dir * ext0;
                    if (k1 == n && ultimo && !fechado) c1 += dir * ext1;
                    a.Perfil(MemberKind.Barra, Roles.GuardaCorpo, corr.Name, c0, c1, 0, Nota + ": corrimão");
                }

                // travessas intermediárias, de face a face dos montantes
                double meio = wm / 2 / cos;
                foreach (double h in hs)
                    for (int k = 0; k < n; k++)
                        a.Perfil(MemberKind.Barra, Roles.GuardaCorpo, trav.Name, A + v * ((double)k / n) + Z * h + dir * meio, A + v * ((double)(k + 1) / n) + Z * h - dir * meio, 0, Nota + ": travessa");

                // rodapé: chapa em pé, encostada na face esquerda dos montantes
                if (rod && Math.Abs(v.Z) < 1 && hrod > 0 && trod > 0)
                {
                    int np = Math.Max(1, (int)Math.Ceiling(lh / modulo - 1e-6));
                    for (int k = 0; k < np; k++)
                    {
                        Point3d c = A + u * (lh * (k + 0.5) / np) + esq * (wm / 2) + Z * (sobe + hrod / 2);
                        a.Ret("Rodapé", c, u, lh / np, Z, hrod, esq, trod);
                    }
                }
                anterior = true;
            }
        }

        /// <summary>Guarda-corpo avulso ao longo de um ou mais caminhos (pontos no nível do piso).</summary>
        public static List<CheckItem> Rail(Database db, Transaction tr, IList<IList<Point3d>> paths, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.Rail;
            paths = paths.Where(c => c != null && c.Count >= 2).ToList();
            p["_pts"] = PtsS(paths);
            double comp = 0; int trechos = 0;
            foreach (var c in paths) for (int i = 0; i < c.Count - 1; i++) { comp += c[i].DistanceTo(c[i + 1]); trechos++; }
            p.Set("_comp", comp); p.Set("_trechos", trechos);
            var checks = ConnectionDefs.Get(T).Check(p);
            if (paths.Count == 0) { checks.Add(new CheckItem(CheckLevel.Erro, "Guarda-corpo: caminho com menos de dois pontos.")); return checks; }
            if (checks.Any(k => k.Level == CheckLevel.Erro)) return checks;
            var a = new Acessos { Db = db, Tr = tr, ConnId = connId, Type = T };
            foreach (var c in paths) RailPath(a, c, p, 0, 0, 0, true);
            a.Fecha(p, checks);
            return checks;
        }

        /// <summary>
        /// Caminhos de guarda-corpo em volta de um polígono fechado (pontos no sentido anti-horário, para o rodapé ficar por dentro),
        /// deixando de fora as aberturas: cada uma é (lado, de, até), em mm a partir do início do lado.
        /// </summary>
        public static List<IList<Point3d>> PathsAround(IList<Point3d> poly, IEnumerable<Tuple<int, double, double>> aberturas)
        {
            int n = poly.Count;
            var cum = new double[n + 1];
            for (int i = 0; i < n; i++) cum[i + 1] = cum[i] + poly[i].DistanceTo(poly[(i + 1) % n]);
            double P = cum[n];
            Point3d At(double s)
            {
                s = ((s % P) + P) % P;
                int i = 0; while (i < n - 1 && s > cum[i + 1]) i++;
                Point3d A = poly[i], B = poly[(i + 1) % n];
                double l = cum[i + 1] - cum[i];
                return l < 1e-6 ? A : A + (B - A) * ((s - cum[i]) / l);
            }
            var ab = new List<Tuple<double, double>>();
            foreach (var o in aberturas ?? Enumerable.Empty<Tuple<int, double, double>>())
            {
                double l = cum[o.Item1 + 1] - cum[o.Item1];
                double s0 = Math.Max(0, Math.Min(o.Item2, o.Item3)), s1 = Math.Min(l, Math.Max(o.Item2, o.Item3));
                if (s1 - s0 > 1) ab.Add(Tuple.Create(cum[o.Item1] + s0, cum[o.Item1] + s1));
            }
            var r = new List<IList<Point3d>>();
            if (ab.Count == 0) { var c = poly.ToList(); c.Add(poly[0]); r.Add(c); return r; }
            ab.Sort((x, y) => x.Item1.CompareTo(y.Item1));
            // junta aberturas encostadas
            var j = new List<Tuple<double, double>>();
            foreach (var o in ab)
                if (j.Count > 0 && o.Item1 <= j[j.Count - 1].Item2 + 1) j[j.Count - 1] = Tuple.Create(j[j.Count - 1].Item1, Math.Max(j[j.Count - 1].Item2, o.Item2));
                else j.Add(o);
            if (j.Count > 1 && j[0].Item1 < 1 && j[j.Count - 1].Item2 > P - 1) { j[0] = Tuple.Create(j[j.Count - 1].Item1 - P, j[0].Item2); j.RemoveAt(j.Count - 1); }
            for (int k = 0; k < j.Count; k++)
            {
                double s0 = j[k].Item2, s1 = k + 1 < j.Count ? j[k + 1].Item1 : j[0].Item1 + P;
                if (s1 - s0 < 300) continue;                                  // sobra curta demais para um guarda-corpo
                var c = new List<Point3d> { At(s0) };
                for (int volta = 0; volta < 2; volta++)
                    for (int i = 0; i < n; i++) { double sc = cum[i] + volta * P; if (sc > s0 + 1 && sc < s1 - 1) c.Add(poly[i]); }
                c.Add(At(s1));
                r.Add(c);
            }
            return r;
        }

        // ================================================================ ESCADA

        /// <summary>Um lance: duas longarinas U, degraus de chapa dobrada, chapas de base e de topo e guarda-corpo.</summary>
        static void Lance(Acessos a, ConnParams p, ConnectionDefs.StairCalc c, Profile lg, Point3d S, Vector3d d, int n, bool noPiso, bool chapaTopo, double tb, bool saiDoPatamar = false)
        {
            Vector3d Z = Vector3d.ZAxis, esq = Z.CrossProduct(d);
            double th = c.Ang * Math.PI / 180, cos = Math.Cos(th), sin = Math.Sin(th), tan = Math.Tan(th);
            double larg = p.Num("larg"), bS = lg.Bf, D = lg.D;
            double off = D / 2 / cos - 40;                                   // topo da longarina 40 mm acima da linha dos degraus
            Point3d Eixo(double x) => S + d * x + Z * (x * tan - off);
            double x1 = noPiso ? (off + cos * D / 2 + tb) / tan : sin * D / 2;
            double x2 = n * c.G - sin * D / 2 - (chapaTopo ? tb : 0);
            string gc = p["gc"] ?? "";
            foreach (int s in new[] { 1, -1 })
            {
                Vector3d lat = esq * (s * (larg / 2 + bS / 2));
                Point3d p1 = Eixo(x1) + lat, p2 = Eixo(x2) + lat;
                a.PerfilU(MemberKind.Viga, Roles.Escada, lg.Name, p1, p2, esq * s, "Escada: longarina");
                double fo = bS / 2 + 25;
                if (noPiso && tb > 0)
                {
                    Point3d cb = S + d * (x1 + sin * D / 2) + lat;
                    a.Ret("Chapa de base", cb, d, 150, esq, bS + 100, Z, tb, new[] { cb + esq * fo, cb - esq * fo }, 18);
                }
                if (chapaTopo && tb > 0)
                {
                    Point3d ct = S + d * (n * c.G - tb) + Z * (p2.Z - S.Z) + lat;
                    a.Ret("Chapa de topo", ct, esq, bS + 100, Z, D * cos + 40, d, tb, new[] { ct + esq * fo, ct - esq * fo }, 18);
                }
                bool quer = gc.StartsWith("Nos dois") || (s == 1 && gc.Contains("esquerda")) || (s == -1 && gc.Contains("direita"));
                if (quer && n * c.G > 700)
                {
                    Point3d Linha(double x) => S + d * x + Z * (x * tan) + lat;
                    RailPath(a, new[] { Linha(150), Linha(n * c.G - 150) }, p, 40, 150 / cos, 150 / cos, false);
                }
            }
            // degraus: chapa xadrez dobrada, com aba para baixo na frente
            double t = p.Num("tDeg", 4.75), aba = Math.Max(t, p.Num("abaDeg", 30)), prof = c.G + 20, w = larg - 4;
            // saindo do patamar há uma chapa a mais, no nível dele: sem ela fica um vão aberto do tamanho da pisada até o primeiro degrau
            for (int i = saiDoPatamar ? 0 : 1; i < n; i++)
            {
                Point3d f = S + d * (i * c.G) + Z * (i * c.E);
                var sol = PartFactory.Box(0, -w / 2, -t, prof, w, t);
                if (aba > t) PartFactory.Unite(sol, PartFactory.Box(0, -w / 2, -aba, t, w, aba - t));
                var pd = Part(PartKind.Chapa, a.ConnId, a.Type, $"Degrau CH {N(t)} xadrez x {N(prof + aba)} x {N(w)} (dobrada, aba {N(aba)})", $"CH {N(t)}");
                pd.Thickness = t; pd.AreaMm2 = (prof + aba) * w; pd.WeightKg = pd.AreaMm2 * t * Rho;
                a.Chapa(pd, sol, PartFactory.FrameOf(f, d, esq));
            }
        }

        /// <summary>
        /// Patamar: quadro de perfis U (abas para dentro), piso de chapa xadrez, pilaretes com chapa de base (se pedidos) e
        /// guarda-corpo nas bordas livres. <paramref name="c0"/> é o canto, no nível do piso acabado; aberturas como em PathsAround,
        /// com os lados na ordem: 0 = ao longo de ux (em uy = 0), 1 = ao longo de uy (em ux = lx), 2 = volta (em uy = ly), 3 = desce (em ux = 0).
        /// </summary>
        static void Patamar(Acessos a, ConnParams p, Profile lg, Point3d c0, Vector3d ux, Vector3d uy, double lx, double ly, double zPiso,
                            bool pilaretes, double tb, IEnumerable<Tuple<int, double, double>> aberturas)
        {
            Vector3d Z = Vector3d.ZAxis;
            if (ux.CrossProduct(uy).DotProduct(Z) < 0) { Patamar(a, p, lg, c0 + uy * ly, ux, -uy, lx, ly, zPiso, pilaretes, tb, Espelha(aberturas, lx, ly)); return; }
            double tp = p.Num("tPiso", 4.75), bS = lg.Bf, D = lg.D, zc = -tp - D / 2;
            Point3d Q(double x, double y, double z) => c0 + ux * x + uy * y + Z * z;
            a.PerfilU(MemberKind.Viga, Roles.Escada, lg.Name, Q(0, bS / 2, zc), Q(lx, bS / 2, zc), uy, "Escada: viga do patamar");
            a.PerfilU(MemberKind.Viga, Roles.Escada, lg.Name, Q(0, ly - bS / 2, zc), Q(lx, ly - bS / 2, zc), -uy, "Escada: viga do patamar");
            a.PerfilU(MemberKind.Viga, Roles.Escada, lg.Name, Q(bS / 2, bS, zc), Q(bS / 2, ly - bS, zc), ux, "Escada: viga do patamar");
            a.PerfilU(MemberKind.Viga, Roles.Escada, lg.Name, Q(lx - bS / 2, bS, zc), Q(lx - bS / 2, ly - bS, zc), -ux, "Escada: viga do patamar");
            var piso = Part(PartKind.Chapa, a.ConnId, a.Type, $"Piso CH {N(tp)} xadrez x {N(Math.Min(lx, ly))} x {N(Math.Max(lx, ly))}", $"CH {N(tp)}");
            piso.Thickness = tp; piso.AreaMm2 = lx * ly; piso.WeightKg = piso.AreaMm2 * tp * Rho;
            a.Chapa(piso, PartFactory.Box(0, 0, -tp, lx, ly, tp), PartFactory.FrameOf(Q(0, 0, 0), ux, uy));
            var pil = Catalog.Find(p["pilarete"]);
            if (pilaretes && pil != null)
            {
                double lado = LadoDe(pil), m = lado / 2, alt = zPiso - tp - D - tb;
                if (alt > 50)
                    foreach (double x in new[] { m, lx - m })
                        foreach (double y in new[] { m, ly - m })
                        {
                            a.Perfil(MemberKind.Pilar, Roles.Escada, pil.Name, Q(x, y, -zPiso + tb), Q(x, y, -tp - D), 0, "Escada: pilarete do patamar");
                            if (tb > 0)
                            {
                                double lb = lado + 120, fo = lb / 2 - 30; Point3d cb = Q(x, y, -zPiso);
                                a.Ret("Chapa de base do pilarete", cb, ux, lb, uy, lb, Z, tb,
                                      new[] { cb + ux * fo + uy * fo, cb - ux * fo + uy * fo, cb - ux * fo - uy * fo, cb + ux * fo - uy * fo }, 18);
                            }
                        }
            }
            if (!(p["gc"] ?? "").StartsWith("Sem"))
            {
                double r = bS / 2;                                           // montantes sobre o eixo das vigas
                var poly = new List<Point3d> { Q(r, r, 0), Q(lx - r, r, 0), Q(lx - r, ly - r, 0), Q(r, ly - r, 0) };
                double[] comp = { lx - 2 * r, ly - 2 * r, lx - 2 * r, ly - 2 * r };
                var ab = (aberturas ?? Enumerable.Empty<Tuple<int, double, double>>())
                    .Select(o => Tuple.Create(o.Item1, Math.Max(0, o.Item2), Math.Min(comp[o.Item1], o.Item3 - 2 * r))).ToList();   // até a linha do guarda-corpo do lance
                foreach (var cam in PathsAround(poly, ab)) RailPath(a, cam, p, 0, 0, 0, true);
            }
        }

        /// <summary>Aberturas do patamar quando uy é invertido: os lados 0 e 2 trocam, e todos correm ao contrário.</summary>
        static List<Tuple<int, double, double>> Espelha(IEnumerable<Tuple<int, double, double>> ab, double lx, double ly) =>
            (ab ?? Enumerable.Empty<Tuple<int, double, double>>()).Select(o =>
                o.Item1 == 0 ? Tuple.Create(2, lx - o.Item3, lx - o.Item2)
                : o.Item1 == 2 ? Tuple.Create(0, lx - o.Item3, lx - o.Item2)
                : Tuple.Create(o.Item1, ly - o.Item3, ly - o.Item2)).ToList();

        /// <summary>
        /// Escada reta, em L ou em U. <paramref name="o"/> é o pé da escada (no piso de baixo, no eixo, onde a linha dos degraus
        /// toca o piso) e <paramref name="dirX"/> o sentido de subida do primeiro lance.
        /// </summary>
        public static List<CheckItem> Stair(Database db, Transaction tr, Point3d o, Vector3d dirX, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.Stair;
            Vector3d Z = Vector3d.ZAxis;
            var hx = new Vector3d(dirX.X, dirX.Y, 0);
            if (hx.Length < 1e-6) hx = Vector3d.XAxis;
            Vector3d X = hx.GetNormal(), Y = Z.CrossProduct(X);
            p["_o"] = V3s(o.GetAsVector()); p["_x"] = V3s(X);
            var checks = ConnectionDefs.Get(T).Check(p);
            var c = new ConnectionDefs.StairCalc(p);
            var lg = Catalog.Find(p["long"]);
            if (!c.Ok || lg == null || checks.Any(k => k.Level == CheckLevel.Erro)) return checks;
            var a = new Acessos { Db = db, Tr = tr, ConnId = connId, Type = T };
            string tipo = p["tipo"] ?? "";
            bool reta = tipo.StartsWith("Reta"), emU = tipo.EndsWith("U");
            double s = (p["giro"] ?? "").StartsWith("Dir") ? -1 : 1;
            double larg = p.Num("larg"), bS = lg.Bf, Wt = larg + 2 * bS, r = bS / 2;
            double tb = p.Bool("chapas") ? Catalog.CommercialThickness(9.5) : 0;
            bool topo = p.Bool("patTopo"); double lTopo = Math.Max(300, p.Num("patTopoL", 800));

            // patamar do topo, na continuação do último lance: sem pilaretes, aberto na chegada e na saída
            void Topo(Point3d fim, Vector3d d)
            {
                Vector3d e = Z.CrossProduct(d);
                Patamar(a, p, lg, fim - e * (Wt / 2), d, e, lTopo, Wt, 0, false, 0,
                        new[] { Tuple.Create(3, 0.0, Wt), Tuple.Create(1, 0.0, Wt) });
                a.Avisos.Add(new CheckItem(CheckLevel.Atencao, "Patamar do topo sem pilaretes: ligue as vigas dele à estrutura."));
            }

            if (reta)
            {
                Lance(a, p, c, lg, o, X, c.N, true, !topo && tb > 0, tb);
                if (topo) Topo(o + X * (c.N * c.G) + Z * (c.N * c.E), X);
            }
            else
            {
                double z1 = c.N1 * c.E, x0 = c.N1 * c.G, lp = Math.Max(p.Num("patamar", 800), Wt);
                Lance(a, p, c, lg, o, X, c.N1, true, false, tb);
                Point3d s2; Vector3d d2;
                if (emU)
                {
                    double vao = Math.Max(0, p.Num("vaoU", 100)), ly = 2 * Wt + vao;
                    // canto do patamar do lado do primeiro lance; uy vai para o lado do giro
                    Point3d c0 = o + X * x0 - Y * (s * Wt / 2) + Z * z1;
                    Patamar(a, p, lg, c0, X, Y * s, lp, ly, z1, true, tb,
                            new[] { Tuple.Create(3, 0.0, Wt), Tuple.Create(3, Wt + vao, ly) });
                    s2 = o + X * x0 + Y * (s * (Wt + vao)) + Z * z1; d2 = -X;
                }
                else
                {
                    Point3d c0 = o + X * x0 - Y * (s * Wt / 2) + Z * z1;
                    Patamar(a, p, lg, c0, X, Y * s, lp, Wt, z1, true, tb,
                            new[] { Tuple.Create(3, 0.0, Wt), Tuple.Create(2, 0.0, Wt) });
                    s2 = o + X * (x0 + lp - Wt / 2) + Y * (s * Wt / 2) + Z * z1; d2 = Y * s;
                }
                Lance(a, p, c, lg, s2, d2, c.N2, false, !topo && tb > 0, tb, true);
                if (topo) Topo(s2 + d2 * (c.N2 * c.G) + Z * (c.N2 * c.E), d2);
            }
            a.Fecha(p, checks);
            return checks;
        }

        // ================================================================ refazer ao editar

        /// <summary>Apaga os perfis criados por uma macro (lista de handles gravada em "_membros").</summary>
        static void ErasePerfis(Database db, Transaction tr, string handles)
        {
            var set = new HashSet<string>((handles ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            if (set.Count == 0) return;
            var ids = new List<ObjectId>();
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                if (br != null && set.Contains(br.Handle.ToString()) && DwgStore.ReadMember(br, tr) != null) ids.Add(id);
            }
            foreach (var id in ids)
            {
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForWrite);
                ObjectId def = br.BlockTableRecord;
                br.Erase();
                var btr = (BlockTableRecord)tr.GetObject(def, OpenMode.ForRead);
                if (btr.IsAnonymous && btr.GetBlockReferenceIds(true, false).Count == 0) { btr.UpgradeOpen(); btr.Erase(); }
            }
        }

        /// <summary>Apaga a escada ou o guarda-corpo inteiro: chapas e perfis.</summary>
        public static void EraseAcesso(Database db, Transaction tr, string connId, ConnParams p)
        {
            ErasePerfis(db, tr, p["_membros"]);
            Erase(db, tr, connId);
        }

        /// <summary>Refaz, na edição, a escada ou o guarda-corpo na posição gravada. Null se a posição se perdeu.</summary>
        public static List<CheckItem> RebuildFree212(Database db, Transaction tr, string type, string oldId, ConnParams p, string newId)
        {
            if (type == ConnectionDefs.Stair)
            {
                if (!V3p(p["_o"], out double ox, out double oy, out double oz) || !V3p(p["_x"], out double xx, out double xy, out double xz)) return null;
                EraseAcesso(db, tr, oldId, p);
                return Stair(db, tr, new Point3d(ox, oy, oz), new Vector3d(xx, xy, xz), p, newId);
            }
            if (type == ConnectionDefs.Rail)
            {
                var paths = PtsP(p["_pts"]);
                if (paths.Count == 0) return null;
                EraseAcesso(db, tr, oldId, p);
                return Rail(db, tr, paths.Select(c => (IList<Point3d>)c).ToList(), p, newId);
            }
            return null;
        }
    }
}
