using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Cad;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>Importar do Cype3D: resumo do arquivo, troca de cada seção do Cype por um perfil HN e opções.</summary>
    public class ImportMapForm : Form
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        readonly CisModel _m;
        readonly DataGridView grid = new DataGridView();
        readonly CheckBox chkGrid = new CheckBox { Text = "Criar eixos e níveis a partir dos pilares", Checked = true, AutoSize = true };
        readonly TextBox tX = new TextBox { Width = 80, Text = "0" }, tY = new TextBox { Width = 80, Text = "0" }, tZ = new TextBox { Width = 80, Text = "0" };
        readonly Label lInfo = new Label { AutoSize = false, Font = Theme.Base };
        readonly Label lMiss = new Label { AutoSize = true, Font = Theme.Bold };
        readonly CheckBox chkTruss = new CheckBox { Text = "Reconstruir as treliças para fabricação", Checked = true, AutoSize = true };
        readonly CheckBox chkPurl = new CheckBox { Text = "Terças sobre os banzos", Checked = true, AutoSize = true };
        public CisImporter.Options Options = new CisImporter.Options();
        DataGridView _roles;

        public ImportMapForm(CisModel m, string fileName)
        {
            _m = m;
            Text = "HN METAL DET — Importar do Cype3D";
            Theme.StyleDialog(this, 860, 700,
                "Confira o perfil que o programa escolheu para cada seção do CYPE antes de importar.");
            Controls.Add(Theme.HeaderBand("Importar do CYPE 3D", fileName));

            double minX = m.Nodes.Count > 0 ? m.Nodes.Min(n => n.X) : 0, maxX = m.Nodes.Count > 0 ? m.Nodes.Max(n => n.X) : 0;
            double minY = m.Nodes.Count > 0 ? m.Nodes.Min(n => n.Y) : 0, maxY = m.Nodes.Count > 0 ? m.Nodes.Max(n => n.Y) : 0;
            double minZ = m.Nodes.Count > 0 ? m.Nodes.Min(n => n.Z) : 0, maxZ = m.Nodes.Count > 0 ? m.Nodes.Max(n => n.Z) : 0;
            lInfo.Text = $"{m.Nodes.Count} nós · {m.Bars.Count} barras · {m.Sections.Count} seções · {m.Nodes.Count(n => n.Support)} apoios\n" +
                         $"Dimensões: {(maxX - minX) / 1000:0.00} × {(maxY - minY) / 1000:0.00} m em planta, altura {(maxZ - minZ) / 1000:0.00} m   (unidade lida: 1 = {m.UnitToMm:0.###} mm)";
            lInfo.Location = new Point(16, 76); lInfo.Size = new Size(828, 38);
            Controls.Add(lInfo);

            grid.Location = new Point(16, 118); grid.Size = new Size(828, 170);
            grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.RowHeadersVisible = false;
            grid.BackgroundColor = Theme.Paper; grid.BorderStyle = BorderStyle.FixedSingle;
            grid.EnableHeadersVisualStyles = false; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            Theme.StyleGrid(grid);
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Navy; grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White; grid.ColumnHeadersDefaultCellStyle.Font = Theme.Bold;
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Seção no Cype3D", ReadOnly = true, FillWeight = 34 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tipo / medidas", ReadOnly = true, FillWeight = 26 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Barras", ReadOnly = true, FillWeight = 10 });
            grid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "Perfil HN (clique para trocar)", FillWeight = 30, FlatStyle = FlatStyle.Flat });
            foreach (var s in m.Sections.OrderByDescending(x => x.Count))
            {
                string dims = s.Kind + (s.Dims.Count > 0 ? "  " + string.Join("×", s.Dims.Take(4).Select(d => d.ToString("0.##", Br))) : "");
                int r = grid.Rows.Add(s.Name, dims, s.Count, string.IsNullOrEmpty(s.Mapped) ? (string.IsNullOrEmpty(s.Suggested) ? "— escolher —" : "≈ " + s.Suggested + "  (clique para confirmar)") : s.Mapped);
                grid.Rows[r].Tag = s;
            }
            grid.CellContentClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 3) return;
                var sec = (CisSection)grid.Rows[e.RowIndex].Tag;
                var kind = sec.Kind.Contains("BAR") || sec.Kind.Contains("ANGLE") ? MemberKind.Barra : MemberKind.Viga;
                string p = ProfilePicker.Pick(sec.Mapped ?? sec.Suggested ?? "", kind);
                if (p != null) { sec.Mapped = p; grid.Rows[e.RowIndex].Cells[3].Value = p; Refresh2(); }
            };
            Controls.Add(grid);

            // função proposta por grupo de peças (perfil + função): o usuário corrige antes de importar
            var roles = new DataGridView { Location = new Point(16, 316), Size = new Size(828, 190), AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
                BackgroundColor = Theme.Paper, BorderStyle = BorderStyle.FixedSingle, EnableHeadersVisualStyles = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, EditMode = DataGridViewEditMode.EditOnEnter };
            Theme.StyleGrid(roles);
            roles.ColumnHeadersDefaultCellStyle.BackColor = Theme.Navy; roles.ColumnHeadersDefaultCellStyle.ForeColor = Color.White; roles.ColumnHeadersDefaultCellStyle.Font = Theme.Bold;
            roles.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Grupo de peças (perfil · posição)", ReadOnly = true, FillWeight = 50 });
            roles.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Peças", ReadOnly = true, FillWeight = 10 });
            var cRole = new DataGridViewComboBoxColumn { HeaderText = "Função (camada, grupo e ligação proposta)", FillWeight = 40, FlatStyle = FlatStyle.Flat };
            cRole.Items.Add("(pela forma)"); foreach (string r0 in Roles.All) cRole.Items.Add(r0);
            roles.Columns.Add(cRole);
            foreach (var g in m.Bars.GroupBy(b => (b.Role ?? "") + "|" + b.Section.Name).OrderByDescending(g => g.Count()))
            {
                var b0 = g.First();
                bool vert = Math.Abs(b0.N2.Z - b0.N1.Z) > 0.99 * Math.Sqrt(Math.Pow(b0.N2.X - b0.N1.X, 2) + Math.Pow(b0.N2.Y - b0.N1.Y, 2) + Math.Pow(b0.N2.Z - b0.N1.Z, 2));
                bool flat = Math.Abs(b0.N2.Z - b0.N1.Z) < 20;
                string role = Roles.All.Contains(b0.Role ?? "") ? b0.Role : "(pela forma)";
                int r = roles.Rows.Add($"{b0.Section.Name}  ·  {(vert ? "vertical" : flat ? "horizontal" : "inclinada")}  ·  ex.: {b0.Name}", g.Count(), role);
                roles.Rows[r].Tag = g.ToList();
            }
            roles.DataError += (s, e) => { e.ThrowException = false; };
            Controls.Add(new Label { Text = "Função proposta para cada grupo — troque se o programa errou:", AutoSize = true, Font = Theme.Bold, Location = new Point(16, 294) });
            Controls.Add(roles);
            _roles = roles;
            int dy = 64;
            lMiss.Location = new Point(16, 454 + dy);
            Controls.Add(lMiss);

            chkGrid.Location = new Point(16, 484 + dy);
            Controls.Add(chkGrid);
            // o modelo de cálculo vem em eixos; marcadas, estas opções montam as peças como serão fabricadas
            chkTruss.Location = new Point(330, 484 + dy); Controls.Add(chkTruss);
            chkPurl.Location = new Point(620, 484 + dy); Controls.Add(chkPurl);
            var tip = new ToolTip();
            tip.SetToolTip(chkTruss, "Banzos contínuos em U deitado (abas para dentro), cantoneiras duplas dentro das abas, folga no nó, presilhas, emendas de fábrica e marcas. Desmarcado: cada barra entra no eixo, como no cálculo.");
            tip.SetToolTip(chkPurl, "Sobe cada terça para cima do banzo superior (ou da viga) e gira a alma com a água. No cálculo todas estão no eixo do banzo.");
            var lo = new Label { Text = "Deslocar a estrutura (mm):   X", AutoSize = true, Location = new Point(16, 516 + dy) };
            Controls.Add(lo);
            tX.Location = new Point(200, 512 + dy); Controls.Add(tX);
            Controls.Add(new Label { Text = "Y", AutoSize = true, Location = new Point(288, 516 + dy) }); tY.Location = new Point(304, 512 + dy); Controls.Add(tY);
            Controls.Add(new Label { Text = "Z", AutoSize = true, Location = new Point(392, 516 + dy) }); tZ.Location = new Point(408, 512 + dy); Controls.Add(tZ);

            var bOk = Theme.FlatButton("Importar", true, 120);
            var bCancel = Theme.FlatButton("Cancelar", false, 100);
            bOk.Location = new Point(620, 548 + dy); bCancel.Location = new Point(746, 548 + dy);
            bOk.Click += (s, e) =>
            {
                if (!Catalog.TryNum(tX.Text, out Options.OffsetX) || !Catalog.TryNum(tY.Text, out Options.OffsetY) || !Catalog.TryNum(tZ.Text, out Options.OffsetZ))
                { MessageBox.Show(this, "Deslocamento inválido (use números em mm).", "HN METAL DET"); return; }
                int miss = m.Sections.Count(x => string.IsNullOrEmpty(x.Mapped));
                if (miss > 0 && MessageBox.Show(this, $"{miss} seção(ões) sem perfil HN: as barras delas não serão importadas. Continuar?", "HN METAL DET", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                _roles.EndEdit();
                foreach (DataGridViewRow row in _roles.Rows)
                {
                    string role = Convert.ToString(row.Cells[2].Value);
                    foreach (var b in (System.Collections.Generic.List<CisBar>)row.Tag) b.Role = role == "(pela forma)" ? "" : role;
                }
                Options.CreateGrid = chkGrid.Checked;
                Options.RebuildTrusses = chkTruss.Checked; Options.PurlinsOnTop = chkPurl.Checked;
                DialogResult = DialogResult.OK; Close();
            };
            bCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(bOk); Controls.Add(bCancel);
            AcceptButton = bOk; CancelButton = bCancel;
            Controls.Add(Theme.TipLabel("As peças entram no eixo analítico do CYPE 3D (perfis duplos viram duas peças). A verificação que roda em seguida sugere subir terças para cima das vigas, ligações e travamentos. Confira as seções trocadas automaticamente (por nome ou por medidas)."));
            Refresh2();
        }

        void Refresh2()
        {
            int miss = _m.Sections.Count(x => string.IsNullOrEmpty(x.Mapped));
            lMiss.Text = miss == 0 ? "✓ Todas as seções têm perfil HN." : $"⚠ {miss} seção(ões) sem perfil HN — clique na coluna da direita para escolher.";
            lMiss.ForeColor = miss == 0 ? Theme.Ok : Theme.Warn;
        }
    }
}
