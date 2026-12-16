using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HnMetal.Core
{
    public enum PartKind { Chapa, Parafuso, Chumbador, Graute, Esticador, Bloco, Telha }

    /// <summary>
    /// Peça de ligação (chapa, parafuso, chumbador, graute, esticador, bloco de concreto).
    /// Todas as peças de uma mesma ligação têm o mesmo ConnId; a primeira guarda os parâmetros
    /// para que a ligação possa ser editada depois.
    /// </summary>
    public class PartData
    {
        public string Id = Guid.NewGuid().ToString("N");
        public PartKind Kind;
        public string ConnId = "";
        public string ConnType = "";
        public string Spec = "";           // texto da lista: "CH 16 x 300 x 400", "A325 3/4\" x 2 1/2\""
        public string Group = "";          // agrupamento na lista: "CH 16" / "A325 3/4\" x 2 1/2\""
        public string Material = "";
        public double Thickness;           // chapas (mm)
        public double AreaMm2;             // chapas: área da face (mm²), já descontados furos
        public double Length;              // parafusos/chumbadores (mm)
        public double VolumeM3;            // graute e bloco
        public double WeightKg;
        public string Hosts = "";          // handles das peças ligadas, separados por vírgula
        public string Params = "";         // parâmetros da ligação (só na peça principal)
        public string Checks = "";         // resumo das verificações (ex.: "0 erro(s), 1 atenção")
        public string Shape = "";          // forma paramétrica local (PL/CY/CB/BX, '&' = união) para as vistas 2D
        public string Site = "";           // onde é montada/soldada: "" = padrão, "F" = fábrica, "O" = obra (2.8)

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public Dictionary<string, string> ToDict()
        {
            var d = new Dictionary<string, string>
            {
                ["classe"] = "PARTE",
                ["v"] = "1",
                ["id"] = Id,
                ["tipo"] = Kind.ToString(),
                ["lig"] = ConnId,
                ["ligtipo"] = ConnType,
                ["spec"] = Spec,
                ["grupo"] = Group,
                ["material"] = Material,
                ["t"] = Thickness.ToString("R", Inv),
                ["area"] = AreaMm2.ToString("R", Inv),
                ["comp"] = Length.ToString("R", Inv),
                ["vol"] = VolumeM3.ToString("R", Inv),
                ["peso"] = WeightKg.ToString("R", Inv),
                ["hosts"] = Hosts,
                ["params"] = Params,
                ["checks"] = Checks,
                ["forma"] = Shape
            };
            if (!string.IsNullOrEmpty(Site)) d["local"] = Site;   // só grava quando foi definido: desenhos antigos ficam iguais
            return d;
        }

        public static PartData FromDict(Dictionary<string, string> d)
        {
            string g(string k) => d.TryGetValue(k, out var v) ? v : "";
            double n(string k) { double.TryParse(g(k), NumberStyles.Float, Inv, out double v); return v; }
            var p = new PartData
            {
                Id = g("id"), ConnId = g("lig"), ConnType = g("ligtipo"), Spec = g("spec"), Group = g("grupo"),
                Material = g("material"), Thickness = n("t"), AreaMm2 = n("area"), Length = n("comp"),
                VolumeM3 = n("vol"), WeightKg = n("peso"), Hosts = g("hosts"), Params = g("params"), Checks = g("checks"), Shape = g("forma"), Site = g("local")
            };
            if (Enum.TryParse(g("tipo"), out PartKind k)) p.Kind = k;
            return p;
        }

        public static bool IsPartDict(Dictionary<string, string> d) => d.TryGetValue("classe", out var c) && c == "PARTE";

        public string KindLabel =>
            Kind == PartKind.Chapa ? "Chapas" : Kind == PartKind.Parafuso ? "Parafusos" : Kind == PartKind.Chumbador ? "Chumbadores"
            : Kind == PartKind.Graute ? "Graute" : Kind == PartKind.Esticador ? "Esticadores" : Kind == PartKind.Telha ? "Telhas" : "Concreto";
    }

    /// <summary>Parâmetros de uma ligação como pares chave=valor (texto), com leitura tipada.</summary>
    public class ConnParams
    {
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public string this[string k]
        {
            get => Values.TryGetValue(k, out var v) ? v : "";
            set => Values[k] = value ?? "";
        }

        public double Num(string k, double def = 0) => Catalog.TryNum(this[k], out double v) ? v : def;
        public int Int(string k, int def = 0) => (int)Math.Round(Num(k, def));
        public bool Bool(string k) => this[k] == "1" || this[k].Equals("sim", StringComparison.OrdinalIgnoreCase);
        public void Set(string k, double v) => Values[k] = v.ToString("0.###", Inv);
        public void Set(string k, bool v) => Values[k] = v ? "1" : "0";

        public string Serialize() =>
            string.Join("&", Values.Select(kv => Uri.EscapeDataString(kv.Key) + "=" + Uri.EscapeDataString(kv.Value)));

        public static ConnParams Parse(string s)
        {
            var p = new ConnParams();
            if (string.IsNullOrEmpty(s)) return p;
            foreach (var pair in s.Split('&'))
            {
                int i = pair.IndexOf('=');
                if (i > 0) p.Values[Uri.UnescapeDataString(pair.Substring(0, i))] = Uri.UnescapeDataString(pair.Substring(i + 1));
            }
            return p;
        }

        public ConnParams Clone() => Parse(Serialize());
    }
}
