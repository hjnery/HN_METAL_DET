using System; using System.Drawing; using System.IO; using System.Windows.Forms;
using HnMetal.Core; using HnMetal.UI;
static class P {
  [STAThread] static void Main(string[] a) {
    string out_ = a.Length > 0 ? a[0] : "out"; Directory.CreateDirectory(out_);
    string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../.."));
    Catalog.Load(Path.Combine(root, "catalogo"));
    Application.EnableVisualStyles();
    void Shot(string name, Func<Form> make) {
      try { using (var f = make()) { f.StartPosition = FormStartPosition.Manual; f.Location = new Point(0, 0); f.Show(); for (int i = 0; i < 30; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); } f.Refresh(); Application.DoEvents();
        using (var bmp = new Bitmap(f.Width, f.Height)) { using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(f.Location, Point.Empty, f.Size); bmp.Save(Path.Combine(out_, name + ".png")); }
        f.Close(); Console.WriteLine("ok " + name + " " + f.Width + "x" + f.Height); } }
      catch (Exception ex) { Console.WriteLine("ERRO " + name + ": " + ex.GetType().Name + " " + ex.Message + "\n" + ex.StackTrace); }
    }
    Shot("cobertura", () => new SchemaForm("Assistente de cobertura", "Treliças, terças, travamentos e telhas sobre pilar metálico, pilar de concreto, console ou viga",
         "Biapoiada, com balanço, marquise (engastada e livre) ou contínua. Tudo vira peça comum do HN METAL DET; Ctrl+Z desfaz a cobertura inteira.",
         CoverDef.Fields(), CoverDef.Defaults(), CoverDef.Check, Previews.Cover, "Gerar cobertura", 1040, 720));
    Shot("galpao", () => new SchemaForm("Assistente de galpão", "Pórticos, terças, correntes, contraventos, telhas e ligações de uma vez",
         "Tudo o que o assistente cria vira peça comum.", ShedDef.Fields(), ShedDef.Defaults(), ShedDef.Check, Previews.ShedTabbed, "Gerar galpão", 1040, 720));
    Shot("mezanino", () => new SchemaForm("Assistente de mezanino", "Pilares, vigas principais e secundárias, piso, travamento e ligações",
         "", MezzDef.Fields(), MezzDef.Defaults(), MezzDef.Check, MezzPreview.Draw, "Gerar mezanino", 1040, 720));
    string t = ConnectionDefs.BasePlate; var d = ConnectionDefs.Get(t);
    Shot("ligacao_placa_base", () => new SchemaForm(d.Title, d.Subtitle, d.Tip, d.Fields, ConnectionDefs.DefaultsBasePlate(Catalog.Find("W 250x32,7") ?? System.Linq.Enumerable.First(Catalog.AllProfiles, x => x.Shape == ShapeKind.I)), d.Check, Previews.For(t)));
    Shot("variantes_placa_base", () => new VariantForm(d.Title, "Escolha a solução.", ConnSketch.Variants(t), null));
    Shot("projeto", () => new ProjectForm(new ProjectInfo()));
    Shot("eixos", () => new GridForm(new AxisGrid()));
    Shot("biblioteca", () => new LibraryForm());
  }
}

namespace ZwSoft.ZwCAD.ApplicationServices { public static class Application { public static DialogResult ShowModalDialog(Form f) => f.ShowDialog(); } }
