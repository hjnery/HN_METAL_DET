using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HnMetal.Core;
using HnMetal.UI;
using Microsoft.Win32;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: ExtensionApplication(typeof(HnMetal.Plugin))]

namespace HnMetal
{
    public class Plugin : IExtensionApplication
    {
        /// <summary>Versão lida do próprio DLL (campo Version do HN_METAL.csproj): não precisa ser atualizada à mão.</summary>
        public static readonly string Version = ReadVersion();
        static string ReadVersion()
        {
            try { var v = typeof(Plugin).Assembly.GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; }
            catch { return "?"; }
        }

        /// <summary>Pasta da DLL (…\HN_METAL\bin).</summary>
        public static string BinFolder => Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

        /// <summary>Pasta de instalação (…\HN_METAL).</summary>
        public static string InstallFolder
        {
            get
            {
                var parent = Directory.GetParent(BinFolder);
                return parent != null && Directory.Exists(Path.Combine(parent.FullName, "catalogo")) ? parent.FullName : BinFolder;
            }
        }

        public static string CatalogFolder => Path.Combine(InstallFolder, "catalogo");

        public void Initialize()
        {
            try
            {
                Settings.Load();
                Catalog.Load(CatalogFolder);
                ZwApp.Idle += OnFirstIdle;   // a paleta abre quando o ZWCAD termina de carregar
            }
            catch (System.Exception ex)
            {
                WriteSafe("\n[HN METAL DET] Erro ao iniciar: " + ex.Message);
            }
        }

        void OnFirstIdle(object sender, EventArgs e)
        {
            ZwApp.Idle -= OnFirstIdle;
            try
            {
                var doc = ZwApp.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                var ed = doc.Editor;
                ed.WriteMessage($"\n[HN METAL DET {Version}] carregado — {Catalog.Families.Count} famílias, {Catalog.AllProfiles.Count()} perfis. " +
                                "Digite HN_METAL para abrir a paleta, HN_AJUDA para o guia rápido.");
                foreach (var w in Catalog.LoadWarnings.Take(5)) ed.WriteMessage("\n[HN METAL DET] aviso do catálogo: " + w);

                if (!AutoLoader.IsRegistered())
                    ed.WriteMessage("\n[HN METAL DET] " + AutoLoader.Set(true));

                PaletteHost.Init();
                PaletteHost.Show();
            }
            catch (System.Exception ex)
            {
                WriteSafe("\n[HN METAL DET] Erro ao abrir a paleta: " + ex.Message);
            }
        }

        public void Terminate()
        {
            try { Settings.Save(); } catch { }
        }

        static void WriteSafe(string s)
        {
            try { ZwApp.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(s); } catch { }
        }
    }

    /// <summary>
    /// Registro para carregar sozinho ao abrir o ZWCAD (mesmo esquema do AutoCAD):
    /// HKCU\[raiz do perfil]\Applications\HN_METAL  LOADER / LOADCTRLS=2 / MANAGED=1 / DESCRIPTION.
    /// </summary>
    public static class AutoLoader
    {
        const string AppKey = "HN_METAL";

        static string ProductRoot()
        {
            // HostApplicationServices.Current.UserRegistryProductRootKey (via reflexão, para não depender da versão da API)
            try
            {
                var hasType = typeof(ZwSoft.ZwCAD.DatabaseServices.Database).Assembly
                    .GetType("ZwSoft.ZwCAD.DatabaseServices.HostApplicationServices");
                var current = hasType?.GetProperty("Current", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
                var prop = current?.GetType().GetProperty("UserRegistryProductRootKey");
                var s = prop?.GetValue(current) as string;
                if (!string.IsNullOrEmpty(s)) return s;
            }
            catch { }
            // reserva: procura o primeiro subnível de Software\ZWSOFT\ZWCAD\2025
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\ZWSOFT\ZWCAD\2025"))
                {
                    if (k == null) return null;
                    foreach (var sub in k.GetSubKeyNames())
                        return @"Software\ZWSOFT\ZWCAD\2025\" + sub;
                }
            }
            catch { }
            return null;
        }

        public static bool IsRegistered()
        {
            var root = ProductRoot();
            if (root == null) return true; // não sabemos: não insiste
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(root + @"\Applications\" + AppKey))
                return k != null;
        }

        public static string Set(bool on)
        {
            var root = ProductRoot();
            if (root == null) return "Não achei o perfil do ZWCAD no registro. Use NETLOAD quando quiser carregar.";
            try
            {
                if (!on)
                {
                    Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(root + @"\Applications\" + AppKey, false);
                    return "O HN METAL DET não carrega mais sozinho (use NETLOAD quando quiser).";
                }
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(root + @"\Applications\" + AppKey))
                {
                    k.SetValue("DESCRIPTION", "HN METAL DET - estruturas metálicas (HN Engenharia)");
                    k.SetValue("LOADCTRLS", 2, RegistryValueKind.DWord);
                    k.SetValue("LOADER", Assembly.GetExecutingAssembly().Location);
                    k.SetValue("MANAGED", 1, RegistryValueKind.DWord);
                }
                return "Carregamento automático ligado: o HN METAL DET abre junto com o ZWCAD.";
            }
            catch (System.Exception ex)
            {
                return "Não consegui gravar no registro: " + ex.Message;
            }
        }
    }
}
