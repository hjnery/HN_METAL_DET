using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    public struct V3
    {
        public double X, Y, Z;
        public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator *(V3 a, double k) => new V3(a.X * k, a.Y * k, a.Z * k);
        public double Dot(V3 b) => X * b.X + Y * b.Y + Z * b.Z;
        public V3 Cross(V3 b) => new V3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
        public double Len => Math.Sqrt(X * X + Y * Y + Z * Z);
        public V3 Unit { get { double l = Len; return l < 1e-12 ? this : this * (1 / l); } }
        public double Dist(V3 b) => (this - b).Len;
    }

    public class AuditMember
    {
        public string Handle, Profile, Note, Role = "";
        public MemberKind Kind;
        public ShapeKind Shape;
        public V3 P1, P2;
        public V3 SecY;           // direção da altura da seção (mundo)
        public double D, Bf;
        public V3 Dir => (P2 - P1).Unit;
        public double Len => P1.Dist(P2);
        public bool Vertical => Math.Abs(Dir.Z) > 0.99;
        public bool Horizontal => Math.Abs(Dir.Z) < 0.02;
        public bool IsI => Shape == ShapeKind.I;
        public bool IsColdFormed => Shape == ShapeKind.UE || Shape == ShapeKind.UD;
        public bool IsRod => Shape == ShapeKind.BR;
        public double R => Math.Max(D, Bf) / 2;
    }

    public class AuditPart
    {
        public string Handle, ConnType, Spec = "";
        public string[] Hosts = new string[0];
        public V3? Pos;              // ponto de inserção (chapa: um canto)
    }

    public enum FixKind { None, SnapNodes, ExtendToMember, DeleteMember, AddBasePlate, AddCleat, AddEndPlate, RotateMember90, LiftPurlins, AddSagRods, AddRodPlates }

    public class AuditIssue
    {
        public string Category, Title, Detail, Ref = "";
        public Severity Severity;
        public List<string> Handles = new List<string>();
        public FixKind Fix;
        public string FixLabel = "";
        /// <summary>Dados da correção: handle → "1|x|y|z" (ponta 1 vai para xyz), handles extras etc.</summary>
        public Dictionary<string, string> FixData = new Dictionary<string, string>();
        public bool Ignored;
    }

    /// <summary>
    /// Revisão do modelo como um engenheiro detalhista faria: geometria, ligações, travamentos,
    /// esbeltez e interferências. Vale para modelo importado do Cype3D, do assistente ou feito à mão.
    /// </summary>
    /// <summary>
    /// Quantidade de presilhas de um par de cantoneiras (NBR 8800 5.3.4): a esbeltez de cada L entre presilhas (a/rmin)
    /// não passa de metade da esbeltez do conjunto (L/r). Usada pelo gerador de treliças e pela auditoria, para as duas baterem.
    /// Para cantoneira de abas iguais isso dá 2 presilhas (nos terços) em praticamente todos os casos.
    /// Barra curta (as pontas já estão soldadas nas abas dos banzos): 1 presilha no meio até 900 mm, nenhuma até 450 mm.
    /// </summary>
    public static class TieRule
    {
        public static int Count(Profile p, double L)
        {
            if (L < 450) return 0;
            if (L < 900) return 1;
            var sp = SectionGeometry.Props(p);
            double r = Math.Max(Math.Min(sp.rx, sp.ry), 1), rmin = Math.Max(sp.rmin, 1);
            double amax = 0.5 * (L / r) * rmin * 1.05;          // 5% de tolerância: abas iguais ficam nos terços
            int n = (int)Math.Ceiling(L / amax) - 1;
            return Math.Max(2, Math.Min(n, 6));
        }
    }

    public static class Audit
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        public const double TolJoin = 0.5;     // mm — abaixo disso, nó coincidente
        public const double TolNear = 60;      // mm — até isso, "quase encontra" (provável erro)

        static string P(V3 p) => $"{p.X.ToString("R", Inv)}|{p.Y.ToString("R", Inv)}|{p.Z.ToString("R", Inv)}";

        public static List<AuditIssue> Run(List<AuditMember> ms, List<AuditPart> parts, ProjectData proj)
        {
            var r = new List<AuditIssue>();
            // escada e guarda-corpo são acessórios soldados de fábrica: as regras de nó, travamento e esbeltez da estrutura não valem para eles
            ms = ms.Where(m => !Roles.Acesso(m.Role)).ToList();
            if (ms.Count == 0) return r;
            double zMin = ms.Min(m => Math.Min(m.P1.Z, m.P2.Z));
            var hostsOf = new Dictionary<string, List<string>>();   // tipo de ligação → hospedeiros
            foreach (var p in parts.Where(p => p.Hosts.Length > 0))
            {
                if (!hostsOf.TryGetValue(p.ConnType, out var l)) hostsOf[p.ConnType] = l = new List<string>();
                l.AddRange(p.Hosts);
            }
            bool HasConn(string type, string h) => hostsOf.TryGetValue(type, out var l) && l.Contains(h);

            // peças unidas por uma ligação já detalhada: o encontro delas foi resolvido pela ligação (chapa, folga, recuo)
            var ligadas = new Dictionary<string, HashSet<string>>();
            foreach (var p in parts.Where(p => p.Hosts.Length > 1))
                foreach (var h in p.Hosts)
                {
                    if (!ligadas.TryGetValue(h, out var set)) ligadas[h] = set = new HashSet<string>();
                    foreach (var o in p.Hosts) if (o != h) set.Add(o);
                }
            // emenda de cumeeira: a ligação grava só a primeira viga; as duas pontas que se encontram nela estão resolvidas
            var naCumeeira = new HashSet<string>(parts.Where(p => p.ConnType == ConnectionDefs.Ridge).SelectMany(p => p.Hosts));
            Geometry(ms, r, zMin, ligadas, naCumeeira,
                parts.Where(p => (p.ConnType ?? "").StartsWith("APOIO_") && p.Pos != null).Select(p => p.Pos.Value).ToList());
            Duplicates(ms, r);
            Orientation(ms, r);
            Connections(ms, r, zMin, HasConn);
            Bracing(ms, r);
            Slender(ms, parts, r);
            NormSpacing(ms, parts, r);
            Clashes(ms, r);
            GridCheck(ms, r, proj);
            return r.OrderByDescending(i => i.Severity).ThenBy(i => i.Category).ToList();
        }

        // ------------------------------------------------ geometria: nós desencontrados e pontas soltas

        static void Geometry(List<AuditMember> ms, List<AuditIssue> r, double zMin, Dictionary<string, HashSet<string>> ligadas = null, HashSet<string> naCumeeira = null, List<V3> apoios = null)
        {
            apoios = apoios ?? new List<V3>();
            naCumeeira = naCumeeira ?? new HashSet<string>();
            ligadas = ligadas ?? new Dictionary<string, HashSet<string>>();
            bool Ligadas(AuditMember a, AuditMember b) => ligadas.TryGetValue(a.Handle, out var set) && set.Contains(b.Handle);
            var porHandle = ms.GroupBy(m => m.Handle).ToDictionary(g => g.Key, g => g.First());
            // 2.20.5: duas pontas que terminam, cada uma pela sua ligação, numa mesma peça que passa entre elas (contravento dos
            // dois lados da alma de uma viga ou pilar): não é nó torto, é o detalhe certo
            bool MesmoApoioNoMeio(Tuple<AuditMember, int, V3> a, Tuple<AuditMember, int, V3> b)
            {
                if (!ligadas.TryGetValue(a.Item1.Handle, out var sa) || !ligadas.TryGetValue(b.Item1.Handle, out var sb)) return false;
                var meio = new V3((a.Item3.X + b.Item3.X) / 2, (a.Item3.Y + b.Item3.Y) / 2, (a.Item3.Z + b.Item3.Z) / 2);
                foreach (var h in sa)
                    if (sb.Contains(h) && h != a.Item1.Handle && h != b.Item1.Handle && porHandle.TryGetValue(h, out var o) && DistPointSeg(meio, o.P1, o.P2) <= o.R + 1)
                        return true;
                return false;
            }
            var ends = new List<Tuple<AuditMember, int, V3>>();
            foreach (var m in ms) { ends.Add(Tuple.Create(m, 1, m.P1)); ends.Add(Tuple.Create(m, 2, m.P2)); }

            // pares de pontas quase coincidentes (mas não iguais)
            // Barras de treliça ficam de fora: no nó soldado as diagonais e os montantes param afastados entre si e do eixo do banzo
            // (folga de solda), e o banzo assenta sobre a chapa do pilar. Unir essas pontas estragaria o nó.
            var soltas = ends.Where(e => !TrussBar(e.Item1)).ToList();
            var used = new HashSet<string>();
            foreach (var a in soltas)
            {
                var near = soltas.Where(b => b.Item1 != a.Item1 && b.Item3.Dist(a.Item3) > TolJoin && b.Item3.Dist(a.Item3) < TolNear).ToList();
                if (near.Count == 0) continue;
                string key = a.Item1.Handle + a.Item2;
                if (used.Contains(key)) continue;
                var cluster = new List<Tuple<AuditMember, int, V3>> { a };
                cluster.AddRange(near);
                foreach (var c in cluster) used.Add(c.Item1.Handle + c.Item2);
                // pontas recuadas pela própria ligação (chapa de topo, cumeeira) ou pontas roscadas de corrente/tirante: não é nó torto
                if (near.All(c => Ligadas(a.Item1, c.Item1) || (SagRod(a.Item1) && SagRod(c.Item1)) || naCumeeira.Contains(a.Item1.Handle) || naCumeeira.Contains(c.Item1.Handle) || MesmoApoioNoMeio(a, c))) continue;
                // alvo: a ponta de pilar, se houver (o pilar manda); senão o centro do grupo
                var col = cluster.FirstOrDefault(c => c.Item1.Vertical);
                V3 target = col != null ? col.Item3 : new V3(cluster.Average(c => c.Item3.X), cluster.Average(c => c.Item3.Y), cluster.Average(c => c.Item3.Z));
                double gap = cluster.Max(c => c.Item3.Dist(target));
                var iss = new AuditIssue
                {
                    Category = "Geometria", Severity = Severity.Atencao,
                    Title = $"Nó desencontrado: {cluster.Count} pontas a até {gap:0} mm",
                    Detail = "Barras que deveriam se encontrar no mesmo nó estão separadas por poucos milímetros. No detalhamento isso vira chapa torta ou furo fora.",
                    Fix = FixKind.SnapNodes, FixLabel = "Unir no mesmo ponto"
                };
                foreach (var c in cluster) { iss.Handles.Add(c.Item1.Handle); iss.FixData[c.Item1.Handle + "#" + c.Item2] = P(target); }
                r.Add(iss);
            }

            // ponta perto do eixo de outra barra (encontro em T) mas sem tocar
            foreach (var e in ends)
            {
                foreach (var o in ms)
                {
                    if (o == e.Item1) continue;
                    if (SagRod(e.Item1) || Ligadas(e.Item1, o)) continue;   // corrente atravessa a alma da terça; ligação detalhada define o recuo
                    double t = (e.Item3 - o.P1).Dot(o.Dir);
                    if (t < 1 || t > o.Len - 1) continue;
                    V3 foot = o.P1 + o.Dir * t;
                    double d = foot.Dist(e.Item3);
                    double face = Math.Max(o.D, o.Bf) / 2;
                    if (d > TolJoin && d < TolNear && d < face * 0.25)
                    {
                        // só reporta encontros praticamente no eixo (modelo analítico)
                        var iss = new AuditIssue
                        {
                            Category = "Geometria", Severity = Severity.Info,
                            Title = $"Barra não chega no eixo da outra ({d:0} mm)",
                            Detail = "A ponta para antes (ou passa) do eixo da peça onde se apoia. Confira se é intencional.",
                            Fix = FixKind.SnapNodes, FixLabel = "Levar a ponta até o eixo"
                        };
                        iss.Handles.Add(e.Item1.Handle); iss.Handles.Add(o.Handle);
                        iss.FixData[e.Item1.Handle + "#" + e.Item2] = P(foot);
                        r.Add(iss);
                    }
                }
            }

            // pontas soltas: não tocam nada e não estão na base
            var loose = new List<AuditMember>();
            foreach (var e in ends)
            {
                bool base0 = e.Item1.Vertical && Math.Abs(e.Item3.Z - zMin) < 1;
                if (base0) continue;
                // chapa de apoio da treliça sobre concreto: o apoio não é uma peça do modelo (T-30). A chapa não grava o banzo; vale a posição
                if (TrussBar(e.Item1) && apoios.Any(q => q.Dist(e.Item3) < 400)) continue;
                bool touches = ms.Any(o => o != e.Item1 && DistPointSeg(e.Item3, o.P1, o.P2) < Math.Max(o.R, e.Item1.R) + TolNear);
                // presa por ligação detalhada a uma peça próxima (terça sobre a viga, mão-francesa na terça, longarina no pilar)
                if (!touches) touches = ms.Any(o => o != e.Item1 && Ligadas(e.Item1, o) && DistPointSeg(e.Item3, o.P1, o.P2) < o.R + e.Item1.R + 400);
                if (!touches) loose.Add(e.Item1);
            }
            foreach (var g in loose.GroupBy(m => m.Handle))
            {
                var m = g.First();
                bool both = g.Count() == 2;
                // banzo com diagonal ou montante chegando nele nunca é "sobra do modelo": pode faltar o apoio, mas não se oferece apagar
                if (both && TrussBar(m) && ends.Any(e => e.Item1 != m && TrussBar(e.Item1) && DistPointSeg(e.Item3, m.P1, m.P2) < m.R + TolNear)) both = false;
                r.Add(new AuditIssue
                {
                    Category = "Geometria", Severity = both ? Severity.Erro : Severity.Atencao,
                    Title = both ? $"Barra solta no espaço ({m.Profile})" : $"Ponta solta ({m.Profile})",
                    Detail = both ? "A barra não encosta em nenhuma outra: sobra do modelo ou falta a peça de apoio." : "Uma ponta não encosta em nenhuma peça (balanço?). Confira se não falta apoio ou ligação.",
                    Handles = { m.Handle },
                    Fix = both ? FixKind.DeleteMember : FixKind.None, FixLabel = both ? "Apagar a barra" : ""
                });
            }

            foreach (var m in ms.Where(x => x.Len < 50))
                r.Add(new AuditIssue { Category = "Geometria", Severity = Severity.Atencao, Title = $"Barra com {m.Len:0} mm", Detail = "Provável clique duplo ou resto de modelo.", Handles = { m.Handle }, Fix = FixKind.DeleteMember, FixLabel = "Apagar a barra" });
        }

        static bool SagRod(AuditMember m) => m.Role == Roles.Corrente || m.Role == Roles.Tirante;
        static bool TrussBar(AuditMember m) => m.Role == Roles.BanzoSup || m.Role == Roles.BanzoInf || m.Role == Roles.Diagonal || m.Role == Roles.Montante;

        static void Duplicates(List<AuditMember> ms, List<AuditIssue> r)
        {
            for (int i = 0; i < ms.Count; i++)
                for (int j = i + 1; j < ms.Count; j++)
                {
                    var a = ms[i]; var b = ms[j];
                    if (Math.Abs(Math.Abs(a.Dir.Dot(b.Dir)) - 1) > 1e-4) continue;
                    if (DistPointLine(b.P1, a.P1, a.Dir) > 5 || DistPointLine(b.P2, a.P1, a.Dir) > 5) continue;
                    double t1 = (b.P1 - a.P1).Dot(a.Dir), t2 = (b.P2 - a.P1).Dot(a.Dir);
                    double lo = Math.Max(0, Math.Min(t1, t2)), hi = Math.Min(a.Len, Math.Max(t1, t2));
                    if (hi - lo < 50) continue;   // só encostam
                    // correntes e tirantes em sequência: as pontas roscadas se cruzam dentro da terça (porca de cada lado), não é barra repetida
                    if (a.IsRod && b.IsRod && SagRod(a) && SagRod(b) && hi - lo < 250) continue;
                    bool same = (a.P1.Dist(b.P1) < 5 && a.P2.Dist(b.P2) < 5) || (a.P1.Dist(b.P2) < 5 && a.P2.Dist(b.P1) < 5);
                    r.Add(new AuditIssue
                    {
                        Category = "Geometria", Severity = Severity.Erro,
                        Title = same ? $"Barra duplicada ({a.Profile})" : $"Barras sobrepostas em {hi - lo:0} mm",
                        Detail = same ? "Duas peças iguais no mesmo lugar: o peso dobra na lista." : "Trechos de duas barras ocupam o mesmo espaço.",
                        Handles = { a.Handle, b.Handle },
                        Fix = same ? FixKind.DeleteMember : FixKind.None, FixLabel = same ? "Apagar a repetida" : "",
                        FixData = same ? new Dictionary<string, string> { ["apagar"] = b.Handle } : new Dictionary<string, string>()
                    });
                }
        }

        // ------------------------------------------------ orientação de pilares em pórticos

        static void Orientation(List<AuditMember> ms, List<AuditIssue> r)
        {
            foreach (var c in ms.Where(m => m.Vertical && m.IsI))
            {
                var top = c.P1.Z > c.P2.Z ? c.P1 : c.P2;
                var beams = ms.Where(b => b != c && b.IsI && !b.Vertical &&
                    (DistPointSeg(b.P1, c.P1, c.P2) < c.R + 100 || DistPointSeg(b.P2, c.P1, c.P2) < c.R + 100)).ToList();
                if (beams.Count == 0) continue;
                // direção horizontal das vigas principais (as mais pesadas: maior altura)
                var main = beams.OrderByDescending(b => b.D).First();
                var h = new V3(main.Dir.X, main.Dir.Y, 0).Unit;
                var sy = new V3(c.SecY.X, c.SecY.Y, 0).Unit;
                if (Math.Abs(sy.Dot(h)) < 0.3 && beams.All(b => b.D >= main.D * 0.8))
                    r.Add(new AuditIssue
                    {
                        Category = "Geometria", Severity = Severity.Atencao,
                        Title = $"Pilar {c.Profile} com a alma fora do plano do pórtico",
                        Detail = "A viga principal chega na direção de menor inércia do pilar. Normalmente a alma do pilar fica no plano do pórtico. Confira o giro (βxy no Cype3D).",
                        Handles = { c.Handle, main.Handle },
                        Fix = FixKind.RotateMember90, FixLabel = "Girar o pilar 90°",
                        FixData = { ["girar"] = c.Handle }
                    });
            }
        }

        // ------------------------------------------------ ligações inexistentes

        static void Connections(List<AuditMember> ms, List<AuditIssue> r, double zMin, Func<string, string, bool> has)
        {
            var noBase = ms.Where(m => m.Vertical && !TrussBar(m) && Math.Abs(Math.Min(m.P1.Z, m.P2.Z) - zMin) < 1 && !has(ConnectionDefs.BasePlate, m.Handle)).ToList();
            if (noBase.Count > 0)
                r.Add(new AuditIssue
                {
                    Category = "Ligações", Severity = Severity.Atencao,
                    Title = $"{noBase.Count} pilar(es) sem placa de base",
                    Detail = "Pilar apoiado na fundação sem placa, chumbadores e graute.",
                    Handles = noBase.Select(m => m.Handle).ToList(),
                    Fix = FixKind.AddBasePlate, FixLabel = "Criar placas de base (padrão)"
                });

            // viga I chegando em pilar sem chapa de extremidade
            var knees = new List<string>();
            foreach (var b in ms.Where(m => m.IsI && !m.Vertical))
                foreach (var c in ms.Where(m => m.Vertical))
                {
                    foreach (var end in new[] { b.P1, b.P2 })
                    {
                        double t = (end - c.P1).Dot(c.Dir);
                        if (t < -50 || t > c.Len + 50) continue;
                        var foot = c.P1 + c.Dir * t;
                        if (new V3(end.X - foot.X, end.Y - foot.Y, 0).Len < c.R + 80 && !has(ConnectionDefs.EndPlate, b.Handle))
                            knees.Add(b.Handle + "," + c.Handle + "," + (end.Dist(b.P1) < 1 ? "1" : "2"));
                    }
                }
            if (knees.Count > 0)
                r.Add(new AuditIssue
                {
                    Category = "Ligações", Severity = Severity.Atencao,
                    Title = $"{knees.Count} encontro(s) viga × pilar sem ligação",
                    Detail = "Sugestão: chapa de extremidade parafusada na mesa do pilar (ligação rígida de pórtico) ou cantoneiras de alma (rotulada), conforme o modelo de cálculo.",
                    Handles = knees.Select(k => k.Split(',')[0]).Distinct().ToList(),
                    Fix = FixKind.AddEndPlate, FixLabel = "Criar chapas de extremidade",
                    FixData = knees.Select((k, i) => new { k, i }).ToDictionary(x => "k" + x.i, x => x.k)
                });

            // contraventos em barra redonda chegando em pilar/viga sem chapa
            var bareRods = new List<string>();
            foreach (var rd in ms.Where(m => m.IsRod))
            {
                if (has(ConnectionDefs.RodPlate, rd.Handle)) continue;
                if (SagRod(rd)) continue;                              // corrente/tirante de terça: passa pela alma com porcas, sem chapa
                bool near = false;
                foreach (var end in new[] { rd.P1, rd.P2 })
                    foreach (var sp in ms.Where(m => !m.IsRod && m.Shape != ShapeKind.FB))
                    {
                        double t = (end - sp.P1).Dot(sp.Dir);
                        if (t < -50 || t > sp.Len + 50) continue;
                        if (end.Dist(sp.P1 + sp.Dir * t) < sp.R + 250) { near = true; break; }
                    }
                if (near) bareRods.Add(rd.Handle);
            }
            if (bareRods.Count > 0)
                r.Add(new AuditIssue
                {
                    Category = "Ligações", Severity = Severity.Erro,
                    Title = $"{bareRods.Count} barra(s) de contravento sem ligação no apoio",
                    Detail = "A barra redonda chega no pilar/viga sem chapa. Sugestão: chapa soldada no apoio, perpendicular à barra, com furo; barra roscada com arruela e porca/contraporca (comprimento da barra é ajustado).",
                    Ref = "NBR 8800 6.3", Handles = bareRods,
                    Fix = FixKind.AddRodPlates, FixLabel = "Criar chapas de contravento"
                });

            // terças cruzando vigas sem suporte
            var purl = ms.Where(m => m.IsColdFormed && m.Horizontal).ToList();   // inclui o banzo horizontal, que também não é apoio aqui
            var sups = ms.Where(m => !m.Vertical && (m.IsI || m.Shape == ShapeKind.U || m.Shape == ShapeKind.UD || m.Shape == ShapeKind.TR) && !purl.Contains(m)).ToList();
            var cleats = new List<string>();
            foreach (var p in purl.Where(m => !TrussBar(m)))                     // o toco horizontal do banzo no pilar não é terça (T-28)
                foreach (var s in sups)
                {
                    if (Math.Abs(p.Dir.Dot(s.Dir)) > 0.9) continue;
                    if (!Crossing(p, s, (p.D + s.D) + 60, out _, out _)) continue;
                    if (!has(ConnectionDefs.PurlinCleat, p.Handle)) cleats.Add(p.Handle + "," + s.Handle);
                }
            if (cleats.Count > 0)
                r.Add(new AuditIssue
                {
                    Category = "Ligações", Severity = Severity.Atencao,
                    Title = $"{cleats.Count} cruzamento(s) terça × viga sem suporte",
                    Detail = "Cada apoio de terça precisa de suporte (chapa soldada na viga, parafusada na alma da terça).",
                    Handles = cleats.Select(k => k.Split(',')[0]).Distinct().ToList(),
                    Fix = FixKind.AddCleat, FixLabel = "Criar suportes de terça",
                    FixData = cleats.Select((k, i) => new { k, i }).ToDictionary(x => "k" + x.i, x => x.k)
                });

            // nós de treliça (barras de alma chegando em banzos) — gusset ainda manual
            int truss = ms.Count(m => m.Kind == MemberKind.Barra && (m.Shape == ShapeKind.L || m.Shape == ShapeKind.TC || m.Shape == ShapeKind.TR));
            if (truss > 6)
                r.Add(new AuditIssue
                {
                    Category = "Ligações", Severity = Severity.Info,
                    Title = $"{truss} barras de treliça/contravento sem detalhe de nó",
                    Detail = "Chapas gusset e soldas dos nós de treliça entram na próxima etapa. Por enquanto, detalhe o nó típico à mão."
                });
        }

        // ------------------------------------------------ travamentos

        /// <summary>O título diz o que são as peças (terça, longarina, frechal): antes tudo saía como "terça(s)".</summary>
        internal static string SemCorrentes(List<AuditMember> noSag)
        {
            int lon = noSag.Count(p => p.Role == Roles.Longarina), fre = noSag.Count(p => p.Role == Roles.Frechal), ter = noSag.Count - lon - fre;
            var partes = new List<string>();
            if (ter > 0) partes.Add($"{ter} terça(s)");
            if (lon > 0) partes.Add($"{lon} longarina(s)");
            if (fre > 0) partes.Add(fre == 1 ? "1 frechal" : $"{fre} frechais");
            string s = partes.Count <= 1 ? string.Join("", partes) : string.Join(", ", partes.Take(partes.Count - 1)) + " e " + partes.Last();
            return s + " acima de 4,5 m sem correntes";
        }

        static void Bracing(List<AuditMember> ms, List<AuditIssue> r)
        {
            var purl = ms.Where(m => m.IsColdFormed && m.Horizontal).ToList();
            var rods = ms.Where(m => m.IsRod || (m.Kind == MemberKind.Barra && (m.Shape == ShapeKind.L || m.Shape == ShapeKind.FB))).ToList();

            // terças longas sem corrente
            var noSag = purl.Where(p => p.Len > 4500 && !rods.Any(b => DistPointSeg(b.P1, p.P1, p.P2) < p.D + 50 || DistPointSeg(b.P2, p.P1, p.P2) < p.D + 50)).ToList();
            if (noSag.Count > 0)
                r.Add(new AuditIssue
                {
                    Category = "Travamentos", Severity = Severity.Atencao,
                    Title = SemCorrentes(noSag),
                    Detail = "Sem correntes a mesa livre da terça fica com todo o vão destravado (flexão lateral e sucção de vento). Usual: 1 linha até 6,5 m, 2 linhas acima.",
                    Ref = "NBR 14762", Handles = noSag.Select(p => p.Handle).ToList(),
                    Fix = FixKind.AddSagRods, FixLabel = "Criar correntes (1/2 ou 1/3 do vão)"
                });

            // contraventamento da cobertura
            if (purl.Count > 0)
            {
                var roofDiag = rods.Where(b => Math.Abs(b.Dir.Z) < 0.5 && purl.All(p => Math.Abs(p.Dir.Dot(b.Dir)) < 0.95)).ToList();
                if (roofDiag.Count == 0)
                    r.Add(new AuditIssue
                    {
                        Category = "Travamentos", Severity = Severity.Erro,
                        Title = "Cobertura sem contraventamento",
                        Detail = "Não há diagonais no plano da cobertura. Sem elas a estrutura não tem estabilidade longitudinal e as vigas/banzos não ficam travados. Usual: X de barras redondas nos vãos extremos.",
                        Handles = purl.Take(1).Select(p => p.Handle).ToList()
                    });
            }

            // contraventamento vertical: por fila de pilares
            var cols = ms.Where(m => m.Vertical && !TrussBar(m)).ToList();
            foreach (var axis in new[] { 0, 1 })
            {
                var rows = cols.GroupBy(c => Math.Round((axis == 0 ? c.P1.Y : c.P1.X) / 10.0) * 10).Where(g => g.Count() >= 3);
                foreach (var row in rows)
                {
                    double coord = row.Key;
                    bool braced = rods.Concat(ms.Where(m => m.Kind == MemberKind.Barra)).Any(b =>
                        Math.Abs(b.Dir.Z) > 0.2 && Math.Abs(b.Dir.Z) < 0.98 &&
                        Math.Abs((axis == 0 ? b.P1.Y : b.P1.X) - coord) < 300 && Math.Abs((axis == 0 ? b.P2.Y : b.P2.X) - coord) < 300);
                    // pórticos (fila ao longo do vão) não precisam de X: só filas longitudinais com vigas leves
                    if (!braced)
                        r.Add(new AuditIssue
                        {
                            Category = "Travamentos", Severity = Severity.Atencao,
                            Title = $"Fila de {row.Count()} pilares em {(axis == 0 ? "Y" : "X")} = {coord / 1000:0.00} m sem contraventamento vertical",
                            Detail = "Se essa fila não é um pórtico rígido, precisa de X (ou mão-francesa) em pelo menos um vão para levar as forças horizontais à fundação.",
                            Handles = row.Select(c => c.Handle).ToList()
                        });
                }
            }

            // viga de pórtico (alma cheia inclinada) longa sem mão-francesa
            var rafters = ms.Where(m => m.IsI && !m.Vertical && !m.Horizontal && m.Len > 6000).ToList();
            var noKnee = rafters.Where(v => !ms.Any(b => b.Kind == MemberKind.Barra && b.Shape == ShapeKind.L &&
                (DistPointSeg(b.P1, v.P1, v.P2) < v.D || DistPointSeg(b.P2, v.P1, v.P2) < v.D))).ToList();
            if (noKnee.Count > 0)
                r.Add(new AuditIssue
                {
                    Category = "Travamentos", Severity = Severity.Info,
                    Title = $"{noKnee.Count} viga(s) de cobertura sem mão-francesa",
                    Detail = "A mesa inferior fica comprimida perto dos pilares (momento negativo) e sob sucção. Mãos-francesas ligando as terças à mesa inferior reduzem o comprimento destravado (FLT).",
                    Ref = "NBR 8800 5.4.2", Handles = noKnee.Select(v => v.Handle).ToList()
                });

            // pilares altos sem nada travando no meio
            foreach (var c in cols.Where(c => c.Len > 6000))
            {
                bool mid = ms.Any(o => o != c && !o.Vertical && new[] { o.P1, o.P2 }.Any(p => DistPointSeg(p, c.P1, c.P2) < c.R + 200 &&
                    Math.Abs(p.Z - Math.Min(c.P1.Z, c.P2.Z)) > 1000 && Math.Abs(p.Z - Math.Max(c.P1.Z, c.P2.Z)) > 1000));
                if (!mid)
                    r.Add(new AuditIssue
                    {
                        Category = "Travamentos", Severity = Severity.Info,
                        Title = $"Pilar de {c.Len / 1000:0.0} m sem travamento intermediário",
                        Detail = "Confira se o comprimento de flambagem no eixo fraco adotado no cálculo bate com o modelo (longarinas, vigas de travamento ou contraventos).",
                        Handles = { c.Handle }
                    });
            }
        }

        static readonly HashSet<string> Compressed = new HashSet<string>
        { Roles.Agulha, Roles.MaoFrancesa, Roles.Diagonal, Roles.Montante, Roles.PilarTrel, Roles.BanzoSup, Roles.BanzoInf, Roles.Pilar, Roles.PilarOitao };
        static readonly HashSet<string> TensionOnly = new HashSet<string> { Roles.Corrente, Roles.Tirante, Roles.Contravento };

        /// <summary>Esbeltez por função: comprimidas L/r ≤ 200 (5.3.4); só tracionadas ≤ 300 (5.2.8; não vale para barra redonda).</summary>
        static void Slender(List<AuditMember> ms, List<AuditPart> parts, List<AuditIssue> r)
        {
            var paired = new HashSet<string>(parts.Where(p => p.ConnType == "PRESILHA").SelectMany(p => p.Hosts));
            var comp = new List<string>(); var tens = new List<string>(); var other = new List<string>();
            var worst = new List<string>();
            var entre = ChordBracing(ms);
            foreach (var m in ms)
            {
                if (m.IsRod) continue;
                var p = Catalog.Find(m.Profile);
                if (p == null) continue;
                var sp = SectionGeometry.Props(p);
                double rr = paired.Contains(m.Handle) ? Math.Max(sp.rx, sp.ry) : sp.rmin;   // L dupla com presilhas: r do conjunto ≈ r da L no eixo paralelo
                if (rr <= 0) continue;
                // banzo: o pior L/r entre o plano da treliça e fora dele, cada um com o seu trecho e o seu raio; as outras peças, o comprimento todo
                double len = m.Len, lr = len / rr;
                if (entre.TryGetValue(m.Handle, out var cb))
                {
                    double ri = rr, ro = rr;
                    if (!paired.Contains(m.Handle) && TwoAxes(p))
                    {
                        // SecY = direção da altura da seção. Se ela sai do plano da treliça (U deitado), fora do plano vale rx e no plano, ry
                        bool deitado = Math.Abs(m.SecY.Dot(cb.Normal)) > 0.7;
                        ro = deitado ? sp.rx : sp.ry; ri = deitado ? sp.ry : sp.rx;
                    }
                    bool fora = cb.Out / ro > cb.In / ri;
                    len = fora ? cb.Out : cb.In; lr = fora ? cb.Out / ro : cb.In / ri;
                }
                string role = string.IsNullOrEmpty(m.Role) ? "" : m.Role;
                if (Compressed.Contains(role) && lr > 200) { comp.Add(m.Handle); if (worst.Count < 3) worst.Add($"{role} {m.Profile} L={len:0} mm, L/r={lr:0}"); }
                else if (TensionOnly.Contains(role) && lr > 300) tens.Add(m.Handle);
                else if (!Compressed.Contains(role) && !TensionOnly.Contains(role) && lr > 300) other.Add(m.Handle);
            }
            if (comp.Count > 0) r.Add(new AuditIssue { Category = "Esbeltez", Severity = Severity.Erro, Title = $"{comp.Count} peça(s) comprimida(s) com L/r > 200",
                Detail = "Agulhas, mãos-francesas, diagonais, montantes, banzos e pilares trabalham à compressão: L/r ≤ 200. Nos banzos, L é o maior trecho entre travamentos: " +
                         "entre nós no plano da treliça; entre terças (banzo superior) ou mãos-francesas (banzo inferior) fora do plano. Ex.: " + string.Join("; ", worst) +
                         ". Sugestão: perfil com raio de giração maior, cantoneira dupla com presilhas ou mais travamentos.", Ref = "NBR 8800 5.3.4", Handles = comp });
            if (tens.Count > 0) r.Add(new AuditIssue { Category = "Esbeltez", Severity = Severity.Erro, Title = $"{tens.Count} peça(s) tracionada(s) com L/r > 300",
                Detail = "Correntes, tirantes e contraventos em perfil (não redondos): L/r ≤ 300. Sugestão: perfil maior ou barra redonda.", Ref = "NBR 8800 5.2.8", Handles = tens });
            if (other.Count > 0) r.Add(new AuditIssue { Category = "Esbeltez", Severity = Severity.Atencao, Title = $"{other.Count} peça(s) com L/r > 300",
                Detail = "Confira os travamentos adotados no cálculo.", Ref = "NBR 8800 5.2.8 / 5.3.4", Handles = other });
        }

        /// <summary>Trechos destravados de um banzo: no plano da treliça e fora dele (mm), e a direção perpendicular a esse plano.</summary>
        public struct ChordBrace { public double In, Out; public V3 Normal; }

        /// <summary>Seção simétrica a um dos eixos x/y: cada plano tem o seu raio. Cantoneira fica com o raio mínimo.</summary>
        static bool TwoAxes(Profile p) => p.Shape == ShapeKind.U || p.Shape == ShapeKind.UD || p.Shape == ShapeKind.UE || p.Shape == ShapeKind.I || p.Shape == ShapeKind.TR;

        /// <summary>Maior trecho destravado de cada banzo, no plano ou fora dele (handle → mm).</summary>
        public static Dictionary<string, double> ChordSpans(List<AuditMember> ms) => ChordBracing(ms).ToDictionary(k => k.Key, k => Math.Max(k.Value.In, k.Value.Out));

        /// <summary>
        /// Comprimento destravado de cada banzo (handle → mm). Os banzos são encadeados ponta a ponta (banzo em segmentos, emendas);
        /// no plano da treliça o trecho vai de nó a nó (pontas de diagonais e montantes); fora do plano, de terça a terça/frechal
        /// (banzo superior) ou de mão-francesa a mão-francesa (banzo inferior). As pontas da cadeia contam como travadas (apoios).
        /// Vale o maior trecho que passa pela peça.
        /// </summary>
        public static Dictionary<string, ChordBrace> ChordBracing(List<AuditMember> ms)
        {
            var r = new Dictionary<string, ChordBrace>();
            var webs = ms.Where(m => m.Role == Roles.Diagonal || m.Role == Roles.Montante).ToList();
            foreach (var role in new[] { Roles.BanzoSup, Roles.BanzoInf })
            {
                var chords = ms.Where(m => m.Role == role && m.Len > 1).ToList();
                var braces = ms.Where(m => role == Roles.BanzoSup ? (m.Role == Roles.Terca || m.Role == Roles.Frechal) : m.Role == Roles.MaoFrancesa).ToList();
                var livres = new HashSet<AuditMember>(chords);
                V3 Ini(Tuple<AuditMember, bool> c) => c.Item2 ? c.Item1.P2 : c.Item1.P1;
                V3 Fim(Tuple<AuditMember, bool> c) => c.Item2 ? c.Item1.P1 : c.Item1.P2;
                Tuple<AuditMember, bool> Vizinho(AuditMember de, V3 ponta)
                {
                    foreach (var b in livres)
                    {
                        if (b == de || Math.Abs(b.Dir.Dot(de.Dir)) < 0.9) continue;
                        if (b.P1.Dist(ponta) < 80) return Tuple.Create(b, false);
                        if (b.P2.Dist(ponta) < 80) return Tuple.Create(b, true);
                    }
                    return null;
                }
                while (livres.Count > 0)
                {
                    // começa por uma peça com ponta livre, para a cadeia sair inteira
                    var first = livres.FirstOrDefault(c => Vizinho(c, c.P1) == null) ?? livres.FirstOrDefault(c => Vizinho(c, c.P2) == null);
                    bool flip = first != null && Vizinho(first, first.P1) != null;
                    first = first ?? livres.First();
                    var chain = new List<Tuple<AuditMember, bool>> { Tuple.Create(first, flip) };
                    livres.Remove(first);
                    for (;;)
                    {
                        var prox = Vizinho(chain[chain.Count - 1].Item1, Fim(chain[chain.Count - 1]));
                        if (prox == null) break;
                        chain.Add(prox); livres.Remove(prox.Item1);
                    }
                    var ini = new double[chain.Count]; double tot = 0;
                    for (int i = 0; i < chain.Count; i++) { ini[i] = tot; tot += chain[i].Item1.Len; }
                    var nos = new List<double>(); var trav = new List<double>(); V3 normal = new V3(0, 0, 0);
                    for (int i = 0; i < chain.Count; i++)
                    {
                        var c = chain[i].Item1; V3 o = Ini(chain[i]), d = (Fim(chain[i]) - o).Unit;
                        foreach (var w in webs)
                            foreach (var e in new[] { w.P1, w.P2 })
                                if (DistPointSeg(e, c.P1, c.P2) < c.R + w.R + 60)
                                {
                                    nos.Add(ini[i] + (e - o).Dot(d));
                                    var nv = d.Cross(w.Dir); if (nv.Len > normal.Len) normal = nv;   // a barra menos alinhada com o banzo define o plano
                                }
                        foreach (var b in braces)
                        {
                            if (role == Roles.BanzoSup)
                            {
                                if (SegSegDist(c.P1, c.P2, b.P1, b.P2, out double sc, out _) < c.R + b.R + 150)
                                    trav.Add(ini[i] + (chain[i].Item2 ? 1 - sc : sc) * c.Len);
                            }
                            else
                                foreach (var e in new[] { b.P1, b.P2 })
                                    if (DistPointSeg(e, c.P1, c.P2) < c.R + b.R + 150) trav.Add(ini[i] + (e - o).Dot(d));
                        }
                    }
                    nos = Stations(nos, tot); trav = Stations(trav, tot);
                    for (int i = 0; i < chain.Count; i++)
                    {
                        double a = ini[i], b = ini[i] + chain[i].Item1.Len;
                        var c = chain[i].Item1; var n = normal.Len > 0.1 ? normal : c.Dir.Cross(new V3(0, 0, 1));
                        r[c.Handle] = new ChordBrace { In = MaxSpan(nos, a, b), Out = MaxSpan(trav, a, b), Normal = n.Unit };
                    }
                }
            }
            return r;
        }

        /// <summary>Estações ordenadas de 0 a tot; pontos a menos de 150 mm viram um só (pontas afastadas do mesmo nó).</summary>
        static List<double> Stations(List<double> pts, double tot)
        {
            var r = new List<double> { 0 };
            var grupo = new List<double>();
            foreach (double x in pts.Where(x => x > 150 && x < tot - 150).OrderBy(x => x))
            {
                if (grupo.Count > 0 && x - grupo[0] > 150) { r.Add(grupo.Average()); grupo.Clear(); }
                grupo.Add(x);
            }
            if (grupo.Count > 0) r.Add(grupo.Average());
            r.Add(tot);
            return r;
        }

        /// <summary>Maior trecho entre estações consecutivas que passa pelo intervalo [a, b].</summary>
        static double MaxSpan(List<double> st, double a, double b)
        {
            double m = 0;
            for (int k = 0; k + 1 < st.Count; k++)
                if (Math.Min(b, st[k + 1]) - Math.Max(a, st[k]) > 1) m = Math.Max(m, st[k + 1] - st[k]);
            return m;
        }

        /// <summary>Espaçamentos normativos detalhados × limites: presilhas de L dupla e terças × vão máximo da telha.</summary>
        static void NormSpacing(List<AuditMember> ms, List<AuditPart> parts, List<AuditIssue> r)
        {
            // presilhas: pares de L com presilhas — espaçamento a ≤ ½·(L/rx)·rmin
            var byHandle = ms.ToDictionary(m => m.Handle);
            var pairs = parts.Where(p => p.ConnType == "PRESILHA" && p.Hosts.Length == 2)
                             .GroupBy(p => string.Join(",", p.Hosts.OrderBy(h => h)));
            var few = new List<string>(); string ex = "";
            foreach (var g in pairs)
            {
                var hs = g.Key.Split(',');
                if (!byHandle.TryGetValue(hs[0], out var m)) continue;
                var p = Catalog.Find(m.Profile);
                if (p == null) continue;
                int need = TieRule.Count(p, m.Len);   // a mesma regra com que o assistente cria as presilhas
                if (g.Count() < need) { few.AddRange(hs); if (ex == "") ex = $"{m.Role} {m.Profile} L={m.Len:0}: {g.Count()} presilha(s), precisa de {need}"; }
            }
            // L iguais e paralelas lado a lado sem presilha nenhuma
            var tied = new HashSet<string>(parts.Where(p => p.ConnType == "PRESILHA").SelectMany(p => p.Hosts));
            var lone = new List<string>();
            var ls = ms.Where(m => m.Shape == ShapeKind.L && !tied.Contains(m.Handle) && (m.Role == Roles.Diagonal || m.Role == Roles.Montante || m.Role == Roles.PilarTrel)).ToList();
            for (int i = 0; i < ls.Count; i++)
                for (int j = i + 1; j < ls.Count; j++)
                {
                    var a = ls[i]; var b = ls[j];
                    if (a.Profile != b.Profile || Math.Abs(a.Len - b.Len) > 5 || Math.Abs(a.Dir.Dot(b.Dir)) < 0.999) continue;
                    double d = DistPointLine(b.P1, a.P1, a.Dir);
                    if (d < 400 && a.Len > 600) { lone.Add(a.Handle); lone.Add(b.Handle); }
                }
            if (few.Count > 0) r.Add(new AuditIssue { Category = "Espaçamentos normativos", Severity = Severity.Atencao, Title = $"{few.Count / 2} cantoneira(s) dupla(s) com presilhas a menos",
                Detail = ex + ". Refaça a treliça/pilar com presilhas ou acrescente chapas.", Ref = "NBR 8800 5.3.4 / 5.2.6", Handles = few.Distinct().ToList() });
            if (lone.Count > 0) r.Add(new AuditIssue { Category = "Espaçamentos normativos", Severity = Severity.Atencao, Title = $"{lone.Distinct().Count() / 2} par(es) de cantoneiras sem presilhas",
                Detail = "Cantoneiras duplas precisam de presilhas para trabalhar em conjunto (senão cada L flamba sozinha com o r mínimo).", Ref = "NBR 8800 5.3.4", Handles = lone.Distinct().ToList() });

            // terças × vão máximo da telha
            var sheets = parts.Where(p => p.ConnType == "TELHA" && p.Spec.StartsWith("Telha ")).Select(p => Catalog.FindRoof(p.Spec.Substring(6).Trim())).Where(x => x != null).Distinct().ToList();
            var sheet = sheets.OrderBy(x => x.MaxSpan).FirstOrDefault();
            if (sheet != null && sheet.MaxSpan > 0)
            {
                var purl = ms.Where(m => m.Role == Roles.Terca && m.Horizontal).ToList();
                var over = new List<string>(); double worstS = 0;
                foreach (var grp in purl.GroupBy(m => Math.Round(m.P1.X / 100) * 100 + Math.Round(m.P2.X / 100) * 1e7))   // mesmo vão (x)
                {
                    var list = grp.OrderBy(m => (m.P1.Y + m.P2.Y) / 2).ToList();
                    for (int i = 0; i + 1 < list.Count; i++)
                    {
                        var a = list[i]; var b = list[i + 1];
                        var mid = new V3((b.P1.X + b.P2.X) / 2, (b.P1.Y + b.P2.Y) / 2, (b.P1.Z + b.P2.Z) / 2);
                        double s = DistPointLine(mid, a.P1, a.Dir);
                        if (s > 4000) continue;                                 // outra água
                        if (s > sheet.MaxSpan + 10) { over.Add(a.Handle); over.Add(b.Handle); worstS = Math.Max(worstS, s); }
                    }
                }
                if (over.Count > 0) r.Add(new AuditIssue { Category = "Espaçamentos normativos", Severity = Severity.Erro, Title = $"Terças a {worstS:0} mm: acima do vão da telha {sheet.Name} ({sheet.MaxSpan:0} mm)",
                    Detail = "Sugestão: acrescentar linhas de terças (reduzir o espaçamento) ou usar telha mais alta/espessa. O vão da tabela é estimado — confirme no catálogo do fabricante (NBR 14514).",
                    Ref = "Catálogo do fabricante / NBR 14514", Handles = over.Distinct().ToList() });
            }
        }

        // ------------------------------------------------ interferências físicas

        static void Clashes(List<AuditMember> ms, List<AuditIssue> r)
        {
            int n = 0;
            for (int i = 0; i < ms.Count && n < 200; i++)
                for (int j = i + 1; j < ms.Count && n < 200; j++)
                {
                    var a = ms[i]; var b = ms[j];
                    if (a.IsRod && b.IsRod) continue;                    // X de contravento se cruza de propósito
                    double ra = Math.Min(a.D, a.Bf > 0 ? a.Bf : a.D) / 2, rb = Math.Min(b.D, b.Bf > 0 ? b.Bf : b.D) / 2;
                    double d = SegSegDist(a.P1, a.P2, b.P1, b.P2, out double ta, out double tb);
                    if (d > ra + rb - 2) continue;
                    // encontros nas pontas (ligações) não contam
                    bool endA = ta * a.Len < Math.Max(b.R, 1) + 30 || (1 - ta) * a.Len < Math.Max(b.R, 1) + 30;
                    bool endB = tb * b.Len < Math.Max(a.R, 1) + 30 || (1 - tb) * b.Len < Math.Max(a.R, 1) + 30;
                    if (endA || endB) continue;
                    n++;
                    bool purlinOnAxis = (a.IsColdFormed && b.IsI) || (b.IsColdFormed && a.IsI);
                    r.Add(new AuditIssue
                    {
                        Category = "Interferências", Severity = Severity.Erro,
                        Title = $"{a.Profile} atravessa {b.Profile}",
                        Detail = purlinOnAxis ? "Típico de modelo analítico: a terça está no eixo da viga. Na posição real ela apoia sobre a mesa superior."
                                              : $"As peças se cruzam a {d:0} mm entre eixos. Desloque uma delas ou crie a ligação adequada.",
                        Handles = { a.Handle, b.Handle },
                        Fix = purlinOnAxis ? FixKind.LiftPurlins : FixKind.None,
                        FixLabel = purlinOnAxis ? "Apoiar a terça sobre a viga" : "",
                        FixData = purlinOnAxis ? new Dictionary<string, string> { ["terca"] = a.IsColdFormed ? a.Handle : b.Handle, ["viga"] = a.IsColdFormed ? b.Handle : a.Handle } : new Dictionary<string, string>()
                    });
                }
        }

        static void GridCheck(List<AuditMember> ms, List<AuditIssue> r, ProjectData proj)
        {
            if (proj == null || proj.Grid.IsEmpty) return;
            var g = proj.Grid;
            double a = g.AngleDeg * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a);
            var off = new List<string>();
            foreach (var c in ms.Where(m => m.Vertical && !TrussBar(m)))
            {
                double dx = c.P1.X - g.OriginX, dy = c.P1.Y - g.OriginY;
                double gx = dx * ca + dy * sa, gy = -dx * sa + dy * ca;
                double ex = g.AxesX.Count > 0 ? g.AxesX.Min(ax => Math.Abs(ax.Position - gx)) : 0;
                double ey = g.AxesY.Count > 0 ? g.AxesY.Min(ax => Math.Abs(ax.Position - gy)) : 0;
                if ((ex > 1 && ex < 150) || (ey > 1 && ey < 150)) off.Add(c.Handle);
            }
            if (off.Count > 0)
                r.Add(new AuditIssue
                {
                    Category = "Geometria", Severity = Severity.Atencao,
                    Title = $"{off.Count} pilar(es) fora dos eixos (até 15 cm)",
                    Detail = "Pilares deslocados poucos milímetros ou centímetros do eixo de locação. Confira com a arquitetura e a fundação.",
                    Handles = off
                });
        }

        // ------------------------------------------------ geometria auxiliar

        public static double DistPointLine(V3 p, V3 a, V3 dir) { var v = p - a; return (v - dir * v.Dot(dir)).Len; }

        public static double DistPointSeg(V3 p, V3 a, V3 b)
        {
            var ab = b - a; double l2 = ab.Dot(ab);
            double t = l2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, (p - a).Dot(ab) / l2));
            return p.Dist(a + ab * t);
        }

        public static double SegSegDist(V3 p1, V3 q1, V3 p2, V3 q2, out double s, out double t)
        {
            V3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            double a = d1.Dot(d1), e = d2.Dot(d2), f = d2.Dot(r);
            if (a < 1e-9 && e < 1e-9) { s = t = 0; return r.Len; }
            if (a < 1e-9) { s = 0; t = Math.Max(0, Math.Min(1, f / e)); }
            else
            {
                double c = d1.Dot(r);
                if (e < 1e-9) { t = 0; s = Math.Max(0, Math.Min(1, -c / a)); }
                else
                {
                    double b = d1.Dot(d2), den = a * e - b * b;
                    s = den > 1e-9 ? Math.Max(0, Math.Min(1, (b * f - c * e) / den)) : 0;
                    t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Math.Max(0, Math.Min(1, -c / a)); }
                    else if (t > 1) { t = 1; s = Math.Max(0, Math.Min(1, (b - c) / a)); }
                }
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).Len;
        }

        static bool Crossing(AuditMember a, AuditMember b, double tol, out double ta, out double tb)
        {
            double d = SegSegDist(a.P1, a.P2, b.P1, b.P2, out ta, out tb);
            return d < tol;
        }
    }
}
