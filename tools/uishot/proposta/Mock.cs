using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Linq; using System.Windows.Forms;
using HnMetal.UI;
// ILUSTRAÇÃO (não é código do plugin): desenha como fica a interface dentro do ZWCAD (a faixa de opções é do ZWCAD e não abre fora dele), com os ícones e a tabela de comandos reais (src/UI/Icons.cs, Cmds.cs).
namespace Proposta {
  class Canvas : Form { public Action<Graphics, Rectangle> Draw;
    public Canvas(int w, int h, Action<Graphics, Rectangle> d) { Draw = d; FormBorderStyle = FormBorderStyle.None; ClientSize = new Size(w, h); DoubleBuffered = true; BackColor = Color.White; }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; Draw(e.Graphics, ClientRectangle); } }

  static class Mock {
    static Color H(string s) => ColorTranslator.FromHtml(s);
    static readonly Color Chrome = H("#2B3036"), Chrome2 = H("#1F2327"), ChromeLine = H("#434A52"), ChromeInk = H("#E4E8EB"), ChromeMuted = H("#9AA5AD"), Model = H("#1A1E22");
    static readonly Font F = Theme.Base, FS = Theme.Small, FB = Theme.Bold, FM = Theme.MonoS, FSec = Theme.Section;
    static void T(Graphics g, string s, Font f, Color c, float x, float y) { using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y); }
    static void TC(Graphics g, string s, Font f, Color c, RectangleF r) { using (var b = new SolidBrush(c)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near }) g.DrawString(s, f, b, r, sf); }
    static void Fill(Graphics g, Color c, RectangleF r) { using (var b = new SolidBrush(c)) g.FillRectangle(b, r); }
    static void Ln(Graphics g, Color c, float x1, float y1, float x2, float y2, float w = 1) { using (var p = new Pen(c, w)) g.DrawLine(p, x1, y1, x2, y2); }
    static void Box(Graphics g, Color fill, Color line, RectangleF r, float rad = 4) { using (var p = Icons.Round(r, rad)) { using (var b = new SolidBrush(fill)) g.FillPath(b, p); using (var pen = new Pen(line)) g.DrawPath(pen, p); } }

    // ---------- faixa de opções ----------
    public static int Ribbon(Graphics g, Rectangle r, string tab, bool dark = true) {
      Color bg = dark ? Chrome : H("#F3F5F4"), bg2 = dark ? Chrome2 : H("#E3E8E7"), ink = dark ? ChromeInk : Theme.Ink, mut = dark ? ChromeMuted : Theme.Muted, line = dark ? ChromeLine : Theme.Line2;
      Fill(g, bg2, new RectangleF(r.X, r.Y, r.Width, 26));
      float x = r.X + 10; string[] tabs = { "Início", "Inserir", "Anotação", "Vista", "Gerenciar", "Saída", Cmds.TabModelo, Cmds.TabDoc };
      foreach (var t in tabs) { float w = g.MeasureString(t, F).Width + 18; bool on = t == tab, hn = t.StartsWith("HN");
        if (on) { Fill(g, bg, new RectangleF(x, r.Y + 2, w, 24)); Fill(g, Theme.AccentOnDark, new RectangleF(x, r.Y + 2, w, 2)); }
        T(g, t, on || hn ? FB : F, on ? ink : hn ? (dark ? Theme.AccentOnDark : Theme.Accent) : mut, x + 8, r.Y + 6); x += w + 2; }
      int top = r.Y + 26, hgt = 98; Fill(g, bg, new RectangleF(r.X, top, r.Width, hgt)); Ln(g, line, r.X, top + hgt, r.Right, top + hgt);
      x = r.X + 8;
      foreach (string panel in Cmds.Panels(tab)) {
        var items = Cmds.In(tab, panel).ToList(); float x0 = x;
        foreach (var c in items.Where(i => i.Big)) { float w = 66; Icons.Tile(g, c.Icon, c.Fam, new RectangleF(x + (w - 32) / 2, top + 7, 32, 32)); TC(g, c.TwoLines, FS, ink, new RectangleF(x - 4, top + 42, w + 8, 34)); x += w; }
        var small = items.Where(i => !i.Big).ToList();
        for (int i = 0; i < small.Count; i += 3) { var col = small.Skip(i).Take(3).ToList(); float w = col.Max(c => g.MeasureString(c.Label, FS).Width) + 30; x += 4;
          for (int j = 0; j < col.Count; j++) { float y = top + 7 + j * 23; Icons.Tile(g, col[j].Icon, col[j].Fam, new RectangleF(x, y, 18, 18)); T(g, col[j].Label, FS, ink, x + 23, y + 1); } x += w; }
        x += 6; TC(g, panel, FS, mut, new RectangleF(x0, top + hgt - 18, x - x0, 16)); Ln(g, line, x, top + 6, x, top + hgt - 6); x += 7; }
      return 26 + hgt;
    }

    // ---------- paleta por etapas ----------
    public static void Palette(Graphics g, Rectangle r) {
      Fill(g, Theme.Bg, r); int x = r.X, w = r.Width, y = r.Y;
      Fill(g, Theme.DarkBand, new RectangleF(x, y, w, 54)); if (Theme.SymbolWhite != null) g.DrawImage(Theme.SymbolWhite, x + 12, y + 11, 32, 32);
      T(g, "HN METAL DET", Theme.Big, Theme.OnDark, x + 52, y + 8); T(g, "GALPÃO EXEMPLO · 40 × 20 m", FM, Theme.OnDarkM, x + 53, y + 31);
      Icons.Glyph(g, "config", new RectangleF(x + w - 34, y + 17, 20, 20), Theme.OnDarkM); y += 54;
      // etapas
      string[] et = { "Projeto", "Modelo", "Ligações", "Conferir", "Pranchas" }; string[] ic = { "eixos", "pilar", "ligacoes", "verificar", "pranchas" }; Fam[] fm = { Fam.Projeto, Fam.Modelar, Fam.Ligar, Fam.Conferir, Fam.Desenhar };
      Fill(g, Theme.Paper, new RectangleF(x, y, w, 76)); Ln(g, Theme.Line, x, y + 76, x + w, y + 76); float cw = w / 5f;
      Ln(g, Theme.Line2, x + cw / 2, y + 26, x + w - cw / 2, y + 26, 2); Ln(g, Theme.Ok, x + cw / 2, y + 26, x + cw * 1.5f, y + 26, 2);
      for (int i = 0; i < 5; i++) { float cx = x + cw * i + cw / 2; bool on = i == 1, done = i < 1;
        if (on) Box(g, Theme.AccentSoft, Theme.Accent, new RectangleF(x + cw * i + 3, y + 5, cw - 6, 66), 5);
        Icons.Tile(g, ic[i], fm[i], new RectangleF(cx - 15, y + 11, 30, 30), on || done);
        if (done) { using (var b = new SolidBrush(Theme.Ok)) g.FillEllipse(b, cx + 7, y + 6, 14, 14); Icons.Glyph(g, "verificar", new RectangleF(cx + 6, y + 5, 16, 16), Color.White); }
        TC(g, (i + 1) + " " + et[i], on ? FB : FS, on ? Theme.Accent : Theme.Ink2, new RectangleF(x + cw * i - 6, y + 47, cw + 12, 18)); }
      y += 76;
      T(g, "2 · MODELO", FSec, Theme.Accent, x + 14, y + 12); T(g, "412 peças · 18,4 t", FM, Theme.Muted, x + w - 128, y + 12); y += 32;
      void Sec(string s) { T(g, s, FSec, Theme.Muted, x + 14, y); Ln(g, Theme.Line, x + 18 + g.MeasureString(s, FSec).Width, y + 7, x + w - 14, y + 7); y += 20; }
      void Field(string lab, string val) { T(g, lab, FS, Theme.Ink2, x + 14, y + 5); Box(g, Theme.Paper, Theme.Line2, new RectangleF(x + 70, y, w - 84, 24), 3); T(g, val, Theme.Mono, Theme.Ink, x + 76, y + 4); T(g, "▾", FS, Theme.Muted, x + w - 30, y + 5); y += 29; }
      void Tiles(params string[] runs) { float tw = (w - 28 - 8) / 2f; for (int i = 0; i < runs.Length; i++) { var c = Cmds.Find(runs[i]); float tx = x + 14 + (i % 2) * (tw + 8), ty = y + (i / 2) * 42;
          Box(g, Theme.Paper, Theme.Line, new RectangleF(tx, ty, tw, 36), 4); Icons.Tile(g, c.Icon, c.Fam, new RectangleF(tx + 5, ty + 5, 26, 26)); T(g, c.Label, F, Theme.Ink, tx + 37, ty + 9); }
        y += ((runs.Length + 1) / 2) * 42 + 6; }
      Sec("PERFIL ATIVO"); Field("Pilar", "W 250x32,7 · A572"); Field("Viga", "W 310x38,7 · A572"); y += 4;
      Sec("ASSISTENTES"); Tiles("HN_GALPAO", "HN_COBERTURA", "HN_MEZANINO", "HN_IMPORTAR_CYPE");
      Sec("LANÇAR"); Tiles("HN_PILAR", "HN_VIGA", "HN_BARRA", "HN_PILAR Intersecoes");
      Sec("TRAVAMENTOS"); Tiles("HN_LONGARINA", "HN_AGULHA", "HN_CORRENTES", "HN_CONTRAVENTO", "HN_MAOFRANCESA", "HN_ESTICADOR");
      Sec("VISTA DE TRABALHO"); float bx = x + 14; foreach (var k in new[] { "planta", "elevacao", "3d", "visib", "estilo", "janelas" }) { Box(g, Theme.Paper, Theme.Line, new RectangleF(bx, y, 40, 34), 4); Icons.Tile(g, k, Fam.Vista, new RectangleF(bx + 8, y + 5, 24, 24)); bx += 46; } y += 44;
      // rodapé: avisos + próxima etapa
      int fy = r.Bottom - 92; Box(g, Theme.CautSoft, Theme.WarnFill, new RectangleF(x + 14, fy, w - 28, 38), 4); Theme.Shape(g, 1, x + 24, fy + 12, 13);
      T(g, "3 avisos no modelo", FB, Theme.Ink, x + 44, fy + 4); T(g, "2 terças sem suporte · 1 barra com L/r > 200", FS, Theme.Ink2, x + 44, fy + 19);
      Box(g, Theme.Accent, Theme.Accent, new RectangleF(x + 14, fy + 46, w - 28, 34), 4); TC(g, "Próxima etapa: 3 Ligações  →", FB, Theme.OnAccent, new RectangleF(x + 14, fy + 55, w - 28, 20));
    }

    // ---------- navegador ----------
    public static void Navigator(Graphics g, Rectangle r) {
      Fill(g, Theme.Paper, r); Ln(g, Theme.Line2, r.X, r.Y, r.X, r.Bottom); int x = r.X + 10, y = r.Y + 8;
      T(g, "NAVEGADOR DO PROJETO", FSec, Theme.Muted, x, y + 2); y += 22;
      Box(g, Theme.Bg, Theme.Line2, new RectangleF(x, y, r.Width - 20, 24), 3); T(g, "Buscar marca, perfil ou eixo…", FS, Theme.Muted, x + 8, y + 5); y += 32;
      void Row(int lvl, string arrow, string icon, Fam f, string text, string count = null, int state = -1, bool sel = false) {
        float rx = x + lvl * 16; if (sel) Fill(g, Theme.AccentSoft, new RectangleF(r.X + 1, y - 2, r.Width - 2, 22));
        T(g, arrow, FS, Theme.Muted, rx, y + 1); if (icon != null) Icons.Tile(g, icon, f, new RectangleF(rx + 14, y, 17, 17));
        T(g, text, lvl == 0 ? FB : F, Theme.Ink, rx + (icon != null ? 36 : 14), y);
        if (count != null) { float cwid = g.MeasureString(count, FM).Width; T(g, count, FM, Theme.Muted, r.Right - cwid - (state >= 0 ? 30 : 12), y + 2); }
        if (state >= 0) Theme.Shape(g, state, r.Right - 24, y + 3, 11); y += 22; }
      Row(0, "▾", "obra", Fam.Projeto, "Galpão Exemplo");
      Row(1, "▸", "eixos", Fam.Projeto, "Eixos e níveis", "A–I · 1–2");
      Row(1, "▾", "pilar", Fam.Modelar, "Peças", "412");
      Row(2, "▸", "pilar", Fam.Modelar, "Pilares", "18");
      Row(2, "▾", "cobertura", Fam.Assistente, "Treliças", "9");
      Row(3, "", null, Fam.Modelar, "TR1 · banzos 2L 64×6,3", "×7", -1, true);
      Row(3, "", null, Fam.Modelar, "TR2 · oitão", "×2");
      Row(2, "▸", "longarina", Fam.Travar, "Terças e longarinas", "132");
      Row(2, "▸", "contravento", Fam.Travar, "Travamentos", "84");
      Row(1, "▾", "ligacoes", Fam.Ligar, "Ligações", "146");
      Row(2, "▸", "placabase", Fam.Ligar, "Placa de base", "18", 0);
      Row(2, "▸", "chapatopo", Fam.Ligar, "Chapa de topo", "18", 0);
      Row(2, "▸", "suporteterca", Fam.Ligar, "Suporte de terça", "96", 1);
      Row(2, "▸", "gusset", Fam.Ligar, "Gusset", "14", 0);
      Row(1, "▸", "marcas", Fam.Conferir, "Marcas", "37");
      Row(1, "▾", "desenho", Fam.Desenhar, "Desenhos", "24");
      Row(2, "", "desgerais", Fam.Desenhar, "Planta de locação", "1:100");
      Row(2, "", "destrelica", Fam.Desenhar, "Treliça TR1", "1:25");
      Row(2, "", "desligacoes", Fam.Desenhar, "Ligações", "1:10");
      Row(1, "▾", "pranchas", Fam.Desenhar, "Pranchas", "6");
      Row(2, "", "pranchas", Fam.Desenhar, "EM-01 · Locação e bases", "A1", 0);
      Row(2, "", "pranchas", Fam.Desenhar, "EM-02 · Pórticos e treliças", "A1", 0);
      Row(2, "", "pranchas", Fam.Desenhar, "EM-03 · Ligações", "A1", 1);
      y = r.Bottom - 56; Ln(g, Theme.Line, r.X, y, r.Right, y); T(g, "TR1 · 7 iguais · 286 kg cada", FB, Theme.Ink, x, y + 8); T(g, "Duplo clique: zoom e seleção · botão direito: ações", FS, Theme.Muted, x, y + 28);
    }

    // ---------- área do modelo (galpão em arame) + menu do botão direito ----------
    static void ModelArea(Graphics g, Rectangle r) {
      Fill(g, Model, r); PointF Iso(float X, float Y, float Z) { float s = r.Width / 62f; return new PointF(r.X + r.Width * 0.47f + (X - Y) * 0.86f * s, r.Y + r.Height * 0.72f + (X + Y) * 0.42f * s - Z * 1.25f * s); }
      void L3(Color c, float x1, float y1, float z1, float x2, float y2, float z2, float w = 1.2f) { var a = Iso(x1, y1, z1); var b = Iso(x2, y2, z2); Ln(g, c, a.X, a.Y, b.X, b.Y, w); }
      Color cPil = H("#5B9BE6"), cTr = H("#3FB5A8"), cTe = H("#D9A441"), cCv = H("#C78BE0"), cEx = H("#55616A");
      for (int i = 0; i <= 8; i++) { float X = i * 5 - 20; L3(cEx, X, -12, 0, X, 12, 0, 1); }
      L3(cEx, -22, -10, 0, 22, -10, 0, 1); L3(cEx, -22, 10, 0, 22, 10, 0, 1);
      for (int i = 0; i <= 8; i++) { float X = i * 5 - 20; bool sel = i == 3; Color ct = sel ? Color.White : cTr; float wt = sel ? 2.4f : 1.3f;
        L3(cPil, X, -10, 0, X, -10, 7, 2); L3(cPil, X, 10, 0, X, 10, 7, 2);
        L3(ct, X, -10, 7, X, 0, 9, wt); L3(ct, X, 0, 9, X, 10, 7, wt); L3(ct, X, -10, 6, X, 10, 6, wt);
        for (int k = -4; k <= 4; k++) { float Y = k * 2.5f, zt = 9 - Math.Abs(Y) * 0.2f; if (Math.Abs(k) < 4) L3(ct, X, Y, 6, X, Y, zt, sel ? 1.6f : 0.9f); if (k < 4) L3(ct, X, Y, k % 2 == 0 ? 6 : zt, X, Y + 2.5f, k % 2 == 0 ? 9 - Math.Abs(Y + 2.5f) * 0.2f : 6, sel ? 1.6f : 0.9f); } }
      for (int k = -5; k <= 5; k++) { float Y = k * 2f, z = 9.1f - Math.Abs(Y) * 0.2f; L3(cTe, -20, Y, z, 20, Y, z, 1); }
      L3(cCv, -20, -10, 0, -15, -10, 7); L3(cCv, -20, -10, 7, -15, -10, 0); L3(cCv, 15, -10, 0, 20, -10, 7); L3(cCv, 15, -10, 7, 20, -10, 0);
      T(g, "[–][Isométrica SE][Arame]", FS, ChromeMuted, r.X + 10, r.Y + 8);
      // menu do botão direito
      var p = Iso(-5, 3, 8.4f); var m = new RectangleF(p.X + 14, p.Y - 8, 268, 214);
      Fill(g, Color.FromArgb(90, 0, 0, 0), new RectangleF(m.X + 4, m.Y + 4, m.Width, m.Height)); Box(g, Theme.Paper, Theme.Line2, m, 4);
      Fill(g, Theme.Bg, new RectangleF(m.X + 1, m.Y + 1, m.Width - 2, 30)); T(g, "TR1 · TRELIÇA · 7 IGUAIS", FSec, Theme.Accent, m.X + 12, m.Y + 9);
      string[][] it = { new[] { "propriedades", "Propriedades…", "5" }, new[] { "editarligacao", "Editar ligação…", "4" }, new[] { "marcas", "Selecionar mesma marca (7)", "6" }, new[] { "visib", "Isolar / esconder nesta vista", "8" }, new[] { "destrelica", "Desenhar esta treliça…", "7" }, new[] { "navegador", "Mostrar no navegador", "0" } };
      Fam[] ff = { Fam.Editar, Fam.Ligar, Fam.Conferir, Fam.Vista, Fam.Desenhar, Fam.Projeto };
      for (int i = 0; i < it.Length; i++) { float yy = m.Y + 36 + i * 29; if (i == 0) Fill(g, Theme.AccentSoft, new RectangleF(m.X + 1, yy - 3, m.Width - 2, 28)); Icons.Tile(g, it[i][0], ff[i], new RectangleF(m.X + 10, yy, 21, 21)); T(g, it[i][1], F, Theme.Ink, m.X + 40, yy + 2); }
      using (var b = new SolidBrush(Color.White)) g.FillPolygon(b, new[] { new PointF(p.X, p.Y), new PointF(p.X, p.Y + 16), new PointF(p.X + 4.5f, p.Y + 12), new PointF(p.X + 11, p.Y + 11) });
    }

    public static Form Shell() => new Canvas(1760, 990, (g, r) => {
      Fill(g, Chrome2, new RectangleF(0, 0, r.Width, 30)); T(g, "ZWCAD 2025 Professional  –  [Galpão Exemplo.dwg]", F, ChromeMuted, r.Width / 2 - 170, 7);
      int rh = Ribbon(g, new Rectangle(0, 30, r.Width, 130), Cmds.TabModelo); int top = 30 + rh + 1, bot = r.Height - 58, pw = 326, nw = 312;
      Palette(g, new Rectangle(0, top, pw, bot - top)); Navigator(g, new Rectangle(r.Width - nw, top, nw, bot - top)); ModelArea(g, new Rectangle(pw, top, r.Width - pw - nw, bot - top));
      Fill(g, Chrome2, new RectangleF(0, bot, r.Width, 58)); Ln(g, ChromeLine, 0, bot, r.Width, bot);
      T(g, "Comando: HN_PROPRIEDADES", Theme.Mono, ChromeMuted, 10, bot + 6); T(g, "Selecione as peças (1 treliça TR1 selecionada · 7 iguais no grupo):", Theme.Mono, ChromeInk, 10, bot + 24);
      T(g, "MODELO   GRADE   ORTO   OSNAP        1:1", FM, ChromeMuted, r.Width - 330, bot + 38); });

    public static Form RibbonOnly(string tab, bool dark) => new Canvas(1760, 124, (g, r) => Ribbon(g, r, tab, dark));
    public static Form PaletteOnly() => new Canvas(326, 800, (g, r) => Palette(g, r));

    public static Form Sheet() { var fams = (Fam[])Enum.GetValues(typeof(Fam)); var all = Cmds.All.GroupBy(c => c.Icon).Select(x => x.First()).ToList();
      int rows = fams.Sum(f => 1 + (all.Count(c => c.Fam == f) + 5) / 6);
      return new Canvas(1320, 96 + fams.Length * 34 + fams.Sum(f => ((all.Count(c => c.Fam == f) + 5) / 6) * 56) + 20, (g, r) => {
        Fill(g, Theme.Bg, r); Fill(g, Theme.DarkBand, new RectangleF(0, 0, r.Width, 64)); T(g, "Ícones do HN METAL DET", Theme.Title, Theme.OnDark, 24, 10); T(g, "DESENHO PRÓPRIO EM VETOR · UMA COR POR FAMÍLIA · 32 px (FAIXA) E 16 px (LISTAS E MENUS)", FM, Theme.OnDarkM, 26, 40);
        float y = 84; foreach (var f in fams) { var l = all.Where(c => c.Fam == f).ToList(); if (l.Count == 0) continue;
          using (var b = new SolidBrush(Icons.FamColor(f))) g.FillRectangle(b, 24, y + 2, 14, 14); T(g, Icons.FamName(f).ToUpper(), FSec, Theme.Ink2, 46, y + 2); Ln(g, Theme.Line, 60 + g.MeasureString(Icons.FamName(f).ToUpper(), FSec).Width, y + 9, r.Width - 24, y + 9); y += 30;
          for (int i = 0; i < l.Count; i++) { float x = 24 + (i % 6) * 214, yy = y + (i / 6) * 56; Box(g, Theme.Paper, Theme.Line, new RectangleF(x, yy, 204, 46), 4);
            Icons.Tile(g, l[i].Icon, f, new RectangleF(x + 8, yy + 7, 32, 32)); Icons.Tile(g, l[i].Icon, f, new RectangleF(x + 48, yy + 15, 16, 16)); T(g, l[i].Label, F, Theme.Ink, x + 72, yy + 6); T(g, l[i].Run.Split(' ')[0], FM, Theme.Muted, x + 72, yy + 24); }
          y += ((l.Count + 5) / 6) * 56 + 4; } }); }
  }
}
