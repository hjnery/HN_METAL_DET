using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;

// o catálogo e as configurações são estáticos: os testes rodam em série
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace HnMetal.Tests
{
    /// <summary>Apoio dos testes: carrega o catálogo do repositório e roda um gerador num banco em memória.</summary>
    public static class Apoio
    {
        static bool loaded;
        public static string Raiz
        {
            get
            {
                var d = new DirectoryInfo(AppContext.BaseDirectory);
                while (d != null && !File.Exists(Path.Combine(d.FullName, "HN_METAL.csproj"))) d = d.Parent;
                return d?.FullName ?? throw new InvalidOperationException("Raiz do repositório não encontrada.");
            }
        }
        static readonly object trava = new object();
        public static void Catalogo() { lock (trava) { if (loaded) return; Catalog.Load(Path.Combine(Raiz, "catalogo")); loaded = true; } }
        public static string Dado(string nome) => Path.Combine(Raiz, "tests", "dados", nome);

        public static ModelSnapshot Rodar(Action<Database, Transaction> gerar)
        {
            Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction()) { gerar(db, tr); tr.Commit(); }
            return ModelReader.Snapshot(db);
        }

        /// <summary>A treliça de referência TRELICA_130: banzos paralelos U 150x50x3, 27 painéis, 2L 2" x 1/4", 1 300 fora a fora.</summary>
        public static ConnParams Trelica130()
        {
            Catalogo();
            var p = CoverDef.Defaults();
            p.Set("ntrel", 1); p["escopo"] = CoverDef.Scopes[1];
            p["sistema"] = CoverDef.Systems[0]; p["vaos"] = "17500"; p["forma"] = "Banzos paralelos (plana)"; p.Set("h0", 1250); p.Set("painel", 648.15); p["trel"] = "Howe";
            p["bs"] = "U 150x50x3"; p["bi"] = "U 150x50x3"; p["diag"] = "L 2\" x 1/4\""; p.Set("montIgual", true);
            p["apoio"] = CoverDef.Supports[1]; p["apoioPor"] = "Montante extremo (na lateral do apoio)"; p["engTipo"] = CoverDef.EndTypes[1];
            p.Set("concH", 200); p.Set("concB", 300); p.Set("zApoio", 6000);
            return p;
        }
        public static ModelSnapshot Gerar(ConnParams p, out CoverBuilder b)
        {
            CoverBuilder bb = null;
            var s = Rodar((db, tr) => { bb = new CoverBuilder(db, tr, p); bb.Build(); });
            b = bb; return s;
        }
        public static V3 A(MemberSnap m) => new V3(m.X1, m.Y1, m.Z1);
        public static V3 B(MemberSnap m) => new V3(m.X2, m.Y2, m.Z2);
        public static double L(MemberSnap m) => A(m).Dist(B(m));
    }
}
