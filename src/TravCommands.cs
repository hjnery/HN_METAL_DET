using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using HnMetal.UI;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.TravCommands))]

namespace HnMetal
{
    /// <summary>
    /// Lançamento de travamentos separado das barras comuns: longarinas (com suporte no pilar) e agulhas/escoras
    /// (correntes rígidas, parafusadas nas almas). A ligação é proposta na hora, numa janela já preenchida.
    /// </summary>
    public class TravCommands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        static ConnParams AskConn(string type, ConnParams start)
        {
            return ConnCommands.AskConn(type, start);
        }

        static string AskProfile(Editor ed, string what, string def, MemberKind kind)
        {
            var o = new PromptKeywordOptions($"\nPerfil das {what}: {def} — [Manter/Trocar]", "Manter Trocar") { AllowNone = true };
            o.Keywords.Default = "Manter";
            var r = ed.GetKeywords(o);
            if (r.Status != PromptStatus.OK && r.Status != PromptStatus.None) return null;
            if (r.Status == PromptStatus.OK && r.StringResult == "Trocar") return ProfilePicker.Pick(def, kind) ?? def;
            return def;
        }

        /// <summary>Pares de pontos (início/fim) em sequência; Enter termina. Devolve em WCS.</summary>
        static IEnumerable<Tuple<Point3d, Point3d>> Pairs(Editor ed, string what)
        {
            while (true)
            {
                var a = ed.GetPoint(new PromptPointOptions($"\n{what} — primeiro ponto (Enter termina): ") { AllowNone = true });
                if (a.Status != PromptStatus.OK) yield break;
                var bo = new PromptPointOptions($"\n{what} — segundo ponto: ") { UseBasePoint = true, BasePoint = a.Value };
                var b = ed.GetPoint(bo);
                if (b.Status != PromptStatus.OK) yield break;
                var ucs = ed.CurrentUserCoordinateSystem;
                yield return Tuple.Create(a.Value.TransformBy(ucs), b.Value.TransformBy(ucs));
            }
        }

        [CommandMethod("HN_LONGARINA")]
        public void GirtCmd()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            string prof = AskProfile(ed, "longarinas", "Ue 150x60x20x2,25", MemberKind.Viga);
            if (prof == null) return;
            var pr = Catalog.Find(prof);
            if (pr == null) { Msg(ed, "Perfil fora do catálogo."); return; }
            Msg(ed, "Clique as pontas na linha do eixo da longarina (ela sai centrada, Ue com a abertura para baixo). Dica: em elevação da fila.");
            ConnParams cp = null; bool asked = false;
            int n = 0, k = 0;
            foreach (var pt in Pairs(ed, "Longarina"))
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    double rot = TrussKit.IsChannel(pr) ? TrussKit.RotationFor(pt.Item1, pt.Item2, -Vector3d.ZAxis) : 0;
                    var m = new MemberData { Kind = MemberKind.Viga, Profile = prof, Material = ShedMaterials.For(prof), RotationDeg = rot, Justify = Justify.Centro, Note = "Longarinas", Role = Roles.Longarina };
                    MemberGeo g;
                    try { g = MemberGeo.Read(tr, MemberFactory.Create(db, tr, m, pt.Item1, pt.Item2)); n++; }
                    catch (System.Exception ex) { Msg(ed, ex.Message); continue; }
                    // pilares nas pontas
                    var cols = new List<MemberGeo>();
                    foreach (var e in new[] { g.P1, g.P2 })
                    {
                        var c = Connections.NearestSupport(db, tr, e, g.Handle, 400, x => x.IsVertical);
                        if (c != null && cols.All(q => q.Handle != c.Handle)) cols.Add(c);
                    }
                    if (cols.Count > 0)
                    {
                        if (!asked) { cp = AskConn(ConnectionDefs.GirtCleat, ConnectionDefs.DefaultsGirtCleat(pr)); asked = true; }
                        if (cp != null) foreach (var c in cols) { Connections.GirtCleat(db, tr, g, c, cp.Clone(), Connections.NewId()); k++; }
                    }
                    tr.Commit();
                }
            }
            if (n > 0) Msg(ed, $"{n} longarina(s) {prof}" + (k > 0 ? $", {k} suporte(s) no pilar." : ". (Nenhum pilar a até 40 cm das pontas: sem suporte.)"));
        }

        [CommandMethod("HN_AGULHA")]
        public void StrutCmd()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            string prof = AskProfile(ed, "agulhas (correntes rígidas/escoras)", "L 1 1/2\" x 3/16\"", MemberKind.Barra);
            if (prof == null) return;
            var pr = Catalog.Find(prof);
            if (pr == null) { Msg(ed, "Perfil fora do catálogo."); return; }
            Msg(ed, "Clique nas almas das peças a travar (ex.: entre terças, ou terça × cumeeira).");
            ConnParams cp = null; bool asked = false;
            int n = 0;
            foreach (var pt in Pairs(ed, "Agulha"))
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    var m = new MemberData { Kind = MemberKind.Barra, Profile = prof, Material = ShedMaterials.For(prof), Justify = Justify.Centro, Note = "Agulhas", Role = Roles.Agulha };
                    MemberGeo g;
                    try { g = MemberGeo.Read(tr, MemberFactory.Create(db, tr, m, pt.Item1, pt.Item2)); n++; }
                    catch (System.Exception ex) { Msg(ed, ex.Message); continue; }
                    if (!asked) { cp = AskConn(ConnectionDefs.Strut, ConnectionDefs.DefaultsStrut(pr)); asked = true; }
                    if (cp != null) Connections.StrutEnds(db, tr, g, cp.Clone(), Connections.NewId());
                    var sp = HnMetal.Core.SectionGeometry.Props(pr);
                    if (sp.rmin > 0 && g.Length / sp.rmin > 200)
                        Msg(ed, $"Atenção: agulha com L/r = {g.Length / sp.rmin:0} > 200 (compressão, NBR 8800 5.3.4). Use perfil maior.");
                    tr.Commit();
                }
            }
            if (n > 0) Msg(ed, $"{n} agulha(s) {prof}.");
        }
    }
}
