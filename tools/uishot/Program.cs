using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Reflection; using System.Windows.Forms;
using HnMetal.Core; using HnMetal.UI; using HnMetal.UI.Proposta;
// uishot: abre as janelas reais fora do ZWCAD e salva PNG.  mono bin/uishot.exe <pasta> [antes|depois]
//   antes  = janelas atuais de src/UI;  depois = protótipos da proposta em tools/uishot/proposta (mesmos campos e regras)
//   HN_TEMA=escuro força o tema escuro na proposta.
static class P {
  static string mode = "antes";
  [STAThread] static void Main(string[] a) {
    string out_ = a.Length > 0 ? a[0] : "out"; if (a.Length > 1) mode = a[1]; Directory.CreateDirectory(out_);
    string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../.."));
    Catalog.Load(Path.Combine(root, "catalogo"));
    Application.EnableVisualStyles();
    SchemaForm2.Symbol = Theme.LoadImage("simbolo_branco_128.png") ?? Theme.SymbolWhite;
    bool dep = mode == "depois";
    // HN_ESCALA=1.5 simula o Windows a 150 %: as fontes ficam 1,5× maiores em pixels; na proposta (AutoScaleMode.Dpi) o layout escala junto
    float k = float.TryParse(Environment.GetEnvironmentVariable("HN_ESCALA"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var kk) ? kk : 1f;
    if (k != 1f) foreach (var ty in new[] { typeof(Theme), typeof(T2) }) foreach (var fi in ty.GetFields(BindingFlags.Static | BindingFlags.Public))
      if (fi.FieldType == typeof(Font)) { var fo = (Font)fi.GetValue(null); fi.SetValue(null, new Font(fo.FontFamily, fo.Size * k, fo.Style)); }
    void Shot(string name, Func<Form> make, Action<Form> before = null) {
      if (a.Length > 2 && !a[2].Split(',').Contains(name)) return;
      try { using (var f = make()) { if (k != 1f && dep) f.Scale(new SizeF(k, k)); f.StartPosition = FormStartPosition.Manual; f.Location = new Point(0, 0); f.Show();
        for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
        before?.Invoke(f); for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(15); } f.Refresh(); Application.DoEvents();
        using (var bmp = new Bitmap(f.Width, f.Height)) { using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(f.Location, Point.Empty, f.Size); bmp.Save(Path.Combine(out_, name + ".png")); }
        f.Close(); Console.WriteLine("ok " + name + " " + f.Width + "x" + f.Height); } }
      catch (Exception ex) { Console.WriteLine("ERRO " + name + ": " + ex.GetType().Name + " " + ex.Message + "\n" + ex.StackTrace); }
    }
    Form Schema(string title, string sub, string tip, List<FieldDef> fl, ConnParams st, Func<ConnParams, List<CheckItem>> ck, Action<Graphics, Rectangle, ConnParams> pt, string ok, bool wide) =>
      dep ? (Form)new SchemaForm2(title, sub, tip, fl, st, ck, pt, ok) : wide ? new SchemaForm(title, sub, tip, fl, st, ck, pt, ok, 1040, 720) : new SchemaForm(title, sub, tip, fl, st, ck, pt, ok);
    // vai para a seção/aba de nome dado (antes: clica na aba do TabControl; depois: item da navegação lateral)
    Action<Form> Go(string sec) => f => {
      if (f is SchemaForm2 s2) { var gs = CoverGroups(f); s2.Go(gs.IndexOf(sec)); return; }
      var tabs = (TabControl)typeof(SchemaForm).GetField("tabs", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(f);
      foreach (TabPage tp in tabs.TabPages) if (tp.Text == sec) tabs.SelectedTab = tp; };
    Action<Form> Set(string key, string v) => f => {
      if (f is SchemaForm2 s2) { s2.SetValue(key, v); return; }
      var d = (Dictionary<string, Control>)typeof(SchemaForm).GetField("_inputs", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(f);
      if (d[key] is TextBox t) t.Text = v; };

    Func<Form> cob = () => Schema("Assistente de cobertura", "Treliças, terças, travamentos e telhas sobre pilar metálico, pilar de concreto, console ou viga",
         "Biapoiada, com balanço, marquise (engastada e livre) ou contínua. Tudo vira peça comum do HN METAL DET; Ctrl+Z desfaz a cobertura inteira.",
         CoverDef.Fields(), CoverDef.Defaults(), CoverDef.Check, Previews.Cover, "Gerar cobertura", true);
    Shot("cobertura", cob);
    Shot("cobertura_apoios", cob, Go("Apoios"));
    Shot("galpao", () => Schema("Assistente de galpão", "Pórticos, terças, correntes, contraventos, telhas e ligações de uma vez",
         "Tudo o que o assistente cria vira peça comum.", ShedDef.Fields(), ShedDef.Defaults(), ShedDef.Check, Previews.ShedTabbed, "Gerar galpão", true), Go("Pórtico"));
    Shot("mezanino", () => Schema("Assistente de mezanino", "Pilares, vigas principais e secundárias, piso, travamento e ligações",
         "", MezzDef.Fields(), MezzDef.Defaults(), MezzDef.Check, MezzPreview.Draw, "Gerar mezanino", true));
    string t = ConnectionDefs.BasePlate; var d = ConnectionDefs.Get(t);
    var col = Catalog.Find("W 250x32,7") ?? Catalog.AllProfiles.First(x => x.Shape == ShapeKind.I);
    Func<Form> pb = () => Schema(d.Title, d.Subtitle, d.Tip, d.Fields, ConnectionDefs.DefaultsBasePlate(col), d.Check, Previews.For(t), "Aplicar", false);
    Shot("ligacao_placa_base", pb);
    Shot("ligacao_placa_base_erro", pb, f => { Set("B", "150")(f); });
    string te = ConnectionDefs.EndPlate; var de = ConnectionDefs.Get(te);
    Shot("variantes_chapa_extremidade", () => dep ? (Form)new VariantForm2(de.Title, "Escolha a solução.", ConnSketch.Variants(te), null) : new VariantForm(de.Title, "Escolha a solução.", ConnSketch.Variants(te), null));
    Shot("eixos", () => dep ? (Form)new GridForm2(new AxisGrid()) : new GridForm(new AxisGrid()));
    Shot("eixos_galpao", () => dep ? (Form)new GridForm2(new AxisGrid { SpacingX = "8x5000", SpacingY = "20000" }) : new GridForm(new AxisGrid { SpacingX = "8x5000", SpacingY = "20000" }));
    if (!dep) { Shot("projeto", () => new ProjectForm(new ProjectInfo())); Shot("biblioteca", () => new LibraryForm()); }
  }
  static List<string> CoverGroups(Form f) {
    var fl = (List<FieldDef>)typeof(SchemaForm2).GetField("_fields", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(f);
    return fl.Select(x => x.Group).Distinct().ToList(); }
}

namespace ZwSoft.ZwCAD.ApplicationServices { public static class Application { public static DialogResult ShowModalDialog(Form f) => f.ShowDialog(); } }
