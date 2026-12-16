using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Tests
{
    /// <summary>2.9: mover eixo, lista de chapas, filtro, listas por tokens, vigas secundárias, relatório da auditoria e IFC.</summary>
    public class Versao29Tests
    {
        static string W() { Apoio.Catalogo(); return Catalog.AllProfiles.First(p => p.Shape == ShapeKind.I && p.D >= 200 && p.Bf >= 130).Name; }
        static AxisGrid Malha() => new AxisGrid
        {
            AxesX = new List<GridAxis> { new GridAxis { Label = "1", Position = 0 }, new GridAxis { Label = "2", Position = 6000 }, new GridAxis { Label = "3", Position = 12000 } },
            AxesY = new List<GridAxis> { new GridAxis { Label = "A", Position = 0 }, new GridAxis { Label = "B", Position = 8000 } }
        };

        [Fact]
        public void Mover_eixo_recusa_passar_do_vizinho_e_acha_as_pontas_sobre_ele()
        {
            var g = Malha();
            Assert.Null(AxisMove.Check(g, "2", 500));
            Assert.NotNull(AxisMove.Check(g, "2", 6000));      // encosta no 3
            Assert.NotNull(AxisMove.Check(g, "9", 100));
            var ms = new List<MemberSnap>
            {
                new MemberSnap { Handle = "P", X1 = 6000, Y1 = 0, Z1 = 0, X2 = 6000, Y2 = 0, Z2 = 4000, Data = new MemberData() },   // pilar no eixo 2
                new MemberSnap { Handle = "V", X1 = 0, Y1 = 0, Z1 = 4000, X2 = 6000, Y2 = 0, Z2 = 4000, Data = new MemberData() },   // viga 1→2
                new MemberSnap { Handle = "X", X1 = 0, Y1 = 0, Z1 = 0, X2 = 0, Y2 = 0, Z2 = 4000, Data = new MemberData() }
            };
            var ends = AxisMove.Ends(g, "2", ms);
            Assert.Equal(2, ends.Count);
            Assert.True(ends.Single(e => e.Handle == "P").End1 && ends.Single(e => e.Handle == "P").End2);
            var v = ends.Single(e => e.Handle == "V"); Assert.False(v.End1); Assert.True(v.End2);
            AxisMove.Apply(g, "2", 500); Assert.Equal(6500, g.AxesX[1].Position);
        }

        [Fact]
        public void Mover_eixo_no_modelo_leva_o_pilar_inteiro_e_estica_a_viga()
        {
            string w = W();
            var snap = Apoio.Rodar((db, tr) =>
            {
                var md = new MemberData { Kind = MemberKind.Pilar, Profile = w, Material = "ASTM A572 Gr.50" };
                MemberFactory.Create(db, tr, md, new Point3d(6000, 0, 0), new Point3d(6000, 0, 4000));
                MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = w, Material = "ASTM A572 Gr.50" }, new Point3d(0, 0, 4000), new Point3d(6000, 0, 4000));
            });
            // segunda passada: aplica o movimento no mesmo tipo de modelo
            ModelSnapshot depois = null;
            depois = Apoio.Rodar((db, tr) =>
            {
                var a = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Pilar, Profile = w, Material = "ASTM A572 Gr.50" }, new Point3d(6000, 0, 0), new Point3d(6000, 0, 4000));
                var b = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = w, Material = "ASTM A572 Gr.50" }, new Point3d(0, 0, 4000), new Point3d(6000, 0, 4000));
                var ms = new[] { a, b }.Select(id => { var g = MemberGeo.Read(tr, id); return new MemberSnap { Handle = g.Handle, Data = g.Data, X1 = g.P1.X, Y1 = g.P1.Y, Z1 = g.P1.Z, X2 = g.P2.X, Y2 = g.P2.Y, Z2 = g.P2.Z }; }).ToList();
                Assert.Equal(2, Macros29.MoveEnds(db, tr, AxisMove.Ends(Malha(), "2", ms), new Vector3d(500, 0, 0)));
            });
            Assert.Equal(2, snap.Members.Count);
            var pilar = depois.Members.Single(m => m.Data.Kind == MemberKind.Pilar); var viga = depois.Members.Single(m => m.Data.Kind == MemberKind.Viga);
            Assert.Equal(6500, pilar.X1, 3); Assert.Equal(6500, pilar.X2, 3); Assert.Equal(4000, pilar.Data.Length, 3);
            Assert.Equal(6500, Math.Max(viga.X1, viga.X2), 3); Assert.Equal(6500, viga.Data.Length, 3);
        }

        [Fact]
        public void Lista_de_chapas_junta_as_iguais_e_soma_area_e_peso()
        {
            var parts = new List<PartData>
            {
                new PartData { Kind = PartKind.Chapa, Spec = "CH 16 x 300 x 400", Thickness = 16, Material = "A36", AreaMm2 = 120000, WeightKg = 15 },
                new PartData { Kind = PartKind.Chapa, Spec = "CH 16 x 300 x 400", Thickness = 16, Material = "A36", AreaMm2 = 120000, WeightKg = 15 },
                new PartData { Kind = PartKind.Chapa, Spec = "CH 8 x 100 x 100", Thickness = 8, Material = "A36", AreaMm2 = 10000, WeightKg = 0.6 },
                new PartData { Kind = PartKind.Parafuso, Spec = "A325" }
            };
            var rows = PlateList.Build(parts);
            Assert.Equal(2, rows.Count); Assert.Equal(8, rows[0].Thickness);
            Assert.Equal(2, rows[1].Count); Assert.Equal(0.24, rows[1].AreaM2, 6); Assert.Equal(30, rows[1].Kg, 6);
            Assert.Contains("TOTAL;;;3;0,250;30,6", PlateList.Csv(parts));
        }

        [Fact]
        public void Filtro_casa_por_contem_prefixo_e_sufixo_sem_diferenciar_maiusculas()
        {
            var m = new MemberData { Profile = "W200x35,9", Material = "ASTM A572 Gr.50", Mark = "V12" };
            Assert.True(ModelFilter.Match(m, "Perfil", "w200"));
            Assert.True(ModelFilter.Match(m, "Perfil", "W2*")); Assert.False(ModelFilter.Match(m, "Perfil", "200*"));
            Assert.True(ModelFilter.Match(m, "Perfil", "*35,9")); Assert.True(ModelFilter.Match(m, "Marca", "v12"));
            Assert.False(ModelFilter.Match(m, "Material", "A36")); Assert.False(ModelFilter.Match(m, "Marca", ""));
        }

        [Fact]
        public void Lista_por_tokens_respeita_a_ordem_avisa_token_errado_e_fecha_o_total()
        {
            string w = W();
            var rows = MarkList.Build(new List<MemberData>
            {
                new MemberData { Kind = MemberKind.Viga, Profile = w, Material = "ASTM A572 Gr.50", Length = 6000 },
                new MemberData { Kind = MemberKind.Viga, Profile = w, Material = "ASTM A572 Gr.50", Length = 6000 },
                new MemberData { Kind = MemberKind.Viga, Profile = w, Material = "ASTM A572 Gr.50", Length = 3000 }
            });
            var cols = TokenList.Parse("{QTD}; perfil, xyz MARCA", out var ruins);
            Assert.Equal(new[] { "QTD", "PERFIL", "MARCA" }, cols); Assert.Equal(new[] { "XYZ" }, ruins);
            string csv = TokenList.Csv(rows, "QTD;PERFIL;KG_TOTAL", "LISTA");
            var linhas = csv.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal("Quantidade;Perfil;Peso total (kg)", linhas[1]);
            Assert.StartsWith("3;;", linhas.Last());
            double kg = Catalog.Find(w).KgM * 15;
            Assert.EndsWith(kg.ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")), linhas.Last());
        }

        [Fact]
        public void Vigas_secundarias_saem_igualmente_espacadas_no_trecho_comum_dos_apoios()
        {
            string w = W();
            Assert.Equal(new[] { 0.25, 0.5, 0.75 }, Secondary.Fractions(3));
            Assert.Equal(3, Secondary.CountFor(8000, 2000)); Assert.Equal(0, Secondary.CountFor(1500, 2000)); Assert.Equal(4, Secondary.CountFor(8001, 2000));
            var snap = Apoio.Rodar((db, tr) =>
            {
                var a = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = w, Material = "ASTM A572 Gr.50" }, new Point3d(0, 0, 4000), new Point3d(8000, 0, 4000));
                var b = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = w, Material = "ASTM A572 Gr.50" }, new Point3d(8000, 5000, 4000), new Point3d(2000, 5000, 4000));
                var ids = Macros29.SecondaryBeams(db, tr, MemberGeo.Read(tr, a), MemberGeo.Read(tr, b), Secondary.Fractions(2), w, "ASTM A572 Gr.50", "");
                Assert.Equal(2, ids.Count);
                var c = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = w, Material = "ASTM A572 Gr.50" }, new Point3d(0, 9000, 4000), new Point3d(0, 15000, 4000));
                Assert.Empty(Macros29.SecondaryBeams(db, tr, MemberGeo.Read(tr, a), MemberGeo.Read(tr, c), Secondary.Fractions(2), w, "ASTM A572 Gr.50", ""));   // não paralelas
            });
            var novas = snap.Members.Where(m => Math.Abs(m.Data.Length - 5000) < 1).OrderBy(m => m.X1).ToList();
            Assert.Equal(2, novas.Count);
            Assert.Equal(4000, novas[0].X1, 3); Assert.Equal(6000, novas[1].X1, 3);      // trecho comum 2000..8000, em terços
            Assert.All(novas, m => Assert.Equal(m.X1, m.X2, 3));
        }

        [Fact]
        public void Relatorio_da_auditoria_conta_erros_atencoes_e_ignorados()
        {
            var csv = AuditReport.Csv(new[]
            {
                new AuditIssue { Category = "Geometria", Title = "Barra duplicada; teste", Severity = Severity.Erro },
                new AuditIssue { Category = "Ligações", Title = "Sem ligação", Severity = Severity.Atencao },
                new AuditIssue { Category = "Ligações", Title = "Outra", Severity = Severity.Atencao, Ignored = true }
            });
            Assert.Contains("Erros;1", csv); Assert.Contains("Atenções;1", csv); Assert.Contains("Ignorados;1", csv);
            Assert.Contains("Barra duplicada, teste", csv);
        }

        [Fact]
        public void Ifc_tem_uma_entidade_por_peca_com_o_eixo_certo_e_identificador_valido()
        {
            string w = W();
            var snap = Apoio.Rodar((db, tr) =>
            {
                MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Pilar, Profile = w, Material = "ASTM A572 Gr.50", Mark = "P1" }, new Point3d(0, 0, 0), new Point3d(0, 0, 4000));
                MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = w, Material = "ASTM A572 Gr.50", Mark = "V1" }, new Point3d(0, 0, 4000), new Point3d(6000, 0, 4000));
                MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Barra, Profile = "TQ 100x100x3,00", Material = "ASTM A36" }, new Point3d(0, 0, 0), new Point3d(6000, 0, 4000));
            });
            snap.Members.Add(new MemberSnap { Handle = "ZZ", Data = new MemberData { Kind = MemberKind.Barra, Profile = "NAO EXISTE 123" }, X2 = 3000 });   // perfil fora do catálogo: fica de fora
            snap.Project.Info.Obra = "Galpão de teste";
            string ifc = IfcWriter.Write(snap, "teste.ifc", new DateTime(2026, 12, 16), out int n, out int fora);
            Assert.Equal(snap.Members.Count(m => Catalog.Find(m.Data.Profile) != null), n); Assert.Equal(snap.Members.Count - n, fora);
            Assert.Equal(1, ifc.Split(new[] { "IFCCOLUMN(" }, StringSplitOptions.None).Length - 1);
            Assert.Equal(1, ifc.Split(new[] { "IFCBEAM(" }, StringSplitOptions.None).Length - 1);
            Assert.Contains("Galp\\X2\\00E3\\X0\\o de teste", ifc);
            Assert.Equal(22, IfcWriter.Guid22("0123456789abcdef0123456789abcdef").Length);
            IfcWriter.Axes(snap.Members.Single(m => m.Data.Kind == MemberKind.Viga), out var x, out var z);
            Assert.Equal(1, z[0], 6); Assert.Equal(0, x[0], 6); Assert.Equal(1, Math.Abs(x[1]), 6);
            string saida = Environment.GetEnvironmentVariable("HN_IFC_SAIDA");
            if (!string.IsNullOrEmpty(saida)) File.WriteAllText(saida, ifc);
        }
    }
}
