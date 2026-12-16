using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Tests
{
    /// <summary>2.7: formas novas de perfil, sob medida, compostos, furos avulsos, espelhar, chapa por contorno e viga de alma variável.</summary>
    public class Versao27Tests
    {
        static ObjectId Peca(Database db, Transaction tr, string perfil, Point3d a, Point3d b, Justify j = Justify.Topo, double rot = 0) =>
            MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = perfil, Material = "ASTM A572 Gr.50", Justify = j, RotationDeg = rot }, a, b);

        static string W() { Apoio.Catalogo(); return Catalog.AllProfiles.First(p => p.Shape == ShapeKind.I && p.D >= 300 && p.Bf >= 150).Name; }

        [Fact]
        public void Perfil_T_da_Gerdau_entra_no_catalogo_com_a_area_da_tabela()
        {
            Apoio.Catalogo();
            var t = Catalog.Find("T 2\" x 1/4\"");
            Assert.NotNull(t); Assert.Equal(ShapeKind.T, t.Shape);
            Assert.Equal(4.74, t.KgM, 2);
            Assert.InRange(t.Area / 100, 6.05 * 0.98, 6.05 * 1.02);     // tabela Gerdau: 6,05 cm²
            Assert.Equal(10, Catalog.AllProfiles.Count(p => p.Shape == ShapeKind.T));
        }

        [Fact]
        public void Formas_Z_Z_enrijecido_e_cartola_tem_a_area_das_chapas()
        {
            Apoio.Catalogo();
            var z = Catalog.Find("DOB Z 200x75x3"); var ze = Catalog.Find("DOB ZE 200x75x20x3"); var ca = Catalog.Find("DOB CA 100x80x25x2");
            Assert.Equal(ShapeKind.Z, z.Shape); Assert.Equal(ShapeKind.ZE, ze.Shape); Assert.Equal(ShapeKind.CA, ca.Shape);
            Assert.Equal(200 * 3 + 2 * (75 - 3) * 3, z.Area, 3);
            Assert.Equal(200 * 3 + 2 * (75 - 3) * 3 + 2 * (20 - 3) * 3, ze.Area, 3);
            Assert.Equal(80 * 2 + 2 * (100 - 2) * 2 + 2 * 25 * 2, ca.Area, 3);
            Assert.Equal(2 * 75 - 3, SectionExtra.Width(z), 6); Assert.Equal(80 + 50, SectionExtra.Width(ca), 6);
            var pr = SectionGeometry.Props(z);
            Assert.True(pr.Ix > pr.Iy && pr.Imin < pr.Iy, "Z: eixos principais inclinados");
            Assert.True(z.KgMCalculated && Math.Abs(z.KgM - z.Area * 7.85e-3) < 0.01);
        }

        [Fact]
        public void Perfil_dobrado_sob_medida_sai_do_nome_e_recusa_medidas_erradas()
        {
            Apoio.Catalogo();
            var u = Catalog.Find("dob u 150 x 60 x 3,0");
            Assert.NotNull(u); Assert.Equal(ShapeKind.UD, u.Shape); Assert.Equal("DOB U 150x60x3", u.Name);
            Assert.Same(u, Catalog.Find("dob u 150 x 60 x 3,0"));
            Assert.Equal(CustomProfiles.FoldedName("UE", 200, 75, 25, 3), Catalog.Find("DOB UE 200x75x25x3").Name);
            Assert.Null(Catalog.Find("DOB U 150x60"));                 // falta a espessura
            Assert.Null(Catalog.Find("DOB U 150x60x40"));              // espessura grande demais
            Assert.Null(CustomProfiles.Folded("DOB UE 200x75x3", out string erro)); Assert.Contains("enrijecedor", erro);
            Assert.Equal(147 + 2 * 58.5, SectionExtra.Developed(u), 6);
            Assert.Equal((200 - 3) + 2 * (75 - 3) + 2 * (25 - 1.5), SectionExtra.Developed(Catalog.Find("DOB UE 200x75x25x3")), 6);
            Assert.Equal(0, SectionExtra.Developed(Catalog.Find(W())), 6);
            Assert.True(SectionExtra.IsFolded(u)); Assert.False(SectionExtra.IsFolded(Catalog.Find(W())));
        }

        [Fact]
        public void Composto_dobra_peso_e_area_e_fica_centrado()
        {
            Apoio.Catalogo();
            var l = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.L && p.D >= 50);
            var cc = Catalog.Find("2CC " + l.Name + " #10");
            Assert.NotNull(cc); Assert.Equal(ShapeKind.COMP, cc.Shape);
            Assert.Equal(2 * l.Bf + 10, cc.Bf, 6); Assert.Equal(l.D, cc.D, 6);
            Assert.Equal(2 * l.Area, cc.Area, 3); Assert.Equal(2 * l.KgM, cc.KgM, 2);
            var loops = SectionGeometry.Loops(cc, Justify.Centro);
            Assert.Equal(2, loops.Count);
            Assert.Equal(5, loops.SelectMany(q => q.Points).Where(q => q.X > 0).Min(q => q.X), 6);   // afastamento de 10 mm entre as costas
            Assert.Equal(-5, loops.SelectMany(q => q.Points).Where(q => q.X < 0).Max(q => q.X), 6);
            var u = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.UE && p.D >= 150);
            var cx = Catalog.Find("2CX " + u.Name);
            Assert.Equal(2 * u.Bf, cx.Bf, 6);
            Assert.Equal(u.Bf, SectionGeometry.Loops(cx, Justify.Centro).SelectMany(q => q.Points).Max(q => q.X), 6);   // caixa fechada: almas por fora
            Assert.Null(Catalog.Find("2CC " + W()));                    // I não entra em composto
            // a justificação não estraga o contorno guardado
            double y0 = SectionGeometry.Loops(cc, Justify.Topo).SelectMany(q => q.Points).Max(q => q.Y);
            Assert.Equal(0, y0, 6);
            Assert.Equal(l.D / 2, SectionGeometry.Loops(cc, Justify.Centro).SelectMany(q => q.Points).Max(q => q.Y), 6);

            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                Peca(db, tr, cc.Name, new Point3d(0, 0, 0), new Point3d(2000, 0, 0), Justify.Centro);
                tr.Commit();
            }
            var m = ModelReader.Snapshot(db).Members.Single();
            Assert.Equal(2 * l.KgM * 2, m.Data.WeightKg, 1);
        }

        [Fact]
        public void Furos_avulsos_sao_validados_gravados_e_mudam_a_marca_e_o_NC1()
        {
            string w = W(); var prof = Catalog.Find(w); var db = new Database(); ObjectId id, id2;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                id = Peca(db, tr, w, new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000));
                id2 = Peca(db, tr, w, new Point3d(0, 2000, 3000), new Point3d(6000, 2000, 3000));
                var g = MemberGeo.Read(tr, id);
                var novos = MemberHoles.Series('A', 500, 0, 22, 3, 100);
                novos.Add(new MemberHole { Face = 'S', X = 1000, Y = prof.Bf / 4, D = 18 });
                novos.Add(new MemberHole { Face = 'A', X = 2000, Y = prof.D / 2 - 5, D = 22 });      // em cima da mesa: recusado
                novos.Add(new MemberHole { Face = 'A', X = 5995, Y = 0, D = 22 });                   // fora da ponta: recusado
                var erros = Connections.SetHoles(db, tr, g, novos, false);
                Assert.Equal(2, erros.Count);
                Assert.Empty(Connections.SetHoles(db, tr, MemberGeo.Read(tr, id), MemberHoles.Series('A', 500, 0, 22, 1, 0), false));   // repetido: não duplica
                tr.Commit();
            }
            var ms = ModelReader.Snapshot(db).Members;
            var furada = ms.Single(m => m.Data.Holes.Length > 0); var lisa = ms.Single(m => m.Data.Holes.Length == 0);
            Assert.Equal(4, MemberHoles.Parse(furada.Data.Holes).Count);
            Assert.NotEqual(Marks.Key(furada.Data), Marks.Key(lisa.Data));
            Assert.DoesNotContain("furos", lisa.Data.ToDict().Keys);       // peça sem furo grava os mesmos dados de antes
            Assert.Equal(furada.Data.Holes, MemberData.FromDict(furada.Data.ToDict()).Holes);
            string nc = Nc1.Build("Obra", "1", "V1", prof, "A572", 1, 6000, furada.Data.Holes);
            Assert.Contains("BO\r\n", nc); Assert.Equal(4, nc.Split('\n').Count(l => l.StartsWith("  v") || l.StartsWith("  o")));
            Assert.DoesNotContain("BO", Nc1.Build("Obra", "1", "V1", prof, "A572", 1, 6000));
            // corte do furo: a alma do I é atravessada no eixo X; a mesa superior no eixo Y
            var ca = MemberHoles.Cut(prof, new MemberHole { Face = 'A', X = 0, Y = 10, D = 18 }).Value;
            Assert.True(ca.AlongX && ca.A0 < -prof.Tw / 2 && ca.A1 > prof.Tw / 2 && ca.U == 10);
            var cs = MemberHoles.Cut(prof, new MemberHole { Face = 'S', X = 0, Y = 30, D = 18 }).Value;
            Assert.True(!cs.AlongX && cs.A0 < prof.D / 2 - prof.Tf && cs.A1 > prof.D / 2);
            Assert.NotNull(MemberHoles.Validate(Catalog.AllProfiles.First(p => p.Shape == ShapeKind.L), 1000, new MemberHole { Face = 'S', X = 100, D = 10 }));
        }

        [Fact]
        public void Inverter_e_quebrar_levam_os_furos_junto()
        {
            string w = W(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, w, new Point3d(0, 0, 0), new Point3d(6000, 0, 0));
                Connections.SetHoles(db, tr, MemberGeo.Read(tr, id), new[] { new MemberHole { Face = 'A', X = 500, Y = 20, D = 18 }, new MemberHole { Face = 'S', X = 5000, Y = 30, D = 18 } }, true);
                Connections.FlipMember(db, tr, MemberGeo.Read(tr, id));
                var hs = MemberHoles.Parse(MemberGeo.Read(tr, id).Data.Holes);
                Assert.Contains(hs, h => h.Face == 'A' && Math.Abs(h.X - 5500) < 0.1 && Math.Abs(h.Y - 20) < 0.1);
                Assert.Contains(hs, h => h.Face == 'S' && Math.Abs(h.X - 1000) < 0.1 && Math.Abs(h.Y + 30) < 0.1);
                var nova = Connections.SplitMember(db, tr, MemberGeo.Read(tr, id), new Point3d(3000, 0, 0), 10);
                var a = MemberGeo.Read(tr, id); var b = MemberGeo.Read(tr, nova);
                Assert.Single(MemberHoles.Parse(a.Data.Holes)); Assert.Single(MemberHoles.Parse(b.Data.Holes));
                double xa = MemberHoles.Parse(a.Data.Holes)[0].X, xb = MemberHoles.Parse(b.Data.Holes)[0].X;
                // posição real no espaço continua a mesma: 1000 e 5500 a partir da ponta que agora é P1 (x = 6000 no desenho)
                Assert.Equal(5000, (a.P1 + a.Z * xa).X, 0); Assert.Equal(500, (b.P1 + b.Z * xb).X, 0);
                tr.Commit();
            }
        }

        [Fact]
        public void Espelhar_passa_a_peca_para_o_outro_lado_com_a_abertura_espelhada()
        {
            Apoio.Catalogo(); string ue = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.UE && p.D >= 150).Name; var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, ue, new Point3d(0, 1000, 3000), new Point3d(6000, 1500, 3500), Justify.Base, 15);
                var g = MemberGeo.Read(tr, id);
                Connections.SetHoles(db, tr, g, new[] { new MemberHole { Face = 'A', X = 400, Y = 0, D = 14 } }, true);
                g = MemberGeo.Read(tr, id);
                Point3d R(Point3d p) => new Point3d(p.X, -p.Y, p.Z); Vector3d Rv(Vector3d v) => new Vector3d(v.X, -v.Y, v.Z);
                var nid = Connections.MirrorMember(db, tr, g, new Point3d(0, 0, 0), new Point3d(1000, 0, 0), true);
                var h = MemberGeo.Read(tr, nid);
                Assert.True(h.P1.DistanceTo(R(g.P2)) < 0.01 && h.P2.DistanceTo(R(g.P1)) < 0.01);
                Assert.True(h.Y.DotProduct(Rv(g.Y)) > 0.99999, "a alma espelhada");
                Assert.True(h.X.DotProduct(Rv(g.X)) > 0.99999, "a abertura espelhada");
                Assert.Equal(g.Length, h.Length, 1);
                Assert.Equal(g.Length - 400, MemberHoles.Parse(h.Data.Holes).Single().X, 1);
                Assert.NotEqual(g.Data.Id, h.Data.Id);
                // espelhar duas vezes no mesmo plano volta ao lugar
                var volta = MemberGeo.Read(tr, Connections.MirrorMember(db, tr, h, new Point3d(0, 0, 0), new Point3d(1000, 0, 0), false));
                Assert.True(volta.P1.DistanceTo(g.P1) < 0.01 && volta.X.DotProduct(g.X) > 0.99999 && volta.Y.DotProduct(g.Y) > 0.99999);
                tr.Commit();
            }
            Assert.Equal(2, ModelReader.Snapshot(db).Members.Count);
        }

        [Fact]
        public void Chapa_por_contorno_tem_a_area_do_poligono_e_troca_a_espessura_na_edicao()
        {
            Apoio.Catalogo(); var db = new Database();
            var pts = new List<P2> { new P2(0, 0), new P2(300, 0), new P2(300, 100), new P2(100, 100), new P2(100, 250), new P2(0, 250) };   // L: 300×100 + 100×150
            var p = ConnectionDefs.DefaultsContourPlate(); p.Set("t", 8);
            string id = Connections.NewId(), id2 = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ck = Connections.ContourPlate(db, tr, new Point3d(1000, 2000, 500), Vector3d.XAxis, Vector3d.ZAxis, pts, p, id);
                Assert.DoesNotContain(ck, c => c.Level == CheckLevel.Erro);
                tr.Commit();
            }
            var pd = ModelReader.Snapshot(db).Parts.Single().Data;
            Assert.Equal(45000, pd.AreaMm2, 3); Assert.Equal(45000 * 8 * 7.85e-6, pd.WeightKg, 4);
            Assert.NotNull(PlateDxf.Parse(pd.Shape));
            var q = ConnParams.Parse(pd.Params); q.Set("t", 16);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                Assert.NotNull(Connections.RebuildFree27(db, tr, pd.ConnType, id, q, id2));
                tr.Commit();
            }
            var pd2 = ModelReader.Snapshot(db).Parts.Single().Data;
            Assert.Equal(16, pd2.Thickness, 6); Assert.Equal(45000, pd2.AreaMm2, 3); Assert.Equal(id2, pd2.ConnId);
        }

        [Fact]
        public void Viga_de_alma_variavel_sai_com_duas_mesas_e_alma_trapezoidal()
        {
            Apoio.Catalogo(); var db = new Database();
            var p = ConnectionDefs.DefaultsTaperBeam(); p.Set("h1", 600); p.Set("h2", 300); p.Set("bf", 200); p.Set("tf", 12.5); p.Set("tw", 6.3);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ck = Connections.TaperBeam(db, tr, new Point3d(0, 0, 5000), new Point3d(8000, 0, 5000), Vector3d.ZAxis, p, Connections.NewId());
                Assert.DoesNotContain(ck, c => c.Level == CheckLevel.Erro);
                tr.Commit();
            }
            var ps = ModelReader.Snapshot(db).Parts.Select(x => x.Data).ToList();
            Assert.Equal(3, ps.Count);
            var sup = ps.Single(x => x.Spec.StartsWith("Mesa superior")); var inf = ps.Single(x => x.Spec.StartsWith("Mesa inferior")); var alma = ps.Single(x => x.Spec.StartsWith("Alma"));
            Assert.Equal(200 * 8000.0, sup.AreaMm2, 0);
            Assert.Equal(200 * Math.Sqrt(8000.0 * 8000 + 300 * 300), inf.AreaMm2, 0);
            double tfv = 12.5 / Math.Cos(Math.Atan(300.0 / 8000));
            Assert.Equal((600 - 12.5 - tfv + 300 - 12.5 - tfv) / 2 * 8000, alma.AreaMm2, 0);
            Assert.Equal(6.3, alma.Thickness, 6);
            Assert.False(string.IsNullOrEmpty(sup.Params));

            // com aberturas
            var db2 = new Database(); var q = p.Clone(); q.Set("abert", true); q.Set("da", 150); q.Set("pa", 400); q.Set("e0", 400);
            Assert.Equal(19, ConnectionDefs.TaperOpenings(q, 8000).Count);          // 400, 800, ..., 7600
            using (var tr = db2.TransactionManager.StartTransaction())
            {
                var ck = Connections.TaperBeam(db2, tr, new Point3d(0, 0, 5000), new Point3d(8000, 0, 5000), Vector3d.ZAxis, q, Connections.NewId());
                Assert.Contains(ck, c => c.Level == CheckLevel.Atencao);
                tr.Commit();
            }
            var alma2 = ModelReader.Snapshot(db2).Parts.Select(x => x.Data).Single(x => x.Spec.StartsWith("Alma"));
            Assert.Equal(alma.AreaMm2 - 19 * Math.PI * 150 * 150 / 4, alma2.AreaMm2, 0);
            Assert.Contains("19 aberturas", alma2.Spec);

            // abertura que não cabe: nada é criado
            var db3 = new Database(); var r = q.Clone(); r.Set("da", 290);
            using (var tr = db3.TransactionManager.StartTransaction())
            {
                Assert.Contains(Connections.TaperBeam(db3, tr, new Point3d(0, 0, 0), new Point3d(8000, 0, 0), Vector3d.ZAxis, r, Connections.NewId()), c => c.Level == CheckLevel.Erro);
                tr.Commit();
            }
            Assert.Empty(ModelReader.Snapshot(db3).Parts);
        }

        [Fact]
        public void Emenda_de_T_usa_uma_tala_de_mesa_so()
        {
            Apoio.Catalogo(); var t = Catalog.Find("T 2\" x 1/4\""); var db = new Database();
            Assert.Equal(ConnectionDefs.Splice, Connections.SpliceTypeFor(t));
            Assert.Equal(ConnectionDefs.Splice, Connections.SpliceTypeFor(Catalog.Find(W())));
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = MemberGeo.Read(tr, Peca(db, tr, t.Name, new Point3d(0, 0, 0), new Point3d(1000, 0, 0)));
                var b = MemberGeo.Read(tr, Peca(db, tr, t.Name, new Point3d(1005, 0, 0), new Point3d(2000, 0, 0)));
                var p = Connections.SpliceDefaults(t); p.Set("mesas", true); p.Set("alma", false);
                Connections.SpliceAny(db, tr, ConnectionDefs.Splice, a, 2, b, p, Connections.NewId());
                tr.Commit();
            }
            Assert.Single(ModelReader.Snapshot(db).Parts.Where(x => x.Data.Spec.StartsWith("Tala de mesa")));
        }

        [Fact]
        public void O_resto_do_programa_aguenta_as_formas_novas()
        {
            Apoio.Catalogo(); var db = new Database();
            var l = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.L && p.D >= 50).Name;
            var nomes = new[] { "T 2\" x 1/4\"", "DOB Z 200x75x3", "DOB ZE 200x75x20x3", "DOB CA 100x80x25x2", "DOB L 100x50x3", "DOB U 150x60x3", "2CC " + l + " #8", "2CX " + l };
            using (var tr = db.TransactionManager.StartTransaction())
            {
                for (int i = 0; i < nomes.Length; i++)
                {
                    Assert.NotNull(Catalog.Find(nomes[i]));
                    Peca(db, tr, nomes[i], new Point3d(0, i * 1000, 3000), new Point3d(4000, i * 1000, 3000), i % 2 == 0 ? Justify.Topo : Justify.Centro, i * 10);
                }
                Connections.SetHoles(db, tr, MemberGeo.Read(tr, db.Model.First()), MemberHoles.Series('A', 200, -10, 8, 2, 50), false);
                tr.Commit();
            }
            var snap = ModelReader.Snapshot(db);
            Assert.Equal(nomes.Length, snap.Members.Count);
            Assert.All(snap.Members, m => Assert.True(m.Data.WeightKg > 0));
            Marks.Assign(snap.Members.Select(m => m.Data).ToList());
            Advice.Check(snap); Advice.Steps(snap);
            var plan = FabReports.Plan(snap, "Misto", 5, 0);
            Assert.Equal(nomes.Length, plan.Sum(g => g.Bars.Sum(b => b.Cuts.Count)));
            var files = FabReports.NcFiles(snap, out int nc, out _, out _);
            Assert.Equal(nomes.Length, nc);
            Assert.Single(files.Values.Where(v => v.Contains("BO\r\n")));
            Clash.Find(snap.Members.Select(Clash.BoxOf).ToList(), 2);
            Assert.Equal(5, FoldedReport.Rows(snap.Members.Select(m => m.Data)).Count);   // Z, ZE, cartola, L e U dobrados; T e compostos ficam de fora
            string csv = FoldedReport.Csv(FoldedReport.Rows(snap.Members.Select(m => m.Data)));
            Assert.Contains("DOB Z 200x75x3;3;", csv); Assert.Contains("344", csv);      // (200 − 3) + 2 × (75 − 1,5) = 344
            foreach (var m in snap.Members) { var p = Catalog.Find(m.Data.Profile); SectionGeometry.Props(p); SectionGeometry.PaintPerimeter(p); p.Summary(); Nc1.Code(p.Shape); }
        }
    }
}