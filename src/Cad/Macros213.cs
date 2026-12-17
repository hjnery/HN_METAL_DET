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
    /// Macros da 2.13: contravento de uma barra (tirante ou escora de compressão), beiral e telhas calandradas.
    /// Criam peças comuns (perfis e telhas); nada aqui guarda parâmetros para refazer depois.
    /// </summary>
    public static partial class Connections
    {
        static readonly CultureInfo Br213 = CultureInfo.GetCultureInfo("pt-BR");

        // ================================================================ CONTRAVENTO DE UMA BARRA

        /// <summary>
        /// Uma barra de contravento entre dois nós. Tirante: barra redonda, como as do X (chapas e esticador opcionais).
        /// Escora: perfil que trabalha comprimido; avisa quando L/r passa de 200, o limite que a auditoria já usa.
        /// </summary>
        public static ObjectId BraceBar(Database db, Transaction tr, Point3d a, Point3d b, string prof, bool escora, bool estic, ConnParams plate, List<CheckItem> checks)
        {
            checks = checks ?? new List<CheckItem>();
            var pr = Catalog.Find(prof);
            if (pr == null) { checks.Add(new CheckItem(CheckLevel.Erro, "Perfil do contravento não está no catálogo.")); return ObjectId.Null; }
            if (a.DistanceTo(b) < 50) { checks.Add(new CheckItem(CheckLevel.Erro, "Os dois nós estão no mesmo lugar.")); return ObjectId.Null; }
            if (!escora)
            {
                var m = new MemberData { Kind = MemberKind.Barra, Profile = pr.Name, Material = "SAE 1020", Justify = Justify.Centro, Note = "Contraventos" };
                var id = MemberFactory.Create(db, tr, m, a, b);
                if (pr.Shape == ShapeKind.BR)
                {
                    if (plate != null) RodPlatesAuto(db, tr, MemberGeo.Read(tr, id), plate);
                    if (estic) Turnbuckle(db, tr, MemberGeo.Read(tr, id), NewId());
                }
                return id;
            }
            var e = new MemberData { Kind = MemberKind.Barra, Profile = pr.Name, Material = ShedMaterials.For(pr.Name), Justify = Justify.Centro, Role = Roles.Agulha, Note = "Escora de compressão" };
            var ide = MemberFactory.Create(db, tr, e, a, b);
            double esb = StrutSlenderness(pr, a.DistanceTo(b));
            if (esb > ConnectionDefs.StrutSlender)
                checks.Add(new CheckItem(CheckLevel.Atencao, $"Escora {pr.Name} de {a.DistanceTo(b).ToString("0", Br213)} mm: L/r = {esb.ToString("0", Br213)}, acima de {ConnectionDefs.StrutSlender:0} (limite de peça comprimida que a auditoria usa). Troque o perfil ou reduza o vão."));
            return ide;
        }

        /// <summary>Esbeltez L/r mínimo da seção (0 quando a seção não tem propriedades).</summary>
        public static double StrutSlenderness(Profile pr, double len)
        {
            try { var sp = HnMetal.Core.SectionGeometry.Props(pr); return sp != null && sp.rmin > 0.01 ? len / sp.rmin : 0; }
            catch { return 0; }
        }

        // ================================================================ BEIRAL

        /// <summary>
        /// Beiral: cada viga cresce (ou ganha um toco) da ponta mais próxima do ponto clicado, com o balanço medido na
        /// horizontal. Opcionais: mão-francesa a 45° até o prumo da ponta antiga, terças no balanço e testeira nas pontas.
        /// </summary>
        public static List<CheckItem> Eave(Database db, Transaction tr, IList<MemberGeo> vigas, Point3d lado, ConnParams p)
        {
            var r = new List<CheckItem>();
            var lista = (vigas ?? new List<MemberGeo>()).Where(g => g != null && g.Profile != null && !g.IsVertical && g.Length > 50).ToList();
            if (lista.Count == 0) return Falha("Selecione as vigas ou banzos da borda (peças não verticais).");
            double bal = p.Num("balanco");
            if (bal < 50) return Falha("Balanço menor que 50 mm.");
            string estr = p["estrutura"] ?? "";
            bool toco = estr.StartsWith("Toco"), mf = estr.EndsWith("mão-francesa");
            var mfProf = mf ? Catalog.Find(p["mfPerfil"]) : null;
            if (mf && mfProf == null) return Falha("Perfil da mão-francesa não está no catálogo.");

            // peça que carrega o balanço (a viga prolongada ou o toco) → topo na ponta nova e na ponta antiga, e eixo na ponta nova
            var topoPonta = new Dictionary<ObjectId, Point3d>(); var topoAntigo = new Dictionary<ObjectId, Point3d>(); var eixoPonta = new Dictionary<ObjectId, Point3d>();
            var pecas = new List<MemberGeo>();
            int nmf = 0;
            foreach (var g in lista)
            {
                int end = NearEnd(g, lado);
                Vector3d fora = OutDir(g, end);
                double h = Math.Sqrt(fora.X * fora.X + fora.Y * fora.Y);
                if (h < 0.2) { r.Add(new CheckItem(CheckLevel.Atencao, $"Peça {g.Profile.Name} quase vertical: ficou sem beiral.")); continue; }
                double lb = bal / h;
                Point3d antiga = EndPt(g, end), nova = antiga + fora * lb;
                MemberGeo c;
                if (toco)
                {
                    var d = new MemberData { Kind = g.Data.Kind, Profile = g.Data.Profile, Material = g.Data.Material, RotationDeg = g.Data.RotationDeg, Justify = g.Data.Justify, Role = g.Data.Role, Group = g.Data.Group, Note = "Beiral" };
                    // mesmo sentido da viga, para a seção sair com a mesma orientação
                    var id = end == 1 ? MemberFactory.Create(db, tr, d, nova, antiga) : MemberFactory.Create(db, tr, d, antiga, nova);
                    c = MemberGeo.Read(tr, id);
                }
                else
                {
                    MoveEnd(db, tr, g, end, nova);
                    c = MemberGeo.Read(tr, g.Id);
                }
                double zPonta = end == 1 ? 0 : c.Length, zAntigo = end == 1 ? lb : c.Length - lb;
                topoPonta[c.Id] = c.At(0, c.YTop, zPonta); topoAntigo[c.Id] = c.At(0, c.YTop, zAntigo); eixoPonta[c.Id] = nova;
                pecas.Add(c);
                if (mf)
                {
                    double dist = Math.Min(Math.Max(p.Num("mfDist", bal * 0.75), 100), bal) / h;
                    Point3d em = c.At(0, c.YBottom, end == 1 ? lb - dist : c.Length - lb + dist);
                    double hd = Math.Sqrt(Math.Pow(em.X - antiga.X, 2) + Math.Pow(em.Y - antiga.Y, 2));
                    var pe = new Point3d(antiga.X, antiga.Y, em.Z - hd);
                    var md = new MemberData { Kind = MemberKind.Barra, Profile = mfProf.Name, Material = ShedMaterials.For(mfProf.Name), Justify = Justify.Centro, Role = Roles.MaoFrancesa, Note = "Mão-francesa do beiral" };
                    MemberFactory.Create(db, tr, md, pe, em); nmf++;
                }
            }
            if (pecas.Count == 0) { r.Insert(0, new CheckItem(CheckLevel.Erro, "Nenhuma viga pôde receber o beiral.")); return r; }
            r.Add(new CheckItem(CheckLevel.Ok, $"{pecas.Count} viga(s) com beiral de {bal.ToString("0", Br213)} mm ({(toco ? "toco separado" : "viga prolongada")})" + (nmf > 0 ? $" e {nmf} mão(s)-francesa(s) {mfProf.Name}" : "") + "."));
            if (mf) r.Add(new CheckItem(CheckLevel.Atencao, "As mãos-francesas descem a 45° até o prumo da ponta antiga da viga e saem sem ligação: confira o apoio no pilar e faça as ligações."));
            if (toco) r.Add(new CheckItem(CheckLevel.Atencao, "O toco sai encostado na ponta da viga, sem ligação: faça a emenda (HN_EMENDA) ou a solda."));

            int nTer = p.Int("nTer"); bool test = p.Bool("testeira");
            if (nTer <= 0 && !test) return r;
            if (pecas.Count < 2) { r.Add(new CheckItem(CheckLevel.Atencao, "Com uma viga só não há terças nem testeira.")); return r; }
            var w = PurlinMacro.Read(pecas);
            foreach (var s in w.Sup) { s.Low = topoPonta[s.G.Id]; s.High = topoAntigo[s.G.Id]; }
            w.Length = w.Sup.Min(s => s.Len);
            if (nTer > 0)
            {
                double k = w.Length / bal;                       // da horizontal para a inclinação
                double first = Math.Max(0, p.Num("terPonta")) * k, step = ConnectionDefs.EaveStep(p) * k;
                var pp = PurlinDef.Defaults();
                pp["perfil"] = p["terPerfil"];
                string F(double v) => Math.Round(v, 1).ToString("0.#", CultureInfo.InvariantCulture);
                pp["esp"] = nTer == 1 ? F(first) : $"{F(first)}; {nTer - 1}*{F(step)}";
                pp.Set("soCabe", false); pp.Set("suportes", false);
                var msgs = new List<CheckItem>();
                var ids = PurlinMacro.Build(db, tr, w, pp, msgs);
                r.AddRange(msgs.Where(m => m.Level != CheckLevel.Ok));
                if (ids.Count > 0) r.Add(new CheckItem(CheckLevel.Ok, $"{ids.Count} terça(s) {p["terPerfil"]} no balanço ({nTer} linha(s))."));
            }
            if (test)
            {
                var tp = Catalog.Find(p["testPerfil"]);
                if (tp == null) r.Add(new CheckItem(CheckLevel.Erro, "Perfil da testeira não está no catálogo."));
                else
                {
                    int nt = 0;
                    for (int i = 0; i + 1 < w.Sup.Count; i++)
                    {
                        Point3d a = eixoPonta[w.Sup[i].G.Id], b = eixoPonta[w.Sup[i + 1].G.Id];
                        if (a.DistanceTo(b) < 50) continue;
                        var d = new MemberData { Kind = MemberKind.Viga, Profile = tp.Name, Material = ShedMaterials.For(tp.Name), Justify = Justify.Centro, Role = Roles.Barra, Note = "Testeira do beiral" };
                        MemberFactory.Create(db, tr, d, a, b); nt++;
                    }
                    r.Add(new CheckItem(CheckLevel.Ok, $"{nt} peça(s) de testeira {tp.Name}, no eixo das pontas das vigas (sem ligação)."));
                }
            }
            return r;
        }

        // ================================================================ TELHAS CALANDRADAS

        /// <summary>Arco que passa pelo topo das terças, visto no plano perpendicular a elas.</summary>
        public class PurlinArc
        {
            public string Erro;
            public int N;
            public double R, Cx, Cy, Desvio;          // raio, centro (no plano x = vão, y = altura) e maior afastamento das terças ao arco
            public double A0, A1;                      // ângulos da primeira e da última terça (A0 > A1: o arco anda no sentido do x)
            public double Arco => R * (A0 - A1);       // comprimento do arco entre a primeira e a última terça
            public Point3d O; public Vector3d U, S;    // origem, direção das terças e direção do vão (horizontal)
            public double Al0, Al1;                    // extensão das terças ao longo de U, a partir de O
            public Point3d At(double x, double y) => O + S * x + Vector3d.ZAxis * y;
        }

        public static PurlinArc FitPurlins(IList<MemberGeo> tercas)
        {
            var f = new PurlinArc();
            var l = (tercas ?? new List<MemberGeo>()).Where(g => g != null && g.Profile != null && g.Length > 50).ToList();
            if (l.Count < 3) { f.Erro = "Selecione pelo menos três terças do arco."; return f; }
            Vector3d u = l[0].Z;
            if (Math.Abs(u.Z) > 0.05) { f.Erro = "As terças têm de estar na horizontal."; return f; }
            u = new Vector3d(u.X, u.Y, 0).GetNormal();
            if (l.Any(g => Math.Abs(g.Z.DotProduct(u)) < 0.995)) { f.Erro = "As terças selecionadas não são paralelas."; return f; }
            f.U = u; f.S = Vector3d.ZAxis.CrossProduct(u).GetNormal(); f.O = l[0].P1; f.N = l.Count;
            f.Al0 = double.MaxValue; f.Al1 = double.MinValue;
            var pts = new List<P2>();
            foreach (var g in l)
            {
                Point3d t = g.At(0, g.YTop, g.Length / 2);
                pts.Add(new P2((t - f.O).DotProduct(f.S), t.Z - f.O.Z));
                foreach (var e in new[] { g.P1, g.P2 }) { double a = (e - f.O).DotProduct(u); f.Al0 = Math.Min(f.Al0, a); f.Al1 = Math.Max(f.Al1, a); }
            }
            pts = pts.OrderBy(q => q.X).ToList();
            // círculo por mínimos quadrados: x² + y² + D·x + E·y + F = 0, com as coordenadas centradas para não perder precisão
            double mx = pts.Average(q => q.X), my = pts.Average(q => q.Y);
            double sxx = 0, sxy = 0, syy = 0, sxz = 0, syz = 0, sz = 0;
            foreach (var q in pts)
            {
                double x = q.X - mx, y = q.Y - my, z = x * x + y * y;
                sxx += x * x; sxy += x * y; syy += y * y; sxz += x * z; syz += y * z; sz += z;
            }
            double det = sxx * syy - sxy * sxy;
            if (Math.Abs(det) < 1e-6 * Math.Max(1, sxx * syy)) { f.Erro = "As terças estão num plano só: telha calandrada é só para cobertura em arco."; return f; }
            double cx = (sxz * syy - syz * sxy) / det / 2, cy = (syz * sxx - sxz * sxy) / det / 2;
            f.R = Math.Sqrt(cx * cx + cy * cy + sz / pts.Count);
            f.Cx = cx + mx; f.Cy = cy + my;
            if (f.R > 1e6) { f.Erro = "As terças estão praticamente num plano: telha calandrada é só para cobertura em arco."; return f; }
            if (f.Cy > pts.Average(q => q.Y)) { f.Erro = "O arco das terças está de cabeça para baixo (centro acima das terças)."; return f; }
            f.Desvio = pts.Max(q => Math.Abs(Math.Sqrt(Math.Pow(q.X - f.Cx, 2) + Math.Pow(q.Y - f.Cy, 2)) - f.R));
            f.A0 = Math.Atan2(pts[0].Y - f.Cy, pts[0].X - f.Cx); f.A1 = Math.Atan2(pts[pts.Count - 1].Y - f.Cy, pts[pts.Count - 1].X - f.Cx);
            if (f.A0 <= f.A1) { f.Erro = "Não consegui ordenar as terças no arco (arco de mais de meia volta?)."; return f; }
            return f;
        }

        /// <summary>
        /// Telhas calandradas sobre as terças de um arco: uma peça por trecho de arco (o comprimento máximo divide em
        /// peças iguais, com transpasse), cada uma na largura inteira da cobertura, como as telhas dos assistentes.
        /// </summary>
        public static List<CheckItem> CurvedSheets(Database db, Transaction tr, IList<MemberGeo> tercas, ConnParams p)
        {
            var r = new List<CheckItem>();
            var f = FitPurlins(tercas);
            if (f.Erro != null) return Falha(f.Erro);
            var sheet = Catalog.RoofSheets.FirstOrDefault(x => x.Name == p["telha"]);
            if (sheet == null) return Falha("Telha não está na tabela.");
            double max = p.Num("compMax", 12000), lap = Math.Max(0, p.Num("transp", 200)), av = Math.Max(0, p.Num("avanco")), lat = Math.Max(0, p.Num("lateral"));
            if (max < 500 || lap >= max / 2) return Falha("Comprimento máximo e transpasse incompatíveis.");
            double dev = f.Arco + 2 * av;
            int n = ConnectionDefs.CurvedPieces(dev, max, lap, out double each);
            double h = Math.Max(sheet.Height, 1), len = f.Al1 - f.Al0 + 2 * lat;
            var frame = PartFactory.FrameOf(f.At(0, 0), f.S, Vector3d.ZAxis);
            bool mesmo = Vector3d.ZAxis.TransformBy(frame).DotProduct(f.U) > 0;
            double z0 = mesmo ? f.Al0 - lat : -(f.Al1 + lat);
            string connId = NewId();
            string raio = (f.R / 1000).ToString("0.00", Br213);
            double area = 0;
            for (int k = 0; k < n; k++)
            {
                double s0 = k * (each - lap), s1 = s0 + each;                 // medidos no arco, a partir do início com avanço
                double a0 = f.A0 + av / f.R - s0 / f.R, a1 = f.A0 + av / f.R - s1 / f.R;
                int seg = Math.Max(2, (int)Math.Ceiling(each / 150));
                var under = new List<P2>();
                for (int i = 0; i <= seg; i++)
                {
                    double a = a0 + (a1 - a0) * i / seg;
                    under.Add(new P2(f.Cx + f.R * Math.Cos(a), f.Cy + f.R * Math.Sin(a)));
                }
                var outline = new List<P2>(under); outline.AddRange(under.Offset(h).AsEnumerable().Reverse());
                string nome = $"Telha {sheet.Name} calandrada R {raio} m · L {each.ToString("0", Br213)} mm";
                var pd = Part(PartKind.Telha, connId, "TELHA", $"Telha {sheet.Name}", nome, sheet.Type);
                pd.AreaMm2 = len * each;
                pd.WeightKg = pd.AreaMm2 * 1e-6 * sheet.KgM2;
                pd.Thickness = sheet.Thickness;
                pd.Params = new ConnParams().Serialize();
                PartFactory.Create(db, tr, pd, PartFactory.Plate(outline, len, null, z0), frame);
                area += pd.AreaMm2;
            }
            r.Add(new CheckItem(CheckLevel.Ok, $"Raio de calandragem: {raio} m (arco pelo topo de {f.N} terças)."));
            r.Add(new CheckItem(CheckLevel.Ok, n == 1 ? $"Uma peça de {each.ToString("0", Br213)} mm no arco × {len.ToString("0", Br213)} mm de largura." : $"{n} peças de {each.ToString("0", Br213)} mm no arco, com {lap.ToString("0", Br213)} mm de transpasse, × {len.ToString("0", Br213)} mm de largura."));
            r.Add(new CheckItem(CheckLevel.Ok, $"Área de telha: {(area * 1e-6).ToString("0.0", Br213)} m² ({(area * 1e-6 * sheet.KgM2).ToString("0", Br213)} kg)."));
            if (f.Desvio > 5) r.Add(new CheckItem(CheckLevel.Atencao, $"As terças não estão num arco só: desvio de até {f.Desvio.ToString("0", Br213)} mm do arco médio."));
            if (sheet.MinRadius > 0 && f.R < sheet.MinRadius) r.Add(new CheckItem(CheckLevel.Atencao, $"Raio menor que o mínimo de calandragem informado para a telha ({(sheet.MinRadius / 1000).ToString("0.00", Br213)} m)."));
            else if (sheet.MinRadius <= 0) r.Add(new CheckItem(CheckLevel.Ok, "Raio mínimo de calandragem não informado na tabela de telhas: confira com o fabricante."));
            return r;
        }
    }
}
