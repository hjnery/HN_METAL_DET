#if HN_RIBBON
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZwSoft.Windows;
#endif

namespace HnMetal.UI
{
    /// <summary>
    /// Faixa de opções do HN METAL DET no ZWCAD: abas "HN Modelo" e "HN Documentação", montadas da tabela Cmds
    /// (mesmos nomes, ícones e dicas da paleta). Se o ZWCAD estiver sem faixa de opções (menus clássicos) ou a
    /// biblioteca da faixa não existir nesta instalação, nada quebra: a paleta continua com todos os comandos.
    /// </summary>
    public static class RibbonHost
    {
        public const string IdModelo = "HN_METAL_TAB_MODELO", IdDoc = "HN_METAL_TAB_DOC";

        /// <summary>Cria as abas se ainda não existem. Devolve a mensagem para a linha de comando (vazia = já estava criada).</summary>
        public static string Ensure(bool force = false)
        {
#if HN_RIBBON
            try { return Build(force); }
            catch (Exception ex) { return "Não consegui criar a faixa de opções (" + ex.GetType().Name + ": " + ex.Message + "). A paleta tem todos os comandos."; }
#else
            return force ? "Esta compilação não inclui a faixa de opções (ZdWindows.dll não foi achado na pasta do ZWCAD ao compilar). A paleta tem todos os comandos." : "";
#endif
        }

#if HN_RIBBON
        sealed class Handler : ICommand
        {
            public event EventHandler CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object parameter) => true;
            public void Execute(object parameter)
            {
                string cmd = (parameter as RibbonCommandItem)?.CommandParameter as string ?? parameter as string;
                if (!string.IsNullOrEmpty(cmd)) Shell.Run(cmd);
            }
        }
        static readonly Handler _handler = new Handler();

        static ImageSource Img(Cmd c, int px)
        {
            using (var bmp = Icons.Bitmap(c.Icon, c.Fam, px))
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                ms.Position = 0;
                var bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.StreamSource = ms; bi.EndInit(); bi.Freeze();
                return bi;
            }
        }

        static RibbonButton Button(Cmd c, bool big)
        {
            var b = new RibbonButton
            {
                Id = "HN_BTN_" + c.Run.Replace(' ', '_'),
                Text = big ? c.TwoLines : c.Label,
                Name = c.Label,
                ShowText = true, ShowImage = true,
                Image = Img(c, 16), LargeImage = Img(c, 32),
                Size = big ? RibbonItemSize.Large : RibbonItemSize.Standard,
                Orientation = big ? System.Windows.Controls.Orientation.Vertical : System.Windows.Controls.Orientation.Horizontal,
                CommandParameter = c.Run, CommandHandler = _handler,
                ToolTip = new RibbonToolTip { Title = c.Label, Content = c.Tip, Command = c.Run.Split(' ')[0] }
            };
            return b;
        }

        static string Build(bool force)
        {
            var rc = ComponentManager.Ribbon;
            if (rc == null) return force ? "O ZWCAD está sem faixa de opções (menus clássicos). Ligue com o comando RIBBON e repita HN_FAIXA." : "";
            bool created = false;
            foreach (var t in new[] { new { Id = IdModelo, Title = Cmds.TabModelo }, new { Id = IdDoc, Title = Cmds.TabDoc } })
            {
                var old = rc.Tabs.FirstOrDefault(x => x.Id == t.Id);
                if (old != null) { if (!force) continue; rc.Tabs.Remove(old); }
                var tab = new RibbonTab { Title = t.Title, Id = t.Id };
                foreach (string panel in Cmds.Panels(t.Title))
                {
                    var src = new RibbonPanelSource { Title = panel };
                    var items = Cmds.In(t.Title, panel).ToList();
                    foreach (var c in items.Where(i => i.Big)) src.Items.Add(Button(c, true));
                    var small = items.Where(i => !i.Big).ToList();
                    for (int i = 0; i < small.Count; i += 3)
                    {
                        var col = new RibbonRowPanel();
                        var grp = small.Skip(i).Take(3).ToList();
                        for (int j = 0; j < grp.Count; j++)
                        {
                            if (j > 0) col.Items.Add(new RibbonRowBreak());
                            col.Items.Add(Button(grp[j], false));
                        }
                        src.Items.Add(col);
                    }
                    tab.Panels.Add(new RibbonPanel { Source = src });
                }
                rc.Tabs.Add(tab);
                created = true;
            }
            return created ? "Faixa de opções criada: abas \"" + Cmds.TabModelo + "\" e \"" + Cmds.TabDoc + "\"." : "";
        }
#endif
    }
}
