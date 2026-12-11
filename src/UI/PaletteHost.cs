using System;
using System.Collections.Generic;
using System.Drawing;
using HnMetal.Cad;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Windows;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

namespace HnMetal.UI
{
    /// <summary>Cria a paleta, envia comandos e mantém o estado atualizado depois de cada comando.</summary>
    public static class PaletteHost
    {
        static PaletteSet _ps;
        static MainPalette _palette;
        static NavigatorPalette _nav;
        static bool _dirty, _hooked;
        public static List<string> PendingSelection { get => Shell.PendingSelection; set => Shell.PendingSelection = value; }

        // só recalcula a paleta depois de comandos que mudam o modelo (evita travar a edição em modelos grandes)
        static readonly HashSet<string> Relevant = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "ERASE", "U", "UNDO", "REDO", "COPY", "MOVE", "ROTATE", "MIRROR", "ARRAY", "PASTECLIP", "STRETCH", "OPEN", "NEW", "QSAVE", "SAVEAS", "INSERT", "EXPLODE", "DELETE", "CUTCLIP" };
        static DateTime _last = DateTime.MinValue;
        static bool IsRelevant(string cmd) =>
            cmd != null && (Relevant.Contains(cmd) || (cmd.StartsWith("HN_", StringComparison.OrdinalIgnoreCase) && !cmd.Equals("HN_SELECIONAR", StringComparison.OrdinalIgnoreCase)));

        public static void Init()
        {
            if (_ps != null) return;
            Shell.Runner = Run;
            Shell.Version = Plugin.Version;
            Shell.ViewLabel = () => WorkPlanes.CurrentLabel;
            Shell.VisState = () =>
            {
                var d = ZwApp.DocumentManager.MdiActiveDocument;
                return d == null ? new Dictionary<string, bool?>() : Visibility.State(d.Database);
            };
            _palette = new MainPalette();
            _nav = new NavigatorPalette();
            _ps = new PaletteSet("HN METAL DET", new Guid("6b7d2f3e-1c4a-4e9b-9a51-3d8c2b7e4f10"))
            {
                Style = PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowAutoHideButton | PaletteSetStyles.ShowPropertiesMenu,
                MinimumSize = new Size(290, 480),
                DockEnabled = DockSides.Left | DockSides.Right
            };
            _ps.Add("HN METAL DET", _palette);
            _ps.Add("Navegador", _nav);
            ContextMenus.Register();
            HookEvents();
        }

        public static void Show()
        {
            Init();
            bool first = !_ps.Visible;
            _ps.Visible = true;
            if (first)
            {
                try { _ps.Dock = DockSides.Left; } catch { }
                try { _ps.Size = new Size(310, 760); } catch { }
            }
            RefreshNow();
            EnsureRibbon();
        }

        static bool _ribbonTold;
        /// <summary>Cria a faixa de opções (se o ZWCAD estiver com ela ligada). Chamado de novo a cada atualização: troca de espaço de trabalho apaga as abas.</summary>
        static void EnsureRibbon()
        {
            try
            {
                string msg = RibbonHost.Ensure();
                if (msg != "" && !_ribbonTold) { _ribbonTold = true; ZwApp.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[HN METAL DET] " + msg); }
            }
            catch { }
        }

        /// <summary>Abre a paleta na aba do navegador do projeto.</summary>
        public static void ShowNavigator()
        {
            Show();
            try { _ps.Activate(1); } catch { }
        }

        /// <summary>Executa um comando SEM cancelar o que está selecionado (menu do botão direito: o comando usa a seleção atual).</summary>
        public static void RunKeep(string command)
        {
            var doc = ZwApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            doc.SendStringToExecute(command + " ", true, false, false);
        }

        static List<string> SheetNames(Database db)
        {
            var names = new List<KeyValuePair<int, string>>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                foreach (DBDictionaryEntry e in dict)
                {
                    var lay = tr.GetObject(e.Value, OpenMode.ForRead) as Layout;
                    if (lay != null && !lay.ModelType) names.Add(new KeyValuePair<int, string>(lay.TabOrder, lay.LayoutName));
                }
                tr.Commit();
            }
            names.Sort((a, b) => a.Key.CompareTo(b.Key));
            return names.ConvertAll(x => x.Value);
        }

        /// <summary>Executa um comando como se fosse digitado (cancela o que estiver em andamento).</summary>
        public static void Run(string command)
        {
            var doc = ZwApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            doc.SendStringToExecute("\x03\x03" + command + " ", true, false, false);
        }

        public static void RefreshSoon() => _dirty = true;

        public static void RefreshNow()
        {
            _dirty = false;
            if (_palette == null || _ps == null || !_ps.Visible) return;
            var doc = ZwApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            try
            {
                using (doc.LockDocument())
                {
                    var snap = ModelReader.Snapshot(doc.Database);
                    _palette.UpdateFrom(snap);
                    try { _nav?.UpdateFrom(snap, SheetNames(doc.Database)); } catch { }
                }
            }
            catch (System.Exception ex)
            {
                try { doc.Editor.WriteMessage("\n[HN METAL DET] Não consegui atualizar a paleta: " + ex.Message); } catch { }
            }
        }

        static void HookEvents()
        {
            if (_hooked) return;
            _hooked = true;
            var dm = ZwApp.DocumentManager;
            dm.DocumentActivated += (s, e) => { WorkPlanes.CurrentLabel = "—"; RefreshSoon(); };
            dm.DocumentCreated += (s, e) => { Hook(e.Document); RefreshSoon(); };
            foreach (Document d in dm) Hook(d);
            ZwApp.Idle += (s, e) =>
            {
                if (!_dirty) return;
                if ((DateTime.Now - _last).TotalMilliseconds < 1500) return;   // no máximo a cada 1,5 s
                _last = DateTime.Now;
                RefreshNow();
                EnsureRibbon();
            };
        }

        static void Hook(Document d)
        {
            if (d == null) return;
            d.CommandEnded += (s, e) => { if (IsRelevant(e.GlobalCommandName)) RefreshSoon(); };
            d.CommandCancelled += (s, e) => { if (IsRelevant(e.GlobalCommandName)) RefreshSoon(); };
        }
    }
}
