using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>Lista de material rápida: por perfil (ou por tipo e perfil), com exportação para Excel (CSV).</summary>
    public class BomForm : Form
    {
        readonly ModelSnapshot _snap;
        readonly string _dwgName;
        readonly DataGridView grid = new DataGridView();
        readonly DataGridView gridParts = new DataGridView();

        static void StyleGrid(DataGridView g)
        {
            g.ReadOnly = true; g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false; g.RowHeadersVisible = false;
            g.BackgroundColor = Theme.Paper; g.BorderStyle = BorderStyle.FixedSingle;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect; g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.EnableHeadersVisualStyles = false;
            Theme.StyleGrid(g);
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Navy; g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.Font = Theme.Bold;
            g.AlternatingRowsDefaultCellStyle.BackColor = Theme.Zebra;
        }
        readonly CheckBox chkKind = new CheckBox { Text = "Separar por tipo (pilares, vigas, barras)", AutoSize = true, Checked = true };
        readonly Label lTotal = new Label { AutoSize = true, Font = Theme.Big, ForeColor = Theme.Navy };
        readonly Label lWarn = new Label { AutoSize = true, Font = Theme.Small, ForeColor = Theme.Error, MaximumSize = new Size(700, 0) };
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        List<BomRow> _rows;
        List<PartRow> _parts = new List<PartRow>();

        public BomForm(ModelSnapshot snap, string dwgName)
        {
            _snap = snap; _dwgName = dwgName;
            Text = "HN METAL DET — Lista de material";
            Theme.StyleDialog(this, 780, 720,
                "Pesos pelos catálogos; chapas pela área líquida. Exporte para Excel para orçar.");
            string obra = string.IsNullOrWhiteSpace(snap.Project.Info.Obra) ? Path.GetFileNameWithoutExtension(dwgName) : snap.Project.Info.Obra;
            Controls.Add(Theme.HeaderBand("Lista de material", obra));

            chkKind.Location = new Point(18, 76);
            chkKind.CheckedChanged += (s, e) => Fill();
            Controls.Add(chkKind);

            grid.Location = new Point(18, 104);
            grid.Size = new Size(744, 260);
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.RowHeadersVisible = false;
            grid.BackgroundColor = Theme.Paper;
            grid.BorderStyle = BorderStyle.FixedSingle;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.EnableHeadersVisualStyles = false;
            Theme.StyleGrid(grid);
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Navy;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Font = Theme.Bold;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.Zebra;
            Controls.Add(grid);

            var lp = new Label { Text = "CHAPAS, FIXAÇÃO E ACESSÓRIOS", Font = Theme.Section, ForeColor = Theme.TextMuted, AutoSize = true, Location = new Point(18, 372) };
            Controls.Add(lp);
            StyleGrid(gridParts);
            gridParts.Location = new Point(18, 392);
            gridParts.Size = new Size(744, 190);
            Controls.Add(gridParts);
            lTotal.Location = new Point(18, 590);
            Controls.Add(lTotal);
            lWarn.Location = new Point(18, 618);
            Controls.Add(lWarn);

            var bCsv = Theme.FlatButton("Exportar para Excel…", true, 170);
            var bCopy = Theme.FlatButton("Copiar", false, 90);
            var bClose = Theme.FlatButton("Fechar", false, 90);
            bCsv.Location = new Point(ClientSize.Width - 370, ClientSize.Height - 44);
            bCopy.Location = new Point(ClientSize.Width - 192, ClientSize.Height - 44);
            bClose.Location = new Point(ClientSize.Width - 98, ClientSize.Height - 44);
            Controls.Add(bCsv); Controls.Add(bCopy); Controls.Add(bClose);
            CancelButton = bClose;
            bClose.DialogResult = DialogResult.Cancel;
            bCsv.Click += (s, e) => ExportCsv();
            bCopy.Click += (s, e) => { Clipboard.SetText(ToCsv('\t')); bCopy.Text = "Copiado ✓"; };

            var tip = Theme.HelpText("Peso nominal (catálogo × comprimento; chapas pela área), sem perdas. Graute e blocos em m³.");
            tip.Location = new Point(18, ClientSize.Height - 40); tip.MaximumSize = new Size(380, 0);
            Controls.Add(tip);

            Fill();
        }

        void Fill()
        {
            bool byKind = chkKind.Checked;
            _rows = Bom.Build(_snap.Members.Select(m => m.Data), byKind);
            grid.Columns.Clear();
            if (byKind) grid.Columns.Add("tipo", "Tipo");
            grid.Columns.Add("perfil", "Perfil");
            grid.Columns.Add("mat", "Material");
            grid.Columns.Add("qtd", "Qtd.");
            grid.Columns.Add("comp", "Compr. total (m)");
            grid.Columns.Add("kgm", "kg/m");
            grid.Columns.Add("peso", "Peso (kg)");
            foreach (DataGridViewColumn c in grid.Columns)
                if (c.Name == "qtd" || c.Name == "comp" || c.Name == "kgm" || c.Name == "peso")
                    c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            grid.Rows.Clear();
            foreach (var r in _rows)
            {
                var cells = new List<object>();
                if (byKind) cells.Add(r.Kind);
                cells.Add(r.Profile + (r.UnknownProfile ? "  (fora do catálogo)" : ""));
                cells.Add(r.Material);
                cells.Add(r.Count);
                cells.Add(r.TotalLengthM.ToString("N2", Br));
                cells.Add(r.KgM.ToString("N2", Br));
                cells.Add(r.TotalKg.ToString("N1", Br));
                int i = grid.Rows.Add(cells.ToArray());
                if (r.UnknownProfile) grid.Rows[i].DefaultCellStyle.ForeColor = Theme.Error;
            }
            // chapas, fixação e acessórios
            _parts = Bom.BuildParts(_snap.Parts.Select(x => x.Data));
            gridParts.Columns.Clear(); gridParts.Rows.Clear();
            gridParts.Columns.Add("tipo", "Tipo"); gridParts.Columns.Add("item", "Item"); gridParts.Columns.Add("mat", "Material");
            gridParts.Columns.Add("qtd", "Qtd."); gridParts.Columns.Add("q", "Quant."); gridParts.Columns.Add("un", "Un."); gridParts.Columns.Add("peso", "Peso (kg)");
            gridParts.Columns[1].FillWeight = 180;
            foreach (var c in new[] { "qtd", "q", "peso" }) gridParts.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            foreach (var r in _parts)
                gridParts.Rows.Add(r.Kind, r.Group, r.Material, r.Count, r.Quantity.ToString(r.Unit == "un" ? "N0" : "N2", Br), r.Unit,
                    r.TotalKg > 0 ? r.TotalKg.ToString("N1", Br) : "—");

            double kgProf = _rows.Sum(r => r.TotalKg), m = _rows.Sum(r => r.TotalLengthM);
            double kgParts = _parts.Where(r => r.Kind != "Telhas").Sum(r => r.TotalKg);
            double kgRoof = _parts.Where(r => r.Kind == "Telhas").Sum(r => r.TotalKg);
            int n = _rows.Sum(r => r.Count);
            double kg = kgProf + kgParts;
            lTotal.Text = string.Format(Br, "Aço: {0:N0} kg  (perfis {1:N0} + ligações {2:N0})  ·  {3} perfis, {4:N1} m", kg, kgProf, kgParts, n, m)
                          + (kgRoof > 0 ? string.Format(Br, "  ·  telhas {0:N0} kg", kgRoof) : "");
            int unk = _rows.Where(r => r.UnknownProfile).Sum(r => r.Count);
            lWarn.Text = unk > 0 ? $"{unk} peça(s) com perfil fora do catálogo não entram no peso. Corrija em Propriedades." : "";
        }

        string ToCsv(char sep)
        {
            var sb = new StringBuilder();
            var info = _snap.Project.Info;
            if (sep == ';')
            {
                sb.AppendLine($"HN Engenharia — Lista de material{sep}");
                sb.AppendLine($"Obra{sep}{info.Obra}");
                sb.AppendLine($"Cliente{sep}{info.Cliente}");
                sb.AppendLine($"Data{sep}{DateTime.Now:dd/MM/yyyy}");
                sb.AppendLine();
            }
            var headers = grid.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText);
            sb.AppendLine(string.Join(sep.ToString(), headers));
            foreach (DataGridViewRow r in grid.Rows)
                sb.AppendLine(string.Join(sep.ToString(), r.Cells.Cast<DataGridViewCell>().Select(c => Convert.ToString(c.Value, Br))));
            if (gridParts.Rows.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Chapas, fixação e acessórios");
                sb.AppendLine(string.Join(sep.ToString(), gridParts.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText)));
                foreach (DataGridViewRow r in gridParts.Rows)
                    sb.AppendLine(string.Join(sep.ToString(), r.Cells.Cast<DataGridViewCell>().Select(c => Convert.ToString(c.Value, Br))));
            }
            sb.AppendLine();
            sb.AppendLine(lTotal.Text);
            return sb.ToString();
        }

        void ExportCsv()
        {
            using (var dlg = new SaveFileDialog
            {
                Filter = "Planilha CSV (Excel)|*.csv",
                FileName = "Lista de material - " + (string.IsNullOrWhiteSpace(_snap.Project.Info.Obra) ? Path.GetFileNameWithoutExtension(_dwgName) : _snap.Project.Info.Obra) + ".csv"
            })
            {
                try { dlg.InitialDirectory = Path.GetDirectoryName(_dwgName); } catch { }
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dlg.FileName, ToCsv(';'), new UTF8Encoding(true));  // BOM: Excel reconhece acentos
                    if (MessageBox.Show(this, "Lista exportada. Abrir no Excel agora?", "HN METAL DET", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                        System.Diagnostics.Process.Start(dlg.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Não consegui gravar o arquivo (está aberto no Excel?)\n\n" + ex.Message, "HN METAL DET", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }
}
