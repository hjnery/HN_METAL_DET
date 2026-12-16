using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Cad;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>Auditoria das pranchas: lista por prancha, ir para a prancha, verificar de novo e aprovar.</summary>
    public class SheetAuditForm : Form
    {
        public string GoTo;          // número da prancha para abrir (o comando abre e volta)
        public bool Approved;
        readonly ListView list = new ListView { View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, BorderStyle = BorderStyle.FixedSingle, ShowGroups = true };
        readonly Func<List<SheetIssue>> _rerun;
        readonly Label lSum = new Label { AutoSize = true, Font = Theme.Bold };
        readonly Label lDet = new Label { AutoSize = false, Font = Theme.Base };
        readonly CheckedListBox manual = new CheckedListBox { CheckOnClick = true, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Small };
        readonly Button bApprove = Theme.FlatButton("Aprovar pranchas ✓", true, 170);

        public SheetAuditForm(List<SheetIssue> issues, int sheets, Func<List<SheetIssue>> rerun)
        {
            _rerun = rerun;
            Text = "HN METAL DET — Auditoria das pranchas";
            Theme.StyleDialog(this, 920, 640,
                "Dois cliques num item levam à prancha. Corrija, verifique de novo e só então aprove.");
            Controls.Add(Theme.HeaderBand("Auditoria das pranchas", $"{sheets} pranchas — escala, títulos, cotas, carimbo, notas e plotagem"));
            lSum.Location = new Point(16, 76); Controls.Add(lSum);
            list.Location = new Point(16, 100); list.Size = new Size(540, 380);
            list.Columns.Add("", 26); list.Columns.Add("Item", 360); list.Columns.Add("Prancha", 130);
            list.SelectedIndexChanged += (s, e) => { var i = Sel(); lDet.Text = i == null ? "" : i.Title + "\n\n" + i.Detail; };
            list.DoubleClick += (s, e) => Go();
            Controls.Add(list);
            lDet.Location = new Point(16, 488); lDet.Size = new Size(540, 60);
            Controls.Add(lDet);

            var lm = new Label { Text = "CONFERÊNCIA VISUAL (marque após olhar)", Font = Theme.Section, ForeColor = Theme.TextMuted, AutoSize = true, Location = new Point(572, 100) };
            Controls.Add(lm);
            manual.Location = new Point(572, 120); manual.Size = new Size(332, 260);
            foreach (var t in new[] {
                "Todas as peças aparecem desenhadas",
                "Vistas em escala e legíveis na impressão",
                "Títulos e escalas embaixo de cada vista",
                "Cotas entre eixos e níveis corretos",
                "Detalhes de ligação com dados conferidos",
                "Carimbo: obra, cliente, responsável, CREA, data",
                "Notas gerais conferidas para esta obra",
                "Lista de material confere com o modelo",
                "Nenhum texto sobreposto a desenho" }) manual.Items.Add(t);
            manual.ItemCheck += (s, e) => { if (IsHandleCreated) BeginInvoke((Action)UpdateApprove); };
            Shown += (s, e) => UpdateApprove();
            Controls.Add(manual);

            var bGo = Theme.FlatButton("Ir para a prancha", false, 140);
            var bRe = Theme.FlatButton("Verificar de novo", false, 140);
            var bClose = Theme.FlatButton("Fechar", false, 90);
            bGo.Location = new Point(572, 392); bRe.Location = new Point(720, 392);
            bApprove.Location = new Point(620, 556); bClose.Location = new Point(814, 556);
            bGo.Click += (s, e) => Go();
            bRe.Click += (s, e) => Fill(_rerun());
            bApprove.Click += (s, e) =>
            {
                int err = Current.Count(x => x.Severity == Severity.Erro);
                if (err > 0 && MessageBox.Show(this, $"Há {err} erro(s) nas pranchas. Aprovar mesmo assim?", "HN METAL DET", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                Approved = true; DialogResult = DialogResult.OK; Close();
            };
            bClose.Click += (s, e) => Close();
            Controls.Add(bGo); Controls.Add(bRe); Controls.Add(bApprove); Controls.Add(bClose);
            Controls.Add(Theme.TipLabel("Ir para a prancha abre o layout no ZWCAD; feche a conferência com Enter na linha de comando para voltar aqui. Ajustes finos (mover um texto, uma vista) podem ser feitos direto no layout."));
            Fill(issues);
        }

        List<SheetIssue> Current = new List<SheetIssue>();
        public bool[] ManualChecks { get => Enumerable.Range(0, manual.Items.Count).Select(manual.GetItemChecked).ToArray(); set { if (value != null) for (int i = 0; i < value.Length && i < manual.Items.Count; i++) manual.SetItemChecked(i, value[i]); } }

        SheetIssue Sel() => list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as SheetIssue : null;

        void Go()
        {
            var i = Sel();
            if (i == null || i.Sheet.Length == 0 || i.Sheet == "Conjunto" || i.Sheet == "Carimbo" || i.Sheet == "Plotagem") return;
            GoTo = i.Sheet; DialogResult = DialogResult.Retry; Close();
        }

        void Fill(List<SheetIssue> issues)
        {
            Current = issues;
            list.BeginUpdate(); list.Items.Clear(); list.Groups.Clear();
            foreach (var g in issues.GroupBy(x => x.Sheet))
            {
                var grp = new ListViewGroup(g.Key.Length == 0 ? "Geral" : g.Key); list.Groups.Add(grp);
                foreach (var i in g.OrderByDescending(x => x.Severity))
                {
                    var it = new ListViewItem(new[] { i.Severity == Severity.Erro ? "✗" : i.Severity == Severity.Atencao ? "!" : "✓", i.Title, i.Sheet }, grp) { Tag = i };
                    it.ForeColor = i.Severity == Severity.Erro ? Theme.Error : i.Severity == Severity.Atencao ? Theme.Warn : Theme.Ok;
                    it.Text = Theme.Mark(i.Severity == Severity.Erro ? 2 : i.Severity == Severity.Atencao ? 1 : 0) + it.Text;
                    list.Items.Add(it);
                }
            }
            list.EndUpdate();
            UpdateApprove();
        }

        void UpdateApprove()
        {
            int err = Current.Count(x => x.Severity == Severity.Erro), att = Current.Count(x => x.Severity == Severity.Atencao);
            int left = manual.Items.Count - manual.CheckedItems.Count;
            lSum.Text = err + att == 0 ? "✓ Conferência automática sem pendências." : $"{err} erro(s) · {att} atenção(ões)";
            lSum.ForeColor = err > 0 ? Theme.Error : att > 0 ? Theme.Warn : Theme.Ok;
            bApprove.Enabled = left == 0;
            bApprove.Text = left == 0 ? "Aprovar pranchas ✓" : $"Falta conferir {left}";
        }
    }
}
