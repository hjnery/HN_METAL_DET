using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>
    /// Bibliotecas de perfis: escolher quais ficam ativas, criar uma própria a partir de outra
    /// e editar os perfis da biblioteca própria (as de fábrica ficam protegidas).
    /// </summary>
    public class LibraryForm : Form
    {
        readonly CheckedListBox list = new CheckedListBox { CheckOnClick = true, IntegralHeight = false };
        readonly Label lInfo = new Label { AutoSize = false, Font = Theme.Small, ForeColor = Theme.Text };
        readonly Button bNew, bEdit, bFolder, bDelete;
        public bool Changed { get; private set; }

        public LibraryForm()
        {
            Text = "HN METAL DET — Bibliotecas de perfis";
            Theme.StyleDialog(this, 720, 470,
                "Nome repetido em duas bibliotecas ativas: vale o da primeira. Bibliotecas próprias podem ser editadas.");
            Controls.Add(Theme.HeaderBand("Bibliotecas de perfis", "Marque as que ficam ativas. Padrão: Gerdau e, onde a Gerdau não tem, Comercial."));

            list.Location = new Point(18, 80); list.Size = new Size(330, 300);
            Controls.Add(list);
            lInfo.Location = new Point(364, 80); lInfo.Size = new Size(338, 150);
            Controls.Add(lInfo);

            bNew = Theme.FlatButton("Criar biblioteca própria a partir desta…", false, 338);
            bEdit = Theme.FlatButton("Editar perfis…", false, 338);
            bFolder = Theme.FlatButton("Abrir a pasta da biblioteca", false, 338);
            bDelete = Theme.FlatButton("Apagar biblioteca própria", false, 338);
            int y = 240;
            foreach (var b in new[] { bNew, bEdit, bFolder, bDelete }) { b.Location = new Point(364, y); Controls.Add(b); y += 34; }
            bNew.Click += (s, e) => CreateFrom();
            bEdit.Click += (s, e) => Edit();
            bFolder.Click += (s, e) => { if (Current != null) Process.Start(Current.Folder); };
            bDelete.Click += (s, e) => Delete();

            var help = Theme.HelpText("Se o mesmo nome de perfil existir em duas bibliotecas ativas, vale o da que está mais acima na lista. Peças já lançadas guardam o nome do perfil: ao desativar uma biblioteca, elas aparecem nos Avisos.");
            help.Location = new Point(18, 386); help.MaximumSize = new Size(500, 0);
            Controls.Add(help);

            var ok = Theme.FlatButton("Gravar", true, 110);
            var cancel = Theme.FlatButton("Fechar", false, 100);
            ok.Location = new Point(ClientSize.Width - 230, ClientSize.Height - 44);
            cancel.Location = new Point(ClientSize.Width - 112, ClientSize.Height - 44);
            Controls.Add(ok); Controls.Add(cancel);
            CancelButton = cancel; cancel.DialogResult = DialogResult.Cancel;
            ok.Click += (s, e) => Save();
            list.SelectedIndexChanged += (s, e) => ShowInfo();
            Fill();
        }

        Library Current => list.SelectedItem as Library;

        void Fill(string select = null)
        {
            list.Items.Clear();
            foreach (var l in Catalog.Libraries) list.Items.Add(l, l.Active);
            int i = Catalog.Libraries.FindIndex(l => l.Key == select);
            list.SelectedIndex = list.Items.Count == 0 ? -1 : Math.Max(0, i);
            ShowInfo();
        }

        void ShowInfo()
        {
            var l = Current;
            bNew.Enabled = l != null; bFolder.Enabled = l != null;
            bEdit.Enabled = l != null && l.Editable; bDelete.Enabled = l != null && l.Editable;
            if (l == null) { lInfo.Text = ""; return; }
            lInfo.Text = $"{l.Name}\n{(l.Editable ? "Própria (editável)" : "De fábrica (protegida)")}\n\n{l.Description}\n\n" +
                         $"{l.Families.Count} famílias · {l.ProfileCount} perfis\n" + string.Join(", ", l.Families.Select(f => f.Name).Take(6));
        }

        void CreateFrom()
        {
            var src = Current;
            string name = Prompt("Nome da nova biblioteca (ex.: HN Engenharia):", "HN Engenharia");
            if (string.IsNullOrWhiteSpace(name)) return;
            try
            {
                var lib = Catalog.CreateLibraryFrom(src, name);
                Settings.ActiveLibraries = string.Join("|", Catalog.Libraries.Where(l => l.Active).Select(l => l.Key).Concat(new[] { lib.Key }));
                Settings.Save();
                Catalog.Load(Catalog.Folder);
                Changed = true;
                Fill(lib.Key);
                MessageBox.Show(this, $"Biblioteca \"{name}\" criada com os perfis de {src?.Name}.\nUse Editar perfis para incluir, corrigir ou apagar.", "HN METAL DET", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "HN METAL DET", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void Edit()
        {
            var l = Current;
            if (l == null || !l.Editable) return;
            using (var f = new ProfileEditorForm(l))
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    Catalog.Load(Catalog.Folder);
                    Changed = true;
                    Fill(l.Key);
                }
        }

        void Delete()
        {
            var l = Current;
            if (l == null || !l.Editable) return;
            if (MessageBox.Show(this, $"Apagar a biblioteca \"{l.Name}\"? Os arquivos vão para a lixeira do HN METAL DET (pasta _apagadas).", "HN METAL DET",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                string bin = Path.Combine(Catalog.Folder, "_apagadas");
                Directory.CreateDirectory(bin);
                Directory.Move(l.Folder, Path.Combine(bin, l.Key + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss")));
                Catalog.Load(Catalog.Folder);
                Changed = true;
                Fill();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "HN METAL DET"); }
        }

        void Save()
        {
            var active = new List<string>();
            for (int i = 0; i < list.Items.Count; i++)
                if (list.GetItemChecked(i)) active.Add(((Library)list.Items[i]).Key);
            if (active.Count == 0) { MessageBox.Show(this, "Deixe pelo menos uma biblioteca ativa.", "HN METAL DET"); return; }
            Settings.ActiveLibraries = active.Count == list.Items.Count ? "" : string.Join("|", active);
            Settings.Save();
            Catalog.Load(Catalog.Folder);
            Changed = true;
            DialogResult = DialogResult.OK;
            Close();
        }

        static string Prompt(string text, string def)
        {
            using (var f = new Form())
            {
                Theme.StyleDialog(f, 420, 130);
                f.Text = "HN METAL DET";
                var l = new Label { Text = text, AutoSize = true, Location = new Point(14, 14) };
                var t = new TextBox { Text = def, Location = new Point(14, 40), Width = 390 };
                var ok = Theme.FlatButton("OK", true, 90); ok.Location = new Point(214, 84); ok.DialogResult = DialogResult.OK;
                var c = Theme.FlatButton("Cancelar", false, 90); c.Location = new Point(314, 84); c.DialogResult = DialogResult.Cancel;
                f.Controls.AddRange(new Control[] { l, t, ok, c });
                f.AcceptButton = ok; f.CancelButton = c;
                return f.ShowDialog() == DialogResult.OK ? t.Text : null;
            }
        }
    }

    /// <summary>Editor das famílias de uma biblioteca própria: tabela com as colunas do CSV.</summary>
    public class ProfileEditorForm : Form
    {
        readonly Library _lib;
        readonly ComboBox cFam = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 360 };
        readonly DataGridView grid = new DataGridView();
        readonly Label lErr = new Label { AutoSize = true, ForeColor = Theme.Error, Font = Theme.Small, MaximumSize = new Size(600, 0) };
        string _file;
        List<string> _meta = new List<string>();
        bool _dirty;

        public ProfileEditorForm(Library lib)
        {
            _lib = lib;
            Text = "HN METAL DET — Editar perfis: " + lib.Name;
            Theme.StyleDialog(this, 820, 600);
            Controls.Add(Theme.HeaderBand("Editar perfis — " + lib.Name, "Medidas em mm, peso em kg/m (deixe kgm vazio para calcular pela seção). Decimal com vírgula."));
            var l = new Label { Text = "Família:", AutoSize = true, Location = new Point(18, 82) };
            Controls.Add(l);
            cFam.Location = new Point(80, 78);
            foreach (var f in Directory.GetFiles(lib.Folder, "*.csv").OrderBy(x => x)) cFam.Items.Add(Path.GetFileName(f));
            Controls.Add(cFam);

            grid.Location = new Point(18, 112); grid.Size = new Size(784, 380);
            grid.BackgroundColor = Theme.Paper; grid.RowHeadersVisible = true;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.EnableHeadersVisualStyles = false;
            Theme.StyleGrid(grid);
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Navy;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Font = Theme.Bold;
            grid.CellValueChanged += (s, e) => _dirty = true;
            grid.UserDeletedRow += (s, e) => _dirty = true;
            Controls.Add(grid);
            lErr.Location = new Point(18, 498);
            Controls.Add(lErr);
            var help = Theme.HelpText("Linha em branco no fim: novo perfil. Para apagar: selecione a linha (clique à esquerda) e tecle Delete.");
            help.Location = new Point(18, 520); help.MaximumSize = new Size(560, 0);
            Controls.Add(help);

            var save = Theme.FlatButton("Gravar", true, 110);
            var close = Theme.FlatButton("Fechar", false, 100);
            save.Location = new Point(ClientSize.Width - 230, ClientSize.Height - 44);
            close.Location = new Point(ClientSize.Width - 112, ClientSize.Height - 44);
            Controls.Add(save); Controls.Add(close);
            close.Click += (s, e) =>
            {
                if (_dirty && MessageBox.Show(this, "Há alterações não gravadas. Sair mesmo assim?", "HN METAL DET", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                DialogResult = DialogResult.OK; Close();
            };
            save.Click += (s, e) => SaveFile();
            cFam.SelectedIndexChanged += (s, e) =>
            {
                if (_dirty && MessageBox.Show(this, "Gravar as alterações da família anterior?", "HN METAL DET", MessageBoxButtons.YesNo) == DialogResult.Yes) SaveFile();
                LoadFile(Path.Combine(_lib.Folder, (string)cFam.SelectedItem));
            };
            if (cFam.Items.Count > 0) cFam.SelectedIndex = 0;
        }

        void LoadFile(string file)
        {
            _file = file; _meta.Clear(); _dirty = false;
            grid.Columns.Clear(); grid.Rows.Clear();
            string[] header = null;
            foreach (var raw in File.ReadAllLines(file, Encoding.UTF8))
            {
                string line = raw.TrimStart('﻿');
                if (line.Trim().Length == 0) continue;
                if (line.StartsWith("#")) { _meta.Add(line); continue; }
                var c = line.Split(';');
                if (header == null) { header = c; foreach (var h in c) grid.Columns.Add(h, h); continue; }
                grid.Rows.Add(c.Cast<object>().ToArray());
            }
            _dirty = false;
            lErr.Text = "";
        }

        void SaveFile()
        {
            if (_file == null) return;
            var sb = new StringBuilder();
            foreach (var m in _meta) sb.AppendLine(m);
            sb.AppendLine(string.Join(";", grid.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText)));
            int n = 0;
            var names = new HashSet<string>();
            foreach (DataGridViewRow r in grid.Rows)
            {
                if (r.IsNewRow) continue;
                var vals = r.Cells.Cast<DataGridViewCell>().Select(c => Convert.ToString(c.Value ?? "").Trim().Replace(";", ",")).ToArray();
                if (vals.All(v => v == "")) continue;
                if (vals[0] == "") { lErr.Text = "Há uma linha sem nome de perfil."; return; }
                if (!names.Add(vals[0].ToUpperInvariant())) { lErr.Text = $"Nome repetido: {vals[0]}"; return; }
                for (int i = 1; i < vals.Length; i++)
                    if (vals[i] != "" && !Catalog.TryNum(vals[i], out _)) { lErr.Text = $"{vals[0]}: \"{vals[i]}\" não é número."; return; }
                sb.AppendLine(string.Join(";", vals)); n++;
            }
            File.Copy(_file, _file + ".bak", true);
            File.WriteAllText(_file, sb.ToString(), new UTF8Encoding(true));
            _dirty = false;
            lErr.ForeColor = Theme.Ok;
            lErr.Text = $"Gravado: {n} perfis. (cópia anterior em {Path.GetFileName(_file)}.bak)";
        }
    }
}
