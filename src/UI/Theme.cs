using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace HnMetal.UI
{
    /// <summary>
    /// Identidade visual HN Engenharia — HN Sistema v3.3 (design system único da HN; tokens em docs/design/hn-tokens.css).
    /// TEMA ÚNICO: toda janela sai daqui (Dialog/StyleDialog, Header, Field, Combo, Btn, StateChip, Frame, StyleGrid).
    /// HN METAL usa o sinal azul. Faixa do topo sempre escura (#0A0F12) com grade de prancha, símbolo HN, linha de cota
    /// sob o título, rótulos em mono com losango e marca de 120 px no canto. O tema segue o Windows (claro/escuro). Estados sempre com cor E forma:
    /// atende = círculo verde, atenção = triângulo amarelo, não atende = quadrado vermelho. Petróleo nunca indica estado.
    /// Os desenhos (pré-visualizações) ficam sempre em "papel" branco, como uma folha de desenho.
    /// </summary>
    public static class Theme
    {
        /// <summary>Windows em modo escuro para aplicativos (HKCU\...\Personalize\AppsUseLightTheme = 0).</summary>
        public static readonly bool Dark = DetectDark();
        static bool DetectDark()
        {
            string forced = Environment.GetEnvironmentVariable("HN_TEMA");
            if (forced == "escuro") return true;
            if (forced == "claro") return false;
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var v = k?.GetValue("AppsUseLightTheme");
                    if (v is int i) return i == 0;
                }
            }
            catch (Exception) { /* sem registro (Mono) ou sem permissão: tema claro */ }
            return false;
        }
        /// <summary>
        /// Fator de escala da tela (DPI do Windows / 96; HN_ESCALA força no uishot). Controles e posições escalam sozinhos
        /// pelo AutoScaleMode.Dpi; tudo que é DESENHADO À MÃO (Paint) e toda medida calculada depois de aberta a janela usa S().
        /// </summary>
        public static readonly float K = DetectScale();
        static float DetectScale()
        {
            if (float.TryParse(Environment.GetEnvironmentVariable("HN_ESCALA"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var k) && k > 0) return k;
            try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f, g.DpiX / 96f); }
            catch (Exception) { return 1f; }
        }
        public static int S(int px) => (int)Math.Round(px * K);
        public static float S(float px) => px * K;
        /// <summary>Escala de espaço HN (4 8 12 16 24).</summary>
        public const int E1 = 4, E2 = 8, E3 = 12, E4 = 16, E5 = 24;

        static Color Hex(string h) => ColorTranslator.FromHtml(h);
        static Color T(string light, string dark) => Hex(Dark ? dark : light);

        // ---- tokens HN Sistema v3.3 -------------------------------------------------------------------------
        public static readonly Color Bg = T("#F3F5F4", "#0D1215");          // --bg (fundo das janelas)
        public static readonly Color Paper = T("#FFFFFF", "#131B20");       // --paper (painéis, campos, listas)
        public static readonly Color Ink = T("#0F1417", "#E7ECEE");         // --ink
        public static readonly Color Muted = T("#5A656B", "#97A3AA");       // --muted
        public static readonly Color Line = T("#D5DBDA", "#24313A");        // --line
        public static readonly Color Line2 = T("#B6C1C0", "#33434D");       // --line-2
        public static readonly Color DarkBand = Hex("#0A0F12");             // --dark (topo sempre escuro)
        public static readonly Color Accent = T("#1D5FB0", "#6BA6EE");      // --accent azul (HN METAL usa azul em vez de petróleo)
        public static readonly Color AccentOnDark = Hex("#7FB2FF");         // --accent-on-dark (sinal azul)
        public static readonly Color AccentSoft = T("#E8EFF8", "#12233A");  // --hn-pago-soft (v3.3): seleção, seção aberta, hover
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
        public static readonly Color Ink2 = T("#2C363B", "#C3CDD1");        // --ink-2 (rótulos de campo)
        public static readonly Color OkSoft = T("#E8F5EC", "#10261A");
        public static readonly Color CautSoft = T("#FFF6D6", "#2B240C");    // linha de atenção / dica
        public static readonly Color CritSoft = T("#FDECEE", "#341517");    // linha/campo que não atende
        public static readonly Color OnState = Dark ? Hex("#0A0F12") : Color.White;   // texto sobre selo verde/vermelho
        public static readonly Color OnDark = Hex("#E8EEEF"), OnDarkM = Hex("#93A3AA"), CotaOnDark = Hex("#E5735F");
        // apelidos usados pelos componentes novos
        public static Color Caut => WarnFill;
        public static Color CautInk => WarnOnFill;
        public static Color Crit => Error;
        public static Color Signal => AccentOnDark;

        // nomes antigos mantidos (todo o código usa) — apontam para os tokens novos
        public static readonly Color Navy = DarkBand;                        // faixa escura / cabeçalhos de tabela
        public static readonly Color Navy2 = Hex("#1B252B");
        public static readonly Color Concrete = Bg;
        public static readonly Color ConcreteDark = T("#E3E8E7", "#1B252B");
        public static readonly Color Cyan = Accent;
        public static readonly Color CyanSoft = AccentSoft;
        public static readonly Color Text = Ink;
        public static readonly Color TextMuted = Muted;
        public static readonly Color TipBg = T("#FFF6D6", "#2B240C");   // --hn-caut-soft

        // ---- tipografia: Archivo nos títulos, IBM Plex Sans no texto, IBM Plex Mono nos rótulos/números ----------
        // (se as fontes não estiverem instaladas no Windows, cai para Segoe UI / Consolas)
        static bool Has(string family)
        {
            try { using (var f = new FontFamily(family)) return true; } catch { return false; }
        }
        static readonly string FTitle = Has("Archivo SemiCondensed") ? "Archivo SemiCondensed" : Has("Archivo") ? "Archivo" : "Segoe UI Semibold";
        static readonly string FText = Has("IBM Plex Sans") ? "IBM Plex Sans" : "Segoe UI";
        static readonly string FMono = Has("IBM Plex Mono") ? "IBM Plex Mono" : "Consolas";

        public static readonly Font Base = new Font(FText, 9f);
        public static readonly Font Small = new Font(FText, 8.25f);
        public static readonly Font Bold = FText == "Segoe UI" ? new Font("Segoe UI Semibold", 9f) : new Font(FText, 9f, FontStyle.Bold);
        public static readonly Font Section = new Font(FMono, 7.5f, FontStyle.Bold);      // rótulo de seção (caixa alta)
        public static readonly Font Mono = new Font(FMono, 9f);                            // números e dados
        public static readonly Font MonoS = new Font(FMono, 7.75f);                        // unidade, norma, numeração
        public static readonly Font Title = new Font(FTitle, 15f, FTitle.StartsWith("Segoe") ? FontStyle.Regular : FontStyle.Bold);
        public static readonly Font Big = new Font(FTitle, 11f, FTitle.StartsWith("Segoe") ? FontStyle.Regular : FontStyle.Bold);
        public static readonly Font H2 = new Font(FTitle, 11.5f, FTitle.StartsWith("Segoe") ? FontStyle.Regular : FontStyle.Bold);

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
            catch (Exception) { return null; }
        }

        static byte[] ReadAll(Stream s)
        {
            using (var ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
        }

        static Image _logoWhite, _symbolWhite;
        public static Image LogoWhite => _logoWhite ?? (_logoWhite = LoadImage("logo_branca.png"));
        public static Image SymbolWhite => _symbolWhite ?? (_symbolWhite = LoadImage("simbolo_branco_64.png"));
        static Image _symbolWhite128;
        /// <summary>Símbolo em 128 px (nítido com a escala do Windows em 125–200 %).</summary>
        public static Image SymbolWhite128 => _symbolWhite128 ?? (_symbolWhite128 = LoadImage("simbolo_branco_128.png"));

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

        /// <summary>Faixa HN do topo (nome antigo; todas as janelas chamam). Usa o símbolo embutido.</summary>
        /// <summary>
        /// Texto do botão sempre inteiro e em uma linha: quando o botão fica estreito (paleta fina, Windows em 100 %),
        /// a fonte diminui até caber; no limite, reticências (o texto completo fica na dica).
        /// </summary>
        public static void FitText(Button b)
        {
            var normal = b.Font; bool ocupado = false;
            void Ajusta()
            {
                if (ocupado || b.Width < 10) return;
                ocupado = true;
                try
                {
                    Font escolhida = null;
                    foreach (float pt in new[] { normal.SizeInPoints, 8f, 7.5f, 7f, 6.5f })
                    {
                        if (pt > normal.SizeInPoints + 0.01f) continue;
                        var f = Math.Abs(pt - normal.SizeInPoints) < 0.01f ? normal : new Font(normal.FontFamily, pt, normal.Style);
                        escolhida = f;
                        if (TextRenderer.MeasureText(b.Text, f, new Size(4000, 100), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width <= b.Width - 14) break;
                    }
                    if (escolhida != null && Math.Abs(escolhida.SizeInPoints - b.Font.SizeInPoints) > 0.01f) b.Font = escolhida;
                }
                finally { ocupado = false; }
            }
            b.AutoEllipsis = true;
            b.Resize += (s, e) => Ajusta();
            b.TextChanged += (s, e) => Ajusta();
            Ajusta();
        }

        /// <summary>Altura que um texto ocupa numa largura (para rótulos que quebram linha).</summary>
        public static int TextHeight(string t, Font f, int width) =>
            TextRenderer.MeasureText(t ?? "", f, new Size(Math.Max(20, width), 4000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;

        public static Control HeaderBand(string title, string subtitle) => Header(title, subtitle, SymbolWhite128 ?? SymbolWhite);

        /// <summary>Diálogo padrão: redimensionável, escala por DPI, tamanho mínimo. Nada de ClientSize "na mão" nos filhos.</summary>
        public static void Dialog(Form f, string title, int w, int h)
        {
            f.Text = "HN METAL DET — " + title;
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.AutoScaleDimensions = new SizeF(96f, 96f);
            f.Font = Base; f.BackColor = Bg; f.ForeColor = Ink;
            f.FormBorderStyle = FormBorderStyle.Sizable; f.MinimizeBox = false; f.MaximizeBox = true;
            f.StartPosition = FormStartPosition.CenterParent; f.ShowInTaskbar = false; f.KeyPreview = true;
            f.ClientSize = new Size(w, h); f.MinimumSize = new Size(w * 85 / 100, h * 85 / 100);
        }

        /// <summary>Sinal 1+2+4+5: faixa escura com grade de prancha, símbolo HN, título Archivo, linha de cota, rótulo mono e marca de 120 px.</summary>
        public static Control Header(string title, string subtitle, Image symbol)
        {
            var p = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = 64, BackColor = DarkBand };
            p.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using (var grid = new Pen(Color.FromArgb(10, 255, 255, 255)))
                {
                    for (int x = 0; x < p.Width; x += S(40)) g.DrawLine(grid, x, 0, x, p.Height);
                    for (int y = 0; y < p.Height; y += S(40)) g.DrawLine(grid, 0, y, p.Width, y);
                }
                int x0 = S(E4);
                if (symbol != null)
                {
                    int sh = S(30), sw = symbol.Width * sh / Math.Max(1, symbol.Height);
                    g.DrawImage(symbol, new Rectangle(x0, (p.Height - sh) / 2, sw, sh));
                    x0 += sw + S(E4);
                    using (var sep = new Pen(Color.FromArgb(23, 255, 255, 255))) g.DrawLine(sep, x0 - S(E2), S(14), x0 - S(E2), p.Height - S(14));
                }
                using (var b = new SolidBrush(OnDark)) g.DrawString(title, Title, b, x0 - S(3), S(8));
                float tw = Math.Min(S(180f), g.MeasureString(title, Title).Width - 6);
                using (var pen = new Pen(CotaOnDark))
                { float y = S(37f), d = S(4f); g.DrawLine(pen, x0, y, x0 + tw, y); g.DrawLine(pen, x0, y - d, x0, y + d); g.DrawLine(pen, x0 + tw, y - d, x0 + tw, y + d); }
                bool wide = p.Width >= S(640);   // janela estreita: o subtítulo usa a largura toda
                DrawLabel(g, subtitle, MonoS, OnDarkM, x0, S(44), p.Width - x0 - S(wide ? 150 : 16));
                if (wide) TextRenderer.DrawText(g, "HN METAL DET", Section, new Rectangle(p.Width - S(150), 0, S(134), p.Height), OnDarkM,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                using (var b = new SolidBrush(Signal)) g.FillRectangle(b, 0, p.Height - S(3), S(120), S(3));
            };
            return p;
        }

        /// <summary>Sinal 5: losango de 6 px + texto mono em caixa alta.</summary>
        public static void DrawLabel(Graphics g, string text, Font f, Color c, float x, float y, int maxW = 2000)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float h = f.GetHeight(g), cy = y + h / 2;
            float q = S(3.5f);
            using (var b = new SolidBrush(c)) g.FillPolygon(b, new[] { new PointF(x + q, cy - q), new PointF(x + 2 * q, cy), new PointF(x + q, cy + q), new PointF(x, cy) });
            // GDI+ com suavização: o texto pequeno em fundo escuro saía com as diagonais comidas (o N parecia outra letra)
            var hint = g.TextRenderingHint;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center })
                g.DrawString((text ?? "").ToUpperInvariant(), f, b, new RectangleF(x + S(12), y - 1, Math.Max(10, maxW), h + 3), sf);
            g.TextRenderingHint = hint;
        }

        public static Control SectionLabel(string text, Color? c = null)
        {
            var l = new DoubleBufferedPanel { Height = 20, Dock = DockStyle.Top, Margin = new Padding(0) };
            l.Paint += (s, e) => DrawLabel(e.Graphics, text, Section, c ?? Accent, 1, S(4), l.Width - S(12));
            return l;
        }

        /// <summary>Sinal 3: contorno 1 px, canto superior direito recortado (12 px) e traço de 2 px no sinal no topo.</summary>
        public static void Frame(Control c, Graphics g, bool accentTop = true)
        {
            g.SmoothingMode = SmoothingMode.None;
            int w = c.Width - 1, h = c.Height - 1, k = S(12);
            using (var b = new SolidBrush(c.Parent?.BackColor ?? Bg)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPolygon(b, new[] { new Point(w - k, -1), new Point(w + 2, -1), new Point(w + 2, k + 1) }); }
            using (var p = new Pen(Line)) g.DrawLines(p, new[] { new Point(0, 0), new Point(w - k, 0), new Point(w, k), new Point(w, h), new Point(0, h), new Point(0, 0) });
            if (accentTop) using (var p = new SolidBrush(Accent)) g.FillRectangle(p, 0, 0, w - k, S(2));
        }

        /// <summary>Estado com cor E forma: círculo (atende), triângulo (atenção), quadrado (não atende).</summary>
        public static void Shape(Graphics g, int level, float x, float y, float s, Color? col = null)
        {
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            var c = col ?? (level >= 2 ? Crit : level == 1 ? Caut : Ok);
            using (var b = new SolidBrush(c))
            {
                if (level >= 2) g.FillRectangle(b, x, y, s, s);
                else if (level == 1) g.FillPolygon(b, new[] { new PointF(x + s / 2, y), new PointF(x + s, y + s), new PointF(x, y + s) });
                else g.FillEllipse(b, x, y, s, s);
            }
            g.SmoothingMode = old;
        }

        /// <summary>Selo de estado preenchido (hn-estado): forma + texto mono.</summary>
        public class StateChip : Control
        {
            public int Level;
            public StateChip() { DoubleBuffered = true; Height = 24; Font = MonoS; Margin = new Padding(0, 6, E3, 0); }
            public void Set(int level, string text)
            {
                Level = level; Text = text;
                using (var g = CreateGraphics()) Width = TextRenderer.MeasureText(g, text.ToUpperInvariant(), Font).Width + S(30);
                Invalidate();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; var bg = Level >= 2 ? Crit : Level == 1 ? Caut : Ok; var fg = Level == 1 ? CautInk : OnState;
                using (var b = new SolidBrush(bg)) g.FillRectangle(b, 0, S(2), Width, Height - S(4));
                Shape(g, Level, S(9f), Height / 2 - S(3.5f), S(7f), fg);
                TextRenderer.DrawText(g, Text.ToUpperInvariant(), Font, new Rectangle(S(22), 0, Width - S(24), Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        /// <summary>Botão chapado: principal no sinal, secundário com contorno; raio 2 px (≈ reto).</summary>
        public static Button Btn(string text, bool primary = false, int width = 0)
        {
            var b = new Button
            {
                Text = text, FlatStyle = FlatStyle.Flat, Font = primary ? Bold : Base, Height = 32, Cursor = Cursors.Hand,
                BackColor = primary ? Accent : Paper, ForeColor = primary ? OnAccent : Ink, UseVisualStyleBackColor = false,
                Margin = new Padding(E2, 0, 0, 0), AutoSize = width == 0, MinimumSize = new Size(width > 0 ? width : 96, 32), Padding = new Padding(E3, 0, E3, 0)
            };
            if (width > 0) b.Width = width;
            b.FlatAppearance.BorderColor = primary ? Accent : Line2;
            b.FlatAppearance.MouseOverBackColor = primary ? AccentDeep : AccentSoft;
            return b;
        }

        /// <summary>Campo HN (hn-campo): fundo preenchido, linha de 1 px embaixo, barra de 2 px no sinal com foco; número em mono à direita.</summary>
        public class Field : Panel
        {
            public readonly TextBox Box = new TextBox { BorderStyle = BorderStyle.None };
            bool _bad;
            public Field(bool number, int width)
            {
                DoubleBuffered = true; Height = 26; Width = width; BackColor = Bg; Padding = new Padding(E2, 6, E2, 0); Margin = new Padding(0, 3, 0, 3);
                Box.BackColor = Bg; Box.ForeColor = Ink; Box.Dock = DockStyle.Fill; Box.Font = number ? Mono : Base;
                Box.TextAlign = number ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                Box.GotFocus += (s, e) => Invalidate(); Box.LostFocus += (s, e) => Invalidate();
                Controls.Add(Box);
            }
            public bool Bad { get => _bad; set { _bad = value; BackColor = Box.BackColor = value ? CritSoft : Bg; Invalidate(); } }
            protected override void OnPaint(PaintEventArgs e)
            {
                bool f = Box.Focused;
                using (var b = new SolidBrush(_bad ? Crit : f ? Accent : Line2)) e.Graphics.FillRectangle(b, 0, Height - (f || _bad ? 2 : 1), Width, f || _bad ? 2 : 1);
                if (_bad) Shape(e.Graphics, 2, 2, 3, 4);
            }
        }

        public static ComboBox Combo(int width)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Bg, ForeColor = Ink, Width = width, Margin = new Padding(0, 3, 0, 3) };
            return c;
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
                Height = 44,
                Tag = "hn-ajuda"
            };
        }

        // ------------------------------------------------------------------ janelas antigas no arranjo novo (2.8)

        sealed class Slot { public Control C; public Rectangle R; public bool StretchW, StretchH; }

        static IEnumerable<T> AllOf<T>(Control root) where T : Control
        {
            foreach (Control c in root.Controls) { if (c is T t) yield return t; foreach (var k in AllOf<T>(c)) yield return k; }
        }

        /// <summary>Lista em colunas: a coluna mais larga acompanha a largura da lista (sem faixa vazia à direita ao maximizar).</summary>
        public static void FillColumn(ListView lv)
        {
            if (lv.View != View.Details || lv.Columns.Count == 0) return;
            int idx = 0; for (int i = 1; i < lv.Columns.Count; i++) if (lv.Columns[i].Width > lv.Columns[idx].Width) idx = i;
            int w0 = lv.Columns[idx].Width;
            void Fit()
            {
                int others = 0; for (int i = 0; i < lv.Columns.Count; i++) if (i != idx) others += lv.Columns[i].Width;
                int w = lv.ClientSize.Width - others - SystemInformation.VerticalScrollBarWidth - 4;
                if (w > w0 && lv.Columns[idx].Width != w) lv.Columns[idx].Width = w;
                else if (w <= w0 && lv.Columns[idx].Width != w0) lv.Columns[idx].Width = w0;
            }
            lv.Resize += (s, e) => Fit();
            Fit();
        }

        static bool Stretchy(Control c) =>
            c is DataGridView || c is ListView || c is ListBox || c is TreeView || c is TabControl || c is PictureBox || c is RichTextBox
            || c is Panel || (c is TextBox t && t.Multiline);

        /// <summary>
        /// Passa uma janela de posições fixas para o arranjo novo, sem mexer no conteúdo dela: os botões da faixa de baixo vão
        /// para o rodapé único (ações de lista à esquerda; Cancelar/Fechar e o botão principal à direita, o principal por último),
        /// a dica fica no rodapé, e a janela passa a ser redimensionável: listas e painéis crescem com ela, o resto acompanha.
        /// </summary>
        public static void Modernize(Form f, string tip)
        {
            if (f.Tag as string == "hn-novo") return;
            f.Tag = "hn-novo";
            int W0 = f.ClientSize.Width, H0 = f.ClientSize.Height;
            int strip = S(60);
            // textos de ajuda soltos (direto na janela) vão para uma faixa própria, acima do rodapé, com a largura toda
            var helps = f.Controls.Cast<Control>().Where(c => c is Label && c.Tag as string == "hn-ajuda").OrderBy(c => c.Top).ToList();
            foreach (var c in helps) f.Controls.Remove(c);
            var kids = f.Controls.Cast<Control>().Where(c => c.Dock == DockStyle.None && c.Visible).ToList();
            int top0 = f.Controls.Cast<Control>().Where(c => c.Dock == DockStyle.Top).Sum(c => c.Height);
            // faixa de baixo: a linha dos botões mais baixa da janela e o que estiver nela ou abaixo dela
            var btns = kids.Where(c => c is Button && c.Top > H0 / 2).ToList();
            int rowTop = btns.Count > 0 ? btns.Max(c => c.Top) - S(12) : H0;
            var low = kids.Where(c => c.Top >= rowTop && c.Height <= strip).OrderBy(c => c.Left).ToList();
            var body = kids.Except(low).ToList();

            var foot = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = strip, ColumnCount = 3, RowCount = 1, BackColor = Bg, Padding = new Padding(S(E4), S(E3), S(E4), S(E3)) };
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.Paint += (s, e) => { using (var p = new Pen(Line)) e.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
            var left = new FlowLayoutPanel { AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty, BackColor = Bg, Anchor = AnchorStyles.Left };
            var right = new FlowLayoutPanel { AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty, BackColor = Bg, Anchor = AnchorStyles.Right };
            bool IsPrimary(Control c) => c is Button b && (ReferenceEquals(f.AcceptButton, b) || b.BackColor.ToArgb() == Accent.ToArgb());
            bool IsClose(Control c) => c is Button b && (ReferenceEquals(f.CancelButton, b) || b.Text == "Cancelar" || b.Text == "Fechar");
            var prim = low.Where(IsPrimary).ToList();
            var close = low.Where(c => IsClose(c) && !prim.Contains(c)).ToList();
            var others = low.Except(prim).Except(close).ToList();
            // o que estava do meio para a direita acompanha os botões da direita; o resto (marcar tudo, textos de estado) fica à esquerda
            var othersR = others.Where(c => c is Button && c.Left > W0 / 2).ToList();
            foreach (var c in others.Except(othersR)) { f.Controls.Remove(c); c.Margin = new Padding(0, 0, S(E2), 0); c.Anchor = AnchorStyles.Left; left.Controls.Add(c); }
            foreach (var c in othersR.Concat(close).Concat(prim)) { f.Controls.Remove(c); c.Margin = new Padding(S(E2), 0, 0, 0); right.Controls.Add(c); }
            Control mid;
            if (!string.IsNullOrEmpty(tip))
                mid = new Label { Text = tip, Font = Small, ForeColor = Muted, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false, Margin = new Padding(S(E2), 0, S(E2), 0) };
            else mid = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Margin = Padding.Empty };
            foot.Controls.Add(left, 0, 0); foot.Controls.Add(mid, 1, 0); foot.Controls.Add(right, 2, 0);
            f.Controls.Add(foot);
            foot.SendToBack();   // encaixa embaixo antes da faixa do topo roubar a largura
            int helpH = 0;
            if (helps.Count > 0)
            {
                string txt = string.Join("  ", helps.Select(c => c.Text.StartsWith("Dica: ") ? c.Text.Substring(6) : c.Text));
                int wTxt = W0 - 2 * S(E4);
                helpH = TextRenderer.MeasureText(txt, Small, new Size(wTxt, 0), TextFormatFlags.WordBreak).Height + S(E3);
                var bar = new Label { Text = txt, Font = Small, ForeColor = TextMuted, BackColor = Bg, AutoSize = false, Dock = DockStyle.Bottom, Height = helpH, Padding = new Padding(S(E4), S(E1), S(E4), S(E1)) };
                f.Controls.Add(bar); bar.SendToBack(); foot.SendToBack();
                f.Resize += (s2, e2) => { int h = TextRenderer.MeasureText(txt, Small, new Size(Math.Max(50, f.ClientSize.Width - 2 * S(E4)), 0), TextFormatFlags.WordBreak).Height + S(E3); if (h != bar.Height) bar.Height = h; };
            }

            // corpo: guarda o lugar de cada controle e refaz na proporção quando a janela muda de tamanho
            var slots = body.Select(c => new Slot { C = c, R = c.Bounds, StretchW = Stretchy(c) || c is TextBox || c is ComboBox || (c is Label l && !l.AutoSize && c.Width > W0 / 2), StretchH = Stretchy(c) }).ToList();
            // o corpo ocupa da faixa do topo até o último controle; a janela ganha a altura que faltar para rodapé e ajuda
            int bottom0 = body.Count > 0 ? body.Max(c => c.Bottom) + S(E3) : H0 - strip;
            int bodyH0 = Math.Max(1, bottom0 - top0);
            bool temFill = f.Controls.Cast<Control>().Any(c => c.Dock == DockStyle.Fill);
            if (!temFill) f.ClientSize = new Size(W0, bottom0 + helpH + strip);
            void Place()
            {
                int W = f.ClientSize.Width, H = f.ClientSize.Height;
                double kx = W / (double)W0, ky = Math.Max(0.2, (H - strip - helpH - top0) / (double)bodyH0);
                foreach (var sl in slots)
                {
                    int x = (int)Math.Round(sl.R.X * kx), y = top0 + (int)Math.Round((sl.R.Y - top0) * ky);
                    int w = sl.StretchW ? (int)Math.Round(sl.R.Width * kx) : sl.R.Width, h = sl.StretchH ? (int)Math.Round(sl.R.Height * ky) : sl.R.Height;
                    if (!sl.StretchW && sl.R.X > W0 / 2 && sl.R.Right > W0 * 0.8) x = W - (W0 - sl.R.X);   // encostado na direita: continua encostado
                    sl.C.SetBounds(x, y, w, h);
                }
            }
            f.FormBorderStyle = FormBorderStyle.Sizable; f.MaximizeBox = true;
            f.MinimumSize = f.Size;
            foreach (var lv in AllOf<ListView>(f)) FillColumn(lv);
            f.Resize += (s, e) => Place();
        }

        /// <summary>Configura um formulário de diálogo no padrão HN.</summary>
        public static void StyleDialog(Form f, int w, int h, string tip = null)
        {
            f.Load += (s, e) => Modernize(f, tip);
            f.AutoScaleMode = AutoScaleMode.Dpi;               // posições fixas das janelas antigas escalam com o Windows (125–150 %)
            f.AutoScaleDimensions = new SizeF(96f, 96f);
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
            // tabela HN (v3.3): cabeçalho claro em mono, linhas zebradas, seleção suave no sinal, números tabulares
            g.BackgroundColor = Paper; g.GridColor = Line;
            g.DefaultCellStyle.BackColor = Paper; g.DefaultCellStyle.ForeColor = Ink;
            g.AlternatingRowsDefaultCellStyle.BackColor = Zebra;
            g.DefaultCellStyle.SelectionBackColor = AccentSoft;
            g.DefaultCellStyle.SelectionForeColor = Ink;
            g.ColumnHeadersDefaultCellStyle.BackColor = Paper;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
            g.ColumnHeadersDefaultCellStyle.Font = Section;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Paper;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Muted;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            g.RowHeadersDefaultCellStyle.BackColor = Bg; g.RowHeadersDefaultCellStyle.ForeColor = Muted;
            g.EnableHeadersVisualStyles = false;
        }

        /// <summary>Rótulo de uma linha que corta com reticências em vez de passar por cima de outros controles.</summary>
        public static Label FitLabel(string text, Font font = null) =>
            new Label { Text = text, AutoSize = false, AutoEllipsis = true, Font = font ?? Small, ForeColor = TextMuted, Height = 18 };

        public static Label FieldLabel(string text) =>
            new Label { Text = text, AutoSize = true, Font = Base, ForeColor = Text, Margin = new Padding(0, 8, 0, 2) };

        public static Label HelpText(string text) =>
            new Label { Text = text, AutoSize = true, Font = Small, ForeColor = TextMuted, Margin = new Padding(0, 0, 0, 4), MaximumSize = new Size(380, 0), Tag = "hn-ajuda" };
    }
}
