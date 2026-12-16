using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Cad;

namespace HnMetal.UI
{
    /// <summary>Sugestões de agrupamento: o usuário marca o que quer agrupar.</summary>
    public class GroupsForm : Form
    {
        readonly List<GroupSuggestion> _s;
        readonly ListView list = new ListView { View = View.Details, CheckBoxes = true, FullRowSelect = true, ShowGroups = true, BorderStyle = BorderStyle.FixedSingle };
        readonly Label lDesc = new Label { AutoSize = false, Font = Theme.Base };
        public string ShowHandlesOf;   // nome da sugestão para ver no desenho
        public List<GroupSuggestion> Chosen => _s.Where(x => x.Selected && !x.Informative).ToList();

        public GroupsForm(List<GroupSuggestion> sugg, int existing)
        {
            _s = sugg;
            Text = "HN METAL DET — Grupos de peças iguais";
            Theme.StyleDialog(this, 820, 600,
                "Marque os conjuntos de peças iguais que devem andar juntos. Dá para desagrupar depois.");
            Controls.Add(Theme.HeaderBand("Grupos de peças iguais", "Alterar uma peça agrupada pergunta se aplica às demais — escolha o que agrupar"));
            var lTop = new Label { AutoSize = true, Location = new Point(16, 76), Font = Theme.Bold,
                Text = existing > 0 ? $"{existing} peça(s) já estão em grupos. Agrupar de novo substitui o grupo delas." : "Nenhuma peça agrupada ainda." };
            Controls.Add(lTop);
            list.Location = new Point(16, 100); list.Size = new Size(788, 330);
            list.Columns.Add("Grupo", 300); list.Columns.Add("Peças", 70); list.Columns.Add("Descrição", 400);
            foreach (var cat in sugg.GroupBy(x => x.Category))
            {
                var g = new ListViewGroup(cat.Key);
                list.Groups.Add(g);
                foreach (var x in cat)
                {
                    var it = new ListViewItem(new[] { x.Name, x.Handles.Count.ToString(), x.Description }, g) { Tag = x, Checked = x.Selected };
                    if (x.Informative) it.ForeColor = Theme.TextMuted;
                    list.Items.Add(it);
                }
            }
            list.ItemChecked += (s, e) => { if (e.Item.Tag is GroupSuggestion x) { if (x.Informative) e.Item.Checked = false; x.Selected = e.Item.Checked; } };
            list.SelectedIndexChanged += (s, e) =>
            {
                var x = list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as GroupSuggestion : null;
                lDesc.Text = x == null ? "" : x.Description + (x.Informative ? "\n(Informativo: ligações iguais são editadas em lote pelo Editar ligação.)" : "");
            };
            Controls.Add(list);
            lDesc.Location = new Point(16, 436); lDesc.Size = new Size(788, 50);
            Controls.Add(lDesc);

            var bAll = Theme.FlatButton("Marcar tudo", false, 110);
            var bNone = Theme.FlatButton("Desmarcar", false, 100);
            var bShow = Theme.FlatButton("Ver no desenho", false, 130);
            var bOk = Theme.FlatButton("Agrupar marcados", true, 160);
            var bCancel = Theme.FlatButton("Fechar", false, 90);
            bAll.Location = new Point(16, 492); bNone.Location = new Point(132, 492); bShow.Location = new Point(238, 492);
            bOk.Location = new Point(616, 492); bCancel.Location = new Point(714, 492);
            bAll.Click += (s, e) => { foreach (ListViewItem it in list.Items) if (!((GroupSuggestion)it.Tag).Informative) it.Checked = true; };
            bNone.Click += (s, e) => { foreach (ListViewItem it in list.Items) it.Checked = false; };
            bShow.Click += (s, e) =>
            {
                if (list.SelectedItems.Count == 0) return;
                ShowHandlesOf = ((GroupSuggestion)list.SelectedItems[0].Tag).Name;
                DialogResult = DialogResult.Retry; Close();
            };
            bOk.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            bCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(bAll); Controls.Add(bNone); Controls.Add(bShow); Controls.Add(bOk); Controls.Add(bCancel);
            Controls.Add(Theme.TipLabel("Treliças iguais: cada função (banzo superior, banzo inferior, diagonais, montantes) vira um subgrupo — trocar o perfil de um banzo troca o de todos os banzos iguais. Desagrupe com HN_DESAGRUPAR."));
        }
    }
}
