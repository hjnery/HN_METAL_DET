using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>
    /// Desenha a malha de eixos em planta e a malha 3D de referência
    /// (eixos repetidos em cada nível + verticais nos cruzamentos + rótulos legíveis nas elevações).
    /// Tudo o que é gerado leva a marca HNMETAL/EIXO ou HNMETAL/REF e é apagado e refeito a cada atualização.
    /// </summary>
    public static class GridDrawer
    {
        public const string TagGrid = "EIXO";
        public const string TagRef = "REF";
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public struct GridFrame
        {
            public Point3d Origin;
            public Vector3d X, Y;
            public Point3d At(double gx, double gy, double z) =>
                new Point3d(Origin.X, Origin.Y, 0) + X * gx + Y * gy + Vector3d.ZAxis * z;
        }

        public static GridFrame FrameOf(AxisGrid g)
        {
            double a = g.AngleDeg * Math.PI / 180.0;
            return new GridFrame
            {
                Origin = new Point3d(g.OriginX, g.OriginY, 0),
                X = new Vector3d(Math.Cos(a), Math.Sin(a), 0),
                Y = new Vector3d(-Math.Sin(a), Math.Cos(a), 0)
            };
        }

        /// <summary>Apaga o que foi gerado antes e redesenha. Retorna quantas entidades criou.</summary>
        public static int Redraw(Database db, Transaction tr, ProjectData p)
        {
            DwgStore.EnsureStandardLayers(db, tr);
            var ms = DwgStore.ModelSpace(db, tr, OpenMode.ForWrite);

            // apaga o antigo (primeiro junta, depois apaga: não mexe na coleção enquanto percorre)
            var toErase = new List<Entity>();
            foreach (ObjectId id in ms)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null) continue;
                string tag = DwgStore.GetTag(e);
                if (tag == TagGrid || tag == TagRef) toErase.Add(e);
            }
            foreach (var e in toErase) { e.UpgradeOpen(); e.Erase(); }

            var g = p.Grid;
            if (g.IsEmpty) return 0;
            var f = FrameOf(g);
            int count = 0;
            double ext = g.Extension, bub = g.BubbleDiameter, r = bub / 2.0;
            double lx = g.LengthX, ly = g.LengthY;
            double txtH = bub * 0.45;

            // ---- Malha em planta (Z = 0) ----
            foreach (var ax in g.AxesX)
            {
                Point3d a = f.At(ax.Position, -ext, 0), b = f.At(ax.Position, ly + ext, 0);
                count += Add(ms, tr, new Line(a, b), DwgStore.LyEixos, TagGrid);
                count += Bubble(ms, tr, f.At(ax.Position, -ext - r, 0), r, ax.Label, txtH, f.X, f.Y);
                count += Bubble(ms, tr, f.At(ax.Position, ly + ext + r, 0), r, ax.Label, txtH, f.X, f.Y);
            }
            foreach (var ay in g.AxesY)
            {
                Point3d a = f.At(-ext, ay.Position, 0), b = f.At(lx + ext, ay.Position, 0);
                count += Add(ms, tr, new Line(a, b), DwgStore.LyEixos, TagGrid);
                count += Bubble(ms, tr, f.At(-ext - r, ay.Position, 0), r, ay.Label, txtH, f.X, f.Y);
                count += Bubble(ms, tr, f.At(lx + ext + r, ay.Position, 0), r, ay.Label, txtH, f.X, f.Y);
            }

            // ---- Malha 3D de referência ----
            var levels = p.LevelsSorted;
            if (!p.ShowReference3D || levels.Count == 0) return count;

            double zMin = Math.Min(0, levels.First().Elevation);
            double zMax = Math.Max(0, levels.Last().Elevation);
            double refTxt = Math.Max(150, bub * 0.3);

            foreach (var lv in levels)
            {
                double z = lv.Elevation;
                if (Math.Abs(z) > 0.5) // em Z=0 a malha de planta já existe
                {
                    foreach (var ax in g.AxesX)
                        count += Add(ms, tr, new Line(f.At(ax.Position, -ext * 0.5, z), f.At(ax.Position, ly + ext * 0.5, z)), DwgStore.LyRefNiveis, TagRef);
                    foreach (var ay in g.AxesY)
                        count += Add(ms, tr, new Line(f.At(-ext * 0.5, ay.Position, z), f.At(lx + ext * 0.5, ay.Position, z)), DwgStore.LyRefNiveis, TagRef);
                }
                string lvTxt = string.Format(Br, "{0}  {1:+0;-0;±0}", lv.Name.ToUpperInvariant(), z);
                // rótulo do nível nas elevações frontais (plano X-Z, visto de -Y) e laterais (plano Y-Z, visto de +X)
                count += Text(ms, tr, lvTxt, refTxt, f.At(-ext * 0.5 - refTxt * 0.5, 0, z + refTxt * 0.3), f.X, Vector3d.ZAxis, alignRight: true);
                count += Text(ms, tr, lvTxt, refTxt, f.At(lx, -ext * 0.5 - refTxt * 0.5, z + refTxt * 0.3), f.Y, Vector3d.ZAxis, alignRight: true);
            }

            // verticais nos cruzamentos
            if (zMax - zMin > 1)
                foreach (var ax in g.AxesX)
                    foreach (var ay in g.AxesY)
                        count += Add(ms, tr, new Line(f.At(ax.Position, ay.Position, zMin), f.At(ax.Position, ay.Position, zMax)), DwgStore.LyRefVerticais, TagRef);

            // rótulos dos eixos acima do nível mais alto, em pé, legíveis nas elevações
            double zLabel = zMax + bub;
            foreach (var ax in g.AxesX)
                count += Text(ms, tr, ax.Label, txtH, f.At(ax.Position, 0, zLabel), f.X, Vector3d.ZAxis, center: true);
            foreach (var ay in g.AxesY)
                count += Text(ms, tr, ay.Label, txtH, f.At(lx, ay.Position, zLabel), f.Y, Vector3d.ZAxis, center: true);

            return count;
        }

        static int Add(BlockTableRecord ms, Transaction tr, Entity e, string layer, string tag)
        {
            e.SetDatabaseDefaults(ms.Database);
            e.Layer = layer;
            ms.AppendEntity(e);
            tr.AddNewlyCreatedDBObject(e, true);
            DwgStore.Tag(e, tag);
            return 1;
        }

        static int Bubble(BlockTableRecord ms, Transaction tr, Point3d c, double r, string label, double h, Vector3d dirX, Vector3d dirY)
        {
            Add(ms, tr, new Circle(c, Vector3d.ZAxis, r), DwgStore.LyEixosTexto, TagGrid);
            Text(ms, tr, label, h, c, dirX, dirY, center: true, layer: DwgStore.LyEixosTexto, tag: TagGrid);
            return 2;
        }

        /// <summary>
        /// Texto num plano qualquer: criado em XY na origem e levado ao plano (dirX = sentido da leitura, dirY = "para cima").
        /// </summary>
        static int Text(BlockTableRecord ms, Transaction tr, string s, double h, Point3d at, Vector3d dirX, Vector3d dirY,
                        bool center = false, bool alignRight = false, string layer = DwgStore.LyRefTexto, string tag = TagRef)
        {
            var t = new DBText { TextString = s, Height = h, Position = Point3d.Origin };
            t.SetDatabaseDefaults(ms.Database);
            if (center || alignRight)
            {
                t.HorizontalMode = center ? TextHorizontalMode.TextCenter : TextHorizontalMode.TextRight;
                t.VerticalMode = center ? TextVerticalMode.TextVerticalMid : TextVerticalMode.TextBase;
                t.AlignmentPoint = Point3d.Origin;
            }
            Vector3d n = dirX.CrossProduct(dirY).GetNormal();
            t.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                at, dirX.GetNormal(), dirY.GetNormal(), n));
            Add(ms, tr, t, layer, tag);
            try { t.AdjustAlignment(ms.Database); } catch { }
            return 1;
        }

        /// <summary>Cruzamentos da malha (em WCS, Z = 0).</summary>
        public static List<Tuple<string, Point3d>> Intersections(AxisGrid g)
        {
            var f = FrameOf(g);
            var list = new List<Tuple<string, Point3d>>();
            foreach (var ax in g.AxesX)
                foreach (var ay in g.AxesY)
                    list.Add(Tuple.Create(ax.Label + "-" + ay.Label, f.At(ax.Position, ay.Position, 0)));
            return list;
        }
    }
}
