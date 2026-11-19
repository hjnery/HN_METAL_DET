using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using HnMetal.UI;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.GroupCommands))]

namespace HnMetal
{
    /// <summary>Grupos de peças iguais, camadas por função e visibilidade por tipo de elemento.</summary>
    public class GroupCommands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        [CommandMethod("HN_GRUPOS")]
        public void GroupsCmd()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            while (true)
            {
                var snap = ModelReader.Snapshot(db);
                if (snap.Members.Count == 0) { Msg(ed, "Nenhuma peça no modelo."); return; }
                var sugg = Groups.Suggest(snap);
                if (sugg.Count == 0) { Msg(ed, "Não encontrei peças iguais para agrupar."); return; }
                int existing = snap.Members.Count(m => !string.IsNullOrEmpty(m.Data.Group));
                using (var f = new GroupsForm(sugg, existing))
                {
                    var r = ZwApp.ShowModalDialog(f);
                    if (r == System.Windows.Forms.DialogResult.Retry && f.ShowHandlesOf != null)
                    {
                        var s = sugg.First(x => x.Name == f.ShowHandlesOf);
                        var ids = s.Handles.Select(h => AuditRunner.IdOf(db, h)).Where(id => !id.IsNull).ToArray();
                        ed.SetImpliedSelection(ids);
                        ed.GetString(new PromptStringOptions($"\n{ids.Length} peça(s) de \"{s.Name}\" selecionadas. Enter para voltar: ") { AllowSpaces = true });
                        continue;
                    }
                    if (r != System.Windows.Forms.DialogResult.OK) return;
                    int n = Groups.SetGroup(db, f.Chosen.SelectMany(x => x.Assign));
                    Msg(ed, $"{n} peça(s) agrupada(s) em {f.Chosen.Count} grupo(s). Ao editar uma delas (HN_PROPRIEDADES), o programa pergunta se aplica ao grupo.");
                    return;
                }
            }
        }

        [CommandMethod("HN_AGRUPAR", CommandFlags.UsePickSet)]
        public void GroupManualCmd() => Guard.Run("HN_AGRUPAR", GroupManualCmdCore);

        void GroupManualCmdCore()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var ids = SelectMembers(doc, "\nSelecione as peças que formam o grupo: ");
            if (ids.Count < 2) { Msg(ed, "Selecione pelo menos 2 peças."); return; }
            var r = ed.GetString(new PromptStringOptions("\nNome do grupo: ") { AllowSpaces = true, DefaultValue = "G" + DateTime.Now.ToString("HHmmss") });
            if (r.Status != PromptStatus.OK) return;
            string name = string.IsNullOrWhiteSpace(r.StringResult) ? "G" + DateTime.Now.ToString("HHmmss") : r.StringResult.Trim();
            var handles = new List<KeyValuePair<string, string>>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids) handles.Add(new KeyValuePair<string, string>(((Entity)tr.GetObject(id, OpenMode.ForRead)).Handle.ToString(), name));
                tr.Commit();
            }
            Msg(ed, $"{Groups.SetGroup(db, handles)} peça(s) no grupo \"{name}\".");
        }

        [CommandMethod("HN_DESAGRUPAR", CommandFlags.UsePickSet)]
        public void UngroupCmd() => Guard.Run("HN_DESAGRUPAR", UngroupCmdCore);

        void UngroupCmdCore()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var ids = SelectMembers(doc, "\nSelecione as peças para tirar do grupo: ");
            if (ids.Count == 0) return;
            var handles = new List<KeyValuePair<string, string>>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids) handles.Add(new KeyValuePair<string, string>(((Entity)tr.GetObject(id, OpenMode.ForRead)).Handle.ToString(), ""));
                tr.Commit();
            }
            Msg(ed, $"{Groups.SetGroup(db, handles)} peça(s) desagrupada(s).");
        }

        /// <summary>Recoloca cada peça na camada da sua função (útil em desenhos de versões antigas).</summary>
        [CommandMethod("HN_ATUALIZARCAMADAS")]
        public void LayersCmd() => Guard.Run("HN_ATUALIZARCAMADAS", LayersCmdCore);

        void LayersCmdCore()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
                {
                    var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (br == null) continue;
                    var m = DwgStore.ReadMember(br, tr);
                    if (m != null)
                    {
                        if (string.IsNullOrEmpty(m.Role)) { br.UpgradeOpen(); m.Role = Roles.Of(m); DwgStore.WriteMember(br, tr, m); }
                        string ly = DwgStore.LayerFor(m);
                        if (br.Layer != ly) { if (!br.IsWriteEnabled) br.UpgradeOpen(); br.Layer = ly; n++; }
                        continue;
                    }
                    var pd = DwgStore.ReadPart(br, tr);
                    if (pd != null)
                    {
                        string ly = DwgStore.LayerFor(pd);
                        if (br.Layer != ly) { br.UpgradeOpen(); br.Layer = ly; n++; }
                    }
                }
                tr.Commit();
            }
            Msg(ed, $"{n} peça(s) mudaram de camada (cada função tem a sua: pilares, treliças, terças, longarinas, correntes, agulhas, contraventos...).");
        }

        /// <summary>HN_VISIB "Rótulo" 0|1 — liga/desliga as camadas de uma categoria da aba Visibilidade. "*" = todas.</summary>
        [CommandMethod("HN_VISIB")]
        public void VisibilityCmd()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var r1 = ed.GetString(new PromptStringOptions("\nCategoria (* = todas, ! = só estrutura principal): ") { AllowSpaces = true });
            if (r1.Status != PromptStatus.OK) return;
            var r2 = ed.GetString("\nLigar (1) ou desligar (0): ");
            if (r2.Status != PromptStatus.OK) return;
            Visibility.Set(db, r1.StringResult.Trim(), r2.StringResult.Trim() == "1");
            ed.Regen();
        }

        static List<ObjectId> SelectMembers(Document doc, string prompt)
        {
            var ed = doc.Editor;
            var ids = new List<ObjectId>();
            var imp = ed.SelectImplied();
            if (imp.Status == PromptStatus.OK && imp.Value != null) ids.AddRange(imp.Value.GetObjectIds());
            else
            {
                var r = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = prompt },
                    new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "INSERT") }));
                if (r.Status != PromptStatus.OK) return ids;
                ids.AddRange(r.Value.GetObjectIds());
            }
            return ModelReader.MembersIn(doc.Database, ids);
        }
    }

    /// <summary>Liga/desliga camadas por categoria de elemento (aba Visibilidade da paleta).</summary>
    public static class Visibility
    {
        public static void Set(Database db, string label, bool on)
        {
            IEnumerable<string> layers;
            if (label == "*") layers = Roles.Visibility.SelectMany(v => v.Item2);
            else if (label == "!")
            {
                // só estrutura principal: liga as principais, desliga o resto
                using (var tr0 = db.TransactionManager.StartTransaction())
                {
                    foreach (var v in Roles.Visibility) Apply(db, tr0, v.Item2, Roles.MainStructure.Contains(v.Item1));
                    tr0.Commit();
                }
                return;
            }
            else layers = Roles.Visibility.Where(v => v.Item1.Equals(label, StringComparison.OrdinalIgnoreCase)).SelectMany(v => v.Item2);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                Apply(db, tr, layers, on);
                tr.Commit();
            }
        }

        static void Apply(Database db, Transaction tr, IEnumerable<string> layers, bool on)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            foreach (var name in layers)
            {
                if (!lt.Has(name)) continue;
                var l = (LayerTableRecord)tr.GetObject(lt[name], OpenMode.ForWrite);
                if (l.ObjectId == db.Clayer && !on) continue;   // não desliga a camada atual
                l.IsOff = !on;
            }
        }

        /// <summary>Estado atual (ligada se ao menos uma camada da categoria existe e está ligada).</summary>
        public static Dictionary<string, bool?> State(Database db)
        {
            var r = new Dictionary<string, bool?>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                foreach (var v in Roles.Visibility)
                {
                    var have = v.Item2.Where(n => lt.Has(n)).ToList();
                    if (have.Count == 0) { r[v.Item1] = null; continue; }
                    r[v.Item1] = have.Any(n => !((LayerTableRecord)tr.GetObject(lt[n], OpenMode.ForRead)).IsOff);
                }
                tr.Commit();
            }
            return r;
        }
    }
}
