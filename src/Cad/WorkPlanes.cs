using System;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>
    /// Vistas de trabalho: ajustam o UCS para que os cliques caiam no plano certo.
    /// Planta no nível = plano horizontal na cota do nível.
    /// Elevação no eixo = plano vertical que passa pelo eixo.
    /// Assim o modelo é um só (3D) e o usuário trabalha em 2D.
    /// </summary>
    public static class WorkPlanes
    {
        public static string CurrentLabel = "3D (mundo)";

        public static void Plan(Document doc, ProjectData p, Level lv)
        {
            var f = GridDrawer.FrameOf(p.Grid);
            double z = lv?.Elevation ?? 0;
            var origin = new Point3d(f.Origin.X, f.Origin.Y, z);
            SetUcs(doc.Editor, origin, f.X, f.Y);
            CurrentLabel = lv == null ? "Planta (Z = 0)" : $"Planta — {lv.Name}";
            doc.SendStringToExecute("_.PLAN _C _.ZOOM _E ", true, false, false);
        }

        /// <summary>Elevação de um eixo. Eixos numerados → vista lateral; eixos com letra → vista frontal.</summary>
        public static bool Elevation(Document doc, ProjectData p, string label)
        {
            var g = p.Grid;
            var f = GridDrawer.FrameOf(g);
            var ax = g.AxesX.FirstOrDefault(a => string.Equals(a.Label, label, StringComparison.OrdinalIgnoreCase));
            if (ax != null)
            {
                // eixo numerado (linha ao longo de Y da malha): olha de +X, letras crescem para a direita
                SetUcs(doc.Editor, f.At(ax.Position, 0, 0), f.Y, Vector3d.ZAxis);
                CurrentLabel = $"Elevação — eixo {ax.Label}";
            }
            else
            {
                var ay = g.AxesY.FirstOrDefault(a => string.Equals(a.Label, label, StringComparison.OrdinalIgnoreCase));
                if (ay == null) return false;
                // eixo com letra (linha ao longo de X da malha): olha de -Y, números crescem para a direita
                SetUcs(doc.Editor, f.At(0, ay.Position, 0), f.X, Vector3d.ZAxis);
                CurrentLabel = $"Elevação — eixo {ay.Label}";
            }
            doc.SendStringToExecute("_.PLAN _C _.ZOOM _E ", true, false, false);
            return true;
        }

        public static void View3D(Document doc)
        {
            var ed = doc.Editor;
            ed.CurrentUserCoordinateSystem = Matrix3d.Identity;
            using (var view = ed.GetCurrentView())
            {
                view.ViewDirection = new Vector3d(-1, -1, 1);   // isométrica sudoeste
                view.ViewTwist = 0;
                ed.SetCurrentView(view);
            }
            CurrentLabel = "3D (isométrica)";
            doc.SendStringToExecute("_.ZOOM _E ", true, false, false);
        }

        static void SetUcs(Editor ed, Point3d origin, Vector3d x, Vector3d y)
        {
            x = x.GetNormal();
            y = y.GetNormal();
            Vector3d z = x.CrossProduct(y).GetNormal();
            ed.CurrentUserCoordinateSystem = Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                origin, x, y, z);
        }
    }
}
