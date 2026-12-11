using System.Drawing;
using System.Windows.Forms;

namespace HnMetal.UI
{
    /// <summary>Pergunta um nome curto (modelos de ligação).</summary>
    public static class NameDialog
    {
        /// <summary>Devolve o texto digitado, ou null se cancelou ou deixou vazio.</summary>
        public static string Ask(IWin32Window owner, string title, string label, string initial = "")
        {
            using (var f = new Form())
            {
                Theme.Dialog(f, title, 460, 170);
                f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MaximizeBox = false; f.MinimizeBox = false; f.MinimumSize = Size.Empty;
                f.StartPosition = FormStartPosition.CenterParent;
                var l = new Label { Text = label, AutoSize = true, Location = new Point(Theme.E4, Theme.E4), ForeColor = Theme.Ink2 };
                var t = new Theme.Field(false, 420) { Location = new Point(Theme.E4, Theme.E4 + 24) };
                t.Box.Text = initial ?? ""; t.Box.MaxLength = 80;
                var ok = Theme.Btn("Salvar", true); var cancel = Theme.Btn("Cancelar");
                ok.DialogResult = DialogResult.OK; cancel.DialogResult = DialogResult.Cancel;
                var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(Theme.E4, 8, Theme.E4, 8), BackColor = Theme.Bg };
                btns.Controls.Add(ok); btns.Controls.Add(cancel);
                f.Controls.Add(l); f.Controls.Add(t); f.Controls.Add(btns);
                f.AcceptButton = ok; f.CancelButton = cancel;
                f.Shown += (s, e) => { t.Box.Focus(); t.Box.SelectAll(); };
                if (f.ShowDialog(owner) != DialogResult.OK) return null;
                string v = t.Box.Text.Trim();
                return v.Length == 0 ? null : v;
            }
        }
    }
}
