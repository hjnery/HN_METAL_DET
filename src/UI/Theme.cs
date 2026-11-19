using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace HnMetal.UI
{
    /// <summary>
    /// Identidade visual HN Engenharia — HN Sistema v3.1 (design system único da HN; tokens de hn-tokens.css).
    /// Programa gratuito: sinal em petróleo. Faixa do topo sempre escura (#0A0F12) com o símbolo HN, linha de cota
    /// sob o título e rótulos em mono com losango. O tema segue o Windows (claro/escuro). Estados sempre com cor E forma:
    /// atende = círculo verde, atenção = triângulo amarelo, não atende = quadrado vermelho. Petróleo nunca indica estado.
    /// Os desenhos (pré-visualizações) ficam sempre em "papel" branco, como uma folha de desenho.
    /// </summary>
    public static class Theme
    {
        /// <summary>Windows em modo escuro para aplicativos (HKCU\...\Personalize\AppsUseLightTheme = 0).</summary>
        public static readonly bool Dark = DetectDark();
        static bool DetectDark()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var v = k?.GetValue("AppsUseLightTheme");
                    if (v is int i) return i == 0;
                }
            }
            catch { }
            return false;
        }
        static Color Hex(string h) => ColorTranslator.FromHtml(h);
        static Color T(string light, string dark) => Hex(Dark ? dark : light);

        // ---- tokens HN Sistema v3.1 -------------------------------------------------------------------------
        public static readonly Color Bg = T("#F3F5F4", "#0D1215");          // --bg (fundo das janelas)
        public static readonly Color Paper = T("#FFFFFF", "#131B20");       // --paper (painéis, campos, listas)
        public static readonly Color Ink = T("#0F1417", "#E7ECEE");         // --ink
        public static readonly Color Muted = T("#5A656B", "#97A3AA");       // --muted
        public static readonly Color Line = T("#D5DBDA", "#24313A");        // --line
        public static readonly Color Line2 = T("#B6C1C0", "#33434D");       // --line-2
        public static readonly Color DarkBand = Hex("#0A0F12");             // --dark (topo sempre escuro)
        public static readonly Color Accent = T("#1D5FB0", "#6BA6EE");      // --accent azul (HN METAL usa azul em vez de petróleo)
        public static readonly Color AccentOnDark = Hex("#7FB2FF");         // --accent-on-dark (sinal azul)
        public static readonly Color AccentSoft = T("#E6EEF8", "#152536");  // fundo suave de seleção/hover
        public static readonly Color AccentDeep = T("#164A8A", "#8FBCF5");  // hover do botão principal
        public static readonly Color Cota = T("#C8432E", "#E5735F");        // --cota (linha de cota decorativa)
        public static readonly Color Zebra = T("#F7F9F8", "#172127");       // linhas alternadas das tabelas
        public static readonly Color OnAccent = Dark ? Hex("#0A0F12") : Color.White;
        // estados (cor + forma)
        public static readonly Color Ok = T("#1A7F37", "#3FB950");
        public static readonly Color Warn = T("#8A6A00", "#F2B705");        // atenção como TEXTO
        public static readonly Color WarnFill = Hex("#F2B705");             // atenção como PREENCHIMENTO (texto #3A2C00)
        public static readonly Color WarnOnFill = Hex("#3A2C00");
        public static readonly Color Error = T("#D62B3A", "#FF5A5F");

        // nomes antigos mantidos (todo o código usa) — apontam para os tokens novos
        public static readonly Color Navy = DarkBand;                        // faixa escura / cabeçalhos de tabela
        public static readonly Color Navy2 = Hex("#1B252B");
        public static readonly Color Concrete = Bg;
        public static readonly Color ConcreteDark = T("#E3E8E7", "#1B252B");
        public static readonly Color Cyan = Accent;
        public static readonly Color CyanSoft = AccentSoft;
        public static readonly Color Text = Ink;
        public static readonly Color TextMuted = Muted;
        public static readonly Color TipBg = T("#FFF7DB", "#2A2410");

        // ---- tipografia: Archivo nos títulos, IBM Plex Sans no texto, IBM Plex Mono nos rótulos/números ----------
        // (se as fontes não estiverem instaladas no Windows, cai para Segoe UI / Consolas)
        static bool Has(string family)
        {
            try { using (var f = new FontFamily(family)) return true; } catch { return false; }
        }
        static readonly string FTitle = Has("Archivo SemiCondensed") ? "Archivo SemiCondensed" : Has("Archivo") ? "Archivo" : "Segoe UI Semibold";
        static readonly string FText = Has("IBM Plex Sans") ? "IBM Plex Sans" : "Segoe UI";
        static readonly string FTextB = Has("IBM Plex Sans SemiBold") ? "IBM Plex Sans SemiBold" : Has("IBM Plex Sans") ? "IBM Plex Sans" : "Segoe UI Semibold";
        static readonly string FMono = Has("IBM Plex Mono") ? "IBM Plex Mono" : "Consolas";

        public static readonly Font Base = new Font(FText, 9f);
        public static readonly Font Small = new Font(FText, 8f);
        public static readonly Font Bold = new Font(FTextB, 9f, FText == FTextB && FText != "Segoe UI" ? FontStyle.Bold : FontStyle.Regular);
        public static readonly Font Section = new Font(FMono, 7.5f, FontStyle.Bold);      // rótulo de seção (caixa alta)
        public static readonly Font Mono = new Font(FMono, 8.5f);                          // números e dados
        public static readonly Font Title = new Font(FTitle, 14f, FTitle.StartsWith("Segoe") ? FontStyle.Regular : FontStyle.Bold);
        public static readonly Font Big = new Font(FTitle, 11f, FTitle.StartsWith("Segoe") ? FontStyle.Regular : FontStyle.Bold);

        /// <summary>Símbolo do estado (forma junto da cor, para impressão em P&amp;B e daltonismo).</summary>
        public static string Mark(int level) => level >= 2 ? "■ " : level == 1 ? "▲ " : "● ";

        /// <summary>Desenha o símbolo de estado preenchido (círculo, triângulo ou quadrado) de lado s.</summary>
        public static void DrawState(Graphics g, int level, float x, float y, float s)
        {
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            if (level >= 2) using (var b = new SolidBrush(Error)) g.FillRectangle(b, x, y, s, s);
            else if (level == 1) using (var b = new SolidBrush(WarnFill)) g.FillPolygon(b, new[] { new PointF(x + s / 2, y), new PointF(x + s, y + s), new PointF(x, y + s) });
            else using (var b = new SolidBrush(Ok)) g.FillEllipse(b, x, y, s, s);
            g.SmoothingMode = old;
        }

        /// <summary>Moldura HN: contorno de 1 px, canto superior direito recortado (12 px) e linha de 2 px no topo, no sinal.</summary>
        public static void PaintFrame(Control c, Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = c.Width - 1, h = c.Height - 1, k = 12;
            var pts = new[] { new Point(0, 0), new Point(w - k, 0), new Point(w, k), new Point(w, h), new Point(0, h) };
            using (var b = new SolidBrush(c.Parent?.BackColor ?? Bg)) g.FillPolygon(b, new[] { new Point(w - k, 0), new Point(w + 1, 0), new Point(w + 1, k) });
            using (var p = new Pen(Line2)) g.DrawPolygon(p, pts);
            using (var p = new Pen(Accent, 2)) g.DrawLine(p, 0, 1, w - k, 1);
        }

        /// <summary>Rótulo de seção no padrão HN: mono em caixa alta com losango de 6 px antes.</summary>
        public static Label SectionLabel(string text) =>
            new Label { Text = "◆ " + text.ToUpperInvariant(), AutoSize = true, Font = Section, ForeColor = Accent, Margin = new Padding(0, 10, 0, 4) };

        /// <summary>Aplica as cores do tema aos controles de entrada (no escuro o Windows os deixaria brancos).</summary>
        public static void ApplyInputs(Control root)
        {
            foreach (Control c in root.Controls)
            {
                if (c is TextBox || c is ComboBox || c is ListBox || c is NumericUpDown || c is CheckedListBox || c is ListView || c is TreeView)
                { c.BackColor = Paper; c.ForeColor = Ink; }
                else if (c is CheckBox || c is RadioButton || c is GroupBox) c.ForeColor = Ink;
                else if (c is DataGridView dg) StyleGrid(dg);
                if (c.HasChildren) ApplyInputs(c);
            }
        }

        public static Image LoadImage(string name)
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("HnMetal." + name))
                    return s == null ? null : Image.FromStream(new MemoryStream(ReadAll(s)));
            }
            catch { return null; }
        }

        static byte[] ReadAll(Stream s)
        {
            using (var ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
        }

        static Image _logoWhite, _symbolWhite;
        public static Image LogoWhite => _logoWhite ?? (_logoWhite = LoadImage("logo_branca.png"));
        public static Image SymbolWhite => _symbolWhite ?? (_symbolWhite = LoadImage("simbolo_branco_64.png"));

        /// <summary>Botão chapado no padrão HN.</summary>
        public static Button FlatButton(string text, bool primary = false, int width = 0)
        {
            var b = new Button
            {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                Font = primary ? Bold : Base,
                BackColor = primary ? Accent : Paper,
                ForeColor = primary ? OnAccent : Text,
                Height = 28,
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleCenter,
                UseVisualStyleBackColor = false
            };
            if (width > 0) b.Width = width;
            // botão principal preenchido no sinal (petróleo), escurece ao passar o mouse; secundário com contorno de 1 px
            b.FlatAppearance.BorderColor = primary ? Accent : Line2;
            b.FlatAppearance.MouseOverBackColor = primary ? AccentDeep : AccentSoft;
            b.FlatAppearance.MouseDownBackColor = primary ? Accent : ConcreteDark;
            // desabilitado: o Windows pinta o texto em cinza — no sinal fica ilegível; usa fundo neutro
            b.EnabledChanged += (s, e) =>
            {
                b.BackColor = b.Enabled ? (primary ? Accent : Paper) : ConcreteDark;
                b.ForeColor = b.Enabled ? (primary ? OnAccent : Text) : TextMuted;
                b.FlatAppearance.BorderColor = b.Enabled ? (primary ? Accent : Line2) : Line;
            };
            return b;
        }

        /// <summary>
        /// Faixa HN do topo (sempre escura): símbolo HN, título em Archivo, linha de cota sob o título (traços nas pontas),
        /// subtítulo em mono com losango e linha de 2 px no sinal (sobre o escuro) na base.
        /// </summary>
        public static Panel HeaderBand(string title, string subtitle)
        {
            var p = new Panel { Dock = DockStyle.Top, Height = 70, BackColor = DarkBand };
            p.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                int x = 16;
                var logo = SymbolWhite;
                if (logo != null)
                {
                    int h = 34, w = logo.Width * h / Math.Max(1, logo.Height);
                    g.DrawImage(logo, new Rectangle(x, (p.Height - h) / 2 - 2, w, h));
                    x += w + 16;
                }
                using (var br = new SolidBrush(Color.White)) g.DrawString(title, Title, br, x, 9);
                // linha de cota sob o título (sinal HN)
                float tw = g.MeasureString(title, Title).Width;
                using (var pen = new Pen(Hex("#E5735F"), 1f))
                {
                    float y = 37;
                    g.DrawLine(pen, x + 2, y, x + tw - 4, y);
                    g.DrawLine(pen, x + 2 - 3, y + 3, x + 2 + 3, y - 3);
                    g.DrawLine(pen, x + tw - 4 - 3, y + 3, x + tw - 4 + 3, y - 3);
                }
                using (var br = new SolidBrush(Hex("#97A3AA"))) g.DrawString("◆ " + subtitle.ToUpperInvariant(), Section, br, x + 1, 44);
                using (var pen = new Pen(AccentOnDark, 2)) g.DrawLine(pen, 0, p.Height - 1, p.Width, p.Height - 1);
            };
            p.Resize += (s, e) => p.Invalidate();
            return p;
        }

        /// <summary>Caixa de dica (fundo creme) para janelas.</summary>
        public static Label TipLabel(string text)
        {
            return new Label
            {
                Text = "Dica: " + text,
                Font = Small,
                ForeColor = Text,
                BackColor = TipBg,
                AutoSize = false,
                Padding = new Padding(8, 6, 8, 6),
                Dock = DockStyle.Bottom,
                Height = 44
            };
        }

        /// <summary>Configura um formulário de diálogo no padrão HN.</summary>
        public static void StyleDialog(Form f, int w, int h)
        {
            f.Font = Base;
            f.BackColor = Concrete;
            f.ForeColor = Text;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.ClientSize = new Size(w, h);
            f.KeyPreview = true;
            f.Load += (s, e) => ApplyInputs(f);
        }

        /// <summary>Seleção clara e legível em grades (o azul escuro padrão some com texto colorido).</summary>
        public static void StyleGrid(DataGridView g)
        {
            // tabela HN: cabeçalho escuro em mono, linhas zebradas, seleção suave no sinal, números tabulares
            g.BackgroundColor = Paper; g.GridColor = Line;
            g.DefaultCellStyle.BackColor = Paper; g.DefaultCellStyle.ForeColor = Ink;
            g.AlternatingRowsDefaultCellStyle.BackColor = Zebra;
            g.DefaultCellStyle.SelectionBackColor = AccentSoft;
            g.DefaultCellStyle.SelectionForeColor = Ink;
            g.ColumnHeadersDefaultCellStyle.BackColor = DarkBand;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.Font = Section;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = DarkBand;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            g.RowHeadersDefaultCellStyle.BackColor = Bg; g.RowHeadersDefaultCellStyle.ForeColor = Muted;
            g.EnableHeadersVisualStyles = false;
        }

        /// <summary>Rótulo de uma linha que corta com reticências em vez de passar por cima de outros controles.</summary>
        public static Label FitLabel(string text, Font font = null) =>
            new Label { Text = text, AutoSize = false, AutoEllipsis = true, Font = font ?? Small, ForeColor = TextMuted, Height = 18 };

        public static Label FieldLabel(string text) =>
            new Label { Text = text, AutoSize = true, Font = Base, ForeColor = Text, Margin = new Padding(0, 8, 0, 2) };

        public static Label HelpText(string text) =>
            new Label { Text = text, AutoSize = true, Font = Small, ForeColor = TextMuted, Margin = new Padding(0, 0, 0, 4), MaximumSize = new Size(380, 0) };
    }
}
