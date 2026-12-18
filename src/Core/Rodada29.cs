using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HnMetal.Core
{
    // ============================================================ PROJETO: mover eixo levando as peças

    public class EndMove { public string Handle; public bool End1, End2; /// <summary>Fração do deslocamento do eixo (1 = anda junto; correntes no meio do vão andam a proporção).</summary>
        public double Factor = 1; }

    /// <summary>Mover um eixo da malha: as pontas de peça que estão sobre ele vão junto (a peça inteira anda ou estica).</summary>
    public static class AxisMove
    {
        public static GridAxis Find(AxisGrid g, string label, out bool isX)
        {
            string l = (label ?? "").Trim();
            var a = g.AxesX.FirstOrDefault(x => string.Equals(x.Label, l, StringComparison.OrdinalIgnoreCase));
            isX = a != null;
            return a ?? g.AxesY.FirstOrDefault(x => string.Equals(x.Label, l, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Texto do problema, ou null se o eixo pode andar <paramref name="delta"/> sem passar do vizinho.</summary>
        public static string Check(AxisGrid g, string label, double delta)
        {
            var a = Find(g, label, out bool isX);
            if (a == null) return $"Não existe eixo \"{label}\" na malha.";
            if (Math.Abs(delta) < 0.5) return "A distância é zero: nada a mover.";
            double novo = a.Position + delta;
            foreach (var o in (isX ? g.AxesX : g.AxesY).Where(o => o != a))
                if ((o.Position - a.Position) * (o.Position - novo) <= 0)
                    return $"O eixo {a.Label} passaria por cima do eixo {o.Label}. Mova menos, ou mova o {o.Label} antes.";
            return null;
        }

        /// <summary>As pontas de peça que estão sobre o eixo (em planta), para irem junto.</summary>
        public static List<EndMove> Ends(AxisGrid g, string label, IEnumerable<MemberSnap> members, double tol = 5)
        {
            var a = Find(g, label, out bool isX);
            var r = new List<EndMove>();
            if (a == null) return r;
            double c = (isX ? g.OriginX : g.OriginY) + a.Position;
            foreach (var m in members)
            {
                double c1 = isX ? m.X1 : m.Y1, c2 = isX ? m.X2 : m.Y2;
                bool e1 = Math.Abs(c1 - c) <= tol, e2 = Math.Abs(c2 - c) <= tol;
                string role = m.Data?.Role ?? "";
                // 2.20.1: a mão-francesa presa no eixo anda inteira (antes esticava, com a outra ponta parada na terça)
                // a ponta de baixo não fica no eixo: prende na lateral do banzo/viga (no galpão padrão, a 56,5 mm). Com a tolerância
                // de 5 mm ela nem era achada e ficava parada (visto no ZWCAD em 18/12/2026); vale a ponta a até MfTol do eixo
                if (role == Roles.MaoFrancesa && Math.Min(Math.Abs(c1 - c), Math.Abs(c2 - c)) <= MfTol) e1 = e2 = true;
                if (e1 || e2) { r.Add(new EndMove { Handle = m.Handle, End1 = e1, End2 = e2 }); continue; }
                // 2.20.1: correntes, tirantes e agulhas dentro do vão vizinho guardam a proporção no vão (a do meio continua no meio)
                if (role != Roles.Corrente && role != Roles.Tirante && role != Roles.Agulha) continue;
                if (Math.Abs(c1 - c2) > tol) continue;
                var viz = (isX ? g.AxesX : g.AxesY).Where(o => o != a).Select(o => (isX ? g.OriginX : g.OriginY) + o.Position)
                    .Where(o => (o - c) * (c1 - c) > 0).OrderBy(o => Math.Abs(o - c)).ToList();
                if (viz.Count == 0) continue;                                   // balanço além do último eixo: fica
                double n = viz[0];
                if ((c1 - n) * (c1 - c) >= 0) continue;                         // fora do vão vizinho
                r.Add(new EndMove { Handle = m.Handle, End1 = true, End2 = true, Factor = (c1 - n) / (c - n) });
            }
            return r;
        }

        /// <summary>Distância máxima, em planta, entre o eixo e a ponta da mão-francesa que prende no pórtico (meia mesa + chapa).</summary>
        public const double MfTol = 200;

        public static void Apply(AxisGrid g, string label, double delta) { var a = Find(g, label, out _); if (a != null) a.Position += delta; }
    }

    // ============================================================ CHAPAS: romaneio

    public class PlateRow { public string Spec, Material; public double Thickness, AreaM2, Kg; public int Count; }

    public static class PlateList
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public static List<PlateRow> Build(IEnumerable<PartData> parts) =>
            parts.Where(p => p.Kind == PartKind.Chapa)
                .GroupBy(p => ((p.Spec ?? "").Trim(), (p.Material ?? "").Trim(), Math.Round(p.Thickness, 2)))
                .Select(g => new PlateRow { Spec = g.Key.Item1, Material = g.Key.Item2, Thickness = g.Key.Item3, Count = g.Count(), AreaM2 = g.Sum(p => p.AreaMm2) / 1e6, Kg = g.Sum(p => p.WeightKg) })
                .OrderBy(r => r.Thickness).ThenBy(r => r.Spec, StringComparer.Ordinal).ToList();

        public static string Csv(IEnumerable<PartData> parts, string obra = "")
        {
            var rows = Build(parts); var sb = new StringBuilder();
            sb.AppendLine("LISTA DE CHAPAS" + (string.IsNullOrWhiteSpace(obra) ? "" : " — " + obra));
            sb.AppendLine("Uma linha por chapa igual (mesma descrição, espessura e material). Área líquida, já descontados os furos; sem perda de corte.");
            sb.AppendLine();
            sb.AppendLine("Chapa;Espessura (mm);Material;Quantidade;Área total (m²);Peso total (kg)");
            foreach (var r in rows)
                sb.AppendLine(string.Join(";", r.Spec, r.Thickness.ToString("0.##", Br), r.Material, r.Count.ToString(Br), r.AreaM2.ToString("0.000", Br), r.Kg.ToString("0.0", Br)));
            sb.AppendLine(string.Join(";", "TOTAL", "", "", rows.Sum(r => r.Count).ToString(Br), rows.Sum(r => r.AreaM2).ToString("0.000", Br), rows.Sum(r => r.Kg).ToString("0.0", Br)));
            return sb.ToString();
        }
    }

    // ============================================================ VISUALIZAÇÃO: filtro de peças

    public static class ModelFilter
    {
        public static readonly string[] Fields = { "Perfil", "Material", "Marca", "Funcao" };

        static string Value(MemberData m, string field)
        {
            switch ((field ?? "").ToLowerInvariant())
            {
                case "perfil": return m.Profile;
                case "material": return m.Material;
                case "marca": return m.Mark;
                default: return Roles.Of(m);
            }
        }

        /// <summary>Texto com * no fim ou no começo casa por prefixo/sufixo; sem *, casa por "contém". Não diferencia maiúsculas.</summary>
        public static bool Match(MemberData m, string field, string text)
        {
            string v = (Value(m, field) ?? "").Trim().ToUpperInvariant(), t = (text ?? "").Trim().ToUpperInvariant();
            if (t.Length == 0) return false;
            bool ini = t.EndsWith("*"), fim = t.StartsWith("*");
            string k = t.Trim('*');
            if (k.Length == 0) return v.Length > 0;
            if (ini && !fim) return v.StartsWith(k);
            if (fim && !ini) return v.EndsWith(k);
            return v.Contains(k);
        }

        public static List<string> Handles(IEnumerable<MemberSnap> members, string field, string text) =>
            members.Where(m => Match(m.Data, field, text)).Select(m => m.Handle).ToList();
    }

    // ============================================================ MARCAÇÃO E LISTAS

    /// <summary>Tabela de marcação e lista personalizada: as colunas são escolhidas por tokens, na ordem que o usuário escrever.</summary>
    public static class TokenList
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public static readonly Dictionary<string, string> Tokens = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["MARCA"] = "Marca", ["PERFIL"] = "Perfil", ["MATERIAL"] = "Material", ["FUNCAO"] = "Função", ["QTD"] = "Quantidade",
            ["COMP"] = "Comprimento (mm)", ["COMP_M"] = "Comprimento (m)", ["COMP_TOTAL_M"] = "Comprimento total (m)",
            ["KG_UN"] = "Peso unitário (kg)", ["KG_TOTAL"] = "Peso total (kg)", ["PINTURA"] = "Pintura (m²)"
        };

        public const string Padrao = "MARCA;PERFIL;MATERIAL;QTD;COMP;KG_UN;KG_TOTAL";

        /// <summary>Separa a lista de colunas; em <paramref name="unknown"/> vão os tokens que não existem.</summary>
        public static List<string> Parse(string spec, out List<string> unknown)
        {
            var cols = (spec ?? "").Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(c => c.Trim('{', '}').ToUpperInvariant()).ToList();
            unknown = cols.Where(c => !Tokens.ContainsKey(c)).ToList();
            var bad = unknown;
            return cols.Where(c => !bad.Contains(c)).ToList();
        }

        static string Cell(MarkRow r, string t)
        {
            switch (t)
            {
                case "MARCA": return r.Mark;
                case "PERFIL": return r.Profile;
                case "MATERIAL": return r.Material;
                case "FUNCAO": return r.Role;
                case "QTD": return r.Count.ToString(Br);
                case "COMP": return r.LengthMm.ToString("0", Br);
                case "COMP_M": return (r.LengthMm / 1000).ToString("0.000", Br);
                case "COMP_TOTAL_M": return (r.LengthMm * r.Count / 1000).ToString("0.00", Br);
                case "KG_UN": return r.KgUnit.ToString("0.0", Br);
                case "KG_TOTAL": return r.KgTotal.ToString("0.0", Br);
                default: return r.PaintM2.ToString("0.00", Br);
            }
        }

        public static string Csv(IEnumerable<MarkRow> rows, string spec, string titulo, string obra = "")
        {
            var cols = Parse(spec, out _);
            if (cols.Count == 0) cols = Parse(Padrao, out _);
            var list = rows.ToList(); var sb = new StringBuilder();
            sb.AppendLine(titulo + (string.IsNullOrWhiteSpace(obra) ? "" : " — " + obra));
            sb.AppendLine();
            sb.AppendLine(string.Join(";", cols.Select(c => Tokens[c])));
            foreach (var r in list) sb.AppendLine(string.Join(";", cols.Select(c => Cell(r, c))));
            if (cols.Contains("KG_TOTAL") || cols.Contains("QTD"))
                sb.AppendLine(string.Join(";", cols.Select((c, i) => c == "KG_TOTAL" ? list.Sum(r => r.KgTotal).ToString("0.0", Br) : c == "QTD" ? list.Sum(r => r.Count).ToString(Br)
                    : c == "PINTURA" ? list.Sum(r => r.PaintM2).ToString("0.00", Br) : i == 0 ? "TOTAL" : "")));
            return sb.ToString();
        }
    }

    // ============================================================ AUDITORIA: relatório

    public static class AuditReport
    {
        public static string Csv(IEnumerable<AuditIssue> issues, string obra = "")
        {
            var list = issues.ToList(); var sb = new StringBuilder();
            string S(string s) => (s ?? "").Replace(";", ",").Replace("\r", " ").Replace("\n", " ");
            sb.AppendLine("RELATÓRIO DA AUDITORIA DO MODELO" + (string.IsNullOrWhiteSpace(obra) ? "" : " — " + obra));
            sb.AppendLine($"Erros;{list.Count(i => i.Severity == Severity.Erro && !i.Ignored)}");
            sb.AppendLine($"Atenções;{list.Count(i => i.Severity == Severity.Atencao && !i.Ignored)}");
            sb.AppendLine($"Ignorados;{list.Count(i => i.Ignored)}");
            sb.AppendLine();
            sb.AppendLine("Gravidade;Categoria;Problema;Detalhe;Peças;Correção proposta;Situação");
            foreach (var i in list.OrderBy(i => i.Ignored).ThenBy(i => i.Severity == Severity.Erro ? 0 : 1).ThenBy(i => i.Category, StringComparer.Ordinal))
                sb.AppendLine(string.Join(";", i.Severity == Severity.Erro ? "ERRO" : i.Severity == Severity.Atencao ? "ATENÇÃO" : "OK", S(i.Category), S(i.Title), S(i.Detail),
                    i.Handles.Count.ToString(), S(i.FixLabel), i.Ignored ? "ignorado" : "aberto"));
            return sb.ToString();
        }
    }

    // ============================================================ MACROS: vigas secundárias

    public static class Secondary
    {
        /// <summary>Posições (0..1) de n vigas igualmente espaçadas entre os apoios, sem contar as pontas.</summary>
        public static List<double> Fractions(int n) => Enumerable.Range(1, Math.Max(0, n)).Select(i => i / (double)(n + 1)).ToList();

        /// <summary>Quantas vigas para o espaçamento não passar de <paramref name="maxSpacing"/> num vão <paramref name="span"/>.</summary>
        public static int CountFor(double span, double maxSpacing) => maxSpacing <= 0 || span <= maxSpacing ? 0 : (int)Math.Ceiling(span / maxSpacing - 1e-9) - 1;
    }

    // ============================================================ BIM: exportar IFC

    /// <summary>
    /// Exporta as barras do modelo em IFC 2x3 (coordination view): cada peça é um IfcColumn, IfcBeam ou IfcMember com a seção
    /// do catálogo extrudada no comprimento, com marca, perfil e material. Chapas e parafusos das ligações não vão.
    /// </summary>
    public static class IfcWriter
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const string B64 = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_$";

        public static string Guid22(string hex32)
        {
            Guid g; if (!Guid.TryParseExact(hex32, "N", out g)) g = Guid.NewGuid();
            var b = g.ToByteArray(); var sb = new StringBuilder();
            // 128 bits em 22 caracteres de 6 bits (o primeiro leva só 2 bits)
            sb.Append(B64[b[0] >> 6 & 3]); sb.Append(B64[b[0] & 63]);
            for (int i = 1; i < 16; i += 3)
            {
                int n = b[i] << 16 | b[i + 1] << 8 | b[i + 2];
                sb.Append(B64[n >> 18 & 63]); sb.Append(B64[n >> 12 & 63]); sb.Append(B64[n >> 6 & 63]); sb.Append(B64[n & 63]);
            }
            return sb.ToString();
        }

        static string T(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "")
                if (c == '\'') sb.Append("''"); else if (c == '\\') sb.Append("\\\\");
                else if (c < 32) sb.Append(' '); else if (c < 127) sb.Append(c);
                else sb.Append("\\X2\\" + ((int)c).ToString("X4") + "\\X0\\");
            return "'" + sb + "'";
        }
        static string N(double v) { string s = Math.Round(v, 4).ToString("0.0###", Inv); return s == "-0.0" ? "0.0" : s; }

        /// <summary>Eixos locais da peça, iguais aos do modelo: z ao longo da peça, y para cima da seção.</summary>
        public static void Axes(MemberSnap m, out double[] x, out double[] z)
        {
            double dx = m.X2 - m.X1, dy = m.Y2 - m.Y1, dz = m.Z2 - m.Z1, l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (l < 1e-9) { x = new[] { 1.0, 0, 0 }; z = new[] { 0, 0, 1.0 }; return; }
            z = new[] { dx / l, dy / l, dz / l };
            double[] up;
            if (Math.Abs(z[2]) > 0.999) up = new[] { 0, 1.0, 0 };
            else { up = new[] { -z[0] * z[2], -z[1] * z[2], 1 - z[2] * z[2] }; Norm(up); }
            double a = m.Data.RotationDeg * Math.PI / 180;
            if (Math.Abs(a) > 1e-9)
            {   // Rodrigues em torno de z (up é perpendicular a z)
                var k = Cross(z, up);
                up = new[] { up[0] * Math.Cos(a) + k[0] * Math.Sin(a), up[1] * Math.Cos(a) + k[1] * Math.Sin(a), up[2] * Math.Cos(a) + k[2] * Math.Sin(a) };
            }
            x = Cross(up, z); Norm(x);
        }
        static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        static void Norm(double[] v) { double l = Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]); if (l > 1e-12) { v[0] /= l; v[1] /= l; v[2] /= l; } }

        public static string Write(ModelSnapshot snap, string arquivo, DateTime quando, out int exportadas, out int semPerfil)
        {
            var sb = new StringBuilder(); int id = 0; exportadas = 0; semPerfil = 0;
            int E(string body) { id++; sb.Append('#').Append(id).Append("= ").Append(body).AppendLine(";"); return id; }
            string obra = string.IsNullOrWhiteSpace(snap.Project.Info.Obra) ? "Obra" : snap.Project.Info.Obra;
            var head = new StringBuilder();
            head.AppendLine("ISO-10303-21;").AppendLine("HEADER;");
            head.AppendLine("FILE_DESCRIPTION(('ViewDefinition [CoordinationView_V2.0]'),'2;1');");
            head.AppendLine($"FILE_NAME({T(arquivo)},'{quando:yyyy-MM-ddTHH:mm:ss}',(''),('HN Engenharia'),'HN METAL DET','HN METAL DET','');");
            head.AppendLine("FILE_SCHEMA(('IFC2X3'));").AppendLine("ENDSEC;").AppendLine("DATA;");

            int org = E("IFCORGANIZATION($,'HN Engenharia',$,$,$)");
            int per = E("IFCPERSON($,$,$,$,$,$,$,$)");
            int po = E($"IFCPERSONANDORGANIZATION(#{per},#{org},$)");
            int app = E($"IFCAPPLICATION(#{org},'2','HN METAL DET','HNMETALDET')");
            int oh = E($"IFCOWNERHISTORY(#{po},#{app},$,.ADDED.,$,$,$,{(long)(quando - new DateTime(1970, 1, 1)).TotalSeconds})");
            int o = E("IFCCARTESIANPOINT((0.0,0.0,0.0))");
            int dz = E("IFCDIRECTION((0.0,0.0,1.0))");
            int dx = E("IFCDIRECTION((1.0,0.0,0.0))");
            int wcs = E($"IFCAXIS2PLACEMENT3D(#{o},#{dz},#{dx})");
            int ctx = E($"IFCGEOMETRICREPRESENTATIONCONTEXT($,'Model',3,1.0E-5,#{wcs},$)");
            int u1 = E("IFCSIUNIT(*,.LENGTHUNIT.,.MILLI.,.METRE.)");
            int u2 = E("IFCSIUNIT(*,.AREAUNIT.,$,.SQUARE_METRE.)");
            int u3 = E("IFCSIUNIT(*,.VOLUMEUNIT.,$,.CUBIC_METRE.)");
            int u4 = E("IFCSIUNIT(*,.PLANEANGLEUNIT.,$,.RADIAN.)");
            int u5 = E("IFCSIUNIT(*,.MASSUNIT.,.KILO.,.GRAM.)");
            int us = E($"IFCUNITASSIGNMENT((#{u1},#{u2},#{u3},#{u4},#{u5}))");
            int proj = E($"IFCPROJECT('{Guid22(Guid.NewGuid().ToString("N"))}',#{oh},{T(obra)},$,$,$,$,(#{ctx}),#{us})");
            int lp0 = E($"IFCLOCALPLACEMENT($,#{wcs})");
            int site = E($"IFCSITE('{Guid22(Guid.NewGuid().ToString("N"))}',#{oh},'Terreno',$,$,#{lp0},$,$,.ELEMENT.,$,$,$,$,$)");
            int lp1 = E($"IFCLOCALPLACEMENT(#{lp0},#{wcs})");
            int bld = E($"IFCBUILDING('{Guid22(Guid.NewGuid().ToString("N"))}',#{oh},{T(obra)},$,$,#{lp1},$,$,.ELEMENT.,$,$,$)");
            int lp2 = E($"IFCLOCALPLACEMENT(#{lp1},#{wcs})");
            int sto = E($"IFCBUILDINGSTOREY('{Guid22(Guid.NewGuid().ToString("N"))}',#{oh},'Estrutura',$,$,#{lp2},$,$,.ELEMENT.,0.0)");
            E($"IFCRELAGGREGATES('{Guid22(Guid.NewGuid().ToString("N"))}',#{oh},$,$,#{proj},(#{site}))");
            E($"IFCRELAGGREGATES('{Guid22(Guid.NewGuid().ToString("N"))}',#{oh},$,$,#{site},(#{bld}))");
            E($"IFCRELAGGREGATES('{Guid22(Guid.NewGuid().ToString("N"))}',#{oh},$,$,#{bld},(#{sto}))");

            var elems = new List<int>();
            var byMat = new Dictionary<string, List<int>>();
            var profCache = new Dictionary<string, List<int>>();
            int ext = E("IFCDIRECTION((0.0,0.0,1.0))");
            int p2o = E("IFCCARTESIANPOINT((0.0,0.0))");
            int ax2 = E($"IFCAXIS2PLACEMENT2D(#{p2o},$)");
            foreach (var m in snap.Members)
            {
                var p = Catalog.Find(m.Data.Profile);
                double len = Math.Sqrt(Math.Pow(m.X2 - m.X1, 2) + Math.Pow(m.Y2 - m.Y1, 2) + Math.Pow(m.Z2 - m.Z1, 2));
                if (p == null || len < 1) { semPerfil++; continue; }
                string key = p.Name + "|" + m.Data.Justify;
                if (!profCache.TryGetValue(key, out var profs))
                {
                    profs = new List<int>();
                    var loops = SectionGeometry.Loops(p, m.Data.Justify);
                    int Curve(Loop l)
                    {
                        if (l.IsCircle)
                        {
                            int c = E($"IFCCARTESIANPOINT(({N(l.Center.X)},{N(l.Center.Y)}))");
                            int a2 = E($"IFCAXIS2PLACEMENT2D(#{c},$)");
                            return E($"IFCCIRCLE(#{a2},{N(l.Radius)})");
                        }
                        var ids = l.Points.Select(q => E($"IFCCARTESIANPOINT(({N(q.X)},{N(q.Y)}))")).ToList();
                        ids.Add(ids[0]);
                        return E($"IFCPOLYLINE(({string.Join(",", ids.Select(i => "#" + i))}))");
                    }
                    var holes = loops.Where(l => l.Hole).ToList();
                    foreach (var outer in loops.Where(l => !l.Hole))
                    {
                        int oc = Curve(outer);
                        // os vazios (tubo) pertencem ao único contorno externo; perfis de várias partes (composto) não têm vazios
                        if (holes.Count > 0 && loops.Count(l => !l.Hole) == 1)
                            profs.Add(E($"IFCARBITRARYPROFILEDEFWITHVOIDS(.AREA.,{T(p.Name)},#{oc},({string.Join(",", holes.Select(h => "#" + Curve(h)))}))"));
                        else profs.Add(E($"IFCARBITRARYCLOSEDPROFILEDEF(.AREA.,{T(p.Name)},#{oc})"));
                    }
                    profCache[key] = profs;
                }
                if (profs.Count == 0) { semPerfil++; continue; }
                Axes(m, out var ax, out var az);
                int pt = E($"IFCCARTESIANPOINT(({N(m.X1)},{N(m.Y1)},{N(m.Z1)}))");
                int dZ = E($"IFCDIRECTION(({N(az[0])},{N(az[1])},{N(az[2])}))");
                int dX = E($"IFCDIRECTION(({N(ax[0])},{N(ax[1])},{N(ax[2])}))");
                int pl = E($"IFCAXIS2PLACEMENT3D(#{pt},#{dZ},#{dX})");
                int lp = E($"IFCLOCALPLACEMENT(#{lp2},#{pl})");
                var solids = profs.Select(pr => E($"IFCEXTRUDEDAREASOLID(#{pr},#{wcs},#{ext},{N(len)})")).ToList();
                int rep = E($"IFCSHAPEREPRESENTATION(#{ctx},'Body','SweptSolid',({string.Join(",", solids.Select(i => "#" + i))}))");
                int pds = E($"IFCPRODUCTDEFINITIONSHAPE($,$,(#{rep}))");
                string tipo = m.Data.Kind == MemberKind.Pilar ? "IFCCOLUMN" : m.Data.Kind == MemberKind.Viga ? "IFCBEAM" : "IFCMEMBER";
                string nome = string.IsNullOrWhiteSpace(m.Data.Mark) ? p.Name : m.Data.Mark.Trim() + " · " + p.Name;
                int el = E($"{tipo}('{Guid22(m.Data.Id)}',#{oh},{T(nome)},{T(Roles.Of(m.Data))},{T(p.Name)},#{lp},#{pds},{T(m.Data.Mark ?? "")})");
                elems.Add(el); exportadas++;
                string mat = string.IsNullOrWhiteSpace(m.Data.Material) ? "Aço" : m.Data.Material.Trim();
                if (!byMat.TryGetValue(mat, out var lm)) byMat[mat] = lm = new List<int>();
                lm.Add(el);
            }
            for (int i = 0; i < elems.Count; i += 500)
                E($"IFCRELCONTAINEDINSPATIALSTRUCTURE('{Guid22(Guid.NewGuid().ToString("N"))}',#{oh},$,$,({string.Join(",", elems.Skip(i).Take(500).Select(e => "#" + e))}),#{sto})");
            foreach (var kv in byMat)
            {
                int mt = E($"IFCMATERIAL({T(kv.Key)})");
                E($"IFCRELASSOCIATESMATERIAL('{Guid22(Guid.NewGuid().ToString("N"))}',#{oh},$,$,({string.Join(",", kv.Value.Select(e => "#" + e))}),#{mt})");
            }
            return head.ToString() + sb + "ENDSEC;" + Environment.NewLine + "END-ISO-10303-21;" + Environment.NewLine;
        }
    }
}
