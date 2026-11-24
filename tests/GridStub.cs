using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;

namespace HnMetal.Cad
{
    /// <summary>Nos testes não há desenho de eixos (texto e linhas do CAD): substituto vazio do GridDrawer do plugin.</summary>
    public static class GridDrawer { public static void Redraw(Database db, Transaction tr, ProjectData p) { } }
}
