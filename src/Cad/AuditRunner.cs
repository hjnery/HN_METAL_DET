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

        /// <summary>
        /// Correntes entre cada terça e as vizinhas do mesmo vão, uma de cada lado, com porca e arruela como nos assistentes.
        /// Duas correntes nunca usam o mesmo furo da terça, contando as que já existem no desenho.
        /// </summary>
        static int SagRods(Database db, Transaction tr, List<MemberGeo> sel)
        {
            const string perfil = "BR 3/8\"";
            var all = new List<MemberGeo>();      // terças, frechais e longarinas do desenho
            var rods = new List<Point3d[]>();     // correntes e tirantes: as duas pontas
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var g = MemberGeo.Read(tr, id);
                if (g == null || g.Profile == null) continue;
                if ((g.Profile.Shape == ShapeKind.UE || g.Profile.Shape == ShapeKind.UD) && !g.IsVertical) all.Add(g);
                else if (g.Profile.Shape == ShapeKind.BR) rods.Add(new[] { g.P1, g.P2 });
            }
            // afastamento de q até a linha da peça, medido na perpendicular
            Vector3d Perp(MemberGeo m, Point3d q) { var v = q - m.P1; return v - m.Z * v.DotProduct(m.Z); }
            bool Chega(MemberGeo m, Point3d q) { double s = (q - m.P1).DotProduct(m.Z); return s > 0 && s < m.Length && Perp(m, q).Length < m.D + 50; }
            bool FuroLivre(MemberGeo m, Point3d q) => !rods.Any(r => r.Any(e => Chega(m, e) && Math.Abs((e - q).DotProduct(m.Z)) < HnMetal.Core.SagRods.Gap - 1));
            int n = 0;
            // a fila segue pela água toda: a terça que encosta em contravento ou mão-francesa não entra no aviso, mas também perdeu a corrente
            var fila = new List<MemberGeo>(sel); var naFila = new HashSet<string>(sel.Select(g => g.Handle));
            for (int i = 0; i < fila.Count; i++)
            {
                var a = fila[i];
                int lines = a.Length <= 6500 ? 1 : 2;
                var meio = a.P1 + a.Z * (a.Length / 2);
                var viz = all.Where(b => b.Id != a.Id && b.Data.Role == a.Data.Role && Math.Abs(b.Z.DotProduct(a.Z)) > 0.99)   // terça com terça, longarina com longarina
                             .Select(b => new { b, s = (meio - b.P1).DotProduct(b.Z), v = Perp(a, b.P1) })
                             .Where(x => x.s > 0 && x.s < x.b.Length && x.v.Length > 100 && x.v.Length < 3500).OrderBy(x => x.v.Length).ToList();
                if (viz.Count == 0) continue;
                var lados = new List<MemberGeo> { viz[0].b };
                var outro = viz.FirstOrDefault(x => x.v.DotProduct(viz[0].v) < -1e-3);   // a mais próxima do lado oposto
                if (outro != null) lados.Add(outro.b);
                foreach (var b in lados)
                {
                    if (naFila.Add(b.Handle)) fila.Add(b);
                    if (rods.Any(r => (Chega(a, r[0]) && Chega(b, r[1])) || (Chega(a, r[1]) && Chega(b, r[0])))) continue;   // este par já tem corrente
                    for (int k = 1; k <= lines; k++)
                    {
                        double g = HnMetal.Core.SagRods.Gap / 2;
                        foreach (double desl in new[] { -g, g, -3 * g, 3 * g })
                        {
                            var pa = a.At(0, a.YMid, a.Length * k / (lines + 1) + desl);
                            double zb = (pa - b.P1).DotProduct(b.Z);
                            if (zb < 0 || zb > b.Length) break;
                            var pb = b.At(0, b.YMid, zb);
                            if (!FuroLivre(a, pa) || !FuroLivre(b, pb)) continue;
                            var m = new MemberData { Kind = MemberKind.Barra, Profile = perfil, Material = "SAE 1020", Justify = Justify.Centro, Role = Roles.Corrente, Note = "Correntes" };
                            var rod = MemberGeo.Read(tr, MemberFactory.Create(db, tr, m, pa, pb)); n++;
                            foreach (var ponta in new[] { new { end = 0, t = a }, new { end = 1, t = b } })
                                Connections.RodThroughWeb(db, tr, rod, ponta.end, ponta.t, ConnectionDefs.DefaultsRodWeb(rod.Profile), Connections.NewId());
                            rods.Add(new[] { pa, pb });
                            break;
                        }
                    }
                }
            }
            return n;
        }
    }
}
