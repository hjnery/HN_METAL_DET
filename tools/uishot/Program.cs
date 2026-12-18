using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Reflection; using System.Windows.Forms;
using HnMetal.Core; using HnMetal.UI;
// uishot: abre as janelas reais do plugin fora do ZWCAD (WinForms no Mono + Xvfb) e salva um PNG de cada.
//   mono bin/uishot.exe <pasta> [nome1,nome2]      só as janelas listadas (sem lista: todas)
//   HN_TEMA=escuro|claro   força o tema.   HN_ESCALA=1.5   simula o Windows a 150 % (fontes e layout 1,5×).
static class P {
  [STAThread] static void Main(string[] a) {
    string out_ = a.Length > 0 ? a[0] : "out"; Directory.CreateDirectory(out_);
    string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../.."));
    Catalog.Load(Path.Combine(root, "catalogo"));
    Application.EnableVisualStyles();
    // o Mono não aplica o DPI: as fontes são aumentadas aqui e a janela é escalada à mão (no Windows quem faz é o AutoScaleMode.Dpi)
    float k = Theme.K;
    if (k != 1f) foreach (var fi in typeof(Theme).GetFields(BindingFlags.Static | BindingFlags.Public))
      if (fi.FieldType == typeof(Font)) { var fo = (Font)fi.GetValue(null); fi.SetValue(null, new Font(fo.FontFamily, fo.Size * k, fo.Style)); }
    void Shot(string name, Func<Form> make, Action<Form> before = null) {
      if (a.Length > 1 && !a[1].Split(',').Contains(name)) return;
      try { using (var f = make()) { if (k != 1f) f.Scale(new SizeF(k, k)); f.StartPosition = FormStartPosition.Manual; f.Location = new Point(0, 0); f.Show();
        for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
        if (Environment.GetEnvironmentVariable("HN_GRANDE") == "1" && f.FormBorderStyle == FormBorderStyle.Sizable) f.ClientSize = new Size(f.ClientSize.Width * 13 / 10, f.ClientSize.Height * 13 / 10);
        before?.Invoke(f); for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(15); } f.Refresh(); Application.DoEvents();
        using (var bmp = new Bitmap(f.ClientSize.Width, f.ClientSize.Height)) { using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(f.PointToScreen(Point.Empty), Point.Empty, f.ClientSize); bmp.Save(Path.Combine(out_, name + ".png")); }
        f.Close(); Console.WriteLine("ok " + name + " " + f.ClientSize.Width + "x" + f.ClientSize.Height); } }
      catch (Exception ex) { Console.WriteLine("ERRO " + name + ": " + ex.GetType().Name + " " + ex.Message + "\n" + ex.StackTrace); }
    }
    Action<Form> Go(string sec) => f => { var s = (SchemaForm)f; s.Go(s.Sections.ToList().IndexOf(sec)); };

