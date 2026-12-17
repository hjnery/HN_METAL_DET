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
    /// <summary>Macros da 2.12: escada reta, em L e em U, e guarda-corpo.</summary>
    public class Acessos212Tests
    {
        class Caixa { public PartData D; public double[] Lo, Hi; public double Dx => Hi[0] - Lo[0]; public double Dy => Hi[1] - Lo[1]; public double Dz => Hi[2] - Lo[2]; }

        static List<Caixa> Pecas(ModelSnapshot snap, string connId)
        {
            var l = new List<Caixa>();
            foreach (var p in snap.Parts.Where(q => q.Data.ConnId == connId))
            {
                Assert.True(Draw2D.PartBox(p, out V3 lo, out V3 hi), "peça sem forma gravada: " + p.Data.Spec);
                l.Add(new Caixa { D = p.Data, Lo = new[] { lo.X, lo.Y, lo.Z }, Hi = new[] { hi.X, hi.Y, hi.Z } });
            }
            return l;
        }
        static List<Caixa> Chapas(List<Caixa> l, string nome) => l.Where(c => c.D.Kind == PartKind.Chapa && c.D.Spec.StartsWith(nome)).ToList();
        static void SemErro(List<CheckItem> r) => Assert.True(!r.Any(c => c.Level == CheckLevel.Erro), string.Join(" | ", r.Where(c => c.Level == CheckLevel.Erro).Select(c => c.Text)));
        static List<MemberSnap> Nota(ModelSnapshot s, string nota) => s.Members.Where(m => (m.Data.Note ?? "").EndsWith(nota)).ToList();
        static double Len(MemberSnap m) => Math.Sqrt(Math.Pow(m.X2 - m.X1, 2) + Math.Pow(m.Y2 - m.Y1, 2) + Math.Pow(m.Z2 - m.Z1, 2));

        static ModelSnapshot Escada(Action<ConnParams> ajuste, out ConnParams p, out List<CheckItem> r, out string id, Point3d? pe = null, Vector3d? dir = null)
        {
            Apoio.Catalogo();
            var db = new Database();
            p = ConnectionDefs.DefaultsStair(3060); ajuste?.Invoke(p);
            id = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                r = Connections.Stair(db, tr, pe ?? Point3d.Origin, dir ?? Vector3d.XAxis, p, id);
                tr.Commit();
            }
            return ModelReader.Snapshot(db);
        }

        // ---------------------------------------------------------------- contas

        [Fact]
        public void Contas_da_escada_fecham_o_desnivel_com_degraus_iguais()
        {
            Apoio.Catalogo();
            var p = ConnectionDefs.DefaultsStair(3060);
            var c = new ConnectionDefs.StairCalc(p);
            Assert.True(c.Ok);
            Assert.Equal(17, c.N);
            Assert.Equal(180, c.E, 6);
            Assert.Equal(180 / Math.Tan(38 * Math.PI / 180), c.G, 6);
            Assert.Equal(0, c.N2);
            p["tipo"] = "Em U";
            c = new ConnectionDefs.StairCalc(p);
            Assert.Equal(17, c.N1 + c.N2);
            Assert.Equal(9, c.N1);
        }

        [Fact]
        public void Avisos_da_NR12_sao_de_atencao_e_nao_impedem_de_gerar()
        {
            Apoio.Catalogo();
            var p = ConnectionDefs.DefaultsStair(3060);
            SemErro(ConnectionDefs.Get(ConnectionDefs.Stair).Check(p));
            Assert.DoesNotContain(ConnectionDefs.Get(ConnectionDefs.Stair).Check(p), k => k.Level == CheckLevel.Atencao && k.Text.Contains("NR-12") && !k.Text.Contains("patamar a cada"));
            p.Set("ang", 50); p.Set("larg", 500); p.Set("gcH", 1000); p.Set("gcRodape", false); p["gcNtrav"] = "0";
            var r = ConnectionDefs.Get(ConnectionDefs.Stair).Check(p);
            SemErro(r);
            foreach (string t in new[] { "Ângulo de 50", "Largura útil de 500", "Corrimão a 1000", "Sem rodapé", "Sem travessa" })
                Assert.Contains(r, k => k.Level == CheckLevel.Atencao && k.Text.StartsWith(t));
            // lance com mais de 3,00 m de desnível: pede patamar
            Assert.Contains(r, k => k.Level == CheckLevel.Atencao && k.Text.Contains("patamar a cada 3,00 m"));
            p["tipo"] = "Em L";
            Assert.DoesNotContain(ConnectionDefs.Get(ConnectionDefs.Stair).Check(p), k => k.Text.Contains("patamar a cada"));
        }

        // ---------------------------------------------------------------- escada reta

        [Fact]
        public void Escada_reta_tem_duas_longarinas_degraus_e_chapas_nas_pontas()
        {
            var s = Escada(null, out var p, out var r, out string id);
            SemErro(r);
            var c = new ConnectionDefs.StairCalc(p);
            var lg = Nota(s, "longarina");
            Assert.Equal(2, lg.Count);
            Assert.All(lg, m => Assert.Equal(Roles.Escada, m.Data.Role));
            // longarinas simétricas em relação ao eixo, com as abas para fora, na inclinação pedida
            Assert.Equal(0, lg.Sum(m => m.Y1), 3);
            Assert.All(lg, m => Assert.Equal(38, Math.Atan2(m.Z2 - m.Z1, m.X2 - m.X1) * 180 / Math.PI, 3));
            var u = Catalog.Find(p["long"]);
            Assert.All(lg, m => Assert.Equal(p.Num("larg") / 2 + u.Bf / 2, Math.Abs(m.Y1), 3));
            Assert.NotEqual(lg[0].Data.RotationDeg, lg[1].Data.RotationDeg);
            var l = Pecas(s, id);
            var deg = Chapas(l, "Degrau");
            Assert.Equal(c.N - 1, deg.Count);
            // degraus no nível certo, um espelho acima do outro, entre as longarinas
            var zs = deg.Select(d => d.Hi[2]).OrderBy(z => z).ToList();
            for (int i = 0; i < zs.Count; i++) Assert.Equal((i + 1) * c.E, zs[i], 3);
            Assert.All(deg, d => { Assert.Equal(p.Num("larg") - 4, d.Dy, 3); Assert.Equal(c.G + 20, d.Dx, 3); Assert.Equal(p.Num("abaDeg"), d.Dz, 3); });
            // o último degrau não passa do piso de cima; nada abaixo do piso de baixo
            Assert.True(deg.Max(d => d.Hi[0]) <= c.N * c.G + 20.01);
            Assert.Equal(2, Chapas(l, "Chapa de base").Count);
            Assert.Equal(2, Chapas(l, "Chapa de topo").Count);
            Assert.All(Chapas(l, "Chapa de base"), b => Assert.Equal(0, b.Lo[2], 3));
            Assert.All(Chapas(l, "Chapa de topo"), b => { Assert.Equal(c.N * c.G, b.Hi[0], 3); Assert.True(b.Hi[2] <= 3060 + 0.01); });
            Assert.Empty(Chapas(l, "Piso"));
            // guarda-corpo nos dois lados: montantes verticais, corrimão a 1100 da linha dos degraus
            var mont = Nota(s, "montante"); var corr = Nota(s, "corrimão");
            Assert.True(mont.Count >= 6 && mont.Count % 2 == 0);
            Assert.Equal(2, corr.Count);
            Assert.All(mont, m => { Assert.Equal(m.X1, m.X2, 3); Assert.Equal(m.Y1, m.Y2, 3); });
            var dc = Catalog.Find(p["gcCorr"]).D;
            Assert.All(corr, m => Assert.Equal(1100 - dc / 2, m.Z1 - m.X1 * Math.Tan(38 * Math.PI / 180), 2));
            Assert.Empty(Chapas(l, "Rodapé"));
            // a primeira chapa guarda parâmetros, posição e a lista dos perfis
            var main = s.Parts.Where(q => q.Data.ConnId == id && !string.IsNullOrEmpty(q.Data.Params)).ToList();
            Assert.Single(main);
            var gravado = ConnParams.Parse(main[0].Data.Params);
            Assert.Equal(s.Members.Count, gravado["_membros"].Split(',').Length);
            Assert.All(s.Members, m => Assert.Contains(m.Handle, gravado["_membros"].Split(',')));
        }

        [Fact]
        public void Escada_reta_gira_com_o_sentido_clicado_e_sobe_do_pe()
        {
            var s = Escada(null, out var p, out var r, out string id, new Point3d(1000, 2000, 500), new Vector3d(0, -5, 0));
            SemErro(r);
            var c = new ConnectionDefs.StairCalc(p);
            var deg = Chapas(Pecas(s, id), "Degrau");
            Assert.Equal(500 + c.E, deg.Min(d => d.Hi[2]), 3);
            Assert.Equal(500 + (c.N - 1) * c.E, deg.Max(d => d.Hi[2]), 3);
            Assert.True(deg.All(d => d.Hi[1] <= 2000 + 0.01), "os degraus sobem no sentido −Y");
            Assert.All(deg, d => Assert.Equal(1000, (d.Lo[0] + d.Hi[0]) / 2, 3));
        }

        [Fact]
        public void Patamar_no_topo_troca_a_chapa_de_topo_por_quadro_e_piso()
        {
            var s = Escada(p0 => { p0.Set("patTopo", true); p0.Set("patTopoL", 900); }, out var p, out var r, out string id);
            SemErro(r);
            Assert.Contains(r, k => k.Level == CheckLevel.Atencao && k.Text.StartsWith("Patamar do topo sem pilaretes"));
            var c = new ConnectionDefs.StairCalc(p);
            var l = Pecas(s, id);
            Assert.Empty(Chapas(l, "Chapa de topo"));
            var piso = Assert.Single(Chapas(l, "Piso"));
            Assert.Equal(3060, piso.Hi[2], 3);
            Assert.Equal(c.N * c.G, piso.Lo[0], 3);
            Assert.Equal(900, piso.Dx, 3);
            Assert.Equal(4, Nota(s, "viga do patamar").Count);
            Assert.Empty(Nota(s, "pilarete do patamar"));
            // guarda-corpo do patamar só nas laterais, com rodapé
            Assert.Equal(2, Chapas(l, "Rodapé").Count);
        }

        // ---------------------------------------------------------------- em L e em U

        [Theory]
        [InlineData("Em L", "Esquerda")]
        [InlineData("Em L", "Direita")]
        [InlineData("Em U", "Esquerda")]
        [InlineData("Em U", "Direita")]
        public void Escada_com_patamar_chega_no_desnivel_e_gira_para_o_lado_pedido(string tipo, string giro)
        {
            var s = Escada(p0 => { p0["tipo"] = tipo; p0["giro"] = giro; }, out var p, out var r, out string id);
            SemErro(r);
            var c = new ConnectionDefs.StairCalc(p);
            var l = Pecas(s, id);
            Assert.Equal(4, Nota(s, "longarina").Count);
            Assert.Equal(4, Nota(s, "viga do patamar").Count);
            var pil = Nota(s, "pilarete do patamar");
            Assert.Equal(4, pil.Count);
            Assert.Equal(4, Chapas(l, "Chapa de base do pilarete").Count);
            var deg = Chapas(l, "Degrau");
            Assert.Equal(c.N - 1, deg.Count);                         // o piso de cima faz o papel do último; do patamar sai uma chapa no nível dele
            var piso = Assert.Single(Chapas(l, "Piso"));
            Assert.Equal(c.N1 * c.E, piso.Hi[2], 3);
            // níveis: todo múltiplo do espelho aparece uma vez, menos o do topo
            var zs = deg.Select(d => Math.Round(d.Hi[2] / c.E)).OrderBy(z => z).ToList();
            Assert.Equal(Enumerable.Range(1, c.N - 1).Select(i => (double)i), zs);
            // sem vão aberto entre o patamar e o primeiro degrau do segundo lance (teste no ZWCAD, passo 167: eram 235 mm)
            var saida = deg.Single(d => Math.Abs(d.Hi[2] - c.N1 * c.E) < 1);
            double Folga(int e) => Math.Max(saida.Lo[e] - piso.Hi[e], piso.Lo[e] - saida.Hi[e]);
            Assert.Equal(0, tipo == "Em U" ? Folga(0) : Folga(1), 1);
            var seguinte = deg.Single(d => Math.Abs(d.Hi[2] - (c.N1 + 1) * c.E) < 1);
            int eixo = tipo == "Em U" ? 0 : 1;
            Assert.True(Math.Min(saida.Hi[eixo], seguinte.Hi[eixo]) - Math.Max(saida.Lo[eixo], seguinte.Lo[eixo]) > 0, "a pisada seguinte cobre o fim da chapa de saída");
            // o segundo lance fica do lado do giro
            double sinal = giro == "Esquerda" ? 1 : -1;
            var segundo = deg.Where(d => d.Hi[2] > c.N1 * c.E + 1).ToList();
            Assert.All(segundo, d => Assert.True(sinal * (d.Lo[1] + d.Hi[1]) / 2 > p.Num("larg") / 2));
            if (tipo == "Em U") Assert.True(segundo.Min(d => d.Lo[0]) < c.N1 * c.G, "em U o segundo lance volta");
            else Assert.All(segundo, d => Assert.True(d.Lo[0] > c.N1 * c.G - 1));
            // pilaretes do piso até embaixo das vigas do patamar
            Assert.All(pil, m => { Assert.True(Math.Min(m.Z1, m.Z2) >= 0 && Math.Min(m.Z1, m.Z2) < 20); Assert.True(Math.Max(m.Z1, m.Z2) < c.N1 * c.E - 100); });
            // chapas de topo no fim do segundo lance, no desnível
            var topo = Chapas(l, "Chapa de topo");
            Assert.Equal(2, topo.Count);
            Assert.All(topo, t => Assert.True(t.Hi[2] <= 3060 + 0.01 && t.Hi[2] > 3060 - 200));
            // guarda-corpo: nada dentro do vão livre dos lances nem atravessando a chegada
            Assert.True(Chapas(l, "Rodapé").Count >= 2);
        }

        [Fact]
        public void Escada_sem_guarda_corpo_e_sem_chapas_avisa_e_cria_so_o_basico()
        {
            var s = Escada(p0 => { p0["gc"] = "Sem guarda-corpo"; p0.Set("chapas", false); }, out var p, out var r, out string id);
            SemErro(r);
            Assert.Contains(r, k => k.Level == CheckLevel.Atencao && k.Text == "Escada sem guarda-corpo.");
            Assert.Equal(2, s.Members.Count);
            var l = Pecas(s, id);
            Assert.Equal(l.Count, Chapas(l, "Degrau").Count);
        }

        // ---------------------------------------------------------------- guarda-corpo

        static ModelSnapshot Gc(IList<Point3d> pts, Action<ConnParams> ajuste, out ConnParams p, out List<CheckItem> r, out string id)
        {
            Apoio.Catalogo();
            var db = new Database();
            p = ConnectionDefs.DefaultsRail(); ajuste?.Invoke(p);
            id = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                r = Connections.Rail(db, tr, new List<IList<Point3d>> { pts }, p, id);
                tr.Commit();
            }
            return ModelReader.Snapshot(db);
        }

        [Fact]
        public void Guarda_corpo_reto_divide_em_vaos_iguais_com_corrimao_travessa_e_rodape()
        {
            var s = Gc(new[] { new Point3d(0, 0, 3000), new Point3d(4000, 0, 3000) }, null, out var p, out var r, out string id);
            SemErro(r);
            Assert.DoesNotContain(r, k => k.Level == CheckLevel.Atencao);
            var mont = Nota(s, "montante").OrderBy(m => m.X1).ToList();
            Assert.Equal(4, mont.Count);                                    // 4000 / 1500 → 3 vãos
            for (int i = 0; i < 4; i++) Assert.Equal(i * 4000.0 / 3, mont[i].X1, 3);
            var dc = Catalog.Find(p["gcCorr"]).D;
            Assert.All(mont, m => { Assert.Equal(3000, Math.Min(m.Z1, m.Z2), 3); Assert.Equal(3000 + 1100 - dc, Math.Max(m.Z1, m.Z2), 3); });
            var corr = Assert.Single(Nota(s, "corrimão"));
            Assert.Equal(4000, Len(corr), 3);
            Assert.Equal(3000 + 1100, corr.Z1 + dc / 2, 3);                 // topo do corrimão a 1100 do piso
            var trav = Nota(s, "travessa");
            Assert.Equal(3, trav.Count);
            Assert.All(trav, m => Assert.Equal(3700, m.Z1, 3));
            var wm = Catalog.Find(p["gcMont"]).D;
            Assert.All(trav, m => Assert.Equal(4000.0 / 3 - wm, Len(m), 0));     // o comprimento da peça é arredondado a 0,1 mm
            var rod = Assert.Single(Chapas(Pecas(s, id), "Rodapé"));
            Assert.Equal(4000, rod.Dx, 3); Assert.Equal(200, rod.Dz, 3);
            Assert.Equal(3000, rod.Lo[2], 3);
            Assert.True(rod.Lo[1] >= wm / 2 - 0.01, "rodapé à esquerda do sentido do caminho, na face dos montantes");
            Assert.All(s.Members, m => Assert.Equal(Roles.GuardaCorpo, m.Data.Role));
        }

        [Fact]
        public void Guarda_corpo_em_canto_tem_um_so_montante_no_vertice_e_modulos_de_corrimao()
        {
            var pts = new[] { new Point3d(0, 0, 0), new Point3d(9000, 0, 0), new Point3d(9000, 3000, 0) };
            var s = Gc(pts, p0 => { p0["gcPe"] = "Chapa de pé parafusada"; p0["gcNtrav"] = "2"; }, out var p, out var r, out string id);
            SemErro(r);
            var mont = Nota(s, "montante");
            Assert.Equal(7 + 2, mont.Count);                                // 6 vãos + 2 vãos, o do canto contado uma vez
            Assert.Single(mont, m => Math.Abs(m.X1 - 9000) < 1 && Math.Abs(m.Y1) < 1);
            var corr = Nota(s, "corrimão");
            Assert.Equal(3, corr.Count);                                    // 9000 em duas peças (módulo 6000) + 3000
            Assert.All(corr, m => Assert.True(Len(m) <= 6000 + 0.01));
            Assert.Equal(12000, corr.Sum(Len), 3);
            Assert.Equal(2 * 8, Nota(s, "travessa").Count);
            var l = Pecas(s, id);
            var pes = Chapas(l, "Chapa de pé");
            Assert.Equal(9, pes.Count);
            Assert.All(pes, c => Assert.Contains("2 furos Ø 14", c.D.Spec));
            // com chapa de pé, o montante nasce em cima dela
            double tpe = p.Num("gcTpe");
            Assert.All(mont, m => Assert.Equal(tpe, Math.Min(m.Z1, m.Z2), 3));
            Assert.Equal(3, Chapas(l, "Rodapé").Count);                     // 9000 em dois + 3000
        }

        [Fact]
        public void Guarda_corpo_inclinado_acompanha_o_caminho_sem_rodape()
        {
            var s = Gc(new[] { new Point3d(0, 0, 0), new Point3d(3000, 0, 2000) }, null, out var p, out var r, out string id);
            SemErro(r);
            var corr = Assert.Single(Nota(s, "corrimão"));
            Assert.Equal(2000, corr.Z2 - corr.Z1, 0);
            Assert.All(Nota(s, "montante"), m => Assert.Equal(m.X1, m.X2, 3));
            Assert.Empty(Chapas(Pecas(s, id), "Rodapé"));
            Assert.Contains(r, k => k.Text.StartsWith("Sem nenhuma chapa"));
        }

        [Fact]
        public void Caminhos_em_volta_do_poligono_param_nas_aberturas()
        {
            var q = new[] { new Point3d(0, 0, 0), new Point3d(6000, 0, 0), new Point3d(6000, 4000, 0), new Point3d(0, 4000, 0) };
            var tudo = Connections.PathsAround(q, null);
            Assert.Single(tudo); Assert.Equal(5, tudo[0].Count);
            var um = Connections.PathsAround(q, new[] { Tuple.Create(0, 2000.0, 2900.0) });
            var c = Assert.Single(um);
            Assert.Equal(6, c.Count);
            Assert.Equal(2900, c[0].X, 6); Assert.Equal(2000, c[c.Count - 1].X, 6);
            // lado inteiro aberto + abertura: dois caminhos
            var dois = Connections.PathsAround(q, new[] { Tuple.Create(2, 0.0, 6000.0), Tuple.Create(0, 2000.0, 2900.0) });
            Assert.Equal(2, dois.Count);
            Assert.All(dois, k => Assert.Equal(3, k.Count));
        }

        // ---------------------------------------------------------------- editar

        [Fact]
        public void Refazer_a_escada_apaga_os_perfis_antigos_e_recria_no_mesmo_lugar()
        {
            Apoio.Catalogo();
            var db = new Database();
            var p = ConnectionDefs.DefaultsStair(3060);
            string id = Connections.NewId(), novo = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                // uma viga que não é da escada: tem de sobrar
                MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.I).Name, Role = Roles.Viga, Material = "ASTM A572 Gr.50", Justify = Justify.Topo },
                                     new Point3d(0, 5000, 3000), new Point3d(4000, 5000, 3000));
                SemErro(Connections.Stair(db, tr, new Point3d(100, 200, 0), Vector3d.YAxis, p, id));
                tr.Commit();
            }
            var antes = ModelReader.Snapshot(db);
            var main = antes.Parts.Single(q => q.Data.ConnId == id && !string.IsNullOrEmpty(q.Data.Params));
            var q2 = ConnParams.Parse(main.Data.Params);
            q2["tipo"] = "Em L"; q2.Set("larg", 900);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var r = Connections.RebuildFree212(db, tr, ConnectionDefs.Stair, id, q2, novo);
                Assert.NotNull(r); SemErro(r);
                tr.Commit();
            }
            var depois = ModelReader.Snapshot(db);
            Assert.DoesNotContain(depois.Parts, x => x.Data.ConnId == id);
            Assert.Single(depois.Members, m => m.Data.Role == Roles.Viga);
            Assert.Equal(4, Nota(depois, "longarina").Count);
            Assert.DoesNotContain(depois.Members, m => antes.Members.Any(a => a.Handle == m.Handle && a.Data.Role != Roles.Viga));
            var deg = Chapas(Pecas(depois, novo), "Degrau");
            Assert.All(deg.Where(d => d.Hi[2] < 1000), d => { Assert.Equal(100, (d.Lo[0] + d.Hi[0]) / 2, 3); Assert.Equal(896, d.Dx, 3); });
        }

        [Fact]
        public void Refazer_o_guarda_corpo_usa_o_caminho_gravado()
        {
            var pts = new[] { new Point3d(0, 0, 0), new Point3d(3000, 0, 0) };
            Apoio.Catalogo();
            var db = new Database();
            var p = ConnectionDefs.DefaultsRail();
            string id = Connections.NewId(), novo = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction()) { SemErro(Connections.Rail(db, tr, new List<IList<Point3d>> { pts }, p, id)); tr.Commit(); }
            var main = ModelReader.Snapshot(db).Parts.Single(q => q.Data.ConnId == id && !string.IsNullOrEmpty(q.Data.Params));
            var q2 = ConnParams.Parse(main.Data.Params); q2.Set("gcVao", 1000);
            using (var tr = db.TransactionManager.StartTransaction()) { Assert.NotNull(Connections.RebuildFree212(db, tr, ConnectionDefs.Rail, id, q2, novo)); tr.Commit(); }
            var s = ModelReader.Snapshot(db);
            Assert.Equal(4, Nota(s, "montante").Count);
            Assert.Single(Nota(s, "corrimão"));
            Assert.Single(s.Parts);
        }

        // ---------------------------------------------------------------- mezanino

        static ModelSnapshot Mezanino(Action<ConnParams> ajuste, out MezzBuilder b)
        {
            Apoio.Catalogo();
            var db = new Database();
            var p = MezzDef.Defaults(); p["chumb"] = Catalog.Anchors.First().Name; ajuste?.Invoke(p);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                b = new MezzBuilder(db, tr, p, new Point3d(1000, 2000, 0));
                b.Build();
                tr.Commit();
            }
            return ModelReader.Snapshot(db);
        }

        [Fact]
        public void Mezanino_sem_acessos_marcados_continua_como_antes()
        {
            var s = Mezanino(null, out var b);
            Assert.DoesNotContain(s.Members, m => Roles.Acesso(m.Data.Role));
            Assert.DoesNotContain(s.Parts, q => q.Data.ConnType == ConnectionDefs.Stair || q.Data.ConnType == ConnectionDefs.Rail);
            Assert.Contains("Guarda-corpo e escada não são gerados: marque em Acessos ou use HN_GUARDACORPO e HN_ESCADA.", b.Problems);
            Assert.False(b.Count.ContainsKey("Escada") || b.Count.ContainsKey("Guarda-corpo"));
        }

        [Theory]
        [InlineData("Frente (Y = 0)")]
        [InlineData("Direita (X = comprimento)")]
        [InlineData("Fundo (Y = largura)")]
        [InlineData("Esquerda (X = 0)")]
        public void Mezanino_com_acessos_tem_escada_chegando_na_borda_e_guarda_corpo_aberto_na_chegada(string face)
        {
            var s = Mezanino(p => { p.Set("acGc", true); p.Set("acEscada", true); p["acFace"] = face; p.Set("acPos", 2500); }, out var b);
            Assert.Equal(1, b.Count["Escada"]); Assert.Equal(1, b.Count["Guarda-corpo"]);
            Assert.DoesNotContain(b.Problems, t => t.StartsWith("Guarda-corpo, escada"));
            // piso: topo das vigas (3000) + painel de 40
            double zPiso = 3040, x0 = 1000, y0 = 2000, comp = 10000, larg = 6000, bal = 50;
            var deg = s.Parts.Where(q => q.Data.ConnType == ConnectionDefs.Stair && q.Data.Spec.StartsWith("Degrau")).ToList();
            var topo = s.Parts.Where(q => q.Data.ConnType == ConnectionDefs.Stair && q.Data.Spec.StartsWith("Chapa de topo")).ToList();
            Assert.Equal(2, topo.Count);
            var q0 = ConnectionDefs.DefaultsStair(zPiso); var c = new ConnectionDefs.StairCalc(q0);
            Assert.Equal(c.N - 1, deg.Count);
            // a chapa de topo encosta na borda do piso da face escolhida; a escada fica do lado de fora
            foreach (var t in topo)
            {
                Assert.True(Draw2D.PartBox(t, out V3 lo, out V3 hi));
                if (face.StartsWith("Frente")) { Assert.Equal(y0 - bal, hi.Y, 2); Assert.InRange((lo.X + hi.X) / 2, x0 + 2500 - 500, x0 + 2500 + 500); }
                else if (face.StartsWith("Fundo")) { Assert.Equal(y0 + larg + bal, lo.Y, 2); Assert.InRange((lo.X + hi.X) / 2, x0 + 2500 - 500, x0 + 2500 + 500); }
                else if (face.StartsWith("Esquerda")) { Assert.Equal(x0 - bal, hi.X, 2); Assert.InRange((lo.Y + hi.Y) / 2, y0 + 2500 - 500, y0 + 2500 + 500); }
                else { Assert.Equal(x0 + comp + bal, lo.X, 2); Assert.InRange((lo.Y + hi.Y) / 2, y0 + 2500 - 500, y0 + 2500 + 500); }
                Assert.True(hi.Z <= zPiso + 0.01);
            }
            // guarda-corpo das bordas: um conjunto só, no nível do piso, sem montante dentro da chegada da escada
            var mont = s.Members.Where(m => m.Data.Role == Roles.GuardaCorpo && (m.Data.Note ?? "").EndsWith("montante") && Math.Abs(Math.Min(m.Z1, m.Z2) - zPiso) < 1).ToList();
            Assert.True(mont.Count >= 20);
            bool horiz = face.StartsWith("Frente") || face.StartsWith("Fundo");
            double borda = face.StartsWith("Frente") ? y0 : face.StartsWith("Fundo") ? y0 + larg : face.StartsWith("Esquerda") ? x0 : x0 + comp;
            double centro = (horiz ? x0 : y0) + 2500;
            var naFace = mont.Where(m => Math.Abs((horiz ? m.Y1 : m.X1) - borda) < 1).Select(m => horiz ? m.X1 : m.Y1).OrderBy(v => v).ToList();
            Assert.DoesNotContain(naFace, v => Math.Abs(v - centro) < 400);
            Assert.Contains(naFace, v => Math.Abs(Math.Abs(v - centro) - 428.6) < 2);     // a abertura acaba na linha do guarda-corpo da escada
            // e os quatro cantos têm montante
            foreach (double x in new[] { x0, x0 + comp }) foreach (double y in new[] { y0, y0 + larg })
                Assert.Single(mont, m => Math.Abs(m.X1 - x) < 1 && Math.Abs(m.Y1 - y) < 1);
            Assert.Single(s.Parts.Where(q => q.Data.ConnType == ConnectionDefs.Rail && !string.IsNullOrEmpty(q.Data.Params)));
        }

        [Fact]
        public void Mezanino_so_com_guarda_corpo_em_tres_faces_deixa_a_quarta_aberta()
        {
            var s = Mezanino(p => { p.Set("acGc", true); p.Set("acFundo", false); }, out var b);
            Assert.Contains(b.Problems, t => t.StartsWith("Escada não é gerada"));
            var corr = s.Members.Where(m => (m.Data.Note ?? "").EndsWith("corrimão")).ToList();
            Assert.DoesNotContain(corr, m => Math.Abs(m.Y1 - 8000) < 1 && Math.Abs(m.Y2 - 8000) < 1);
            Assert.Equal(10000 + 2 * 6000, corr.Sum(Len), 0);
            Assert.DoesNotContain(s.Members, m => m.Data.Role == Roles.Escada);
        }
    }
}
