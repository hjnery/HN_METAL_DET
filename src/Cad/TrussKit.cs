using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>Banzo já lançado: ponto do eixo, direção "para fora" (oposta ao miolo da treliça) e perfil.</summary>
    public class ChordInfo
    {
        public MemberGeo Geo;
        public Profile Prof;
        public Vector3d Out;          // unitário, no plano da treliça, perpendicular ao banzo, apontando para fora
        public bool OpenInward;       // U/Ue girado: alma por fora, abas para dentro
        /// <summary>Distância do eixo do banzo até a face interna da alma (para fora) — onde as diagonais encostam.</summary>
        public double WebInnerOut => OpenInward ? Prof.Bf / 2 - Web(Prof) : -HalfIn;
        /// <summary>Meia-extensão do banzo na direção perpendicular a ele, no plano da treliça.</summary>
        public double HalfIn => (OpenInward ? Prof.Bf : Prof.D) / 2;
        /// <summary>Folga livre entre as abas (onde entram as cantoneiras), medida na normal do plano.</summary>
        public double InnerGap => OpenInward ? Prof.D - 2 * Flange(Prof) : 0;
        public static double Web(Profile p) => p.Shape == ShapeKind.U ? p.Tw : p.T;
        public static double Flange(Profile p) => p.Shape == ShapeKind.U ? p.Tf : p.T;
    }

    /// <summary>Banzo de uma treliça: uma ou mais barras retas em sequência (2 águas = 2; arco = uma por painel).</summary>
    public class ChordRun
    {
        readonly List<Tuple<double, double, ChordInfo>> segs = new List<Tuple<double, double, ChordInfo>>();
        public void Add(double ya, double yb, ChordInfo c) { if (c != null) segs.Add(Tuple.Create(ya, yb, c)); }
        public bool Ok => segs.Count > 0;
        public IEnumerable<ChordInfo> All => segs.Select(s => s.Item3);
        /// <summary>Barra do banzo em y. Num nó de quina, "toward" escolhe o lado; sem ele, a barra da esquerda.</summary>
        public ChordInfo At(double y, double toward = double.NaN)
        {
            if (segs.Count == 0) return null;
            double q = double.IsNaN(toward) ? y : y + Math.Sign(toward - y) * 1.5;
            foreach (var s in segs) if (q <= s.Item2 + 1) return s.Item3;
            return segs[segs.Count - 1].Item3;
        }
    }

    /// <summary>
    /// Monta treliças planas e pilares treliçados no padrão HN:
    /// banzos U/Ue com a alma por fora e as abas para dentro (a terça apoia na alma, as diagonais entram entre as abas);
    /// diagonais e montantes em cantoneira dupla, cada L encostada na face interna de uma aba, a ponta parando a
    /// "folga" antes da alma do banzo; presilhas entre as duas L conforme a NBR 8800. Diagonal/montante em U/Ue segue o
    /// mesmo princípio: abas paralelas às do banzo, alma atravessando o plano, encaixado entre as abas.
    /// </summary>
    public class TrussKit
    {
        readonly Database db;
        readonly Transaction tr;
        readonly Func<MemberData, Point3d, Point3d, MemberGeo> add;
        public Vector3d N;                 // normal do plano da treliça (unitária)
        public double Folga = 5;
        /// <summary>Contraflecha da treliça no meio do vão (mm): gravada nos banzos, para os desenhos.</summary>
        public double Camber;
        public bool Presilhas = true;
        public string Group = "";          // prefixo do grupo (ex.: "TR1"): cada função vira "TR1 · Diagonal"
        public readonly List<string> Warnings = new List<string>();
        public int TieCount;

        public TrussKit(Database db, Transaction tr, Vector3d planeNormal, Func<MemberData, Point3d, Point3d, MemberGeo> add)
        {
            this.db = db; this.tr = tr; this.add = add; N = planeNormal.GetNormal();
        }

        public static bool IsChannel(Profile p) => p != null && (p.Shape == ShapeKind.U || p.Shape == ShapeKind.UD || p.Shape == ShapeKind.UE);

        /// <summary>Altura que o banzo ocupa no plano da treliça (U/Ue girado: a largura da aba).</summary>
        public static double ChordDepthInPlane(Profile p) => p == null ? 150 : IsChannel(p) ? p.Bf : p.D;

        /// <summary>Giro (graus) que leva o X da seção (direção das abas do U) a apontar para "want".</summary>
        public static double RotationFor(Point3d a, Point3d b, Vector3d want)
        {
            var mt = MemberFactory.Frame(a, b, 0);
            Vector3d x0 = Vector3d.XAxis.TransformBy(mt).GetNormal(), z = (b - a).GetNormal();
            Vector3d w = (want - z * want.DotProduct(z));
            if (w.Length < 1e-9) return 0;
            w = w.GetNormal();
            return Math.Atan2(x0.CrossProduct(w).DotProduct(z), x0.DotProduct(w)) * 180 / Math.PI;
        }

        /// <summary>Aço das próximas peças lançadas (importação: o aço do cálculo). Vazio = padrão por tipo de perfil.</summary>
        public string MaterialOverride;

        string G(string role) => string.IsNullOrEmpty(Group) ? "" : Group + " · " + role;

        MemberData Data(string prof, string role, double rot, Justify j, string note) => new MemberData
        {
            Kind = Roles.KindFor(role), Profile = prof, Role = role, Group = G(role), RotationDeg = rot, Justify = j,
            Material = string.IsNullOrEmpty(MaterialOverride) ? ShedMaterials.For(prof) : MaterialOverride, Note = note
        };

        /// <summary>Lança um banzo. inward = direção (no plano) para o miolo da treliça.</summary>
        public ChordInfo Chord(string prof, Point3d a, Point3d b, Vector3d inward, string role, string note)
        {
            var p = Catalog.Find(prof);
            if (p == null) { Warnings.Add($"Perfil {prof} não encontrado."); return null; }
            Vector3d z = (b - a).GetNormal();
            Vector3d inw = (inward - z * inward.DotProduct(z)).GetNormal();
            double rot = IsChannel(p) ? RotationFor(a, b, inw) : 0;
            var md = Data(prof, role, rot, Justify.Centro, note);
            if (role == Roles.BanzoSup || role == Roles.BanzoInf) md.Camber = Camber;
            var g = add(md, a, b);
            if (g == null) return null;
            return new ChordInfo { Geo = g, Prof = p, Out = -inw, OpenInward = IsChannel(p) };
        }

        /// <summary>Comprimento da mão-francesa para um afastamento, já na posição final (com a ligação, ela encosta na chapa e na alma da terça).</summary>
        public static Func<double, double> KneeLength(Func<double, Tuple<Point3d, Point3d>> axis, string knee, MemberGeo chord, MemberGeo purlin, ConnParams conn)
        {
            var pk = Catalog.Find(knee);
            var bolt = conn == null ? null : Catalog.FindBolt(conn["paraf"]);
            var fr = bolt == null || pk == null ? null : new Connections.KneeFrame(chord, purlin, conn, bolt.D);
            return r =>
            {
                var k = axis(r);
                if (fr != null && fr.Ok && fr.Rod(purlin, pk.Bf, k.Item2, fr.Side(k.Item2), out _, out _, out _, out var A, out var B)) return A.DistanceTo(B);
                return k.Item1.DistanceTo(k.Item2);
            };
        }

        /// <summary>Afastamento do topo da mão-francesa no arco: diminui (peça mais em pé) só quando ela cruza um contravento de cobertura. Ver <see cref="KneeClear"/>.</summary>
        public static double KneeReach(double reach, double rise, Func<double, Tuple<Point3d, Point3d>> axis, List<Tuple<Point3d, Point3d>> braces, string knee, string brace, List<string> problems,
            MemberGeo chord, MemberGeo purlin, ConnParams conn)
        {
            V3 V(Point3d q) => new V3(q.X, q.Y, q.Z);
            var pk = Catalog.Find(knee); var pb = Catalog.Find(brace);
            // com a ligação lançada, a cantoneira encosta na chapa e na alma da terça: vale a posição final dela
            var bolt = conn == null ? null : Catalog.FindBolt(conn["paraf"]);
            var fr = bolt == null || pk == null ? null : new Connections.KneeFrame(chord, purlin, conn, bolt.D);
            Tuple<Point3d, Point3d> Final(double r)
            {
                var k = axis(r);
                return fr != null && fr.Ok && fr.Rod(purlin, pk.Bf, k.Item2, fr.Side(k.Item2), out _, out _, out _, out var A, out var B) ? Tuple.Create(A, B) : k;
            }
            double gap = KneeClear.AxisGap(Math.Max(pk?.D ?? 50, pk?.Bf ?? 50), Math.Max(pb?.D ?? 16, pb?.Bf ?? 16));
            double a = KneeClear.Reach(reach, Math.Max(300, rise / 2), r => { var k = Final(r); return Tuple.Create(V(k.Item1), V(k.Item2)); },
                braces.Select(b => Tuple.Create(V(b.Item1), V(b.Item2))).ToList(), gap, out bool ok);
            string msg = "Mão-francesa cruza o contravento de cobertura e não coube mais em pé: confira com HN_COLISAO e ajuste à mão.";
            if (!ok && !problems.Contains(msg)) problems.Add(msg);
            return a;
        }

        /// <summary>
        /// Banzo inteiro pelos vértices (posição no vão, cota). As barras vão sempre do apoio para o meio (yMid), para as
        /// duas metades saírem com peças iguais. top = banzo superior (o miolo da treliça fica embaixo dele).
        /// </summary>
        public ChordRun ChordPath(string prof, IList<P2> path, double yMid, Func<double, double, Point3d> at, bool top, string role, string note)
        {
            var run = new ChordRun();
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Point3d a = at(path[i].X, path[i].Y), b = at(path[i + 1].X, path[i + 1].Y);
                Vector3d up = N.CrossProduct((b - a).GetNormal()).GetNormal();
                if (up.Z < 0) up = -up;
                bool rev = path.Count > 2 && (path[i].X + path[i + 1].X) / 2 > yMid + 1;
                run.Add(path[i].X, path[i + 1].X, Chord(prof, rev ? b : a, rev ? a : b, top ? -up : up, role, note));
            }
            return run;
        }

        /// <summary>
        /// Fechamento da extremidade da treliça com o MESMO perfil dos banzos (U/Ue com a alma por fora e as abas para
        /// dentro), do banzo inferior ao superior. A face de fora da alma fica na linha do nó; as pontas param nas faces
        /// internas dos banzos (sem atravessar). inward = direção, no plano, para o miolo da treliça.
        /// </summary>
        public ChordInfo EndPost(string prof, Point3d nodeBot, ChordInfo cBot, Point3d nodeTop, ChordInfo cTop, Vector3d inward, string role, string note)
        {
            var p = Catalog.Find(prof);
            if (p == null || cBot == null || cTop == null) return null;
            Vector3d dir = (nodeTop - nodeBot).GetNormal();
            Vector3d inw = (inward - dir * inward.DotProduct(dir)).GetNormal();
            double w = IsChannel(p) ? p.Bf : p.D;
            Vector3d nb = -cBot.Out, nt = -cTop.Out;                       // para o miolo
            double db_ = dir.DotProduct(nb), dt_ = dir.DotProduct(nt);
            if (Math.Abs(db_) < 0.2 || Math.Abs(dt_) < 0.2) return null;
            double tBot = double.MinValue, tTop = double.MaxValue;
            foreach (double o in new[] { 0.0, w })
            {
                tBot = Math.Max(tBot, (cBot.HalfIn - o * inw.DotProduct(nb)) / db_);
                tTop = Math.Min(tTop, (cTop.HalfIn - (nodeBot - nodeTop).DotProduct(nt) - o * inw.DotProduct(nt)) / dt_);
            }
            Point3d a = nodeBot + inw * (w / 2) + dir * tBot, b = nodeBot + inw * (w / 2) + dir * tTop;
            if ((b - a).DotProduct(dir) < 80) { Warnings.Add("Fechamento da extremidade da treliça muito curto: mantido o montante comum."); return null; }
            return Chord(prof, a, b, inw, role, note);
        }

        /// <summary>
        /// Diagonal ou montante do nó nA (no banzo cA) ao nó nB (no banzo cB). As pontas são estendidas/encurtadas até
        /// a face interna da alma de cada banzo menos a folga. Cantoneira com banzo U/Ue → L dupla encostada nas abas.
        /// </summary>
        public List<MemberGeo> Web(string prof, Point3d nA, ChordInfo cA, Point3d nB, ChordInfo cB, string role, string note)
        {
            var made = new List<MemberGeo>();
            var p = Catalog.Find(prof);
            if (p == null || cA == null || cB == null) return made;
            Vector3d dir = (nB - nA).GetNormal();
            Vector3d e = N.CrossProduct(dir).GetNormal();
            bool chan = IsChannel(p) && cA.OpenInward && cB.OpenInward;   // U/Ue como diagonal/montante: altura atravessando o plano
            double half = p.Shape == ShapeKind.L ? Math.Max(p.Bf, p.D) / 2 : chan ? p.Bf / 2 : p.D / 2;
            Point3d a = Trim(nA, -dir, e, half, cA), b = Trim(nB, dir, e, half, cB);
            if (a.DistanceTo(b) < 50 || (b - a).DotProduct(dir) <= 0) { Warnings.Add($"{role} muito curto entre os banzos (painel pequeno?)."); return made; }

            bool dbl = p.Shape == ShapeKind.L && cA.OpenInward && cB.OpenInward;
            if (dbl)
            {
                double gap = Math.Min(cA.InnerGap, cB.InnerGap);      // vão livre entre as abas
                double leg = Math.Max(p.Bf, p.D);
                if (gap < 2 * leg + 2)
                {
                    Warnings.Add($"{prof} dupla não cabe entre as abas do banzo (vão livre {gap:0} mm < 2 × {leg:0} mm): lançada cantoneira simples centrada.");
                    dbl = false;
                }
                else
                {
                    double face = gap / 2;                              // face interna da aba, a partir do plano
                    // L do lado +N: perna encostada na aba (+N), outra perna para dentro (-N); X da seção = -N
                    double cPlus = face - p.Bf / 2;
                    var gp = add(Data(prof, role, RotationFor(a, b, -N), Justify.Centro, note), a + N * cPlus, b + N * cPlus);
                    // L do lado -N espelhada: Y da seção = +N (perna horizontal na aba), X = e
                    double cMinus = -(face - p.D / 2);
                    var gm = add(Data(prof, role, RotationFor(a, b, e), Justify.Centro, note), a + N * cMinus, b + N * cMinus);
                    if (gp != null) made.Add(gp);
                    if (gm != null) made.Add(gm);
                    if (Presilhas && gp != null && gm != null) Ties(p, a, b, dir, e, face, gp, gm);
                    return made;
                }
            }
            if (chan)
            {
                // mesmo princípio da L dupla: as abas do U/Ue ficam paralelas às abas do banzo, a alma atravessa o plano;
                // a ponta para a "folga" antes da alma do banzo. Altura do U = vão livre entre as abas do banzo (ou menos, com calço).
                double gap = Math.Min(cA.InnerGap, cB.InnerGap);
                if (p.D > gap + 0.5)
                {
                    double dch = Math.Min(cA.Prof.D, cB.Prof.D);
                    if (Math.Abs(p.D - dch) <= 1 && (note ?? "").Contains("sobre os apoios")) { }   // escolha do usuário: sem aviso
                    else if (Math.Abs(p.D - dch) <= 1)
                        Warnings.Add($"{prof} com a mesma altura do banzo: fica alinhado por fora das abas (topo cortado e soldado na alma).");
                    else
                        Warnings.Add($"{prof} ({p.D:0} mm) não cabe entre as abas do banzo (vão livre {gap:0} mm). Use um U/Ue de altura até {Math.Floor(gap):0} mm.");
                }
                else if (gap - p.D > 6)
                    Warnings.Add($"{prof}: sobra {(gap - p.D) / 2:0.#} mm de cada lado entre o U e as abas do banzo — prever calço ou solda de filete maior.");
                var gu = add(Data(prof, role, RotationFor(a, b, e), Justify.Centro, note), a, b);
                if (gu != null) made.Add(gu);
                return made;
            }
            var g1 = add(Data(prof, role, 0, Justify.Centro, note), a, b);
            if (g1 != null) made.Add(g1);
            return made;
        }

        /// <summary>Barra comercial dos banzos (mm); 0 = não emendar.</summary>
        public double BarLength;
        public int SpliceCount;

        /// <summary>
        /// Uma tala de emenda soldada por dentro da alma de um U/Ue, centrada no ponto "on" do eixo.
        /// outDir = do eixo para a alma; n = direção da altura da alma; d = eixo da peça. Usada pelo gerador e pelo HN_EMENDA.
        /// </summary>
        public static PartData SplicePlate(Database db, Transaction tr, MemberGeo geo, Profile prof, Vector3d outDir, Vector3d n, Vector3d d, Point3d on)
        {
            ChordSplice.Plate(prof, out double t, out double w, out double pl);
            double webInner = prof.Bf / 2 - ChordInfo.Web(prof);
            // a tala encosta na face interna da alma: ocupa de (webInner - t) a webInner, na direção "para fora"
            Point3d org = on + outDir * (webInner - t) - n * (w / 2) - d * (pl / 2);
            var frame = PartFactory.FrameOf(org, n, d);
            Vector3d fz = Vector3d.ZAxis.TransformBy(frame);
            double z0 = fz.DotProduct(outDir) > 0 ? 0 : -t;
            var pd = new PartData
            {
                Kind = PartKind.Chapa, ConnId = Connections.NewId(), ConnType = ChordSplice.ConnType, Material = "ASTM A36", Thickness = t,
                Spec = $"Tala de emenda do banzo CH {t:0.##} x {w:0} x {pl:0} — emenda de fábrica: topo do banzo soldado + filete em todo o contorno da tala",
                Group = $"CH {t:0.##}", AreaMm2 = w * pl, Hosts = geo.Handle
            };
            pd.WeightKg = pd.AreaMm2 * t * 7.85e-6;
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(0, 0, w, pl), t, null, z0), frame);
            return pd;
        }

        /// <summary>
        /// Emendas de fábrica de um banzo: tala soldada por dentro da alma, no meio do painel, a cada barra comercial.
        /// nodes = nós da treliça sobre este banzo (pontos no eixo). O banzo continua uma peça só no modelo (a treliça
        /// sai inteira da fábrica); as talas marcam onde as barras são emendadas. fromEnd desencontra banzo de cima e de baixo.
        /// </summary>
        public List<Point3d> SpliceChord(ChordInfo c, IEnumerable<Point3d> nodes, bool fromEnd)
        {
            var made = new List<Point3d>();
            if (c?.Geo == null || BarLength < 500 || !c.OpenInward) return made;
            Point3d a = c.Geo.P1; Vector3d d = (c.Geo.P2 - c.Geo.P1).GetNormal();
            double len = c.Geo.Length;
            var along = (nodes ?? new Point3d[0]).Select(q => (q - a).DotProduct(d)).ToList();
            var pos = ChordSplice.Positions(len, BarLength, along, fromEnd);
            if (pos.Count == 0) return made;
            var segs = ChordSplice.Segments(len, pos);
            foreach (double s in pos)
            {
                Point3d on = a + d * s;
                SplicePlate(db, tr, c.Geo, c.Prof, c.Out, N, d, on);
                made.Add(on); SpliceCount++;
            }
            Warnings.Add($"Banzo {c.Prof.Name} de {len:0} mm emendado na fábrica em {pos.Count} ponto(s): barras de {string.Join(" + ", segs.Select(x => x.ToString("0")))} mm (barra comercial de {BarLength:0} mm).");
            return made;
        }

        /// <summary>Folga livre entre a diagonal e o montante (ou o fechamento) no nó, em mm.</summary>
        public double FolgaNo = TrussNode.FolgaPadrao;

        /// <summary>Largura da barra de alma vista no plano da treliça.</summary>
        public static double WidthInPlane(Profile p) => p == null ? 50 : p.Shape == ShapeKind.L ? Math.Max(p.Bf, p.D) : IsChannel(p) ? p.Bf : p.D;

        /// <summary>
        /// Pontos de trabalho de uma diagonal entre os nós a (banzo cA) e b (banzo cB), deslocados ao longo de cada
        /// banzo para a diagonal não tocar no montante do nó (nó soldado direto). montA/montB = largura do montante
        /// a vencer em cada nó, a partir da linha do nó: meia largura do montante comum, ou a largura inteira do
        /// fechamento de extremidade (que fica todo para dentro da linha do nó).
        /// </summary>
        public void DiagonalNodes(string prof, ref Point3d a, ChordInfo cA, double montA, ref Point3d b, ChordInfo cB, double montB)
        {
            var p = Catalog.Find(prof);
            if (p == null || cA?.Geo == null || cB?.Geo == null) return;
            double half = WidthInPlane(p) / 2;
            Point3d a0 = a, b0 = b;
            Vector3d ua = cA.Geo.Z.GetNormal(), ub = cB.Geo.Z.GetNormal();
            if ((b0 - a0).DotProduct(ua) < 0) ua = -ua;            // em A, anda rumo a B
            if ((a0 - b0).DotProduct(ub) < 0) ub = -ub;            // em B, anda rumo a A
            // montante é vertical; com o banzo inclinado a face dele corta o banzo enviesada: a folga é medida na
            // borda das abas, então o deslocamento cresce de (meia altura do banzo × tg) + largura × (1/cos − 1)
            double Skew(ChordInfo c, Vector3d u, double mont)
            {
                double sin = Math.Min(0.95, Math.Abs(u.Z)), cos = Math.Sqrt(1 - sin * sin);
                return c.HalfIn * sin / cos + mont * (1 / cos - 1) + (sin > 1e-4 ? 1.0 : 0);
            }
            montA += Skew(cA, ua, montA); montB += Skew(cB, ub, montB);
            double ea = 0, eb = 0;
            for (int it = 0; it < 4; it++)
            {
                Point3d pa = a0 + ua * ea, pb = b0 + ub * eb;
                Vector3d d = pb - pa;
                if (d.Length < 50) return;
                d = d.GetNormal();
                double ta = Math.Acos(Math.Max(-1, Math.Min(1, Math.Abs(d.DotProduct(ua)))));
                double tb = Math.Acos(Math.Max(-1, Math.Min(1, Math.Abs(d.DotProduct(ub)))));
                ea = TrussNode.Shift(montA, half, ta, Math.Max(0, cA.WebInnerOut - Folga), FolgaNo);
                eb = TrussNode.Shift(montB, half, tb, Math.Max(0, cB.WebInnerOut - Folga), FolgaNo);
            }
            if ((b0 - a0).Length - ea - eb < 150) { Warnings.Add("Painel curto demais para a folga do nó: diagonal mantida no nó teórico."); return; }
            a = a0 + ua * ea; b = b0 + ub * eb;
            Eccentricity = Math.Max(Eccentricity, Math.Max(ea, eb));
        }
        /// <summary>Maior excentricidade de nó gerada (mm), para o aviso ao projetista.</summary>
        public double Eccentricity;

        /// <summary>Ponta: anda a partir do nó (na direção "toward", rumo ao banzo) até a face interna da alma menos a folga.</summary>
        Point3d Trim(Point3d node, Vector3d toward, Vector3d e, double half, ChordInfo c)
        {
            double cosOut = toward.DotProduct(c.Out);
            if (cosOut < 0.05) return node;                        // paralela ao banzo: não mexe
            double target = c.WebInnerOut - Folga - half * Math.Abs(e.DotProduct(c.Out));
            double s = target / cosOut;
            return node + toward * s;
        }

        /// <summary>
        /// Presilhas (chapas espaçadoras) entre as duas L — só as necessárias.
        /// Critério (NBR 8800, barras compostas comprimidas): a esbeltez de cada cantoneira entre presilhas (a / r_mín)
        /// não passa de metade da esbeltez da barra composta (L / r), com pelo menos 2 presilhas igualmente espaçadas.
        /// Para cantoneira de abas iguais isso dá 2 presilhas (nos terços) em praticamente todos os casos.
        /// Barra curta (as pontas já estão soldadas nas abas dos banzos): 1 presilha no meio até 900 mm, nenhuma até 450 mm.
        /// </summary>
        public static int TieCountFor(Profile p, double L, int forced = -1)
        {
            return forced >= 0 ? forced : TieRule.Count(p, L);   // regra única, a mesma da auditoria (Core/Audit.cs)
        }

        /// <summary>-1 = automático (TieCountFor); 0, 1, 2... = quantidade fixa por barra.</summary>
        public int TiesForced = -1;

        void Ties(Profile p, Point3d a, Point3d b, Vector3d dir, Vector3d e, double face, MemberGeo gp, MemberGeo gm)
        {
            double L = a.DistanceTo(b);
            int n = TieCountFor(p, L, TiesForced);
            if (n <= 0) return;
            double tp = Catalog.CommercialThickness(Math.Max(p.T, 6.3)), w = 60, h = Math.Max(p.Bf, p.D) / 2;
            for (int k = 1; k <= n; k++)
            {
                Point3d c = a + dir * (L * k / (n + 1));
                var pd = new PartData
                {
                    Kind = PartKind.Chapa, ConnId = Connections.NewId(), ConnType = "PRESILHA", Material = "ASTM A36",
                    Spec = $"Presilha CH {tp:0.##} x {w:0} x {2 * face:0}", Group = $"Presilha CH {tp:0.##}",
                    Thickness = tp, AreaMm2 = w * 2 * face, Hosts = gp.Handle + "," + gm.Handle
                };
                pd.WeightKg = pd.AreaMm2 * tp * 7.85e-6;
                // sistema: x ao longo da barra, y = normal do plano, z = -e (lado das pernas internas)
                var frame = PartFactory.FrameOf(c, dir, N);
                PartFactory.Create(db, tr, pd, PartFactory.Box(-w / 2, -face, h, w, 2 * face, tp), frame);
                TieCount++;
            }
        }

        // ------------------------------------------------------------------ pilar treliçado

        /// <summary>
        /// Pilar treliçado no plano da treliça: dois banzos verticais afastados "width" (entre eixos), diagonais em
        /// zigue-zague e montantes a cada "step". Devolve os dois banzos (o primeiro é o do lado "outward").
        /// </summary>
        public ChordInfo[] LatticeColumn(Point3d baseAxis, double height, Vector3d inPlane, double width, string chordProf,
                                          string diagProf, string montProf, double step, string note)
        {
            Vector3d u = inPlane.GetNormal();
            Point3d b1 = baseAxis - u * (width / 2), b2 = baseAxis + u * (width / 2);
            var c1 = Chord(chordProf, b1, b1 + Vector3d.ZAxis * height, u, Roles.PilarTrel, note + " (banzo)");
            var c2 = Chord(chordProf, b2, b2 + Vector3d.ZAxis * height, -u, Roles.PilarTrel, note + " (banzo)");
            if (c1 == null || c2 == null) return new[] { c1, c2 };
            int n = Math.Max(2, (int)Math.Round((height - 200) / Math.Max(step, 200)));
            double z0 = 100, dz = (height - 200) / n;
            for (int k = 0; k <= n; k++)
            {
                double z = z0 + k * dz;
                if (!string.IsNullOrEmpty(montProf))
                    Web(montProf, b1 + Vector3d.ZAxis * z, c1, b2 + Vector3d.ZAxis * z, c2, Roles.PilarTrel, note + " (montante)");
                if (k < n)
                {
                    bool up = k % 2 == 0;
                    Point3d pa = (up ? b1 : b2) + Vector3d.ZAxis * z, pb = (up ? b2 : b1) + Vector3d.ZAxis * (z + dz);
                    Web(diagProf, pa, up ? c1 : c2, pb, up ? c2 : c1, Roles.PilarTrel, note + " (diagonal)");
                }
            }
            return new[] { c1, c2 };
        }

        /// <summary>"Pilar" virtual que envolve os dois banzos (para placa de base e chapa de topo únicas).</summary>
        public static MemberGeo Envelope(ChordInfo c1, ChordInfo c2)
        {
            var g1 = c1.Geo; var g2 = c2.Geo;
            Point3d bot = new Point3d((g1.Bottom.X + g2.Bottom.X) / 2, (g1.Bottom.Y + g2.Bottom.Y) / 2, Math.Min(g1.Bottom.Z, g2.Bottom.Z));
            Point3d top = new Point3d(bot.X, bot.Y, Math.Max(g1.Top.Z, g2.Top.Z));
            Vector3d u = (g2.Bottom - g1.Bottom); u = new Vector3d(u.X, u.Y, 0).GetNormal();
            double depth = g1.Bottom.DistanceTo(new Point3d(g2.Bottom.X, g2.Bottom.Y, g1.Bottom.Z)) + c1.HalfIn * 2;
            var prof = new Profile
            {
                Family = "Pilar treliçado", Name = $"Pilar treliçado 2×{c1.Prof.Name}", Shape = ShapeKind.I,
                D = depth, Bf = c1.Prof.D, Tw = 0.1, Tf = ChordInfo.Web(c1.Prof)
            };
            return new MemberGeo
            {
                Id = g1.Id, Handle = g1.Handle + "," + g2.Handle, Data = g1.Data, Profile = prof,
                P1 = bot, P2 = top, Z = Vector3d.ZAxis, Y = u, X = u.CrossProduct(Vector3d.ZAxis).GetNormal(), YBottom = -depth / 2
            };
        }
    }

    /// <summary>Material padrão por tipo de perfil.</summary>
    public static class ShedMaterials
    {
        public static string For(string prof)
        {
            var pr = Catalog.Find(prof);
            if (pr == null) return Settings.Material;
            if (pr.Shape == ShapeKind.UE || pr.Shape == ShapeKind.UD) return "ZAR 345 (NBR 7008)";
            if (pr.Shape == ShapeKind.BR) return "SAE 1020";
            if (pr.Shape == ShapeKind.TR || pr.Shape == ShapeKind.TC) return "ASTM A500 Gr.B";
            if (pr.Shape == ShapeKind.L || pr.Shape == ShapeKind.U || pr.Name.StartsWith("I ")) return "ASTM A36";
            return "ASTM A572 Gr.50";
        }
    }
}
