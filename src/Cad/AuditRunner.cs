using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>Monta os dados da auditoria a partir do desenho e aplica as correções aceitas.</summary>
    public static class AuditRunner
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static List<AuditIssue> Run(Database db, out List<AuditMember> members, out string signature)
        {
            members = new List<AuditMember>();
            var parts = new List<AuditPart>();
            ProjectData proj;
            var checksBad = new List<string>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                proj = DwgStore.LoadProject(db, tr);
                foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
                {
                    var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (br == null) continue;
                    var dict = DwgStore.ReadDict(br, tr);
                    if (dict == null) continue;
                    if (PartData.IsPartDict(dict))
                    {
                        var pd = PartData.FromDict(dict);
                        parts.Add(new AuditPart { Handle = br.Handle.ToString(), Pos = V(Point3d.Origin.TransformBy(br.BlockTransform)), ConnType = pd.ConnType, Spec = pd.Spec ?? "", Hosts = pd.Hosts.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries) });
                        if (pd.Checks.Length > 0 && !pd.Checks.StartsWith("0 erro")) checksBad.Add(br.Handle.ToString());
                        continue;
                    }
                    var g = MemberGeo.Read(tr, id);
                    if (g == null) continue;
                    members.Add(new AuditMember
                    {
                        Handle = g.Handle, Profile = g.Data.Profile, Kind = g.Data.Kind, Note = g.Data.Note, Role = Roles.Of(g.Data),
                        Shape = g.Profile?.Shape ?? ShapeKind.I, D = g.D, Bf = g.Bf,
                        P1 = V(g.At(0, g.YMid, 0)), P2 = V(g.At(0, g.YMid, g.Length)), SecY = new V3(g.Y.X, g.Y.Y, g.Y.Z)
                    });
                }
                tr.Commit();
            }
            var issues = Audit.Run(members, parts, proj);
            if (checksBad.Count > 0)
                issues.Insert(0, new AuditIssue
                {
                    Category = "Ligações", Severity = Severity.Erro,
                    Title = $"{checksBad.Count} ligação(ões) com erro na NBR 8800",
                    Detail = "Bordas, espaçamentos ou folgas fora do limite. Use Editar ligação em cada uma (o detalhe aparece em HN_VERIFICAR).",
                    Ref = "NBR 8800", Handles = checksBad
                });
            signature = Signature(members, parts.Count);
            return issues;
        }

        static V3 V(Point3d p) => new V3(p.X, p.Y, p.Z);
        static Point3d Pt(V3 v) => new Point3d(v.X, v.Y, v.Z);

        /// <summary>Assinatura do modelo: muda quando uma peça é criada, apagada, movida ou trocada.</summary>
        public static string Signature(List<AuditMember> ms, int parts)
        {
            var sb = new StringBuilder();
            foreach (var m in ms.OrderBy(x => x.Handle))
                sb.Append(m.Handle).Append(m.Profile).Append(Math.Round(m.P1.X)).Append(Math.Round(m.P1.Y)).Append(Math.Round(m.P1.Z))
                  .Append(Math.Round(m.P2.X)).Append(Math.Round(m.P2.Y)).Append(Math.Round(m.P2.Z)).Append(';');
            sb.Append(parts);
            using (var sha = SHA1.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).Replace("-", "").Substring(0, 16);
        }

        public static ObjectId IdOf(Database db, string handle)
        {
            try
            {
                var id = db.GetObjectId(false, new Handle(Convert.ToInt64(handle, 16)), 0);
                return id.IsErased ? ObjectId.Null : id;
            }
            catch { return ObjectId.Null; }
        }

        static V3 ParseP(string s)
        {
            var c = s.Split('|');
            return new V3(double.Parse(c[0], Inv), double.Parse(c[1], Inv), double.Parse(c[2], Inv));
        }

        /// <summary>Aplica a correção sugerida. Retorna a descrição do que foi feito.</summary>
        public static string Apply(Database db, AuditIssue iss)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                switch (iss.Fix)
                {
                    case FixKind.SnapNodes:
                    case FixKind.ExtendToMember:
                        foreach (var kv in iss.FixData)
                        {
                            var hk = kv.Key.Split('#');
                            var id = IdOf(db, hk[0]);
                            if (id.IsNull) continue;
                            var g = MemberGeo.Read(tr, id);
                            if (g == null) continue;
                            // o alvo está no eixo da seção; a linha de lançamento pode estar deslocada (alinhamento)
                            var target = Pt(ParseP(kv.Value)) - g.Y * g.YMid;
                            var br = (BlockReference)tr.GetObject(id, OpenMode.ForWrite);
                            if (hk[1] == "1") MemberFactory.Rebuild(db, tr, br, g.Data, newP1: target);
                            else MemberFactory.Rebuild(db, tr, br, g.Data, newP2: target);
                            n++;
                        }
                        break;

                    case FixKind.DeleteMember:
                        var del = iss.FixData.TryGetValue("apagar", out var h1) ? new List<string> { h1 } : iss.Handles.Take(1).ToList();
                        foreach (var h in del)
                        {
                            var id = IdOf(db, h);
                            if (id.IsNull) continue;
                            tr.GetObject(id, OpenMode.ForWrite).Erase();
                            n++;
                        }
                        break;

                    case FixKind.RotateMember90:
                        if (iss.FixData.TryGetValue("girar", out var hr))
                        {
                            var id = IdOf(db, hr);
                            var g = id.IsNull ? null : MemberGeo.Read(tr, id);
                            if (g != null)
                            {
                                g.Data.RotationDeg = (g.Data.RotationDeg + 90) % 360;
                                MemberFactory.Rebuild(db, tr, (BlockReference)tr.GetObject(id, OpenMode.ForWrite), g.Data);
                                n++;
                            }
                        }
                        break;

                    case FixKind.AddBasePlate:
                        foreach (var h in iss.Handles)
                        {
                            var id = IdOf(db, h);
                            var g = id.IsNull ? null : MemberGeo.Read(tr, id);
                            if (g == null) continue;
                            Connections.BasePlate(db, tr, g, ConnectionDefs.DefaultsBasePlate(g.Profile), Connections.NewId());
                            n++;
                        }
                        break;

                    case FixKind.AddEndPlate:
                        foreach (var v in iss.FixData.Values)
                        {
                            var c = v.Split(',');
                            var b = MemberGeo.Read(tr, IdOf(db, c[0]));
                            var col = MemberGeo.Read(tr, IdOf(db, c[1]));
                            if (b == null || col == null || b.Profile?.Shape != ShapeKind.I) continue;
                            var p = ConnectionDefs.DefaultsEndPlate(b.Profile, col.Profile, false, true);
                            Connections.EndPlate(db, tr, b, int.Parse(c[2]), p, Connections.NewId(), col);
                            n++;
                        }
                        break;

                    case FixKind.AddCleat:
                        foreach (var v in iss.FixData.Values)
                        {
                            var c = v.Split(',');
                            var pu = MemberGeo.Read(tr, IdOf(db, c[0]));
                            var s = MemberGeo.Read(tr, IdOf(db, c[1]));
                            if (pu == null || s == null) continue;
                            Connections.PurlinCleat(db, tr, pu, s, ConnectionDefs.DefaultsCleat(pu.Profile), Connections.NewId());
                            n++;
                        }
                        break;

                    case FixKind.LiftPurlins:
                        if (iss.FixData.TryGetValue("terca", out var ht) && iss.FixData.TryGetValue("viga", out var hv))
                        {
                            var pu = MemberGeo.Read(tr, IdOf(db, ht));
                            var bm = MemberGeo.Read(tr, IdOf(db, hv));
                            if (pu != null && bm != null)
                            {
                                // terça apoiada: base da terça na face de cima da viga, seção girada com a inclinação da viga
                                double z = Connections.ClosestParam(bm.P1, bm.Z, pu.P1, pu.Z);
                                Point3d topBeam = bm.At(0, bm.YTop, z);
                                Vector3d nrm = bm.Y;                  // "cima" da viga = normal da água
                                pu.Data.Justify = Justify.Base;
                                // giro da terça para acompanhar a água
                                double slope = Math.Atan2(Math.Sqrt(nrm.X * nrm.X + nrm.Y * nrm.Y), nrm.Z) * 180 / Math.PI;
                                var horiz = new Vector3d(nrm.X, nrm.Y, 0);
                                if (slope > 0.5 && horiz.Length > 1e-6)
                                {
                                    var side = pu.Z.CrossProduct(Vector3d.ZAxis);
                                    pu.Data.RotationDeg = side.DotProduct(horiz) > 0 ? -slope : slope;
                                }
                                // a nova linha de lançamento (alinhamento Base) passa pela face de baixo da terça
                                Vector3d toBottom = pu.Y * pu.YBottom;
                                Vector3d shift = nrm * (topBeam - (pu.P1 + toBottom)).DotProduct(nrm);
                                var br = (BlockReference)tr.GetObject(pu.Id, OpenMode.ForWrite);
                                MemberFactory.Rebuild(db, tr, br, pu.Data, pu.P1 + toBottom + shift, pu.P2 + toBottom + shift);
                                n++;
                            }
                        }
                        break;

                    case FixKind.AddSagRods:
                        var purl = iss.Handles.Select(h => MemberGeo.Read(tr, IdOf(db, h))).Where(g => g != null).ToList();
                        n = SagRods(db, tr, purl);
                        break;
                    case FixKind.AddRodPlates:
                        foreach (var h in iss.Handles)
                        {
                            var g = MemberGeo.Read(tr, IdOf(db, h));
                            if (g != null) n += Connections.RodPlatesAuto(db, tr, g);
                        }
                        break;
                }
                tr.Commit();
            }
            return n == 0 ? "Nada a corrigir (as peças podem ter mudado)." : $"{n} correção(ões) aplicada(s).";
        }

        /// <summary>Correntes entre terças vizinhas e paralelas (mesma água).</summary>
        static int SagRods(Database db, Transaction tr, List<MemberGeo> sel)
        {
            if (sel.Count == 0) return 0;
            // inclui as terças vizinhas paralelas do desenho
            var all = new List<MemberGeo>();
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var g = MemberGeo.Read(tr, id);
                if (g != null && g.Profile != null && (g.Profile.Shape == ShapeKind.UE || g.Profile.Shape == ShapeKind.UD) && !g.IsVertical) all.Add(g);
            }
            int n = 0;
            var done = new HashSet<string>();
            // fila de cada terça ao longo da água, para desencontrar os furos como nos assistentes (SagRods.Offset): duas correntes
            // nunca chegam no mesmo furo da terça
            Vector3d eixo = sel[0].Z, atraves = eixo.CrossProduct(Vector3d.ZAxis);
            if (atraves.Length < 1e-6) atraves = Vector3d.XAxis;
            atraves = atraves.GetNormal();
            var filas = new List<double>();
            foreach (double q in all.Where(b => Math.Abs(b.Z.DotProduct(eixo)) > 0.99).Select(b => b.P1.GetAsVector().DotProduct(atraves)).OrderBy(q => q))
                if (filas.Count == 0 || q - filas[filas.Count - 1] > 100) filas.Add(q);
            int Fila(MemberGeo g) { double q = g.P1.GetAsVector().DotProduct(atraves); int best = 0; for (int i = 1; i < filas.Count; i++) if (Math.Abs(filas[i] - q) < Math.Abs(filas[best] - q)) best = i; return best; }
            foreach (var a in sel)
            {
                int lines = a.Length <= 6500 ? 1 : 2;
                // vizinha mais próxima "acima" na água (mesma direção, distância perpendicular mínima)
                var nb = all.Where(b => b.Id != a.Id && Math.Abs(b.Z.DotProduct(a.Z)) > 0.99)
                            .Select(b => new { b, d = Audit.DistPointLine(new V3(b.P1.X, b.P1.Y, b.P1.Z), new V3(a.P1.X, a.P1.Y, a.P1.Z), new V3(a.Z.X, a.Z.Y, a.Z.Z)) })
                            .Where(x => x.d > 100 && x.d < 3500).OrderBy(x => x.d).Take(2).Select(x => x.b);
                foreach (var b in nb)
                {
                    string key = string.CompareOrdinal(a.Handle, b.Handle) < 0 ? a.Handle + b.Handle : b.Handle + a.Handle;
                    if (!done.Add(key)) continue;
                    for (int k = 1; k <= lines; k++)
                    {
                        double desl = HnMetal.Core.SagRods.Offset(Math.Min(Fila(a), Fila(b)));
                        var pa = a.At(0, a.YMid, a.Length * k / (lines + 1)) + eixo * desl;
                        double zb = (pa - b.P1).DotProduct(b.Z);
                        if (zb < 0 || zb > b.Length) continue;
                        var m = new MemberData { Kind = MemberKind.Barra, Profile = "BR 3/8\"", Material = "SAE 1020", Justify = Justify.Centro, Role = Roles.Corrente, Note = "Correntes" };
                        try { MemberFactory.Create(db, tr, m, pa, b.At(0, b.YMid, zb)); n++; } catch { }
                    }
                }
            }
            return n;
        }
    }
}
