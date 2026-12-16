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
    /// <summary>Copiar e propagar ligações: achar os nós iguais ao de origem e repetir a ligação com os mesmos parâmetros.</summary>
    public class PropagarTests
    {
        const string Col = "W200x35,9", Viga = "W250x25,3";

        static ObjectId Peca(Database db, Transaction tr, MemberKind k, string perfil, string role, Point3d a, Point3d b) =>
            MemberFactory.Create(db, tr, new MemberData { Kind = k, Profile = perfil, Role = role, Material = "ASTM A572 Gr.50" }, a, b);

        /// <summary>Pórticos: n filas de 2 pilares (vão 6 m) com uma viga no topo; um pilar de outro perfil no fim.</summary>
        static Database Porticos(int n, out List<ObjectId> pilares, out List<ObjectId> vigas)
        {
            Apoio.Catalogo();
            var db = new Database(); pilares = new List<ObjectId>(); vigas = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                for (int i = 0; i < n; i++)
                {
                    double x = i * 5000;
                    pilares.Add(Peca(db, tr, MemberKind.Pilar, Col, Roles.Pilar, new Point3d(x, 0, 0), new Point3d(x, 0, 4000)));
                    pilares.Add(Peca(db, tr, MemberKind.Pilar, Col, Roles.Pilar, new Point3d(x, 6000, 0), new Point3d(x, 6000, 4000)));
                    vigas.Add(Peca(db, tr, MemberKind.Viga, Viga, Roles.Viga, new Point3d(x, 0, 3800), new Point3d(x, 6000, 3800)));
                }
                Peca(db, tr, MemberKind.Pilar, "W250x32,7", Roles.Pilar, new Point3d(n * 5000, 0, 0), new Point3d(n * 5000, 0, 4000));
                tr.Commit();
            }
            return db;
        }

        static List<PartData> Principais(Database db, Transaction tr, string type) =>
            DwgStore.ModelSpace(db, tr).Cast<ObjectId>().Select(id => tr.GetObject(id, OpenMode.ForRead) as BlockReference).Where(b => b != null)
                .Select(b => DwgStore.ReadPart(b, tr)).Where(q => q != null && q.ConnType == type && q.Params.Length > 3 && q.Hosts.Length > 0).ToList();

        [Fact]
        public void Placa_de_base_propaga_para_os_pilares_iguais_e_so_para_eles()
        {
            var db = Porticos(3, out var pil, out _);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var c0 = MemberGeo.Read(tr, pil[0]);
                var p = ConnectionDefs.DefaultsBasePlate(c0.Profile); p.Set("B", 320);
                string id = Connections.NewId();
                Connections.BasePlate(db, tr, c0, p, id);
                var src = ConnCopy.Read(db, tr, id);
                Assert.Equal(ConnCopy.Mode.Single, src.Mode);
                var alvos = ConnCopy.FindEqual(db, tr, src);
                Assert.Equal(5, alvos.Count);                               // os outros 5 pilares W200; o W250 fica de fora
                Assert.DoesNotContain(alvos, t => t.A.Handle == c0.Handle);
                Assert.All(alvos, t => Assert.Equal(Col, t.A.Profile.Name));
                int n = ConnCopy.ApplyAll(db, tr, src, alvos, out var pior, out int comErro);
                Assert.Equal(5, n);
                var todas = Principais(db, tr, ConnectionDefs.BasePlate);
                Assert.Equal(6, todas.Count);
                Assert.Equal(6, todas.Select(q => q.Hosts).Distinct().Count());   // uma por pilar
                Assert.All(todas, q => Assert.Equal(320, ConnParams.Parse(q.Params).Num("B")));
                Assert.Equal(6, todas.Select(q => q.ConnId).Distinct().Count());
                // propagar de novo não acha mais nada (não duplica)
                Assert.Empty(ConnCopy.FindEqual(db, tr, src));
                tr.Commit();
            }
        }

        [Fact]
        public void Consolo_nao_e_propagado_para_ponta_que_ja_tem_chapa_de_topo()
        {
            // T-24: a ponta da viga que já tem outra ligação viga × pilar ficava com duas ligações
            var db = Porticos(3, out var pil, out var vig);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                MemberGeo V(int i) => MemberGeo.Read(tr, vig[i]); MemberGeo P(int i) => MemberGeo.Read(tr, pil[i]);
                string id = Connections.NewId();
                Connections.Bracket(db, tr, V(0), 1, P(0), ConnectionDefs.DefaultsBracket(V(0).Profile), id);
                var src = ConnCopy.Read(db, tr, id);
                int antes = ConnCopy.FindEqual(db, tr, src).Count;
                Assert.True(antes >= 2);
                // chapa de topo na ponta 1 da segunda viga
                Connections.EndPlate(db, tr, V(1), 1, ConnectionDefs.DefaultsEndPlate(V(1).Profile, P(2).Profile, false, false), Connections.NewId(), P(2));
                var depois = ConnCopy.FindEqual(db, tr, ConnCopy.Read(db, tr, id));
                Assert.Equal(antes - 1, depois.Count);
                Assert.DoesNotContain(depois, t => t.A.Handle == V(1).Handle && t.End == 1);
                tr.Commit();
            }
        }

        [Fact]
        public void Propagar_respeita_a_selecao()
        {
            var db = Porticos(3, out var pil, out _);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var c0 = MemberGeo.Read(tr, pil[0]);
                string id = Connections.NewId();
                Connections.BasePlate(db, tr, c0, ConnectionDefs.DefaultsBasePlate(c0.Profile), id);
                var escopo = new HashSet<string> { MemberGeo.Read(tr, pil[2]).Handle, MemberGeo.Read(tr, pil[3]).Handle, c0.Handle };
                var alvos = ConnCopy.FindEqual(db, tr, ConnCopy.Read(db, tr, id), escopo);
                Assert.Equal(2, alvos.Count);
            }
        }

        [Fact]
        public void Viga_pilar_propaga_para_as_outras_pontas_iguais()
        {
            var db = Porticos(3, out var pil, out var vig);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v0 = MemberGeo.Read(tr, vig[0]); var c0 = MemberGeo.Read(tr, pil[0]);
                var p = ConnectionDefs.DefaultsEndPlate(v0.Profile, c0.Profile, false, true);
                string id = Connections.NewId();
                Connections.EndPlate(db, tr, v0, 1, p, id, c0);
                var src = ConnCopy.Read(db, tr, id);
                Assert.Equal(ConnCopy.Mode.End, src.Mode);
                Assert.Equal(1, src.End);
                var alvos = ConnCopy.FindEqual(db, tr, src);
                Assert.Equal(5, alvos.Count);                               // a outra ponta desta viga + 2 pontas das outras duas
                Assert.Contains(alvos, t => t.A.Handle == v0.Handle && t.End == 2);
                int n = ConnCopy.ApplyAll(db, tr, src, alvos, out _, out _);
                Assert.Equal(5, n);
                var todas = Principais(db, tr, ConnectionDefs.EndPlate);
                Assert.Equal(6, todas.Count);
                // cada viga ficou com uma ligação em cada ponta, cada uma no pilar daquela ponta
                foreach (var g in todas.GroupBy(q => q.Hosts.Split(',')[0]))
                {
                    Assert.Equal(2, g.Count());
                    Assert.Equal(new[] { 1, 2 }, g.Select(q => ConnParams.Parse(q.Params).Int("_ponta")).OrderBy(x => x).ToArray());
                    Assert.Equal(2, g.Select(q => q.Hosts.Split(',')[1]).Distinct().Count());
                }
                // as vigas foram ajustadas até a face dos pilares nas duas pontas: todas com o mesmo comprimento
                var comp = vig.Select(v => MemberGeo.Read(tr, v).Length).ToList();
                Assert.True(comp.Max() - comp.Min() < 0.5, "vigas com comprimentos diferentes: " + string.Join(" / ", comp));
                Assert.True(comp[0] < 6000);
                Assert.Empty(ConnCopy.FindEqual(db, tr, src));
                tr.Commit();
            }
        }

        [Fact]
        public void Ligacao_que_depende_de_ponto_clicado_nao_propaga_e_diz_por_que()
        {
            var db = Porticos(1, out _, out var vig);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v0 = MemberGeo.Read(tr, vig[0]);
                string id = Connections.NewId();
                Connections.Stiffener(db, tr, v0, 1500, ConnectionDefs.DefaultsStiffener(v0.Profile), id);
                var src = ConnCopy.Read(db, tr, id);
                Assert.Equal(ConnCopy.Mode.Unsupported, src.Mode);
                Assert.Contains("pontos clicados", src.Why);
                Assert.Empty(ConnCopy.FindEqual(db, tr, src));
            }
        }
    }
}
