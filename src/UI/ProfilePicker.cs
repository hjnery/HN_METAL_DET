using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

namespace HnMetal.UI
{
    /// <summary>Escolha de perfil: famílias, busca, dimensões e desenho da seção.</summary>
    public class ProfilePicker : Form
    {
        public string Selected { get; private set; }

        readonly ListBox lFam = new ListBox { IntegralHeight = false };
        readonly ListBox lProf = new ListBox { IntegralHeight = false };
        readonly TextBox tSearch = new TextBox();
        readonly SectionPreview prev = new SectionPreview();
        readonly Label lInfo = new Label { AutoSize = false, Font = Theme.Small, ForeColor = Theme.Text };
        const string FamFav = "★ Favoritos", FamRec = "Usados por último";
        readonly Button bFav = Theme.FlatButton("☆ Favorito", false, 110);
        readonly Label lNote = new Label { AutoSize = false, Font = Theme.Small, ForeColor = Theme.TextMuted };

        public static string Pick(string current, MemberKind kind)
        {
            using (var f = new ProfilePicker(current, kind))
                return ZwApp.ShowModalDialog(f) == DialogResult.OK ? f.Selected : null;
        }

        public ProfilePicker(string current, MemberKind kind)
        {
            string who = kind == MemberKind.Pilar ? "pilares" : kind == MemberKind.Viga ? "vigas" : "barras";
            Text = "HN METAL DET — Escolher perfil";
            Theme.StyleDialog(this, 720, 520,
                "Dois cliques usam o perfil. A estrela guarda os que você mais usa no topo da lista.");
            Controls.Add(Theme.HeaderBand("Perfil para " + who, "Digite parte do nome para buscar em todas as famílias (ex.: 250, Ue 150, TR 100)"));

            var lb1 = Theme.FieldLabel("Família"); lb1.Location = new Point(18, 76); Controls.Add(lb1);
            lFam.Location = new Point(18, 98); lFam.Size = new Size(210, 340);
            lFam.Items.Add(FamFav); lFam.Items.Add(FamRec);
            lFam.Items.AddRange(Catalog.Families.Cast<object>().ToArray());
            Controls.Add(lFam);

            var lb2 = Theme.FieldLabel("Buscar"); lb2.Location = new Point(242, 76); Controls.Add(lb2);
            tSearch.Location = new Point(290, 74); tSearch.Width = 178;
            Controls.Add(tSearch);
            lProf.Location = new Point(242, 98); lProf.Size = new Size(226, 340);
            Controls.Add(lProf);

            prev.Location = new Point(484, 76); prev.Size = new Size(218, 218);
            Controls.Add(prev);
            lInfo.Location = new Point(484, 300); lInfo.Size = new Size(218, 72);
            Controls.Add(lInfo);
            bFav.Location = new Point(484, 374); Controls.Add(bFav);
            bFav.Click += (s, e) =>
            {
                if (!(lProf.SelectedItem is Profile p)) return;
                ProfileMemory.ToggleFavorite(p.Name);
                if (tSearch.Text.Length == 0 && FamFav.Equals(lFam.SelectedItem)) FillProfiles();
                ShowSelected();
            };
            lNote.Location = new Point(484, 408); lNote.Size = new Size(218, 44);
            Controls.Add(lNote);

            var ok = Theme.FlatButton("Usar este perfil", true, 140);
            var cancel = Theme.FlatButton("Cancelar", false, 100);
            ok.Location = new Point(ClientSize.Width - 260, ClientSize.Height - 44);
            cancel.Location = new Point(ClientSize.Width - 112, ClientSize.Height - 44);
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += (s, e) => Confirm();
            lProf.DoubleClick += (s, e) => Confirm();

            var tip = Theme.HelpText(kind == MemberKind.Pilar ? "Pilares: perfis H (bf ≈ d) trabalham bem nas duas direções."
                                   : kind == MemberKind.Viga ? "Vigas: perfis I altos (d ≈ 2 bf) para vencer vãos. Terças: Ue dobrado."
                                   : "Barras: cantoneiras, tubos e barras redondas para treliças e contraventos.");
            tip.Location = new Point(18, ClientSize.Height - 40); tip.MaximumSize = new Size(420, 0);
            Controls.Add(tip);

            lFam.SelectedIndexChanged += (s, e) => { if (tSearch.Text.Length == 0) FillProfiles(); };
            tSearch.TextChanged += (s, e) => FillProfiles();
            lProf.SelectedIndexChanged += (s, e) => ShowSelected();

            var cur = Catalog.Find(current);
            var fam = cur != null ? Catalog.FamilyOf(cur) : Catalog.Families.FirstOrDefault();
            // sem perfil atual, abre nos usados por último (ou nos favoritos) quando houver
            if (cur == null && ProfileMemory.Recents().Count > 0) lFam.SelectedItem = FamRec;
            else if (cur == null && ProfileMemory.Favorites().Count > 0) lFam.SelectedItem = FamFav;
            else if (fam != null) lFam.SelectedItem = fam;
            FillProfiles();
            if (cur != null) lProf.SelectedItem = cur;
            ActiveControl = tSearch;
        }

        void FillProfiles()
        {
            lProf.BeginUpdate();
            lProf.Items.Clear();
            string q = tSearch.Text.Trim().Replace(" ", "").ToUpperInvariant().Replace('.', ',');
            if (q.Length > 0)
                lProf.Items.AddRange(Catalog.AllProfiles.Where(p => p.Name.Replace(" ", "").ToUpperInvariant().Contains(q)).Cast<object>().ToArray());
            else if (FamFav.Equals(lFam.SelectedItem) || FamRec.Equals(lFam.SelectedItem))
                lProf.Items.AddRange((FamFav.Equals(lFam.SelectedItem) ? ProfileMemory.Favorites() : ProfileMemory.Recents())
                    .Select(n => Catalog.Find(n)).Where(x => x != null).Cast<object>().ToArray());
            else if (lFam.SelectedItem is ProfileFamily f)
                lProf.Items.AddRange(f.Profiles.Cast<object>().ToArray());
            lProf.EndUpdate();
            if (lProf.Items.Count > 0 && lProf.SelectedIndex < 0 && q.Length > 0) lProf.SelectedIndex = 0;
        }

        void ShowSelected()
        {
            var p = lProf.SelectedItem as Profile;
            prev.Set(p);
            bFav.Enabled = p != null;
            bFav.Text = p != null && ProfileMemory.IsFavorite(p.Name) ? "★ Favorito" : "☆ Favorito";
            if (p == null) { lInfo.Text = ""; lNote.Text = ""; return; }
            lInfo.Text = $"{p.Name}\n{p.Family}\n{p.Summary()}\nÁrea ≈ {p.Area / 100.0:0.0} cm²";
            var fam = Catalog.FamilyOf(p);
            lNote.Text = fam?.Note ?? "";
        }

        void Confirm()
        {
            if (!(lProf.SelectedItem is Profile p)) return;
            Selected = p.Name;
            ProfileMemory.Touch(p.Name);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
