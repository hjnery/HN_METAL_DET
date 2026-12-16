using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>
    /// Verificar estrutura: lista agrupada por categoria, com gravidade, onde está, o que fazer e a correção sugerida.
    /// Corrigir aplica no modelo na hora; Ver fecha a janela, mostra as peças e volta (o comando reabre).
    /// </summary>
    public class AuditForm : Form
    {
        public enum Outcome { Close, Show, Approve }
        public Outcome Result = Outcome.Close;
        public AuditIssue ShowIssue;

        readonly Func<AuditIssue, string> _apply;
        readonly Func<List<AuditIssue>> _rerun;
        List<AuditIssue> _issues;
        readonly ListView list = new ListView { View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, BorderStyle = BorderStyle.FixedSingle, ShowGroups = true };
        readonly Label lTitle = new Label { Font = Theme.Big, ForeColor = Theme.Navy, AutoSize = false, Height = 24 };
        readonly Label lDetail = new Label { Font = Theme.Base, ForeColor = Theme.Text, AutoSize = false };
        readonly Label lFix = new Label { Font = Theme.Bold, ForeColor = Theme.Ok, AutoSize = false, Height = 36 };
        readonly Label lSummary = new Label { Font = Theme.Bold, AutoSize = true };
        readonly TextBox log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Theme.Paper, ForeColor = Theme.Text, Font = Theme.Small };
        readonly Button bFix = Theme.FlatButton("Corrigir", true, 110);
        readonly Button bFixCat = Theme.FlatButton("Corrigir todos da categoria", false, 190);
        readonly Button bShow = Theme.FlatButton("Ver no desenho", false, 120);
        readonly Button bIgnore = Theme.FlatButton("Ignorar", false, 90);
        readonly Button bRerun = Theme.FlatButton("Verificar de novo", false, 130);
        readonly Button bApprove = Theme.FlatButton("Aprovar estrutura ✓", true, 170);
        readonly Button bClose = Theme.FlatButton("Fechar", false, 90);

        public AuditForm(List<AuditIssue> issues, Func<AuditIssue, string> apply, Func<List<AuditIssue>> rerun, string history)
        {
            _issues = issues; _apply = apply; _rerun = rerun;
            Text = "HN METAL DET — Verificar estrutura";
            Theme.StyleDialog(this, 980, 660,
                "Vermelho impede a aprovação; amarelo pede conferência. Dois cliques mostram o item no desenho.");
            Controls.Add(Theme.HeaderBand("Verificar estrutura", "Auditoria do modelo antes das pranchas — interferências, ligações, travamentos e erros"));

            list.Location = new Point(16, 104); list.Size = new Size(560, 440);
            list.Columns.Add("", 36); list.Columns.Add("Problema", 320); list.Columns.Add("Peças", 60); list.Columns.Add("Correção", 120);
            list.Font = Theme.Base;
            list.SelectedIndexChanged += (s, e) => ShowSel();
            list.DoubleClick += (s, e) => DoShow();
            Controls.Add(list);
            lSummary.Location = new Point(16, 78);
            Controls.Add(lSummary);

            var card = new Panel { Location = new Point(588, 104), Size = new Size(376, 300), BackColor = Theme.Paper, Padding = new Padding(2, 4, 2, 2) };
            card.Paint += (s, e) => Theme.PaintFrame(card, e.Graphics);
            card.Resize += (s, e) => card.Invalidate();        // sem isto a moldura antiga fica no meio do cartão ao maximizar
            lTitle.Location = new Point(10, 8); lTitle.Width = 354;
            lDetail.Location = new Point(10, 36); lDetail.Size = new Size(354, 170);
            lFix.Location = new Point(10, 210); lFix.Width = 354;
            card.Controls.Add(lTitle); card.Controls.Add(lDetail); card.Controls.Add(lFix);
            bFix.Location = new Point(10, 256); bShow.Location = new Point(126, 256); bIgnore.Location = new Point(252, 256);
            card.Controls.Add(bFix); card.Controls.Add(bShow); card.Controls.Add(bIgnore);
            Controls.Add(card);
            bFixCat.Location = new Point(588, 412);
            Controls.Add(bFixCat);
            log.Location = new Point(588, 448); log.Size = new Size(376, 96);
            log.Text = history ?? "";
            Controls.Add(log);

            bRerun.Location = new Point(16, 556); bApprove.Location = new Point(684, 556); bClose.Location = new Point(874, 556);
            Controls.Add(bRerun); Controls.Add(bApprove); Controls.Add(bClose);
            Controls.Add(Theme.TipLabel("Corrija os ERROS antes de gerar pranchas. Os itens de ATENÇÃO podem ser ignorados quando forem decisão de projeto (ex.: travamento feito pelo fechamento). Ctrl+Z desfaz uma correção."));

            bFix.Click += (s, e) => { var i = Sel(); if (i != null) Fix(new[] { i }); };
            bFixCat.Click += (s, e) =>
            {
                var i = Sel(); if (i == null) return;
                var cat = _issues.Where(x => x.Category == i.Category && x.Fix != FixKind.None && !x.Ignored).ToList();
                if (MessageBox.Show(this, $"Aplicar {cat.Count} correção(ões) da categoria \"{i.Category}\"?", "HN METAL DET", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) Fix(cat);
            };
            bShow.Click += (s, e) => DoShow();
            bIgnore.Click += (s, e) => { var i = Sel(); if (i != null) { i.Ignored = !i.Ignored; Fill(); } };
            bRerun.Click += (s, e) => { _issues = Keep(_rerun()); Append("Verificação refeita."); Fill(); };
            bApprove.Click += (s, e) =>
            {
                int err = _issues.Count(x => x.Severity == Severity.Erro && !x.Ignored);
                if (err > 0 && MessageBox.Show(this, $"Ainda há {err} erro(s) sem correção. Aprovar mesmo assim?\n\nA aprovação fica registrada no desenho com data.", "HN METAL DET", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                Result = Outcome.Approve; DialogResult = DialogResult.OK; Close();
            };
            bClose.Click += (s, e) => { Result = Outcome.Close; Close(); };
            Fill();
        }

        public List<AuditIssue> Issues => _issues;
        public string History => log.Text;

        void Append(string s) { log.AppendText(DateTime.Now.ToString("HH:mm") + "  " + s + Environment.NewLine); }

        AuditIssue Sel() => list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as AuditIssue : null;

        void Fix(IEnumerable<AuditIssue> items)
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                foreach (var i in items.ToList())
                {
                    try { Append("✓ " + _apply(i)); }
                    catch (Exception ex) { Append("✗ " + i.Title + ": " + ex.Message); }
                }
                _issues = Keep(_rerun());
                Fill();
            }
            finally { Cursor = Cursors.Default; }
        }

        static string Key(AuditIssue i) => i.Title + "|" + string.Join(",", i.Handles);
        List<AuditIssue> Keep(List<AuditIssue> fresh)
        {
            var ign = new HashSet<string>(_issues.Where(x => x.Ignored).Select(Key));
            foreach (var f in fresh) if (ign.Contains(Key(f))) f.Ignored = true;
            return fresh;
        }

        void DoShow()
        {
            var i = Sel(); if (i == null || i.Handles.Count == 0) return;
            ShowIssue = i; Result = Outcome.Show; DialogResult = DialogResult.Retry; Close();
        }

        void Fill()
        {
            string selTitle = Sel()?.Title;
            list.BeginUpdate();
            list.Items.Clear(); list.Groups.Clear();
            foreach (var g in _issues.GroupBy(x => x.Category))
            {
                var grp = new ListViewGroup(g.Key + $"  ({g.Count()})");
                list.Groups.Add(grp);
                foreach (var i in g.OrderByDescending(x => x.Severity))
                {
                    string ic = i.Ignored ? "–" : i.Severity == Severity.Erro ? "✗" : i.Severity == Severity.Atencao ? "!" : "i";
                    var it = new ListViewItem(new[] { ic, i.Title, i.Handles.Count.ToString(), i.Fix == FixKind.None ? "—" : i.FixLabel }, grp) { Tag = i };
                    it.ForeColor = i.Ignored ? Theme.TextMuted : i.Severity == Severity.Erro ? Theme.Error : i.Severity == Severity.Atencao ? Theme.Warn : Theme.Text;
                    if (!i.Ignored && i.Severity != Severity.Info) it.Text = Theme.Mark(i.Severity == Severity.Erro ? 2 : 1) + it.Text;
                    list.Items.Add(it);
                    if (i.Title == selTitle) it.Selected = true;
                }
            }
            list.EndUpdate();
            int err = _issues.Count(x => x.Severity == Severity.Erro && !x.Ignored), att = _issues.Count(x => x.Severity == Severity.Atencao && !x.Ignored);
            if (err == 0 && att == 0) { lSummary.Text = "● Estrutura sem não conformidades. Pode aprovar e gerar as pranchas."; lSummary.ForeColor = Theme.Ok; }
            else { lSummary.Text = Theme.Mark(err > 0 ? 2 : 1) + $"{err} erro(s) · {att} atenção(ões) · {_issues.Count(x => x.Fix != FixKind.None && !x.Ignored)} com correção automática"; lSummary.ForeColor = err > 0 ? Theme.Error : Theme.Warn; }
            bApprove.BackColor = err == 0 ? Theme.Ok : Theme.Accent;
            if (list.SelectedItems.Count == 0 && list.Items.Count > 0) list.Items[0].Selected = true;
            ShowSel();
        }

        void ShowSel()
        {
            var i = Sel();
            bFix.Enabled = i != null && i.Fix != FixKind.None && !i.Ignored;
            bFixCat.Enabled = bFix.Enabled;
            bShow.Enabled = i != null && i.Handles.Count > 0;
            bIgnore.Enabled = i != null;
            if (i == null) { lTitle.Text = ""; lDetail.Text = "Nenhum item."; lFix.Text = ""; return; }
            lTitle.Text = i.Title;
            lDetail.Text = i.Detail + (string.IsNullOrEmpty(i.Ref) ? "" : "\n\nReferência: " + i.Ref) + (i.Handles.Count > 0 ? $"\n\nPeças envolvidas: {i.Handles.Count} (Ver no desenho para selecionar)." : "");
            lFix.Text = i.Fix == FixKind.None ? "Sem correção automática — ajuste no modelo." : "Correção sugerida: " + i.FixLabel;
            lFix.ForeColor = i.Fix == FixKind.None ? Theme.TextMuted : Theme.Ok;
            bIgnore.Text = i.Ignored ? "Reativar" : "Ignorar";
        }
    }
}
