using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>
    /// Navegador do projeto: árvore com eixos e níveis, peças por função e marca, ligações por tipo (com o estado das verificações),
    /// marcas e pranchas. Duplo clique seleciona as peças no desenho (ou abre o comando / a prancha); botão direito traz as ações.
    /// </summary>
    public class NavigatorPalette : UserControl
    {
        class Row { public NavNode Node; public int Level; public bool HasKids; }

        readonly Theme.Field _search = new Theme.Field(false, 200) { Dock = DockStyle.Top, Margin = new Padding(0) };
        readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 24, BorderStyle = BorderStyle.None, IntegralHeight = false, BackColor = Theme.Paper };
        readonly Label _foot = new Label { Dock = DockStyle.Bottom, Height = 46, Font = Theme.Small, ForeColor = Theme.Muted, Padding = new Padding(10, 6, 10, 4), BackColor = Theme.Bg };
        readonly Label _hint = new Label { Text = "Buscar marca, perfil ou tipo", Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = true, BackColor = Theme.Bg, Cursor = Cursors.IBeam };
        readonly HashSet<string> _open = new HashSet<string>();
        readonly HashSet<string> _closed = new HashSet<string>();
        NavNode _root = new NavNode { Title = "Sem desenho aberto" };
        readonly ContextMenuStrip _menu = new ContextMenuStrip { Font = Theme.Base };

        public NavigatorPalette()
        {
            Font = Theme.Base; BackColor = Theme.Paper; ForeColor = Theme.Ink; DoubleBuffered = true;
            var top = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Theme.Bg, Padding = new Padding(10, 28, 10, 8) };
            top.Paint += (s, e) => { Theme.DrawLabel(e.Graphics, "NAVEGADOR DO PROJETO", Theme.Section, Theme.Muted, 10, 9); using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, top.Height - 1, top.Width, top.Height - 1); };
            top.Controls.Add(_search);
            _search.Box.Controls.Add(_hint); _hint.Location = new Point(1, 1);
            _hint.Click += (s, e) => _search.Box.Focus();
            _search.Box.TextChanged += (s, e) => { _hint.Visible = _search.Box.Text.Length == 0; Rebuild(); };
            _list.DrawItem += DrawRow;
            _list.MouseDown += OnMouseDownList;
            _list.DoubleClick += (s, e) => Activate(Current);
            _list.KeyDown += (s, e) =>
            {
                var r = Current; if (r == null) return;
                if (e.KeyCode == Keys.Enter) { Activate(r); e.Handled = true; }
                else if (e.KeyCode == Keys.Right && r.HasKids) { SetOpen(r.Node, true); e.Handled = true; }
                else if (e.KeyCode == Keys.Left && r.HasKids) { SetOpen(r.Node, false); e.Handled = true; }
            };
            _list.SelectedIndexChanged += (s, e) => ShowFoot();
            _foot.Paint += (s, e) => { using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, 0, _foot.Width, 0); };
            Controls.Add(_list); Controls.Add(_foot); Controls.Add(top);
            ShowFoot();
        }

        Row Current => _list.SelectedItem as Row;
        static string Key(NavNode n, int level) => level + "|" + n.Title;
        bool IsOpen(NavNode n, int level) => _search.Box.Text.Trim().Length > 0 || _open.Contains(Key(n, level)) || (n.Open && !_closed.Contains(Key(n, level)));

        void SetOpen(NavNode n, bool open)
        {
            var r = _list.Items.Cast<Row>().FirstOrDefault(x => x.Node == n); if (r == null) return;
            string k = Key(n, r.Level);
            if (open) { _open.Add(k); _closed.Remove(k); } else { _open.Remove(k); _closed.Add(k); }
            Rebuild(n.Title);
        }

        /// <summary>Recebe o retrato do desenho e as pranchas (layouts) e refaz a árvore, mantendo o que estava aberto.</summary>
        public void UpdateFrom(ModelSnapshot s, List<string> sheets)
        {
            var root = ProjectTree.Build(s);
            var pr = root.Add(new NavNode { Title = "Pranchas", Icon = "pranchas", Family = "Desenhar", Count = (sheets?.Count ?? 0).ToString(), Command = "HN_PRANCHAS" });
            if (sheets != null) foreach (string n in sheets) pr.Add(new NavNode { Title = n, Icon = "pranchas", Family = "Desenhar", Command = "HN_IR_PRANCHA " + n });
            _root = root;
            Rebuild(Current?.Node.Title);
        }

        void Rebuild(string keep = null)
        {
            string q = _search.Box.Text.Trim();
            var rows = new List<Row>();
            void Walk(NavNode n, int lvl)
            {
                if (!ProjectTree.Matches(n, q)) return;
                rows.Add(new Row { Node = n, Level = lvl, HasKids = n.Children.Count > 0 });
                if (n.Children.Count > 0 && IsOpen(n, lvl)) foreach (var c in n.Children) Walk(c, lvl + 1);
            }
            Walk(_root, 0);
            int topIdx = _list.TopIndex;
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var r in rows) _list.Items.Add(r);
            if (keep != null) { int i = rows.FindIndex(r => r.Node.Title == keep); if (i >= 0) _list.SelectedIndex = i; }
            if (topIdx >= 0 && topIdx < _list.Items.Count) _list.TopIndex = topIdx;
            _list.EndUpdate();
            ShowFoot();
        }

        static Fam FamOf(string f) => Enum.TryParse(f, out Fam x) ? x : Fam.Projeto;

        void DrawRow(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count) return;
            var r = (Row)_list.Items[e.Index]; var n = r.Node; var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(sel ? Theme.AccentSoft : Theme.Paper)) g.FillRectangle(b, e.Bounds);
            int x = e.Bounds.X + 8 + r.Level * 14, y = e.Bounds.Y, h = e.Bounds.Height;
            if (r.HasKids)
            {
                bool open = IsOpen(n, r.Level);
                var c = new PointF(x + 5, y + h / 2f);
                using (var b = new SolidBrush(Theme.Muted))
                    g.FillPolygon(b, open ? new[] { new PointF(c.X - 4, c.Y - 2), new PointF(c.X + 4, c.Y - 2), new PointF(c.X, c.Y + 3) }
                                          : new[] { new PointF(c.X - 2, c.Y - 4), new PointF(c.X + 3, c.Y), new PointF(c.X - 2, c.Y + 4) });
            }
            x += 14;
            if (!string.IsNullOrEmpty(n.Icon)) { Icons.Tile(g, n.Icon, FamOf(n.Family), new RectangleF(x, y + (h - 17) / 2f, 17, 17)); x += 23; }
            int right = e.Bounds.Right - 8;
            if (n.State >= 0) { Theme.Shape(g, n.State, right - 12, y + (h - 11) / 2f, 11); right -= 18; }
            if (!string.IsNullOrEmpty(n.Count))
            {
                var sz = TextRenderer.MeasureText(n.Count, Theme.MonoS);
                TextRenderer.DrawText(g, n.Count, Theme.MonoS, new Rectangle(right - sz.Width, y, sz.Width, h), Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
                right -= sz.Width + 6;
            }
            TextRenderer.DrawText(g, n.Title, r.Level == 0 ? Theme.Bold : string.IsNullOrEmpty(n.Icon) ? Theme.Mono : Theme.Base, new Rectangle(x, y, Math.Max(10, right - x), h), Theme.Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        void OnMouseDownList(object sender, MouseEventArgs e)
        {
            int i = _list.IndexFromPoint(e.Location);
            if (i < 0) return;
            _list.SelectedIndex = i;
            var r = (Row)_list.Items[i];
            int ax = 8 + r.Level * 14;
            if (e.Button == MouseButtons.Left && r.HasKids && e.X >= ax - 4 && e.X <= ax + 14) { SetOpen(r.Node, !IsOpen(r.Node, r.Level)); return; }
            if (e.Button == MouseButtons.Right) ShowMenu(r, e.Location);
        }

        void Activate(Row r)
        {
            if (r == null) return;
            if (r.Node.Handles.Count > 0) Shell.Select(r.Node.Handles);
            else if (!string.IsNullOrEmpty(r.Node.Command)) Shell.Run(r.Node.Command);
            else if (r.HasKids) SetOpen(r.Node, !IsOpen(r.Node, r.Level));
        }

        void ShowMenu(Row r, Point at)
        {
            _menu.Items.Clear();
            var n = r.Node;
            void Mi(string icon, Fam fam, string text, Action a) { var it = _menu.Items.Add(text, Icons.Bitmap(icon, fam, 16)); it.Click += (s, e) => a(); }
            // a seleção é feita antes; o comando seguinte usa as peças já selecionadas
            void WithSel(string cmd) { Shell.PendingSelection = n.Handles; Shell.Run("HN_SELECIONAR\n" + cmd); }
            if (n.Handles.Count > 0)
            {
                Mi("marcas", Fam.Conferir, "Selecionar no desenho (" + n.Handles.Count + ")", () => Shell.Select(n.Handles));
                Mi("3d", Fam.Vista, "Selecionar e aproximar", () => WithSel("HN_ZOOM_SELECAO"));
                if (n.Family != "Ligar") Mi("propriedades", Fam.Modelar, "Propriedades…", () => WithSel("HN_PROPRIEDADES"));
                Mi("visib", Fam.Vista, "Isolar estas peças", () => WithSel("HN_ISOLAR"));
                Mi("visib", Fam.Vista, "Mostrar tudo de novo", () => Shell.Run("HN_MOSTRAR_TUDO"));
                Mi("vista", Fam.Desenhar, "Desenhar estas peças…", () => WithSel("HN_DES_VISTA"));
            }
            if (!string.IsNullOrEmpty(n.Command)) Mi(string.IsNullOrEmpty(n.Icon) ? "obra" : n.Icon, FamOf(n.Family), n.Command.StartsWith("HN_IR_PRANCHA") ? "Abrir esta prancha" : "Abrir: " + n.Title + "…", () => Shell.Run(n.Command));
            if (_menu.Items.Count > 0) _menu.Show(_list, at);
        }

        void ShowFoot()
        {
            var n = Current?.Node;
            _foot.Text = n == null ? "Duplo clique: seleciona as peças no desenho.\nBotão direito: ações."
                : n.Handles.Count > 0 ? n.Title + " — " + n.Handles.Count + (n.Handles.Count == 1 ? " objeto" : " objetos") + "\nDuplo clique seleciona · botão direito: ações"
                : n.Title + (string.IsNullOrEmpty(n.Count) ? "" : " — " + n.Count) + (string.IsNullOrEmpty(n.Command) ? "" : "\nDuplo clique abre");
        }
    }
}