    Func<Form> cob = () => new SchemaForm("Assistente de cobertura", "Treliças, terças, travamentos e telhas sobre pilar metálico, pilar de concreto, console ou viga",
         "Biapoiada, com balanço, marquise (engastada e livre) ou contínua. Tudo vira peça comum do HN METAL DET; Ctrl+Z desfaz a cobertura inteira.",
         CoverDef.Fields(), CoverDef.Defaults(), CoverDef.Check, Previews.Cover, "Gerar cobertura", 1040, 720);
    Shot("cobertura", cob);
    Shot("cobertura_apoios", cob, Go("Apoios"));
    Shot("cobertura_trelica", cob, Go("Treliça"));
    Func<Form> gal = () => new SchemaForm("Assistente de galpão", "Pórticos, terças, correntes, contraventos, telhas e ligações de uma vez",
         "Tudo o que o assistente cria vira peça comum.", ShedDef.Fields(), ShedDef.Defaults(), ShedDef.Check, Previews.ShedTabbed, "Gerar galpão", 1040, 720);
    Shot("galpao", gal); Shot("galpao_portico", gal, Go("Pórtico"));
    Shot("mezanino", () => new SchemaForm("Assistente de mezanino", "Pilares, vigas principais e secundárias, piso, travamento e ligações",
         "", MezzDef.Fields(), MezzDef.Defaults(), MezzDef.Check, MezzPreview.Draw, "Gerar mezanino", 1040, 720));
    string t = ConnectionDefs.BasePlate; var d = ConnectionDefs.Get(t);
    var col = Catalog.Find("W 250x32,7") ?? Catalog.AllProfiles.First(x => x.Shape == ShapeKind.I);
    Func<Form> pb = () => new SchemaForm(d.Title, d.Subtitle, d.Tip, d.Fields, ConnectionDefs.DefaultsBasePlate(col), d.Check, Previews.For(t));
    Shot("ligacao_placa_base", pb);
    Shot("ligacao_placa_base_erro", pb, f => ((SchemaForm)f).SetValue("B", "150"));
    Shot("ligacao_placa_base_invalido", pb, f => ((SchemaForm)f).SetValue("B", "abc"));
    // a placa de base não tem variantes (o plugin só abre a galeria com mais de uma): fotografa a chapa de extremidade
    string te = ConnectionDefs.EndPlate; var de = ConnectionDefs.Get(te);
    Shot("variantes_chapa_extremidade", () => new VariantForm(de.Title, "Escolha a solução. Na próxima janela você ajusta as medidas, parafusos e soldas.", ConnSketch.Variants(te), null));
    Shot("ligacoes_familias", () => new VariantForm("Ligações", "Escolha o que quer ligar. Cada opção abre as soluções dela, com figura e medidas editáveis.", ConnSketch.Families));
    // ligações da 2.2: uma foto de cada janela e das galerias de solução
    {
        var w = Catalog.Find("W310x38,7") ?? col;
        var ll = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.L && x.D >= 75);
        var tq = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.TR && x.D >= 100);
        Action<string, string, ConnParams> J = (nome, tipo, ini) => { var df = ConnectionDefs.Get(tipo); Shot(nome, () => new SchemaForm(df.Title, df.Subtitle, df.Tip, df.Fields, ini.Clone(), df.Check, Previews.For(tipo))); };
        J("lig22_emenda_talas", ConnectionDefs.Splice, ConnectionDefs.DefaultsSplice(w));
        J("lig22_emenda_cantoneira", ConnectionDefs.SpliceL, ConnectionDefs.DefaultsSpliceL(ll));
        J("lig22_emenda_tubo", ConnectionDefs.SpliceTube, ConnectionDefs.DefaultsSpliceTube(tq));
        J("lig22_consolo", ConnectionDefs.Bracket, ConnectionDefs.DefaultsBracket(w));
        J("lig22_tubo_chapa", ConnectionDefs.TubePlate, ConnectionDefs.DefaultsTubePlate(tq));
        J("lig22_inserto", ConnectionDefs.Insert, ConnectionDefs.DefaultsInsert(w));
        var ic = ConnectionDefs.DefaultsInsert(w); ic["apoio"] = ConnectionDefs.InsertSupports[1];
        J("lig22_inserto_consolo", ConnectionDefs.Insert, ic);
        // ligações da 2.11
        var tcr = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.TC && x.D >= 100);
        var uu = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.U && x.D >= 150);
        J("lig211_consolo_toco", ConnectionDefs.StubBracket, ConnectionDefs.DefaultsStubBracket(w));
        J("lig211_viga_concreto", ConnectionDefs.BeamOnConcrete, ConnectionDefs.DefaultsBeamOnConcrete(w));
        J("lig211_flange", ConnectionDefs.Flange, ConnectionDefs.DefaultsFlange(tcr));
        var am = ConnectionDefs.DefaultsTubePlate(tcr); am["var"] = ConnectionDefs.TubeFlat; am.Set("nl", 1); am.Set("wp", 150);
        J("lig211_tubo_amassado", ConnectionDefs.TubePlate, am);
        var bt = ConnectionDefs.DefaultsBatten(uu); bt.Set("_dist", 400); bt.Set("_paralelo", 1); bt.Set("_wchapa", 380 + uu.Bf); bt.Set("_n", 3); bt.Set("_passo", 712);
        J("lig211_travejamento", ConnectionDefs.Batten, bt);
        J("mac212_escada", ConnectionDefs.Stair, ConnectionDefs.DefaultsStair(3060));
        var esU = ConnectionDefs.DefaultsStair(3060); esU["tipo"] = "Em U";
        J("mac212_escada_u", ConnectionDefs.Stair, esU);
        J("mac212_guardacorpo", ConnectionDefs.Rail, ConnectionDefs.DefaultsRail());
        var bei = ConnectionDefs.DefaultsEave(); bei["estrutura"] = ConnectionDefs.EaveTypes[2]; bei.Set("nTer", 2); bei.Set("testeira", true); bei.Set("_n", 6); bei.Set("_incl", 10);
        J("mac213_beiral", ConnectionDefs.Eave, bei);
        var tc = ConnectionDefs.DefaultsCurvedSheets(); tc.Set("_R", 18250); tc.Set("_arco", 21480); tc.Set("_n", 15); tc.Set("_desvio", 1);
        J("mac213_telhascurvas", ConnectionDefs.CurvedSheets, tc);
        var rc = ConnectionDefs.DefaultsCope(w); rc.Set("_D", w.D); rc.Set("_L", 6000);
        J("usin214_recorte", ConnectionDefs.Cope, rc);
        var en = ConnectionDefs.DefaultsNotch(1500); en.Set("_D", w.D); en.Set("_L", 6000);
        J("usin214_entalhe", ConnectionDefs.Notch, en);
        J("v23_talas_mesa", ConnectionDefs.FlangePlates, ConnectionDefs.DefaultsFlangePlates(w));
        J("v23_chapa_x", ConnectionDefs.XPlate, ConnectionDefs.DefaultsXPlate(ll));
        J("v25_conectores", ConnectionDefs.Studs, ConnectionDefs.DefaultsStuds(w));
        var chp = ConnectionDefs.DefaultsLoosePlate(); chp.Set("furos", true);
        J("v26_chapa", ConnectionDefs.LoosePlate, chp);
        var vv = ConnectionDefs.DefaultsTaperBeam(); vv.Set("abert", true); vv.Set("_L", 8000);
        J("v27_vigavariavel", ConnectionDefs.TaperBeam, vv);
        var cc = ConnectionDefs.DefaultsContourPlate(); cc["_pts"] = "0,0;300,0;300,100;100,100;100,250;0,250";
        J("v27_chapacontorno", ConnectionDefs.ContourPlate, cc);
        Shot("v23_tercas", () => new SchemaForm("Terças", "Uma terça por vão entre os apoios selecionados", "Escreva os espaços ao longo da água, a partir do beiral.",
            PurlinDef.Fields(), PurlinDef.Defaults(7620, "6000;6000;6000;6000", 10), PurlinDef.Check, Previews.Purlins, "Lançar terças", 1180, 720));
        Shot("lig22_variantes_cantoneira", () => new VariantForm("Emenda de cantoneira", "Escolha a solução.", ConnSketch.Variants(ConnectionDefs.SpliceL), null));
        Shot("lig22_variantes_tubo_chapa", () => new VariantForm("Tubo com chapa", "Escolha a solução.", ConnSketch.Variants(ConnectionDefs.TubePlate), null));
    }
    Shot("prop216_pilar", () => new MemberPropsForm(
        new List<MemberData> { new MemberData { Kind = MemberKind.Pilar, Profile = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.I && x.D >= 240).Name, Material = "ASTM A572 Gr.50", Length = 6100, LevelBase = "N1", LevelTop = "N3" } },
        new List<Level> { new Level { Name = "N1", Elevation = 0 }, new Level { Name = "N2", Elevation = 3000 }, new Level { Name = "N3", Elevation = 6000 } },
        new List<double[]> { new[] { -100.0, 6000.0 } }));
    Shot("eixos", () => new GridForm(new AxisGrid()));
    Shot("eixos_galpao", () => new GridForm(new AxisGrid { SpacingX = "8x5000", SpacingY = "20000" }));
    Shot("projeto", () => new ProjectForm(new ProjectInfo()));
    Shot("biblioteca", () => new LibraryForm());
    Shot("niveis", () => new LevelsForm(new List<Level> { new Level { Name = "Base", Elevation = 0 }, new Level { Name = "Topo dos pilares", Elevation = 6000 }, new Level { Name = "Cumeeira", Elevation = 7500 } }, false));
    Shot("lista", () => new BomForm(new ModelSnapshot(), "Galpao.dwg"));
    Shot("desenhos", () => new DrawingsForm(new List<SheetView>()));
    Shot("auditoria", () => new AuditForm(new List<AuditIssue>(), i => "", () => new List<AuditIssue>(), ""));
    // interface 2.0: paleta por etapas, navegador e modelos (controles reais do plugin, com um modelo de exemplo)
    var snap = Exemplo.Galpao();
    Func<int, Func<Form>> pal = pg => () => { var c = new MainPalette { Dock = DockStyle.Fill }; var f = new Form { FormBorderStyle = FormBorderStyle.None, ClientSize = new Size(326, 860) }; f.Controls.Add(c); c.UpdateFrom(snap); c.ShowPage(pg); return f; };
    string[] pn = { "paleta_1_projeto", "paleta_2_modelo", "paleta_3_ligacoes", "paleta_4_conferir", "paleta_5_pranchas", "paleta_vistas" };
    for (int i = 0; i < pn.Length; i++) Shot(pn[i], pal(i));
    // paleta na largura mínima real (Windows em 100 %): nenhum texto cortado, sem barra horizontal
    Func<int, Func<Form>> palE = pg => () => { var c = new MainPalette { Dock = DockStyle.Fill }; var f = new Form { FormBorderStyle = FormBorderStyle.None, ClientSize = new Size(271, 860) }; f.Controls.Add(c); c.UpdateFrom(snap); c.ShowPage(pg); return f; };
    Shot("paleta_2_modelo_271", palE(1)); Shot("paleta_vistas_271", palE(5));
    Shot("navegador", () => { var c = new NavigatorPalette { Dock = DockStyle.Fill }; var f = new Form { FormBorderStyle = FormBorderStyle.None, ClientSize = new Size(326, 860) }; f.Controls.Add(c); c.UpdateFrom(snap, new List<string> { "EM-01 Locação e bases", "EM-02 Pórticos e treliças", "EM-03 Ligações" }); return f; });
    Presets.Folder = Path.Combine(Path.GetTempPath(), "hn_uishot_modelos"); try { Directory.Delete(Presets.Folder, true); } catch { }
    { var q = ConnectionDefs.DefaultsBasePlate(col); q["B"] = "420"; Presets.Save(d.Title, "W250 · placa 420 · 4 chumbadores", q, d.Fields.Select(x => x.Key)); Presets.Save(d.Title, "Pilar de oitão · leve", ConnectionDefs.DefaultsBasePlate(col), d.Fields.Select(x => x.Key)); }
    Shot("ligacao_modelo", pb, f => ((SchemaForm)f).PickPreset("W250 · placa 420 · 4 chumbadores"));
    Shot("nome_modelo", NomeFoto.Make);
    ProfileMemory.Folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hn_uishot_perfis");
    try { System.IO.Directory.Delete(ProfileMemory.Folder, true); } catch { }
    foreach (var n in Catalog.AllProfiles.Where((p, i) => i % 97 == 5).Take(5).Select(p => p.Name)) { ProfileMemory.ToggleFavorite(n); ProfileMemory.Touch(n); }
    Shot("perfil_favoritos", () => { var f = new ProfilePicker("", MemberKind.Viga); return f; });
    // proposta da interface no padrão de faixa de opções + paleta por etapas + navegador (desenhada, não é o ZWCAD)
    Shot("p_icones", Proposta.Mock.Sheet); Shot("p_shell", Proposta.Mock.Shell); Shot("p_paleta", Proposta.Mock.PaletteOnly);
    Shot("p_faixa_modelo", () => Proposta.Mock.RibbonOnly(Cmds.TabModelo, true)); Shot("p_faixa_doc", () => Proposta.Mock.RibbonOnly(Cmds.TabDoc, true));
    Shot("p_faixa_modelo_claro", () => Proposta.Mock.RibbonOnly(Cmds.TabModelo, false));
  }
}

