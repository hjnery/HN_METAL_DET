using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>Dados da obra (vão para carimbos e listas).</summary>
    public class ProjectForm : Form
    {
        public ProjectInfo Result { get; private set; }

        readonly TextBox tObra = new TextBox(), tCliente = new TextBox(), tLocal = new TextBox(),
                         tResp = new TextBox(), tCrea = new TextBox(), tNum = new TextBox(), tObs = new TextBox();
        readonly ComboBox cMat = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly Label lErr = new Label { ForeColor = Theme.Error, AutoSize = true, Font = Theme.Small };

        public ProjectForm(ProjectInfo info)
        {
            Text = "HN METAL DET — Dados da obra";
            Theme.StyleDialog(this, 880, 500,
                "Obra e Cliente são obrigatórios. O número do projeto vira prefixo das pranchas.");
            Controls.Add(Theme.HeaderBand("Dados da obra", "Aparecem no carimbo das pranchas e nas listas de material"));

            var flow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, WrapContents = true, AutoScroll = true,
                Location = new Point(20, 76), Size = new Size(840, 360), BackColor = Theme.Concrete
            };
            Controls.Add(flow);

            void Field(string label, Control c, string help = null, int w = 400)
            {
                flow.Controls.Add(Theme.FieldLabel(label));
                c.Width = w; c.Font = Theme.Base;
                flow.Controls.Add(c);
                if (help != null) flow.Controls.Add(Theme.HelpText(help));
            }

            Field("Obra *", tObra, "Nome que aparece no carimbo. Ex.: Galpão industrial — Lote 12");
            Field("Cliente *", tCliente);
            Field("Local", tLocal, "Cidade/UF ou endereço");
            Field("Responsável técnico", tResp, null, 260);
            Field("CREA", tCrea, null, 180);
            flow.SetFlowBreak(tCrea, true);   // segunda coluna: número, material e observações
            Field("Número do projeto", tNum, "Usado como prefixo das pranchas. Ex.: HN-2026-031", 180);
            cMat.Items.AddRange(Catalog.Materials.Select(m => (object)m.Name).ToArray());
            Field("Material padrão das peças", cMat, "Cada peça pode ter o seu; este é o sugerido ao lançar.", 260);
            tObs.Multiline = true; tObs.Height = 48;
            Field("Observações", tObs);
            flow.Controls.Add(lErr);

            tObra.Text = info.Obra; tCliente.Text = info.Cliente; tLocal.Text = info.Local;
            tResp.Text = info.Responsavel; tCrea.Text = info.Crea; tNum.Text = info.Numero; tObs.Text = info.Observacoes;
            int mi = cMat.Items.IndexOf(info.MaterialPadrao);
            cMat.SelectedIndex = mi >= 0 ? mi : (cMat.Items.Count > 0 ? 0 : -1);

            var ok = Theme.FlatButton("Gravar", true, 110);
            var cancel = Theme.FlatButton("Cancelar", false, 100);
            ok.Location = new Point(ClientSize.Width - 230, ClientSize.Height - 46);
            cancel.Location = new Point(ClientSize.Width - 115, ClientSize.Height - 46);
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += (s, e) => Save();
        }

        void Save()
        {
            if (string.IsNullOrWhiteSpace(tObra.Text) || string.IsNullOrWhiteSpace(tCliente.Text))
            {
                lErr.Text = "Preencha pelo menos Obra e Cliente (campos com *).";
                (string.IsNullOrWhiteSpace(tObra.Text) ? tObra : tCliente).Focus();
                return;
            }
            Result = new ProjectInfo
            {
                Obra = tObra.Text.Trim(), Cliente = tCliente.Text.Trim(), Local = tLocal.Text.Trim(),
                Responsavel = tResp.Text.Trim(), Crea = tCrea.Text.Trim(), Numero = tNum.Text.Trim(),
                MaterialPadrao = cMat.SelectedItem as string ?? "", Observacoes = tObs.Text.Trim()
            };
            if (!string.IsNullOrEmpty(Result.MaterialPadrao)) { Settings.Material = Result.MaterialPadrao; Settings.Save(); }
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
