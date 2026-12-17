using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.ConnNovasCommands))]

namespace HnMetal
{
    /// <summary>Ligações da 2.2: emenda (talas, cantoneira, flange de tubo), consolo, tubo com chapa e inserto em concreto.</summary>
    public class ConnNovasCommands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        static void Lembrar(ConnParams p)
        {
            if (!string.IsNullOrEmpty(p["paraf"])) { Settings.LastBolt = p["paraf"]; Settings.Save(); }
        }

        // ------------------------------------------------------------------ emenda

        /// <summary>
        /// Emenda de duas peças do mesmo perfil, alinhadas e de topo. O tipo sai do perfil: talas parafusadas (I/H e U),
        /// talas de cantoneira (L) ou flanges (tubos). Enter no lugar da segunda peça corta a primeira num ponto e emenda ali.
        /// </summary>
        [CommandMethod("HN_EMENDA")]
        public void SpliceCmd() => Guard.Run("HN_EMENDA", SpliceCmdCore);

        void SpliceCmdCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var a = ConnCommands.PickGeo(doc, "\nClique a PRIMEIRA peça, perto da ponta a emendar: ", out var pick);
            if (a == null) return;
            // U/Ue dobrado (banzo de treliça): emenda de fábrica com tala soldada por dentro da alma, a mesma do assistente
            if (a.Profile != null && (a.Profile.Shape == ShapeKind.UD || a.Profile.Shape == ShapeKind.UE)) { WeldedSplice(doc, a); return; }
            string type = Connections.SpliceTypeFor(a.Profile);
            if (type == null) { Msg(ed, "A emenda é para perfis I/H, U (laminado com talas parafusadas; dobrado com tala soldada), cantoneira e tubos."); return; }
            int endA = Connections.NearEnd(a, pick);
            var b = ConnCommands.PickGeo(doc, "\nClique a SEGUNDA peça (ou Enter para cortar a primeira num ponto e emendar ali): ", out _, allowNone: true);
            Point3d? corte = null;
            if (b == null)
            {
                var r = ed.GetPoint(new PromptPointOptions("\nPonto da emenda sobre a peça: "));
                if (r.Status != PromptStatus.OK) return;
                corte = r.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                double z = (corte.Value - a.P1).DotProduct(a.Z);
                if (z < 100 || z > a.Length - 100) { Msg(ed, "O ponto da emenda tem de ficar a pelo menos 100 mm das pontas da peça."); return; }
            }
            else
            {
                if (b.Handle == a.Handle) { Msg(ed, "Clique duas peças diferentes (ou Enter para cortar a peça num ponto)."); return; }
                string erro = Connections.Joint(a, endA, b, out _, out _, out _, out _);
                if (erro != null) { Msg(ed, "Emenda não criada: " + erro); return; }
            }
            var p = ConnCommands.AskConn(type, Connections.SpliceDefaults(a.Profile));
            if (p == null) return;
            Lembrar(p);
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                if (corte != null)
                {
                    // tubo: os flanges abrem o próprio espaço; os outros ficam com a folga da janela
                    double folga = type == ConnectionDefs.SpliceTube ? 0 : Math.Max(0, p.Num("folga", 5));
                    var a2 = MemberGeo.Read(tr, a.Id);
                    ObjectId nova = Connections.SplitMember(db, tr, a2, corte.Value, folga);
                    if (nova.IsNull) { Msg(ed, "Não deu para cortar a peça nesse ponto."); return; }
                    a = MemberGeo.Read(tr, a.Id); b = MemberGeo.Read(tr, nova); endA = 2;
                }
                if (type == ConnectionDefs.SpliceTube) p.Set("encurtar", true);
                checks = Connections.SpliceAny(db, tr, type, a, endA, b, p, Connections.NewId());
                tr.Commit();
            }
            ConnCommands.Report(ed, ConnectionDefs.TitleOf(type) + (corte != null ? " (peça cortada em duas)" : ""), checks);
        }

        /// <summary>
        /// Emenda soldada de U/Ue dobrado num ponto da peça: tala por dentro da alma (ChordSplice). A peça continua uma só
        /// no modelo, como no assistente de treliças; a tala marca onde as barras são emendadas na fábrica.
        /// </summary>
        void WeldedSplice(Document doc, MemberGeo a)
        {
            var ed = doc.Editor; var db = doc.Database;
            Msg(ed, $"{a.Profile.Name}: perfil dobrado recebe emenda de fábrica com tala soldada por dentro da alma (sem parafusos).");
            var r = ed.GetPoint(new PromptPointOptions("\nPonto da emenda sobre a peça: "));
            if (r.Status != PromptStatus.OK) return;
            double z = a.Param(r.Value.TransformBy(ed.CurrentUserCoordinateSystem));
            string erro = ChordSplice.CheckAt(a.Length, z);
            if (erro != null) { Msg(ed, "Emenda não criada: " + erro); return; }
            PartData pd;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                var g = MemberGeo.Read(tr, a.Id);
                // seção do U: alma do lado -X, abas para +X; a tala fica centrada na altura da alma
                pd = TrussKit.SplicePlate(db, tr, g, g.Profile, -g.X, g.Y, g.Z, g.At(0, g.YMid, z));
                tr.Commit();
            }
            Msg(ed, $"Emenda soldada criada a {z:0} mm da ponta 1: {pd.Spec}. A peça continua uma só no modelo.");
            var webs = ModelReader.Snapshot(db).Members.Where(m => { string f = Roles.Of(m.Data); return f == Roles.Diagonal || f == Roles.Montante; })
                .SelectMany(m => new[] { new V3(m.X1, m.Y1, m.Z1), new V3(m.X2, m.Y2, m.Z2) });
            V3 V(Point3d q) => new V3(q.X, q.Y, q.Z);
            double no = ChordSplice.NodeDistance(V(a.At(0, a.YMid, 0)), V(a.At(0, a.YMid, a.Length)), z, webs);
            if (no < ChordSplice.NodeClear)
                Msg(ed, $"ATENÇÃO: a emenda ficou a {no:0} mm do nó mais próximo (mínimo {ChordSplice.NodeClear:0} mm). Desfaça com Ctrl+Z e escolha um ponto no meio do painel.");
        }

        // ------------------------------------------------------------------ consolo

        [CommandMethod("HN_CONSOLO")]
        public void BracketCmd() => Guard.Run("HN_CONSOLO", BracketCmdCore);

        void BracketCmdCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var beam = ConnCommands.PickGeo(doc, "\nClique a VIGA perto da ponta que apoia no consolo: ", out var pick);
            if (beam == null) return;
            int end = Connections.NearEnd(beam, pick);
            var col = ConnCommands.PickGeo(doc, "\nClique o PILAR onde o consolo é soldado: ", out _);
            if (col == null) return;
            if (col.Handle == beam.Handle) { Msg(ed, "Clique a viga e depois o pilar."); return; }
            // 2.11: o consolo pode ser de chapas (assento + nervura) ou um toco de perfil I
            var kr = ed.GetKeywords(Ask.Options("Tipo de consolo", "Chapas Toco", "Chapas"));
            if (kr.Status == PromptStatus.Cancel) return;
            bool toco = kr.Status == PromptStatus.OK && kr.StringResult == "Toco";
            if (toco && beam.Profile?.Shape != ShapeKind.I) { Msg(ed, "Consolo em toco é para viga I/H."); return; }
            var p = toco ? ConnCommands.AskConn(ConnectionDefs.StubBracket, ConnectionDefs.DefaultsStubBracket(beam.Profile))
                         : ConnCommands.AskConn(ConnectionDefs.Bracket, ConnectionDefs.DefaultsBracket(beam.Profile));
            if (p == null) return;
            Lembrar(p);
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                checks = toco ? Connections.StubBracket(db, tr, beam, end, col, p, Connections.NewId())
                              : Connections.Bracket(db, tr, beam, end, col, p, Connections.NewId());
                tr.Commit();
            }
            ConnCommands.Report(ed, toco ? "Consolo em toco de perfil" : "Consolo", checks);
        }

        // ------------------------------------------------------------------ tubo com chapa

        [CommandMethod("HN_TUBOCHAPA")]
        public void TubePlateCmd() => Guard.Run("HN_TUBOCHAPA", TubePlateCmdCore);

        void TubePlateCmdCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            ConnParams p = null; int n = 0; List<CheckItem> ultimo = null;
            while (true)
            {
                var tube = ConnCommands.PickGeo(doc, "\nClique o TUBO perto da ponta a ligar (Enter termina): ", out var pick, allowNone: true);
                if (tube == null) break;
                var sh = tube.Profile?.Shape;
                if (sh != ShapeKind.TR && sh != ShapeKind.TC) { Msg(ed, "Esta ligação é para tubo quadrado, retangular ou circular."); continue; }
                int end = Connections.NearEnd(tube, pick);
                var sup = ConnCommands.PickGeo(doc, "\nClique a peça de APOIO (pilar, viga ou banzo): ", out _);
                if (sup == null) break;
                if (sup.Handle == tube.Handle) { Msg(ed, "Clique o tubo e depois a peça de apoio."); continue; }
                if (p == null)
                {
                    p = ConnCommands.AskConn(ConnectionDefs.TubePlate, ConnectionDefs.DefaultsTubePlate(tube.Profile));
                    if (p == null) return;
                    Lembrar(p);
                }
                var q = p.Clone();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    ultimo = Connections.TubePlate(db, tr, tube, end, sup, q, Connections.NewId());
                    tr.Commit();
                }
                n++;
            }
            if (n > 0) ConnCommands.Report(ed, $"{n} ligação(ões) de tubo com chapa", ultimo ?? new List<CheckItem>());
        }

        // ------------------------------------------------------------------ inserto em concreto

        [CommandMethod("HN_INSERTO")]
        public void InsertCmd() => Guard.Run("HN_INSERTO", InsertCmdCore);

        void InsertCmdCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var beam = ConnCommands.PickGeo(doc, "\nClique a VIGA perto da ponta que chega na peça de concreto: ", out var pick);
            if (beam == null) return;
            int end = Connections.NearEnd(beam, pick);
            Msg(ed, "A face do concreto fica na ponta atual da viga; a viga recua a folga da janela.");
            var p = ConnCommands.AskConn(ConnectionDefs.Insert, ConnectionDefs.DefaultsInsert(beam.Profile));
            if (p == null) return;
            Lembrar(p);
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                checks = Connections.Insert(db, tr, beam, end, p, Connections.NewId());
                tr.Commit();
            }
            ConnCommands.Report(ed, "Inserto em concreto", checks);
        }
    }
}
