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
    Shot("eixos", () => new GridForm(new AxisGrid()));
    Shot("eixos_galpao", () => new GridForm(new AxisGrid { SpacingX = "8x5000", SpacingY = "20000" }));
    Shot("projeto", () => new ProjectForm(new ProjectInfo()));
    Shot("biblioteca", () => new LibraryForm());
  }
}

namespace ZwSoft.ZwCAD.ApplicationServices { public static class Application { public static DialogResult ShowModalDialog(Form f) => f.ShowDialog(); } }
