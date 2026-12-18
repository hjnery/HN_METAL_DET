using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.Rodada216Commands))]

namespace HnMetal
{
    /// <summary>Rodada 2.16 (sugestões do dono, "Treliças e pilares"): ajuste de uma ponta e níveis guardados no pilar.</summary>
    public class Rodada216Commands
    {
        const string P = "\n[HN METAL DET] ";
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static double _ultimo = 50;

        [CommandMethod("HN_AJUSTARPONTA")]
        public void AdjustEndCmd() => Guard.Run("HN_AJUSTARPONTA", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            int feitas = 0;
            while (true)
            {
                var g = ConnCommands.PickGeo(doc, "\nClique a peça, perto da ponta que vai mudar (Enter termina): ", out Point3d pick, true);
                if (g == null) break;
                if (g.Profile == null) { ed.WriteMessage(P + "Peça sem perfil no catálogo."); continue; }
                int end = Connections.NearEnd(g, pick);
                var o = new PromptDoubleOptions($"\nQuanto mudar nesta ponta, em mm (positivo prolonga, negativo encurta; a peça tem {g.Length.ToString("0", Br)} mm)")
                { AllowNone = true, DefaultValue = _ultimo, UseDefaultValue = true, AllowNegative = true, AllowZero = true };
                var r = ed.GetDouble(o);
                if (r.Status == PromptStatus.Cancel) break;
                double delta = r.Status == PromptStatus.OK ? r.Value : _ultimo;
                var avisos = new List<string>(); string erro; double novo = 0;
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var gg = MemberGeo.Read(tr, g.Id);
                    erro = Connections.AdjustEnd(db, tr, gg, end, delta, avisos);
                    if (erro == null) { novo = gg.Length; tr.Commit(); }
                }
                if (erro != null) { ed.WriteMessage(P + erro); continue; }
                _ultimo = delta; feitas++;
                ed.WriteMessage(P + $"Ponta {(delta > 0 ? "prolongada" : "encurtada")} {Math.Abs(delta).ToString("0.#", Br)} mm; a peça ficou com {novo.ToString("0", Br)} mm. A outra ponta não mudou.");
                foreach (var a in avisos) ed.WriteMessage(P + "Atenção: " + a);
            }
            if (feitas > 0) ed.WriteMessage(P + $"{feitas} ponta(s) ajustada(s). O comprimento mudou: rode HN_MARCAS de novo.");
        });
    }
}