static class NomeFoto { public static Form Make() { Form got = null; var t = new Timer { Interval = 50 }; var host = new Form { ClientSize = new Size(460, 170), FormBorderStyle = FormBorderStyle.None, Opacity = 0 };
  // a janela de nome é modal: aqui só se monta uma igual para a foto
  var f = new Form(); Theme.Dialog(f, "Salvar modelo", 460, 170); f.FormBorderStyle = FormBorderStyle.None;
  var l = new Label { Text = "Nome do modelo (ex.: W250 · 4 chumbadores Ø19):", AutoSize = true, Location = new Point(Theme.E4, Theme.E4), ForeColor = Theme.Ink2 };
  var tb = new Theme.Field(false, 420) { Location = new Point(Theme.E4, Theme.E4 + 24) }; tb.Box.Text = "W250 · placa 420 · 4 chumbadores";
  var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(Theme.E4, 8, Theme.E4, 8), BackColor = Theme.Bg };
  btns.Controls.Add(Theme.Btn("Salvar", true)); btns.Controls.Add(Theme.Btn("Cancelar")); f.Controls.Add(l); f.Controls.Add(tb); f.Controls.Add(btns); return f; } }

/// <summary>Modelo de exemplo (galpão 40 × 20 m) só para fotografar a paleta e o navegador.</summary>
static class Exemplo {
  public static ModelSnapshot Galpao() {
    var s = new ModelSnapshot(); var p = s.Project; p.Info.Obra = "Galpão Exemplo"; p.Info.Cliente = "HN Engenharia";
    p.Grid.SpacingX = "8x5000"; p.Grid.SpacingY = "20000"; p.Grid.Rebuild();
    p.Levels.Add(new Level { Name = "Base", Elevation = 0 }); p.Levels.Add(new Level { Name = "Topo do pilar", Elevation = 7000 }); p.Levels.Add(new Level { Name = "Cumeeira", Elevation = 9000 });
    int h = 0x100; void M(int n, string role, string mark, string prof, double len, MemberKind k = MemberKind.Barra) { for (int i = 0; i < n; i++) s.Members.Add(new MemberSnap { Handle = (h++).ToString("X"), Data = new MemberData { Role = role, Mark = mark, Profile = prof, Length = len, Kind = k } }); }
    string W(string a) => (Catalog.Find(a) ?? Catalog.AllProfiles.First(x => x.Shape == ShapeKind.I)).Name; string L = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.L).Name, U = Catalog.AllProfiles.First(x => x.Shape != ShapeKind.I && x.Shape != ShapeKind.L).Name;
    M(18, Roles.Pilar, "P1", W("W 250x32,7"), 7000, MemberKind.Pilar); M(9, Roles.BanzoSup, "BS1", L, 20100); M(9, Roles.BanzoInf, "BI1", L, 20000); M(72, Roles.Diagonal, "DG1", L, 1650); M(54, Roles.Montante, "MT1", L, 1200);
    M(88, Roles.Terca, "TE1", U, 5000); M(16, Roles.Longarina, "LG1", U, 5000); M(32, Roles.Corrente, "CR1", L, 1800); M(8, Roles.Contravento, "CV1", L, 8600); M(18, Roles.MaoFrancesa, "MF1", L, 900);
    int c = 0; void C(int n, string type, string checks) { for (int i = 0; i < n; i++) { string id = "c" + (c++); for (int k = 0; k < 3; k++) s.Parts.Add(new PartSnap { Handle = (h++).ToString("X"), Data = new PartData { ConnId = id, ConnType = type, Checks = k == 0 ? checks : "", WeightKg = 4.2 } }); } }
    C(18, ConnectionDefs.BasePlate, "0 erro(s), 0 atenção"); C(18, ConnectionDefs.CapPlate, "0 erro(s), 0 atenção"); C(86, ConnectionDefs.PurlinCleat, "0 erro(s), 1 atenção"); C(14, ConnectionDefs.Gusset, "0 erro(s), 0 atenção"); C(9, ConnectionDefs.Ridge, "1 erro(s), 0 atenção");
    return s; } }

namespace ZwSoft.ZwCAD.ApplicationServices { public static class Application { public static DialogResult ShowModalDialog(Form f) => f.ShowDialog(); } }
