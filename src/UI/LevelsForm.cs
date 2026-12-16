using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>Tabela de níveis com pré-visualização em corte.</summary>
    public class LevelsForm : Form
    {
        public List<Level> Result { get; private set; }
        public bool ShowReference => chkRef.Checked;

        readonly DataGridView grid = new DataGridView();
        readonly CheckBox chkRef = new CheckBox { Text = "Desenhar a malha 3D de referência (recomendado)", AutoSize = true };
        readonly Label lErr = new Label { ForeColor = Theme.Error, AutoSize = true, Font = Theme.Small, MaximumSize = new Size(380, 0) };
        readonly Panel preview = new DoubleBufferedPanel { BackColor = Color.White };
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public LevelsForm(List<Level> levels, bool showRef)
        {
            Text = "HN METAL DET — Níveis";
            Theme.StyleDialog(this, 760, 540,
                "Um nível por linha, em milímetros. O nome aparece nas elevações e nos assistentes.");
            Controls.Add(Theme.HeaderBand("Níveis", "Cotas em milímetros. Base dos pilares, mezanino, topo dos pilares, cumeeira..."));

            var presets = new FlowLayoutPanel { Location = new Point(18, 76), Size = new Size(400, 34), FlowDirection = FlowDirection.LeftToRight };
            presets.Controls.Add(new Label { Text = "Modelos:", AutoSize = true, Margin = new Padding(0, 7, 6, 0), ForeColor = Theme.TextMuted });
            presets.Controls.Add(PresetButton("Galpão", new[] { ("Base", 0.0), ("Topo dos pilares", 8000.0), ("Cumeeira", 10000.0) }));
            presets.Controls.Add(PresetButton("Mezanino", new[] { ("Base", 0.0), ("Mezanino", 3000.0), ("Cobertura", 6500.0) }));
            presets.Controls.Add(PresetButton("Edifício 3 pav.", new[] { ("Térreo", 0.0), ("1º pavimento", 3500.0), ("2º pavimento", 7000.0), ("Cobertura", 10500.0) }));
            Controls.Add(presets);

            grid.Location = new Point(18, 114);
            grid.Size = new Size(400, 260);
            grid.BackgroundColor = Theme.Paper;
            grid.BorderStyle = BorderStyle.FixedSingle;
            grid.RowHeadersVisible = false;
            grid.AllowUserToResizeRows = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.EnableHeadersVisualStyles = false;
            Theme.StyleGrid(grid);
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Navy;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Font = Theme.Bold;
            grid.Columns.Add("nome", "Nome do nível");
            grid.Columns.Add("cota", "Cota (mm)");
            grid.Columns[0].FillWeight = 65;
            grid.Columns[1].FillWeight = 35;
            grid.Columns[1].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            foreach (var l in levels.OrderBy(x => x.Elevation)) grid.Rows.Add(l.Name, l.Elevation.ToString("0.##", Br));
            grid.CellValueChanged += (s, e) => CheckRows(out _);
            grid.RowsRemoved += (s, e) => CheckRows(out _);
            Controls.Add(grid);

            var help = Theme.HelpText("Clique na última linha (em branco) para adicionar. Para apagar: selecione a linha e tecle Delete. A ordem não importa: o programa ordena pela cota.");
            help.Location = new Point(18, 380); help.MaximumSize = new Size(400, 0);
            Controls.Add(help);

            chkRef.Location = new Point(18, 420);
            chkRef.Checked = showRef;
            Controls.Add(chkRef);
            lErr.Location = new Point(18, 446);
            Controls.Add(lErr);

            preview.Location = new Point(434, 76);
            preview.Size = new Size(308, 380);
            preview.Paint += PaintPreview;
            Controls.Add(preview);

            var ok = Theme.FlatButton("Gravar níveis", true, 130);
            var cancel = Theme.FlatButton("Cancelar", false, 100);
            ok.Location = new Point(ClientSize.Width - 250, ClientSize.Height - 44);
            cancel.Location = new Point(ClientSize.Width - 112, ClientSize.Height - 44);
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += (s, e) => Save();

            CheckRows(out _);
        }

        Button PresetButton(string name, (string, double)[] items)
        {
            var b = Theme.FlatButton(name, false);
            b.AutoSize = true; b.Height = 26;
            b.Click += (s, e) =>
            {
                if (grid.Rows.Cast<DataGridViewRow>().Any(r => !r.IsNewRow) &&
                    MessageBox.Show(this, "Substituir os níveis da tabela pelo modelo \"" + name + "\"?", "HN METAL DET",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                grid.Rows.Clear();
                foreach (var it in items) grid.Rows.Add(it.Item1, it.Item2.ToString("0", Br));
                CheckRows(out _);
            };
            return b;
        }

        bool CheckRows(out List<Level> list)
        {
            list = new List<Level>();
            string err = null;
            foreach (DataGridViewRow r in grid.Rows)
            {
                if (r.IsNewRow) continue;
                string name = (r.Cells[0].Value as string ?? Convert.ToString(r.Cells[0].Value) ?? "").Trim();
                string cota = Convert.ToString(r.Cells[1].Value ?? "").Trim();
                if (name == "" && cota == "") continue;
                if (name == "") { err = "Há um nível sem nome."; continue; }
                if (!Catalog.TryNum(cota, out double z)) { err = $"Cota de \"{name}\" não é um número (em mm)."; continue; }
                list.Add(new Level { Name = name, Elevation = z });
            }
            if (err == null && list.GroupBy(l => l.Name.ToUpperInvariant()).Any(g => g.Count() > 1)) err = "Há nomes de nível repetidos.";
            if (err == null && list.GroupBy(l => Math.Round(l.Elevation)).Any(g => g.Count() > 1)) err = "Há dois níveis na mesma cota.";
            if (err == null && list.Count == 1) err = "Defina ao menos 2 níveis (base e topo) para lançar pilares entre eles.";
            if (err == null && list.Any(l => Math.Abs(l.Elevation) > 0 && Math.Abs(l.Elevation) < 100))
                err = "Cota menor que 100 mm: lembre que os valores são em milímetros (3 m = 3000).";
            lErr.Text = err ?? "";
            lErr.ForeColor = err != null && err.StartsWith("Cota menor") ? Theme.Warn : Theme.Error;
            _preview = list.OrderBy(l => l.Elevation).ToList();
            preview.Invalidate();
            return err == null || err.StartsWith("Cota menor") || err.StartsWith("Defina ao menos");
        }

        List<Level> _preview = new List<Level>();

        void PaintPreview(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            using (var pen = new Pen(Theme.Line)) g.DrawRectangle(pen, 0, 0, preview.Width - 1, preview.Height - 1);
            if (_preview.Count == 0)
            {
                TextRenderer.DrawText(g, "Adicione níveis ou escolha um modelo.", Theme.Small, preview.ClientRectangle, Theme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            double zmin = Math.Min(0, _preview.First().Elevation), zmax = Math.Max(_preview.Last().Elevation, zmin + 1000);
            float top = 30, bottom = preview.Height - 30;
            float Y(double z) => bottom - (float)((z - zmin) / (zmax - zmin)) * (bottom - top);
            float x0 = 70, x1 = preview.Width - 30;

            // pórtico esquemático
            using (var col = new Pen(Theme.Navy2, 4))
            {
                g.DrawLine(col, x0 + 20, Y(zmin), x0 + 20, Y(_preview.Last().Elevation));
                g.DrawLine(col, x1 - 20, Y(zmin), x1 - 20, Y(_preview.Last().Elevation));
            }
            using (var lvPen = new Pen(Theme.Cyan, 1) { DashStyle = DashStyle.Dash })
            using (var txt = new SolidBrush(Theme.Text))
            using (var muted = new SolidBrush(Theme.TextMuted))
            {
                foreach (var l in _preview)
                {
                    float y = Y(l.Elevation);
                    g.DrawLine(lvPen, x0, y, x1, y);
                    g.FillPolygon(new SolidBrush(Theme.Cyan), new[] { new PointF(x0 - 8, y - 8), new PointF(x0, y), new PointF(x0 - 16, y) });
                    g.DrawString(l.Name, Theme.Small, txt, x0 + 26, y - 16);
                    g.DrawString(l.Elevation.ToString("+0;-0;±0", Br), Theme.Small, muted, 6, y - 7);
                }
            }
        }

        void Save()
        {
            if (!CheckRows(out var list)) return;
            Result = list.OrderBy(l => l.Elevation).ToList();
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
