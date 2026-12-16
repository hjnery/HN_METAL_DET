using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>
    /// Copiar e propagar ligações. Uma ligação pronta (tipo + parâmetros) é repetida em outros nós:
    ///  - PROPAGAR acha sozinho os nós IGUAIS ao de origem: mesma função e mesmo perfil das peças, mesma ponta
    ///    encostada no mesmo tipo de apoio, mesmo ângulo e mesma face (mesa ou alma), e que ainda não têm essa ligação;
    ///  - COPIAR aplica nos nós que o usuário indicar.
    /// Nada de cálculo novo: cada nó é criado pela mesma rotina da ligação original, com os mesmos parâmetros, e as
    /// verificações são refeitas nó a nó.
    /// </summary>
    public static class ConnCopy
    {
        public enum Mode { Unsupported, Single, End, Cross }

        public class Source
        {
            public string ConnId, Type;
            public ConnParams P;
            public MemberGeo A, B;
            public int End;          // como a ligação grava (1/2 nas chapas de extremidade, 0/1 nas demais)
            public Mode Mode;
            public string Why = "";  // por que não dá para propagar
        }

        public class Target
        {
            public MemberGeo A, B;
            public int End;
            public override string ToString() => A.Handle + (B != null ? " × " + B.Handle : "");
        }

        /// <summary>Tipos em que a ponta é numerada 1/2 (os outros usam 0/1).</summary>
        /// <summary>Ligações que ocupam a ponta de uma viga no apoio: só cabe uma por ponta.</summary>
        static readonly string[] EndTypes = { ConnectionDefs.EndPlate, ConnectionDefs.BeamBeam, ConnectionDefs.FlangePlates, ConnectionDefs.Bracket, ConnectionDefs.TubePlate };
        static bool OneBased(string type) => type == ConnectionDefs.EndPlate || type == ConnectionDefs.BeamBeam
            || type == ConnectionDefs.FlangePlates || type == ConnectionDefs.Bracket || type == ConnectionDefs.TubePlate;

        public static Mode ModeOf(string type, int hosts)
        {
            switch (type)
            {
                case ConnectionDefs.BasePlate: case ConnectionDefs.CapPlate: return hosts == 1 ? Mode.Single : Mode.Unsupported;
                case ConnectionDefs.Strut: case ConnectionDefs.Studs: return Mode.Single;
                case ConnectionDefs.EndPlate: case ConnectionDefs.BeamBeam: case ConnectionDefs.Gusset:
                case ConnectionDefs.RodPlate: case ConnectionDefs.RodWeb:
                case ConnectionDefs.FlangePlates: case ConnectionDefs.Bracket: case ConnectionDefs.TubePlate: return hosts >= 2 ? Mode.End : Mode.Unsupported;
                case ConnectionDefs.PurlinCleat: case ConnectionDefs.GirtCleat: return hosts >= 2 ? Mode.Cross : Mode.Unsupported;
                default: return Mode.Unsupported;
            }
        }

        static MemberGeo Geo(Database db, Transaction tr, string h)
        {
            try
            {
                var id = db.GetObjectId(false, new Handle(Convert.ToInt64(h, 16)), 0);
                return id.IsNull || id.IsErased ? null : MemberGeo.Read(tr, id);
            }
            catch { return null; }
        }

        /// <summary>Peça principal da ligação (a que guarda parâmetros e apoios), ou null.</summary>
        public static PartData MainPart(Database db, Transaction tr, string connId)
        {
            foreach (var id in Connections.PartsOf(db, tr, connId))
            {
                var q = DwgStore.ReadPart((Entity)tr.GetObject(id, OpenMode.ForRead), tr);
                if (q != null && q.Params.Length > 3 && q.Hosts.Length > 0) return q;
            }
            return null;
        }

        public static Source Read(Database db, Transaction tr, string connId)
        {
            var pd = MainPart(db, tr, connId);
            if (pd == null) return null;
            var hosts = pd.Hosts.Split(',').Select(h => h.Trim()).Where(h => h != "").ToArray();
            var s = new Source { ConnId = connId, Type = pd.ConnType, P = ConnParams.Parse(pd.Params) };
            s.A = hosts.Length > 0 ? Geo(db, tr, hosts[0]) : null;
            s.B = hosts.Length > 1 ? Geo(db, tr, hosts[1]) : null;
            s.Mode = ModeOf(pd.ConnType, hosts.Length);
            s.End = s.P.Int("_ponta", OneBased(s.Type) ? 1 : 0);
            if (s.A == null || s.A.Profile == null) { s.Mode = Mode.Unsupported; s.Why = "a peça onde a ligação estava não existe mais"; }
            else if (s.Mode == Mode.Unsupported)
                s.Why = hosts.Length > 1 && (s.Type == ConnectionDefs.BasePlate || s.Type == ConnectionDefs.CapPlate)
                    ? "em pilar treliçado (dois banzos) a ligação é lançada pelo assistente"
                    : "\"" + ConnectionDefs.TitleOf(s.Type) + "\" depende de pontos clicados: lance de novo no outro nó";
            else if (s.Mode != Mode.Single && (s.B == null || s.B.Profile == null)) { s.Mode = Mode.Unsupported; s.Why = "a ligação de origem não tem a peça de apoio"; }
            return s;
        }

        static bool Like(MemberGeo g, MemberGeo model) =>
            g != null && g.Profile != null && g.Profile.Name == model.Profile.Name
            && (g.Data?.Role ?? "") == (model.Data?.Role ?? "") && g.IsVertical == model.IsVertical;

        static Point3d EndPoint(MemberGeo a, int end, string type) => (OneBased(type) ? end == 1 : end == 0) ? a.P1 : a.P2;
        /// <summary>Direção do eixo saindo da ponta para dentro da peça.</summary>
        static Vector3d Into(MemberGeo a, int end, string type) => (OneBased(type) ? end == 1 : end == 0) ? a.Z : a.Z.Negate();

        /// <summary>Distância de um ponto ao eixo (segmento) de uma peça.</summary>
        public static double DistToAxis(MemberGeo g, Point3d p)
        {
            double z = Math.Max(0, Math.Min(g.Length, g.Param(p)));
            return (g.P1 + g.Z * z).DistanceTo(p);
        }

        /// <summary>A peça chega pela mesa (direção da altura da seção do apoio) ou pela alma?</summary>
        static bool ByFlange(Vector3d into, MemberGeo b) => Math.Abs(into.DotProduct(b.Y)) >= Math.Abs(into.DotProduct(b.X));

        /// <summary>Cruzamento terça × viga (mesmo critério do comando do suporte de terça).</summary>
        static bool Crosses(MemberGeo pu, MemberGeo s)
        {
            if (pu.Handle == s.Handle || Math.Abs(pu.Z.DotProduct(s.Z)) > 0.95) return false;
            double z = Connections.ClosestParam(pu.P1, pu.Z, s.P1, s.Z), zs = Connections.ClosestParam(s.P1, s.Z, pu.P1, pu.Z);
            if (z < -60 || z > pu.Length + 60 || zs < -60 || zs > s.Length + 60) return false;
            return (pu.P1 + pu.Z * z).DistanceTo(s.P1 + s.Z * zs) <= (pu.D + s.D) * 1.5 + 100;
        }

        static List<MemberGeo> Members(Database db, Transaction tr)
        {
            var list = new List<MemberGeo>();
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                if (br == null || !DwgStore.IsMember(br, tr)) continue;
                var g = MemberGeo.Read(tr, id);
                if (g != null && g.Profile != null) list.Add(g);
            }
            return list;
        }

        /// <summary>Chaves "tipo|peça|ponta|apoio" das ligações que já existem (para não lançar duas no mesmo nó).</summary>
        static HashSet<string> Existing(Database db, Transaction tr)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                var q = br == null ? null : DwgStore.ReadPart(br, tr);
                if (q == null || q.Params.Length < 4 || q.Hosts.Length == 0) continue;
                var h = q.Hosts.Split(',');
                var p = ConnParams.Parse(q.Params);
                set.Add(Key(q.ConnType, h[0].Trim(), ModeOf(q.ConnType, h.Length) == Mode.End ? p.Int("_ponta", -1) : -1, h.Length > 1 ? h[1].Trim() : ""));
            }
            return set;
        }

        static string Key(string type, string a, int end, string b) => type + "|" + a + "|" + end + "|" + b;
        /// <summary>
        /// Nós iguais ao da ligação de origem que ainda não têm essa ligação. 'scope' limita às peças dadas (handles);
        /// null = o modelo inteiro.
        /// </summary>
        public static List<Target> FindEqual(Database db, Transaction tr, Source s, ICollection<string> scope = null)
        {
            var found = new List<Target>();
            if (s == null || s.Mode == Mode.Unsupported) return found;
            var all = Members(db, tr);
            var done = Existing(db, tr);
            bool InScope(MemberGeo g) => scope == null || scope.Contains(g.Handle);
            var likeA = all.Where(g => Like(g, s.A) && InScope(g)).ToList();

            if (s.Mode == Mode.Single)
            {
                // a chave de quem já tem não leva o apoio (ligação de uma peça só)
                foreach (var a in likeA)
                    if (!done.Any(k => k.StartsWith(s.Type + "|" + a.Handle + "|", StringComparison.OrdinalIgnoreCase)))
                        found.Add(new Target { A = a });
                return found;
            }

            var likeB = all.Where(g => Like(g, s.B)).ToList();
            if (s.Mode == Mode.Cross)
            {
                foreach (var a in likeA)
                    foreach (var b in likeB)
                        if (Crosses(a, b) && !done.Contains(Key(s.Type, a.Handle, -1, b.Handle))) found.Add(new Target { A = a, B = b });
                return found;
            }

            // ponta × apoio: mesma distância ao eixo do apoio, mesmo ângulo entre as peças e mesma face (mesa/alma)
            Point3d e0 = EndPoint(s.A, s.End, s.Type);
            double d0 = DistToAxis(s.B, e0), ang0 = Math.Abs(s.A.Z.DotProduct(s.B.Z));
            bool fl0 = ByFlange(Into(s.A, s.End, s.Type), s.B);
            int first = OneBased(s.Type) ? 1 : 0;
            foreach (var a in likeA)
                for (int end = first; end < first + 2; end++)
                {
                    Point3d e = EndPoint(a, end, s.Type);
                    MemberGeo best = null; double bd = double.MaxValue;
                    foreach (var b in likeB)
                    {
                        if (b.Handle == a.Handle) continue;
                        double d = DistToAxis(b, e);
                        if (d > d0 + 60 || d >= bd) continue;
                        if (Math.Abs(Math.Abs(a.Z.DotProduct(b.Z)) - ang0) > 0.05) continue;
                        if (ByFlange(Into(a, end, s.Type), b) != fl0) continue;
                        best = b; bd = d;
                    }
                    if (best == null || done.Contains(Key(s.Type, a.Handle, end, best.Handle))) continue;
                    // a ponta da viga já tem outra ligação viga × apoio (chapa de topo, talas, consolo…): não cria uma segunda por cima (T-24)
                    if (OneBased(s.Type) && EndTypes.Any(t => t != s.Type && done.Contains(Key(t, a.Handle, end, best.Handle)))) continue;
                    found.Add(new Target { A = a, B = best, End = end });
                }
            return found;
        }

        /// <summary>Parâmetros para um nó novo: os da origem, sem o que é próprio do nó de origem (recalculado na criação).</summary>
        public static ConnParams ParamsFor(Source s, MemberGeo a)
        {
            var p = s.P.Clone();
            foreach (string k in new[] { "_z", "_hostB", "_pontaA", "_pontaB", "_lados", "_tipoUsado", "_tab", "_face" }) p.Values.Remove(k);
            // ligações que recuam a peça até a folga: no nó novo a ponta ainda não foi recuada
            if (s.Type == ConnectionDefs.FlangePlates || s.Type == ConnectionDefs.Bracket || s.Type == ConnectionDefs.TubePlate) p.Set("encurtar", true);
            // perfil diferente do de origem (só na cópia manual): atualiza os dados do perfil que a janela guardou
            if (a.Profile != null && p.Values.ContainsKey("_perfil") && s.A?.Profile != null && p["_perfil"] == s.A.Profile.Name && a.Profile.Name != s.A.Profile.Name)
                ConnectionDefs.PutHost(p, a.Profile);
            return p;
        }

        /// <summary>Cria a ligação da origem no nó dado. Devolve as verificações (null se o tipo não é suportado).</summary>
        public static List<CheckItem> Apply(Database db, Transaction tr, Source s, Target t)
        {
            var p = ParamsFor(s, t.A);
            string id = Connections.NewId();
            switch (s.Type)
            {
                case ConnectionDefs.BasePlate: return Connections.BasePlate(db, tr, t.A, p, id);
                case ConnectionDefs.CapPlate: return Connections.CapPlate(db, tr, t.A, p, id);
                case ConnectionDefs.Strut: return Connections.StrutEnds(db, tr, t.A, p, id);
                case ConnectionDefs.Studs: return Connections.Studs(db, tr, t.A, p, id);
                case ConnectionDefs.EndPlate: return Connections.EndPlate(db, tr, t.A, t.End, p, id, t.B);
                case ConnectionDefs.BeamBeam: return Connections.EndPlate(db, tr, t.A, t.End, p, id, t.B, false, true, ConnectionDefs.BeamBeam);
                case ConnectionDefs.Gusset: return Connections.Gusset(db, tr, t.A, t.End, t.B, p, id);
                case ConnectionDefs.FlangePlates: return Connections.FlangePlates(db, tr, t.A, t.End, t.B, p, id);
                case ConnectionDefs.Bracket: return Connections.Bracket(db, tr, t.A, t.End, t.B, p, id);
                case ConnectionDefs.TubePlate: return Connections.TubePlate(db, tr, t.A, t.End, t.B, p, id);
                case ConnectionDefs.RodPlate: return Connections.RodPlate(db, tr, t.A, t.End, t.B, p, id);
                case ConnectionDefs.RodWeb: return Connections.RodThroughWeb(db, tr, t.A, t.End, t.B, p, id);
                case ConnectionDefs.PurlinCleat: return Connections.PurlinCleat(db, tr, t.A, t.B, p, id);
                case ConnectionDefs.GirtCleat: return Connections.GirtCleat(db, tr, t.A, t.B, p, id);
                default: return null;
            }
        }

        /// <summary>Aplica em todos os nós. Devolve quantos foram criados e, em 'worst', as verificações do pior nó.</summary>
        public static int ApplyAll(Database db, Transaction tr, Source s, IEnumerable<Target> targets, out List<CheckItem> worst, out int withErrors)
        {
            int n = 0, worstScore = -1; worst = new List<CheckItem>(); withErrors = 0;
            foreach (var t in targets)
            {
                // a peça pode ter sido ajustada por um nó anterior (viga encurtada na outra ponta): relê a geometria
                var a = MemberGeo.Read(tr, t.A.Id); var b = t.B == null ? null : MemberGeo.Read(tr, t.B.Id);
                if (a == null) continue;
                var c = Apply(db, tr, s, new Target { A = a, B = b, End = t.End });
                if (c == null) continue;
                n++;
                int e = c.Count(x => x.Level == CheckLevel.Erro), w = c.Count(x => x.Level == CheckLevel.Atencao);
                if (e > 0) withErrors++;
                if (e * 1000 + w > worstScore) { worstScore = e * 1000 + w; worst = c; }
            }
            return n;
        }
    }
}
