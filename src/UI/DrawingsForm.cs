using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>
    /// HN_DESENHO: lista os desenhos que o modelo permite gerar (eixos, locação, plantas, elevações, peças, ligações, chapas),
    /// cada um com a escala proposta para o tipo. O usuário marca os que quer e pode trocar a escala antes de desenhar.
    /// </summary>
    public class DrawingsForm : Form
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        readonly ListView list = new ListView { View = View.Details, CheckBoxes = true, FullRowSelect = true, ShowGroups = true, BorderStyle = BorderStyle.FixedSingle, HideSelection = false };
        readonly ComboBox cbScale = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
        readonly Label lInfo = new Label { AutoSize = false, Font = Theme.Base };
        public List<SheetView> Chosen => list.Items.Cast<ListViewItem>().Where(i => i.Checked).Select(i => (SheetView)i.Tag).ToList();
        /// <summary>Vistas cuja escala foi trocada na janela (as anotações precisam ser refeitas na nova escala).</summary>
        public HashSet<SheetView> Rescaled = new HashSet<SheetView>();

        public DrawingsForm(List<SheetView> views, DrawingKind? only = null)
        {
            Text = "HN METAL DET — Gerar desenhos";
            Theme.StyleDialog(this, 860, 640,
                "Marque o que desenhar. Os desenhos saem no Model, ao lado da estrutura, prontos para as pranchas.");
            Controls.Add(Theme.HeaderBand("Gerar desenhos", "Cada desenho sai no Model em verdadeira grandeza, com cotas, chamadas, título e escala"));
            list.Location = new Point(16, 84); list.Size = new Size(828, 400);
            list.Columns.Add("Desenho", 520); list.Columns.Add("Escala", 80); list.Columns.Add("Tamanho no papel (mm)", 200);
            var order = new[] { DrawingKind.Eixos, DrawingKind.Locacao, DrawingKind.Planta, DrawingKind.Elevacao, DrawingKind.Peca, DrawingKind.CortePeca, DrawingKind.Ligacao, DrawingKind.Chapa, DrawingKind.Ampliado, DrawingKind.Perspectiva };
            foreach (var k in order)
            {
                var vs = views.Where(v => v.DKind == k).ToList();
                if (vs.Count == 0) continue;
                ScaleStd.Range(k, out double def, out double mn, out double mx);
                var g = new ListViewGroup($"{Plural(k)} — padrão 1:{def:0} (faixa 1:{mn:0} a 1:{mx:0})");
                list.Groups.Add(g);
                foreach (var v in vs)
                {
                    var it = new ListViewItem(new[] { v.Title, "1:" + v.Scale.ToString("0", Br), PaperSize(v) }, g) { Tag = v, Checked = only.HasValue && only.Value == k };
                    list.Items.Add(it);
                }
            }
            Controls.Add(list);

            var lS = new Label { Text = "Escala do desenho selecionado:", AutoSize = true, Location = new Point(16, 496), Font = Theme.Base };
            cbScale.Location = new Point(210, 492);
            foreach (var s in ScaleStd.Series) cbScale.Items.Add("1:" + s.ToString("0", Br));
            Controls.Add(lS); Controls.Add(cbScale);
            lInfo.Location = new Point(316, 494); lInfo.Size = new Size(528, 36);
            Controls.Add(lInfo);
            list.SelectedIndexChanged += (s, e) =>
            {
                var v = Sel();
                if (v == null) { lInfo.Text = ""; return; }
                _loading = true; cbScale.SelectedItem = "1:" + v.Scale.ToString("0", Br); _loading = false;
                ScaleStd.Range(v.DKind, out double def, out double mn, out double mx);
                lInfo.Text = $"{ScaleStd.Name(v.DKind)}: escala proposta pelo tipo e pelo tamanho. Textos de 5 mm e títulos de 10 mm no papel em qualquer escala.";
            };
            cbScale.SelectedIndexChanged += (s, e) =>
            {
                if (_loading || list.SelectedItems.Count == 0 || cbScale.SelectedItem == null) return;
                double sc = double.Parse(cbScale.SelectedItem.ToString().Substring(2), Br);
                foreach (ListViewItem it in list.SelectedItems)
                {
                    var v = (SheetView)it.Tag;
                    if (Math.Abs(v.Scale - sc) < 1e-9) continue;
                    v.Rescale(sc); Rescaled.Add(v);
                    it.SubItems[1].Text = "1:" + sc.ToString("0", Br); it.SubItems[2].Text = PaperSize(v);
                }
            };

            var bAll = Theme.FlatButton("Marcar grupo", false, 120);
            var bNone = Theme.FlatButton("Desmarcar tudo", false, 130);
            var bOk = Theme.FlatButton("Desenhar marcados", true, 170);
            var bCancel = Theme.FlatButton("Fechar", false, 90);
            bAll.Location = new Point(16, 540); bNone.Location = new Point(142, 540); bOk.Location = new Point(576, 540); bCancel.Location = new Point(754, 540);
            bAll.Click += (s, e) =>
            {
                var g = list.SelectedItems.Count > 0 ? list.SelectedItems[0].Group : null;
                foreach (ListViewItem it in list.Items) if (g == null || it.Group == g) it.Checked = true;
            };
            bNone.Click += (s, e) => { foreach (ListViewItem it in list.Items) it.Checked = false; };
            bOk.Click += (s, e) => { if (Chosen.Count == 0) { lInfo.Text = "Marque ao menos um desenho."; return; } DialogResult = DialogResult.OK; Close(); };
            bCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(bAll); Controls.Add(bNone); Controls.Add(bOk); Controls.Add(bCancel);
            Controls.Add(Theme.TipLabel("Os desenhos ficam em camadas HND_* à direita do modelo e não são apagados quando você gera as pranchas. Depois é só criar a viewport na escala indicada no título e ajustar na prancha."));
        }

        /// <summary>Marca os desenhos indicados (o que estava selecionado no modelo) e mostra o primeiro.</summary>
        public void Precheck(List<SheetView> vs)
        {
            ListViewItem firstIt = null;
            foreach (ListViewItem it in list.Items)
                if (vs.Contains((SheetView)it.Tag)) { it.Checked = true; if (firstIt == null) firstIt = it; }
            if (firstIt != null) { firstIt.Selected = true; firstIt.EnsureVisible(); }
        }

        bool _loading;
        SheetView Sel() => list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as SheetView : null;
        static string PaperSize(SheetView v) => $"{v.PaperW:0} × {v.PaperH:0}";
        static string Plural(DrawingKind k) =>
            k == DrawingKind.Eixos ? "Eixos" : k == DrawingKind.Locacao ? "Locação" : k == DrawingKind.Planta ? "Plantas" : k == DrawingKind.Elevacao ? "Elevações"
            : k == DrawingKind.Peca ? "Peças" : k == DrawingKind.CortePeca ? "Cortes das peças" : k == DrawingKind.Ligacao ? "Ligações" : k == DrawingKind.Chapa ? "Chapas"
            : k == DrawingKind.Ampliado ? "Detalhes ampliados" : "Perspectiva";
    }
}
