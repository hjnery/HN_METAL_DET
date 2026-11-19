using System;
using System.Collections.Generic;
using System.Text;
using HnMetal.Core;
using ZwSoft.ZwCAD.Colors;
using ZwSoft.ZwCAD.DatabaseServices;

namespace HnMetal.Cad
{
    /// <summary>Leitura e gravação dos dados do HN METAL DET dentro do DWG.</summary>
    public static class DwgStore
    {
        public const string RegApp = "HNMETAL";
        const string ProjectDictName = "HNMETAL_PROJETO";
        const string ProjectRecName = "DADOS";
        const string MemberRecName = "HNMETAL";
        const int Chunk = 1000;

        // ---------------- Projeto ----------------

        public static ProjectData LoadProject(Database db, Transaction tr)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (!nod.Contains(ProjectDictName)) return new ProjectData();
            var dict = (DBDictionary)tr.GetObject(nod.GetAt(ProjectDictName), OpenMode.ForRead);
            if (!dict.Contains(ProjectRecName)) return new ProjectData();
            var xr = (Xrecord)tr.GetObject(dict.GetAt(ProjectRecName), OpenMode.ForRead);
            var sb = new StringBuilder();
            if (xr.Data != null)
                foreach (TypedValue tv in xr.Data)
                    if (tv.TypeCode == (int)DxfCode.Text) sb.Append((string)tv.Value);
            try { return ProjectData.FromJson(sb.ToString()); }
            catch { return new ProjectData(); }
        }

