using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HnMetal.UI.Proposta
{
    /// <summary>
    /// PROPOSTA (entrega 1 do redesenho) — tema único no HN Sistema v3.3. Protótipo para gerar imagens no uishot;
    /// depois de aprovado substitui src/UI/Theme.cs mantendo os nomes antigos.
    /// HN METAL = sinal azul (#1D5FB0 / #6BA6EE no escuro, #7FB2FF sobre a faixa); fundo suave do sinal = --hn-pago-soft.
    /// </summary>
    public static class T2
    {
        public static bool Dark = Environment.GetEnvironmentVariable("HN_TEMA") == "escuro";
        /// <summary>Fator de escala da tela (DeviceDpi / 96 no Windows; HN_ESCALA no uishot). Tudo que é desenhado à mão usa S().</summary>
        public static float K = float.TryParse(Environment.GetEnvironmentVariable("HN_ESCALA"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var k) ? k : 1f;
        public static int S(int px) => (int)Math.Round(px * K);
        public static float S(float px) => px * K;
        static Color Hex(string h) => ColorTranslator.FromHtml(h);
        static Color C(string l, string d) => Hex(Dark ? d : l);

        public static Color Bg => C("#F3F5F4", "#0D1215");
        public static Color Paper => C("#FFFFFF", "#131B20");
        public static Color Ink => C("#0F1417", "#E7ECEE");
        public static Color Ink2 => C("#2C363B", "#C3CDD1");
        public static Color Muted => C("#5A656B", "#97A3AA");
        public static Color Line => C("#D5DBDA", "#24313A");
        public static Color Line2 => C("#B6C1C0", "#33434D");
        public static Color Accent => C("#1D5FB0", "#6BA6EE");
        public static Color AccentDeep => C("#164A8A", "#8FBCF5");
        public static Color AccentSoft => C("#E8EFF8", "#12233A");          // v3.3 --hn-pago-soft
        public static Color OnAccent => Dark ? Hex("#0A0F12") : Color.White;
        public static readonly Color DarkBand = Hex("#0A0F12"), Dark2 = Hex("#111A1F"), OnDark = Hex("#E8EEEF"), OnDarkM = Hex("#93A3AA");
        public static readonly Color Signal = Hex("#7FB2FF"), CotaOnDark = Hex("#E5735F");
        public static Color Ok => C("#1A7F37", "#3FB950");
        public static Color OkSoft => C("#E8F5EC", "#10261A");
        public static readonly Color Caut = Hex("#F2B705"), CautInk = Hex("#3A2C00");
        public static Color CautTxt => C("#8A6A00", "#F2B705");
        public static Color CautSoft => C("#FFF6D6", "#2B240C");
        public static Color Crit => C("#D62B3A", "#FF5A5F");
        public static Color CritSoft => C("#FDECEE", "#341517");
        public static Color OnState => Dark ? Hex("#0A0F12") : Color.White;

        static bool Has(string f) { try { using (new FontFamily(f)) return true; } catch { return false; } }
        static readonly string FTitle = Has("Archivo") ? "Archivo" : "Segoe UI Semibold";
        static readonly string FText = Has("IBM Plex Sans") ? "IBM Plex Sans" : "Segoe UI";
        static readonly string FMono = Has("IBM Plex Mono") ? "IBM Plex Mono" : "Consolas";
        public static readonly Font Base = new Font(FText, 9f);
        public static readonly Font Small = new Font(FText, 8.25f);
        public static readonly Font Bold = new Font(FText, 9f, FontStyle.Bold);
        public static readonly Font Label = new Font(FMono, 7.5f, FontStyle.Bold);    // rótulo de seção (caixa alta)
        public static readonly Font Mono = new Font(FMono, 9f);
        public static readonly Font MonoS = new Font(FMono, 7.75f);
        public static readonly Font Title = new Font(FTitle, 15f, FontStyle.Bold);
        public static readonly Font H2 = new Font(FTitle, 11.5f, FontStyle.Bold);

        // espaço (escala HN: 4 8 12 16 24 32)
        public const int E1 = 4, E2 = 8, E3 = 12, E4 = 16, E5 = 24;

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
            var p = new DbPanel { Dock = DockStyle.Top, Height = 64, BackColor = DarkBand };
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
                DrawLabel(g, subtitle, MonoS, OnDarkM, x0, S(44), p.Width - x0 - S(150));
                TextRenderer.DrawText(g, "HN METAL DET", Label, new Rectangle(p.Width - S(150), 0, S(134), p.Height), OnDarkM,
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
            TextRenderer.DrawText(g, (text ?? "").ToUpperInvariant(), f, new Rectangle((int)x + S(12), (int)y, maxW, (int)h + 2), c,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        public static Control SectionLabel(string text, Color? c = null)
        {
            var l = new DbPanel { Height = 20, Dock = DockStyle.Top, Margin = new Padding(0) };
            l.Paint += (s, e) => DrawLabel(e.Graphics, text, Label, c ?? Accent, 1, S(4), l.Width - S(12));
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

        public class DbPanel : Panel { public DbPanel() { DoubleBuffered = true; ResizeRedraw = true; } }
    }
}
