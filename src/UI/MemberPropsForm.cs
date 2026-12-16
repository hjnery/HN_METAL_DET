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
    /// Propriedades de uma ou várias peças. Campo que difere entre as peças mostra "(manter)":
    /// só muda o que o usuário alterar.
    /// </summary>
    public class MemberPropsForm : Form
    {
        public MemberEdit Result { get; private set; }

        const string Keep = "(manter como está)";
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        readonly List<MemberData> _items;
        readonly Label lProfile = new Label { AutoSize = false, Font = Theme.Bold, Size = new Size(230, 22), TextAlign = ContentAlignment.MiddleLeft };
        readonly ComboBox cKind = Combo(), cMat = Combo(), cRot = Combo(), cJust = Combo();
        readonly TextBox tNote = new TextBox { Width = 330 };
        readonly SectionPreview prev = new SectionPreview { Size = new Size(200, 200) };
        readonly Label lSummary = new Label { AutoSize = false, Font = Theme.Small, ForeColor = Theme.TextMuted, Size = new Size(200, 80) };
        string _newProfile;   // null = manter
        readonly bool _mixedProfile;

        static ComboBox Combo() => new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };

        public MemberPropsForm(List<MemberData> items)
        {
            _items = items;
            Text = "HN METAL DET — Propriedades";
            Theme.StyleDialog(this, 620, 580,
                "Campos em branco não são alterados. A troca vale para todas as peças selecionadas.");
            Controls.Add(Theme.HeaderBand(items.Count == 1 ? $"{items[0].KindLabel} {items[0].Profile}" : $"{items.Count} peças selecionadas",
                                          "Só o que você mudar será aplicado. Campos com valores diferentes mostram (manter como está)."));

            var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, Location = new Point(18, 76), Size = new Size(370, 440), AutoScroll = true };
            Controls.Add(flow);

            // Perfil
            flow.Controls.Add(Theme.FieldLabel("Perfil"));
            var profRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0) };
            var bProf = Theme.FlatButton("Trocar perfil…", false, 110);
            profRow.Controls.Add(lProfile); profRow.Controls.Add(bProf);
            flow.Controls.Add(profRow);
            var profiles = items.Select(i => i.Profile).Distinct().ToList();
            _mixedProfile = profiles.Count > 1;
            lProfile.Text = _mixedProfile ? $"(vários: {profiles.Count} perfis)" : profiles[0];
            bProf.Click += (s, e) =>
            {
                var kind = items.Select(i => i.Kind).Distinct().Count() == 1 ? items[0].Kind : MemberKind.Barra;
                string chosen = ProfilePicker.Pick(_newProfile ?? profiles[0], kind);
                if (chosen == null) return;
                _newProfile = chosen;
                lProfile.Text = chosen + "  (novo)";
                lProfile.ForeColor = Theme.Cyan;
                UpdatePreview();
            };

            // Tipo
            flow.Controls.Add(Theme.FieldLabel("Função"));
            FillCombo(cKind, Roles.All, items.Select(i => Roles.Of(i)));
            flow.Controls.Add(cKind);
            var grp = items.Select(i => i.Group ?? "").Where(g => g.Length > 0).Distinct().ToList();
            flow.Controls.Add(Theme.HelpText("A função define a camada (cor e liga/desliga na aba Visibilidade) e a ligação sugerida." +
                (grp.Count > 0 ? $" Grupo: {string.Join(", ", grp.Take(3))}." : "")));

            // Material
            flow.Controls.Add(Theme.FieldLabel("Material"));
            FillCombo(cMat, Catalog.Materials.Select(m => m.Name).ToArray(), items.Select(i => i.Material));
            flow.Controls.Add(cMat);

            // Giro e alinhamento
            var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0) };
            var colA = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = new Padding(0, 0, 10, 0) };
            var colB = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = new Padding(0) };
            cRot.Width = 110; cJust.Width = 110;
            colA.Controls.Add(Theme.FieldLabel("Giro da seção"));
            FillCombo(cRot, new[] { "0°", "90°", "180°", "270°" }, items.Select(i => ((int)Math.Round(i.RotationDeg)) + "°"));
            colA.Controls.Add(cRot);
            colB.Controls.Add(Theme.FieldLabel("Alinhamento"));
            FillCombo(cJust, new[] { "Topo", "Centro", "Base" }, items.Select(i => i.Justify.ToString()));
            colB.Controls.Add(cJust);
            row.Controls.Add(colA); row.Controls.Add(colB);
            flow.Controls.Add(row);
            flow.Controls.Add(Theme.HelpText("Alinhamento: onde fica a linha clicada em relação à seção. Topo = viga apoiada por baixo do nível."));

            flow.Controls.Add(Theme.FieldLabel("Observação"));
            var notes = items.Select(i => i.Note ?? "").Distinct().ToList();
            tNote.Text = notes.Count == 1 ? notes[0] : "";
            if (notes.Count > 1) tNote.Tag = "mixed";
            flow.Controls.Add(tNote);

            prev.Location = new Point(404, 76);
            Controls.Add(prev);
            lSummary.Location = new Point(404, 284);
            Controls.Add(lSummary);
            double len = items.Sum(i => i.Length) / 1000.0, kg = items.Sum(i => i.WeightKg);
            lSummary.Text = string.Format(Br, "{0} peça(s)\nComprimento total: {1:0.00} m\nPeso atual: {2:N1} kg", items.Count, len, kg);

            foreach (var c in new[] { cRot, cJust }) c.SelectedIndexChanged += (s, e) => UpdatePreview();
            UpdatePreview();

            var ok = Theme.FlatButton("Aplicar", true, 110);
            var cancel = Theme.FlatButton("Cancelar", false, 100);
            ok.Location = new Point(ClientSize.Width - 230, ClientSize.Height - 44);
            cancel.Location = new Point(ClientSize.Width - 112, ClientSize.Height - 44);
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += (s, e) => Apply();
        }

        static void FillCombo(ComboBox c, string[] options, IEnumerable<string> current)
        {
            var distinct = current.Distinct().ToList();
            if (distinct.Count > 1) c.Items.Add(Keep);
            c.Items.AddRange(options.Cast<object>().ToArray());
            if (distinct.Count > 1) c.SelectedIndex = 0;
            else
            {
                int i = c.Items.IndexOf(distinct.FirstOrDefault() ?? "");
                if (i < 0 && distinct.Count == 1 && !string.IsNullOrEmpty(distinct[0])) { c.Items.Add(distinct[0]); i = c.Items.Count - 1; }
                c.SelectedIndex = i >= 0 ? i : 0;
            }
            c.Tag = c.SelectedItem;  // valor inicial, para saber se mudou
        }

        static bool Changed(ComboBox c) => !Equals(c.SelectedItem, c.Tag) && !Equals(c.SelectedItem, Keep);

        void UpdatePreview()
        {
            var p = Catalog.Find(_newProfile ?? (_mixedProfile ? null : _items[0].Profile));
            double rot = 0;
            if (cRot.SelectedItem is string rs && rs != Keep) rot = double.Parse(rs.TrimEnd('°'), CultureInfo.InvariantCulture);
            Justify j = Justify.Centro;
            if (cJust.SelectedItem is string js && js != Keep) Enum.TryParse(js, out j);
            prev.Set(p, rot, j, p == null ? "(vários perfis)" : p.Name);
        }

        void Apply()
        {
            var e = new MemberEdit();
            if (_newProfile != null) e.Profile = _newProfile;
            if (Changed(cKind)) { e.Role = (string)cKind.SelectedItem; e.Kind = Roles.KindFor(e.Role); }
            if (Changed(cMat)) e.Material = (string)cMat.SelectedItem;
            if (Changed(cRot)) e.Rotation = double.Parse(((string)cRot.SelectedItem).TrimEnd('°'), CultureInfo.InvariantCulture);
            if (Changed(cJust)) e.Justify = (Justify)Enum.Parse(typeof(Justify), (string)cJust.SelectedItem);
            if (!(tNote.Tag as string == "mixed" && tNote.Text == "")) e.Note = tNote.Text.Trim();
            Result = e;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