        public static void SaveProject(Database db, Transaction tr, ProjectData p)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForWrite);
            DBDictionary dict;
            if (nod.Contains(ProjectDictName))
                dict = (DBDictionary)tr.GetObject(nod.GetAt(ProjectDictName), OpenMode.ForWrite);
            else
            {
                dict = new DBDictionary();
                nod.SetAt(ProjectDictName, dict);
                tr.AddNewlyCreatedDBObject(dict, true);
            }

            string json = p.ToJson();
            var rb = new ResultBuffer();
            for (int i = 0; i < json.Length; i += Chunk)
                rb.Add(new TypedValue((int)DxfCode.Text, json.Substring(i, Math.Min(Chunk, json.Length - i))));

            if (dict.Contains(ProjectRecName))
            {
                var xr = (Xrecord)tr.GetObject(dict.GetAt(ProjectRecName), OpenMode.ForWrite);
                xr.Data = rb;
            }
            else
            {
                var xr = new Xrecord { Data = rb };
                dict.SetAt(ProjectRecName, xr);
                tr.AddNewlyCreatedDBObject(xr, true);
            }
        }

        // ---------------- Peças ----------------

        /// <summary>Dados brutos (chave=valor) gravados na entidade, ou null.</summary>
        public static Dictionary<string, string> ReadDict(Entity ent, Transaction tr)
        {
            if (!(ent is BlockReference) || ent.ExtensionDictionary.IsNull) return null;
            var ed = (DBDictionary)tr.GetObject(ent.ExtensionDictionary, OpenMode.ForRead);
            if (!ed.Contains(MemberRecName)) return null;
            var xr = (Xrecord)tr.GetObject(ed.GetAt(MemberRecName), OpenMode.ForRead);
            var d = new Dictionary<string, string>();
            if (xr.Data != null)
                foreach (TypedValue tv in xr.Data)
                {
                    if (tv.TypeCode != (int)DxfCode.Text) continue;
                    string s = (string)tv.Value;
                    int i = s.IndexOf('=');
                    if (i > 0) d[s.Substring(0, i)] = s.Substring(i + 1);
                }
            return d;
        }

        public static bool IsMember(Entity ent, Transaction tr)
        {
            var d = ReadDict(ent, tr);
            return d != null && !PartData.IsPartDict(d);
        }

        public static bool IsPart(Entity ent, Transaction tr)
        {
            var d = ReadDict(ent, tr);
            return d != null && PartData.IsPartDict(d);
        }

        public static MemberData ReadMember(Entity ent, Transaction tr)
        {
            var d = ReadDict(ent, tr);
            return d == null || PartData.IsPartDict(d) ? null : MemberData.FromDict(d);
        }

        public static PartData ReadPart(Entity ent, Transaction tr)
        {
            var d = ReadDict(ent, tr);
            return d != null && PartData.IsPartDict(d) ? PartData.FromDict(d) : null;
        }

        public static void WriteMember(Entity ent, Transaction tr, MemberData m) => WriteDict(ent, tr, m.ToDict());
        public static void WritePart(Entity ent, Transaction tr, PartData p) => WriteDict(ent, tr, p.ToDict());

        static void WriteDict(Entity ent, Transaction tr, Dictionary<string, string> dict)
        {
            if (!ent.IsWriteEnabled) ent.UpgradeOpen();
            if (ent.ExtensionDictionary.IsNull) ent.CreateExtensionDictionary();
            var ed = (DBDictionary)tr.GetObject(ent.ExtensionDictionary, OpenMode.ForWrite);
            var rb = new ResultBuffer();
            foreach (var kv in dict) rb.Add(new TypedValue((int)DxfCode.Text, kv.Key + "=" + kv.Value));
            if (ed.Contains(MemberRecName))
            {
                var xr = (Xrecord)tr.GetObject(ed.GetAt(MemberRecName), OpenMode.ForWrite);
                xr.Data = rb;
            }
            else
            {
                var xr = new Xrecord { Data = rb };
                ed.SetAt(MemberRecName, xr);
                tr.AddNewlyCreatedDBObject(xr, true);
            }
        }

        // ---------------- Camadas, linetypes, regapp ----------------

        public static ObjectId EnsureLayer(Database db, Transaction tr, string name, short aci, string linetype = null, LineWeight lw = LineWeight.ByLineWeightDefault)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(name)) return lt[name];
            lt.UpgradeOpen();
            var rec = new LayerTableRecord { Name = name, Color = Color.FromColorIndex(ColorMethod.ByAci, aci), LineWeight = lw };
            if (linetype != null)
            {
                ObjectId ltId = EnsureLinetype(db, tr, linetype);
                if (!ltId.IsNull) rec.LinetypeObjectId = ltId;
            }
            ObjectId id = lt.Add(rec);
            tr.AddNewlyCreatedDBObject(rec, true);
            return id;
        }

        static ObjectId EnsureLinetype(Database db, Transaction tr, string name)
        {
            var ltt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
            if (ltt.Has(name)) return ltt[name];
            foreach (var file in new[] { "zwcadiso.lin", "zwcad.lin", "acadiso.lin" })
            {
                try
                {
                    db.LoadLineTypeFile(name, file);
                    ltt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
                    if (ltt.Has(name)) return ltt[name];
                }
                catch { }
            }
            return ObjectId.Null; // sem linetype: fica contínuo, sem erro
        }

        public static void EnsureRegApp(Database db, Transaction tr)
        {
            var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (rat.Has(RegApp)) return;
            rat.UpgradeOpen();
            var r = new RegAppTableRecord { Name = RegApp };
            rat.Add(r);
            tr.AddNewlyCreatedDBObject(r, true);
        }

        /// <summary>Marca uma entidade gerada (eixos, referência 3D) para poder apagar e refazer.</summary>
        public static void Tag(Entity e, string tag) =>
            e.XData = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, RegApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, tag));

        public static string GetTag(Entity e)
        {
            var rb = e.GetXDataForApplication(RegApp);
            if (rb == null) return null;
            foreach (TypedValue tv in rb)
                if (tv.TypeCode == (int)DxfCode.ExtendedDataAsciiString) return (string)tv.Value;
            return null;
        }

        public static BlockTableRecord ModelSpace(Database db, Transaction tr, OpenMode mode = OpenMode.ForRead)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            return (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], mode);
        }

        // Camadas padrão do HN METAL DET
        public const string LyEixos = "HN_EIXOS";
        public const string LyEixosTexto = "HN_EIXOS_TEXTO";
        public const string LyRefNiveis = "HN_REF_NIVEIS";
        public const string LyRefVerticais = "HN_REF_VERTICAIS";
        public const string LyRefTexto = "HN_REF_TEXTO";
        public const string LyPilares = "HN_PILARES";
        public const string LyVigas = "HN_VIGAS";
        public const string LyBarras = "HN_BARRAS";
        public const string LyChapas = "HN_CHAPAS";
        public const string LyParafusos = "HN_PARAFUSOS";
        public const string LyChumbadores = "HN_CHUMBADORES";
        public const string LyConcreto = "HN_CONCRETO";
        public const string LyTelhas = "HN_TELHAS";
        public const string LyTercas = "HN_TERCAS";

        public static string LayerFor(PartKind k) =>
            k == PartKind.Chapa ? LyChapas : k == PartKind.Parafuso || k == PartKind.Esticador ? LyParafusos
            : k == PartKind.Chumbador ? LyChumbadores : k == PartKind.Telha ? LyTelhas : LyConcreto;

        public static string LayerFor(MemberKind k) =>
            k == MemberKind.Pilar ? LyPilares : k == MemberKind.Viga ? LyVigas : LyBarras;

        /// <summary>Camada pela função da peça (Roles): cada tipo de elemento tem a sua (cor e liga/desliga).</summary>
        public static string LayerFor(MemberData m) => Roles.Layer(Roles.Of(m));

        /// <summary>Camada de uma peça de ligação; telhas de fechamento têm camada própria.</summary>
        public static string LayerFor(PartData pd) =>
            pd.Kind == PartKind.Telha && (pd.ConnType ?? "").EndsWith("FECHAMENTO") ? Roles.LyTelhasFech : LayerFor(pd.Kind);

        /// <summary>Aplica a cor HN se a camada ainda estiver com a cor antiga (ACI) — não mexe em cor escolhida pelo usuário.</summary>
        static void Paint(Database db, Transaction tr, ObjectId layer, short oldAci, byte r, byte g, byte b)
        {
            try
            {
                var l = (LayerTableRecord)tr.GetObject(layer, OpenMode.ForRead);
                bool legacy = l.Color.IsByColor && Roles.LegacyColors.TryGetValue(l.Name, out var old)
                              && l.Color.Red == old[0] && l.Color.Green == old[1] && l.Color.Blue == old[2];
                if ((l.Color.IsByAci && l.Color.ColorIndex == oldAci) || legacy)
                {
                    l.UpgradeOpen();
                    l.Color = Color.FromRgb(r, g, b);
                }
            }
            catch { }
        }

        public static void EnsureStandardLayers(Database db, Transaction tr)
        {
            EnsureLayer(db, tr, LyEixos, 8, "CENTER", LineWeight.LineWeight013);
            EnsureLayer(db, tr, LyEixosTexto, 7, null, LineWeight.LineWeight025);
            EnsureLayer(db, tr, LyRefNiveis, 253, null, LineWeight.LineWeight000);
            EnsureLayer(db, tr, LyRefVerticais, 253, null, LineWeight.LineWeight000);
            EnsureLayer(db, tr, LyRefTexto, 8, null, LineWeight.LineWeight000);
            // cores no padrão das pranchas HN (pilar salmão, viga verde, terça lilás, treliça/barra ciano...)
            // paleta HN v0.6 (ver Roles.LayerColors): família pela cor, importância pela intensidade
            Paint(db, tr, EnsureLayer(db, tr, LyPilares, 4, null, LineWeight.LineWeight035), 4, 200, 55, 45);
            Paint(db, tr, EnsureLayer(db, tr, LyVigas, 3, null, LineWeight.LineWeight035), 3, 30, 95, 185);
            Paint(db, tr, EnsureLayer(db, tr, LyTercas, 6, null, LineWeight.LineWeight025), 6, 40, 150, 75);
            Paint(db, tr, EnsureLayer(db, tr, LyBarras, 2, null, LineWeight.LineWeight025), 2, 70, 150, 180);
            Paint(db, tr, EnsureLayer(db, tr, LyChapas, 1, null, LineWeight.LineWeight025), 1, 95, 105, 120);
            Paint(db, tr, EnsureLayer(db, tr, LyParafusos, 6, null, LineWeight.LineWeight018), 6, 45, 45, 55);
            Paint(db, tr, EnsureLayer(db, tr, LyChumbadores, 30, null, LineWeight.LineWeight018), 30, 205, 120, 20);
            // concreto sempre cinza (imitando concreto), com hachura AR-CONC nas faces
            Paint(db, tr, EnsureLayer(db, tr, LyConcreto, 8, null, LineWeight.LineWeight018), 8, 160, 160, 158);
            Paint(db, tr, EnsureLayer(db, tr, LyTelhas, 151, null, LineWeight.LineWeight000), 151, 185, 200, 212);
            foreach (var kv in Roles.LayerColors)
            {
                if (kv.Key == LyPilares || kv.Key == LyBarras) continue;
                bool fine = kv.Key == Roles.LyCorrentes || kv.Key == Roles.LyContraventos || kv.Key == Roles.LyTelhasFech;
                Paint(db, tr, EnsureLayer(db, tr, kv.Key, 7, null, fine ? LineWeight.LineWeight018 : LineWeight.LineWeight025), 7, kv.Value[0], kv.Value[1], kv.Value[2]);
            }
            EnsureRegApp(db, tr);
        }
    }
}
