using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    public enum MemberKind { Pilar, Viga, Barra }

    /// <summary>
    /// Dados de uma peça linear. Ficam no dicionário de extensão da peça, dentro do DWG.
    /// A posição (pontas) vem da própria peça no desenho, então MOVER/COPIAR/GIRAR funcionam.
    /// </summary>
    public class MemberData
    {
        public string Id = Guid.NewGuid().ToString("N");
        public MemberKind Kind = MemberKind.Viga;
        public string Profile = "";
        public string Material = "";
        public double RotationDeg;          // giro da seção em torno do eixo da peça
        public Justify Justify = Justify.Topo;
        public double Length;               // mm
        public string Mark = "";            // marca (Fase 2)
        public string Note = "";
        public string Role = "";            // função (Roles): decide camada, grupos e ligação proposta
        public string Group = "";           // grupo de peças iguais: alterar uma pode alterar todas
        public string Holes = "";           // furos avulsos (MemberHoles): "face:x:y:d|..."; vazio = sem furos
        public string EndCuts = "";         // cortes de ponta (EndCuts, 2.15): plano ou boca de lobo; vazio = pontas no esquadro
        public string Cuts = "";            // recortes e entalhes (MemberCuts): "lado:x:comp:prof:raio|..."; vazio = sem recortes
        /// <summary>Furos e recortes juntos, para o sólido e para a chave do bloco: "furos#recortes".</summary>
        public string Machining => string.IsNullOrEmpty(Cuts) && string.IsNullOrEmpty(EndCuts) ? Holes ?? "" : (Holes ?? "") + "#" + (Cuts ?? "") + (string.IsNullOrEmpty(EndCuts) ? "" : "#" + EndCuts);
        public string LevelBase, LevelTop;  // pilar (2.16): nome do nível da base e do topo; vazio = pilar antigo (vale o nível mais próximo)
        public double Camber;               // contraflecha da treliça no meio do vão (mm), gravada nos banzos; 0 = sem

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public Dictionary<string, string> ToDict() => new Dictionary<string, string>
        {
            ["v"] = "1",
            ["id"] = Id,
            ["tipo"] = Kind.ToString(),
            ["perfil"] = Profile ?? "",
            ["material"] = Material ?? "",
            ["rot"] = RotationDeg.ToString("R", Inv),
            ["alin"] = Justify.ToString(),
            ["comp"] = Length.ToString("R", Inv),
            ["marca"] = Mark ?? "",
            ["obs"] = Note ?? "",
            ["funcao"] = Role ?? "",
            ["grupo"] = Group ?? "",
            ["contraflecha"] = Camber.ToString("R", Inv)
        }.Concat(string.IsNullOrEmpty(Holes) ? new KeyValuePair<string, string>[0] : new[] { new KeyValuePair<string, string>("furos", Holes) })
         .Concat(string.IsNullOrEmpty(Cuts) ? new KeyValuePair<string, string>[0] : new[] { new KeyValuePair<string, string>("recortes", Cuts) })
         .Concat(string.IsNullOrEmpty(EndCuts) ? new KeyValuePair<string, string>[0] : new[] { new KeyValuePair<string, string>("cortes", EndCuts) })
         .Concat(string.IsNullOrEmpty(LevelBase) ? new KeyValuePair<string, string>[0] : new[] { new KeyValuePair<string, string>("nivelBase", LevelBase) })
         .Concat(string.IsNullOrEmpty(LevelTop) ? new KeyValuePair<string, string>[0] : new[] { new KeyValuePair<string, string>("nivelTopo", LevelTop) })
         .ToDictionary(kv => kv.Key, kv => kv.Value);

        public static MemberData FromDict(Dictionary<string, string> d)
        {
            var m = new MemberData();
            string g(string k) => d.TryGetValue(k, out var v) ? v : "";
            if (g("id") != "") m.Id = g("id");
            if (Enum.TryParse(g("tipo"), out MemberKind k2)) m.Kind = k2;
            m.Profile = g("perfil");
            m.Material = g("material");
            double.TryParse(g("rot"), NumberStyles.Float, Inv, out m.RotationDeg);
            if (Enum.TryParse(g("alin"), out Justify j)) m.Justify = j;
            double.TryParse(g("comp"), NumberStyles.Float, Inv, out m.Length);
            m.Mark = g("marca");
            m.Note = g("obs");
            m.Role = g("funcao");
            m.Group = g("grupo");
            m.Holes = g("furos");
            m.Cuts = g("recortes");
            m.EndCuts = g("cortes");
            m.LevelBase = g("nivelBase"); m.LevelTop = g("nivelTopo");
            double.TryParse(g("contraflecha"), NumberStyles.Float, Inv, out m.Camber);
            return m;
        }

        public MemberData CloneWithNewId()
        {
            var c = FromDict(ToDict());
            c.Id = Guid.NewGuid().ToString("N");
            return c;
        }

        public string KindLabel => Kind == MemberKind.Pilar ? "Pilar" : Kind == MemberKind.Viga ? "Viga" : "Barra";

        public double WeightKg
        {
            get
            {
                var p = Catalog.Find(Profile);
                return p == null ? 0 : p.KgM * Length / 1000.0;
            }
        }
    }

    /// <summary>Linha da lista de material.</summary>
    public class BomRow
    {
        public string Kind, Profile, Material;
        public int Count;
        public double TotalLengthM, KgM, TotalKg;
        public bool UnknownProfile;
    }

    /// <summary>Linha da lista de chapas, fixação e acessórios.</summary>
    public class PartRow
    {
        public string Kind, Group, Material, Unit;
        public int Count;
        public double Quantity, TotalKg;
    }

    public static class Bom
    {
        public static List<PartRow> BuildParts(IEnumerable<PartData> parts)
        {
            return parts.GroupBy(p => p.Kind + "|" + p.Group + "|" + p.Material)
                .Select(g =>
                {
                    var f = g.First();
                    var r = new PartRow { Kind = f.KindLabel, Group = f.Group, Material = f.Material, Count = g.Count(), TotalKg = g.Sum(x => x.WeightKg) };
                    switch (f.Kind)
                    {
                        case PartKind.Chapa: r.Quantity = g.Sum(x => x.AreaMm2) / 1e6; r.Unit = "m²"; break;
                        case PartKind.Telha: r.Quantity = g.Sum(x => x.AreaMm2) / 1e6; r.Unit = "m²"; break;
                        case PartKind.Graute:
                        case PartKind.Bloco: r.Quantity = g.Sum(x => x.VolumeM3); r.Unit = "m³"; r.TotalKg = 0; break;
                        default: r.Quantity = g.Count(); r.Unit = "un"; break;
                    }
                    return r;
                })
                .OrderBy(r => r.Kind).ThenBy(r => r.Group)
                .ToList();
        }

        public static List<BomRow> Build(IEnumerable<MemberData> members, bool byKind)
        {
            return members
                .GroupBy(m => (byKind ? m.KindLabel : "") + "|" + m.Profile + "|" + m.Material)
                .Select(g =>
                {
                    var f = g.First();
                    var p = Catalog.Find(f.Profile);
                    double len = g.Sum(m => m.Length) / 1000.0;
                    return new BomRow
                    {
                        Kind = byKind ? f.KindLabel : "",
                        Profile = f.Profile,
                        Material = f.Material,
                        Count = g.Count(),
                        TotalLengthM = len,
                        KgM = p?.KgM ?? 0,
                        TotalKg = (p?.KgM ?? 0) * len,
                        UnknownProfile = p == null
                    };
                })
                .OrderBy(r => r.Kind).ThenByDescending(r => r.TotalKg)
                .ToList();
        }
    }
}
