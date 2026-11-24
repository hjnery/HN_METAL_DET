using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>Peça em malha 3D lida do DXF do CYPE 3D, já reduzida a eixo + seção.</summary>
    public class DxfPiece
    {
        public string Layer = "";
        public V3 A, B;                     // eixo, pelo centro da caixa da seção
        public V3 E1, E2;                   // eixos da seção (E1 horizontal)
        public double W, H, T;              // caixa da seção em E1 × E2 e espessura medida
        public int Multiple = 1;            // 2 = perfil duplo (duas cantoneiras)
        public double Gap;                  // distância livre entre as faces de dentro das duas peças
        public double Leg;                  // aba da cantoneira
        public string Shape = "";           // "L", "2L", "U", "I", "?"
        public double Length => A.Dist(B);
    }

    /// <summary>
    /// Leitor do DXF 3D exportado pelo CYPE 3D ("Tela atual"): as barras, as chapas de ancoragem e os chumbadores vêm
    /// como malhas (POLYLINE polyface) em camadas PIEZA / PLACA_BASE / PERNOS. O arquivo não traz nome de perfil nem
    /// texto: o perfil é reconhecido pela geometria da seção (e confirmado pelo STP, quando ele é dado junto).
    /// É o único arquivo do CYPE que traz as cantoneiras duplas e as ligações de apoio.
    /// </summary>
    public static class CypeDxf
    {
        public static bool LooksLike(string path)
        {
            try
            {
                if (!path.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase)) return false;
                using (var r = new StreamReader(path))
                {
                    char[] buf = new char[200000]; int n = r.Read(buf, 0, buf.Length);
                    string t = new string(buf, 0, n);
                    return t.Contains("PIEZA") || t.Contains("POLYLINE") || t.Contains("SECTION");
                }
            }
            catch { return false; }
        }

        class Mesh { public string Layer; public List<V3> V = new List<V3>(); }

        static List<Mesh> ReadMeshes(string path)
        {
            var res = new List<Mesh>(); var ic = CultureInfo.InvariantCulture;
            using (var r = new StreamReader(path))
            {
                string type = null, layer = ""; double x = 0, y = 0, z = 0; int flag = 0; bool inEnt = false; Mesh cur = null;
                void Flush()
                {
                    if (type == "POLYLINE") { cur = (flag & 64) != 0 ? new Mesh { Layer = layer } : null; }
                    else if (type == "VERTEX") { if (cur != null && (flag & 64) != 0 && (flag & 128) != 0) cur.V.Add(new V3(x, y, z)); }
                    else if (type == "SEQEND") { if (cur != null && cur.V.Count >= 6) res.Add(cur); cur = null; }
                }
                string c, v;
                while ((c = r.ReadLine()) != null && (v = r.ReadLine()) != null)
                {
                    c = c.Trim();
                    if (c == "0")
                    {
                        if (inEnt) Flush();
                        type = v.Trim(); inEnt = type == "POLYLINE" || type == "VERTEX" || type == "SEQEND";
                        layer = ""; x = y = z = 0; flag = 0;
                        continue;
                    }
                    if (!inEnt) continue;
                    switch (c)
                    {
                        case "8": layer = v.Trim(); break;
                        case "10": double.TryParse(v, NumberStyles.Float, ic, out x); break;
                        case "20": double.TryParse(v, NumberStyles.Float, ic, out y); break;
                        case "30": double.TryParse(v, NumberStyles.Float, ic, out z); break;
                        case "70": int.TryParse(v.Trim(), out flag); break;
                    }
                }
                if (inEnt) Flush();
            }
            return res;
        }

        static List<double> Distinct(IEnumerable<double> v, double tol)
        {
            var r = new List<double>();
            foreach (double q in v.OrderBy(a => a)) if (r.Count == 0 || q - r[r.Count - 1] > tol) r.Add(q);
            return r;
        }

        /// <summary>Espessura de uma seção de chapa dobrada/laminada: menor salto entre a face de fora e a de dentro.</summary>
        static double Thickness(List<double[]> pts)
        {
            double best = double.MaxValue;
            for (int k = 0; k < 2; k++)
            {
                var d = Distinct(pts.Select(p => p[k]), 0.25);
                if (d.Count < 2) continue;
                foreach (double g in new[] { d[1] - d[0], d[d.Count - 1] - d[d.Count - 2] })
                    if (g >= 0.8 && g < best) best = g;
            }
            return best == double.MaxValue ? 0 : best;
        }

        static DxfPiece Analyze(Mesh m, double k)
        {
            var V = m.V.Select(q => q * k).ToList();
            // eixo: direção de maior extensão (iteração de potência na covariância)
            V3 c = new V3(V.Average(q => q.X), V.Average(q => q.Y), V.Average(q => q.Z));
            double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            foreach (var q in V) { var d = q - c; xx += d.X * d.X; xy += d.X * d.Y; xz += d.X * d.Z; yy += d.Y * d.Y; yz += d.Y * d.Z; zz += d.Z * d.Z; }
            V3 ax = new V3(1, 0.9, 0.8).Unit;
            for (int i = 0; i < 60; i++) ax = new V3(xx * ax.X + xy * ax.Y + xz * ax.Z, xy * ax.X + yy * ax.Y + yz * ax.Z, xz * ax.X + yz * ax.Y + zz * ax.Z).Unit;
            // barras de pórtico plano ficam alinhadas aos eixos ou inclinadas num plano vertical: limpa o ruído
            if (Math.Abs(ax.X) < 0.002) ax = new V3(0, ax.Y, ax.Z).Unit;
            if (Math.Abs(ax.Y) < 0.002) ax = new V3(ax.X, 0, ax.Z).Unit;
            if (Math.Abs(ax.Z) < 0.002) ax = new V3(ax.X, ax.Y, 0).Unit;
            if (ax.Z < -1e-9 || (Math.Abs(ax.Z) < 1e-9 && (ax.Y < -1e-9 || (Math.Abs(ax.Y) < 1e-9 && ax.X < 0)))) ax = ax * -1;
            V3 e1 = Math.Abs(ax.Z) > 0.9 ? new V3(1, 0, 0) : new V3(0, 0, 1).Cross(ax).Unit;
            e1 = (e1 - ax * e1.Dot(ax)).Unit;
            V3 e2 = ax.Cross(e1).Unit;
            double t0 = V.Min(q => (q - c).Dot(ax)), t1 = V.Max(q => (q - c).Dot(ax));
            var all = V.Select(q => new[] { (q - c).Dot(e1), (q - c).Dot(e2) }).ToList();
            double a0 = all.Min(q => q[0]), a1 = all.Max(q => q[0]), b0 = all.Min(q => q[1]), b1 = all.Max(q => q[1]);
            V3 mid = c + e1 * ((a0 + a1) / 2) + e2 * ((b0 + b1) / 2);
            var pc = new DxfPiece { Layer = m.Layer, A = mid + ax * t0, B = mid + ax * t1, E1 = e1, E2 = e2, W = a1 - a0, H = b1 - b0 };
            // seção: vértices de uma ponta
            var end = V.Where(q => (q - c).Dot(ax) - t0 < 0.6).Select(q => new[] { (q - c).Dot(e1), (q - c).Dot(e2) }).ToList();
            if (end.Count < 4) end = all;
            // duas cantoneiras: dois grupos de 6 pontos, cada um num quadrado (aba × aba), separados em E1 ou E2
            pc.Shape = "?"; pc.T = Thickness(end);
            for (int axisK = 0; axisK < 2 && pc.Multiple == 1; axisK++)
            {
                var srt = end.OrderBy(q => q[axisK]).ToList();
                double bestGap = 0; int cut = -1;
                for (int i = 0; i + 1 < srt.Count; i++) { double g = srt[i + 1][axisK] - srt[i][axisK]; if (g > bestGap) { bestGap = g; cut = i; } }
                if (cut < 0 || bestGap < 6) continue;
                var g1 = srt.Take(cut + 1).ToList(); var g2 = srt.Skip(cut + 1).ToList();
                bool Sq(List<double[]> g, out double leg)
                {
                    double w = g.Max(q => q[0]) - g.Min(q => q[0]), h = g.Max(q => q[1]) - g.Min(q => q[1]);
                    leg = Math.Max(w, h);
                    return g.Count >= 5 && g.Count <= 8 && Math.Min(w, h) > 0.6 * leg;
                }
                if (Sq(g1, out double l1) && Sq(g2, out double l2) && Math.Abs(l1 - l2) < 2)
                {
                    pc.Multiple = 2; pc.Shape = "2L"; pc.Leg = (l1 + l2) / 2; pc.Gap = bestGap;
                    pc.T = Math.Min(Thickness(g1), Thickness(g2));
                }
            }
            if (pc.Multiple == 1)
            {
                double w = pc.W, h = pc.H;
                bool symA = Math.Abs(Distinct(end.Select(q => q[0]), 0.25).Count % 2) >= 0;   // sem uso: a forma sai pelas medidas
                if (end.Count >= 5 && end.Count <= 8 && Math.Min(w, h) > 0.6 * Math.Max(w, h) && pc.T > 0 && pc.T < 0.3 * Math.Max(w, h)) { pc.Shape = "L"; pc.Leg = Math.Max(w, h); }
                else
                {
                    // U: os pontos de uma das faces largas somem de um lado (aberto); I: simétrico nos dois eixos
                    double cx = (end.Min(q => q[0]) + end.Max(q => q[0])) / 2, cy = (end.Min(q => q[1]) + end.Max(q => q[1])) / 2;
                    double mx = end.Average(q => q[0]) - cx, my = end.Average(q => q[1]) - cy;
                    pc.Shape = Math.Abs(mx) > 0.03 * w || Math.Abs(my) > 0.03 * h ? "U" : "I";
                }
            }
            return pc;
        }

        /// <summary>Perfil do catálogo que casa com a seção medida na malha (null se nenhum chega perto).</summary>
        public static Profile Match(DxfPiece pc)
        {
            Profile best = null; double be = double.MaxValue;
            foreach (var p in Catalog.AllProfiles)
            {
                double e;
                if (pc.Shape == "L" || pc.Shape == "2L")
                {
                    if (p.Shape != ShapeKind.L) continue;
                    e = Math.Abs(Math.Max(p.Bf, p.D) - pc.Leg) + 3 * Math.Abs(p.T - pc.T) + Math.Abs(p.Bf - p.D);
                    if (Math.Abs(Math.Max(p.Bf, p.D) - pc.Leg) > 2.5) continue;
                }
                else if (pc.Shape == "U")
                {
                    if (p.Shape != ShapeKind.U && p.Shape != ShapeKind.UD && p.Shape != ShapeKind.UE) continue;
                    double d = Math.Max(pc.W, pc.H), b = Math.Min(pc.W, pc.H);
                    if (Math.Abs(p.D - d) > 2.5 || Math.Abs(p.Bf - b) > 2.5) continue;
                    double t = p.Shape == ShapeKind.U ? p.Tw : p.T;
                    e = Math.Abs(p.D - d) + Math.Abs(p.Bf - b) + 3 * Math.Abs(t - pc.T) + (p.Shape == ShapeKind.UE ? 1.5 : 0);
                }
                else if (pc.Shape == "I")
                {
                    if (p.Shape != ShapeKind.I) continue;
                    double d = Math.Max(pc.W, pc.H), b = Math.Min(pc.W, pc.H);
                    if (Math.Abs(p.D - d) > 3 || Math.Abs(p.Bf - b) > 3) continue;
                    e = Math.Abs(p.D - d) + Math.Abs(p.Bf - b) + 2 * Math.Abs(p.Tf - pc.T);
                }
                else continue;
                if (e < be) { be = e; best = p; }
            }
            return best;
        }

        /// <summary>
        /// Lê o DXF 3D e monta o modelo de barras + chapas de ancoragem. "stp" (opcional) é o mesmo modelo em CIS/2:
        /// dá o nome exato e o material dos perfis que ele contém e diz se os nós estão na face de fora dos banzos.
        /// </summary>
        public static CisModel Read(string path, CisModel stp = null)
        {
            var meshes = ReadMeshes(path);
            var m = new CisModel { Source = "CYPE 3D (DXF 3D" + (stp != null ? " + STP" : "") + ")" };
            if (meshes.Count == 0) { m.Log.Add("DXF sem malhas 3D (POLYLINE polyface). No CYPE 3D exporte a vista 3D (Tela atual) em DXF."); return m; }
            double ext = meshes.SelectMany(q => q.V).Max(q => Math.Max(Math.Abs(q.X), Math.Max(Math.Abs(q.Y), Math.Abs(q.Z))));
            double k = ext < 500 ? 1000 : 1;                    // CYPE exporta em metros
            m.UnitToMm = k;
            bool IsAnchor(Mesh q) => q.Layer.ToUpperInvariant().Contains("PERNO");
            bool IsPlate(Mesh q) => q.Layer.ToUpperInvariant().Contains("PLACA") && !IsAnchor(q);
            var pieces = meshes.Where(q => !IsPlate(q) && !IsAnchor(q)).Select(q => Analyze(q, k)).ToList();

            // ---- barras
            var nodes = new List<CisNode>(); var secs = new Dictionary<string, CisSection>();
            CisNode Node(V3 p)
            {
                var n = nodes.FirstOrDefault(q => Math.Abs(q.X - p.X) < 1 && Math.Abs(q.Y - p.Y) < 1 && Math.Abs(q.Z - p.Z) < 1);
                if (n == null) { n = new CisNode { Id = nodes.Count + 1, X = p.X, Y = p.Y, Z = p.Z }; nodes.Add(n); m.Nodes.Add(n); }
                return n;
            }
            V3 P(CisNode n) => new V3(n.X, n.Y, n.Z);
            int shortOnes = 0, unknown = 0, fromStp = 0;
            var chordLike = new List<Tuple<DxfPiece, CisBar>>();
            foreach (var pc in pieces)
            {
                if (pc.Length < Math.Max(pc.W, pc.H) * 1.2 || pc.Length < 200) { shortOnes++; continue; }   // toco: tratado adiante
                Profile prof = Match(pc); string mat = "";
                // STP do mesmo modelo: peça paralela, de mesmo comprimento, a menos de 60 mm → vale o perfil e o material dele
                if (stp != null && pc.Multiple == 1)
                {
                    V3 d = (pc.B - pc.A).Unit; V3 mid = (pc.A + pc.B) * 0.5;
                    foreach (var sb in stp.Bars)
                    {
                        V3 a = P(sb.N1), b = P(sb.N2);
                        if (Math.Abs(a.Dist(b) - pc.Length) > 5 || Math.Abs((b - a).Unit.Dot(d)) < 0.999) continue;
                        V3 off = (a + b) * 0.5 - mid;
                        if (off.Len > 60) continue;
                        var sp = Catalog.Find(sb.Section?.Mapped);
                        if (sp != null) { prof = sp; mat = sb.Material ?? ""; fromStp++; }
                        break;
                    }
                }
                if (prof == null) { unknown++; continue; }
                string sname = (pc.Multiple == 2 ? "2x" : "") + prof.Name;
                if (!secs.TryGetValue(sname, out var sec)) { sec = new CisSection { Id = secs.Count + 1, Name = sname + " (pela geometria do DXF)", Mapped = prof.Name, Multiple = pc.Multiple, Gap = pc.Gap }; secs[sname] = sec; m.Sections.Add(sec); }
                sec.Count++;
                var bar = new CisBar { Id = m.Bars.Count + 1, Name = "D" + (m.Bars.Count + 1), N1 = Node(pc.A), N2 = Node(pc.B), Section = sec, Multiple = pc.Multiple, Gap = pc.Gap, Material = mat };
                m.Bars.Add(bar);
                if (pc.Shape == "U") chordLike.Add(Tuple.Create(pc, bar));
            }
            // tocos de banzo (peça curta colada na ponta de um banzo, mesma seção): o banzo é esticado até a ponta do toco
            foreach (var pc in pieces.Where(q => q.Length < Math.Max(q.W, q.H) * 1.2 || q.Length < 200))
            {
                V3 c = (pc.A + pc.B) * 0.5;
                foreach (var cb in chordLike)
                {
                    V3 a = P(cb.Item2.N1), b = P(cb.Item2.N2); V3 d = (b - a).Unit;
                    if (Math.Abs(d.Z) > 0.3) continue;
                    V3 rel = c - a; double s = rel.Dot(d); V3 perp = rel - d * s;
                    if (perp.Len > 90) continue;
                    // extensão do toco na direção do banzo
                    V3 pa = (pc.B - pc.A).Unit;
                    double half = (Math.Abs(d.Dot(pa)) * pc.Length + Math.Abs(d.Dot(pc.E1)) * pc.W + Math.Abs(d.Dot(pc.E2)) * pc.H) / 2;
                    double L = a.Dist(b);
                    if (s < 0 && s + half > -60) { cb.Item2.N1 = Node(a + d * (s - half)); m.Log.Add($"Toco de banzo de {2 * half:0} mm incorporado ao banzo (ponta inicial)."); break; }
                    if (s > L && s - half < L + 60) { cb.Item2.N2 = Node(a + d * (s + half)); m.Log.Add($"Toco de banzo de {2 * half:0} mm incorporado ao banzo (ponta final)."); break; }
                }
            }

            Classify(m);

            // ---- chapas de ancoragem e chumbadores
            var plateMeshes = meshes.Where(IsPlate).ToList(); var anchorMeshes = meshes.Where(IsAnchor).ToList();
            foreach (var pm in plateMeshes)
            {
                var V = pm.V.Select(q => q * k).ToList();
                V3 lo = new V3(V.Min(q => q.X), V.Min(q => q.Y), V.Min(q => q.Z)), hi = new V3(V.Max(q => q.X), V.Max(q => q.Y), V.Max(q => q.Z));
                double[] dim = { hi.X - lo.X, hi.Y - lo.Y, hi.Z - lo.Z };
                int kn = dim[0] <= dim[1] && dim[0] <= dim[2] ? 0 : dim[1] <= dim[2] ? 1 : 2;
                V3[] axes = { new V3(1, 0, 0), new V3(0, 1, 0), new V3(0, 0, 1) };
                V3 n = axes[kn]; V3 u = kn == 2 ? axes[0] : (kn == 0 ? axes[1] : axes[0]); V3 v = n.Cross(u).Unit;
                var pl = new CisPlate { Center = (lo + hi) * 0.5, T = dim[kn], U = u, V = v, W = Math.Abs((hi - lo).Dot(u)), H = Math.Abs((hi - lo).Dot(v)) };
                // chumbadores desta chapa: a malha de PERNOS mais próxima
                var am = anchorMeshes.OrderBy(a => a.V.Min(q => (q * k).Dist(pl.Center))).FirstOrDefault();
                if (am != null && am.V.Min(q => (q * k).Dist(pl.Center)) < 400)
                {
                    var A = am.V.Select(q => q * k).ToList();
                    double far = A.OrderByDescending(q => Math.Abs((q - pl.Center).Dot(n))).Select(q => (q - pl.Center).Dot(n)).First();
                    V3 into = n * Math.Sign(far);                         // da chapa para dentro do concreto
                    pl.Normal = into * -1;
                    double len = Math.Abs(far) - pl.T / 2;
                    // fuste: pontos junto da chapa, agrupados no plano dela
                    var near = A.Where(q => (q - pl.Center).Dot(into) < pl.T / 2 + 40).Select(q => new[] { (q - pl.Center).Dot(u), (q - pl.Center).Dot(v) }).ToList();
                    var groups = new List<List<double[]>>();
                    foreach (var q in near)
                    {
                        var g = groups.FirstOrDefault(x => x.Any(w => Math.Sqrt((w[0] - q[0]) * (w[0] - q[0]) + (w[1] - q[1]) * (w[1] - q[1])) < 14));
                        if (g == null) groups.Add(new List<double[]> { q }); else g.Add(q);
                    }
                    // junta grupos que se tocam (o primeiro ponto pode ter aberto dois)
                    bool merged = true;
                    while (merged)
                    {
                        merged = false;
                        for (int i = 0; i < groups.Count && !merged; i++)
                            for (int j = i + 1; j < groups.Count && !merged; j++)
                                if (groups[i].Any(a => groups[j].Any(w => Math.Sqrt((w[0] - a[0]) * (w[0] - a[0]) + (w[1] - a[1]) * (w[1] - a[1])) < 14)))
                                { groups[i].AddRange(groups[j]); groups.RemoveAt(j); merged = true; }
                    }
                    // gancho: extensão lateral da malha além dos fustes
                    var lat = A.Select(q => new[] { (q - pl.Center).Dot(u), (q - pl.Center).Dot(v) }).ToList();
                    foreach (var g in groups.Where(g => g.Count >= 6))
                    {
                        double cu = (g.Min(q => q[0]) + g.Max(q => q[0])) / 2, cv = (g.Min(q => q[1]) + g.Max(q => q[1])) / 2;
                        double dia = Math.Max(g.Max(q => q[0]) - g.Min(q => q[0]), g.Max(q => q[1]) - g.Min(q => q[1]));
                        var an = new CisAnchor { At = pl.Center + into * (pl.T / 2) + u * cu + v * cv, D = dia, Length = len };
                        // pontos da malha na mesma "linha" do fuste, afastados dele: a perna do gancho
                        foreach (int ax in new[] { 0, 1 })
                        {
                            int ot = 1 - ax;
                            var row = lat.Where(q => Math.Abs(q[ot] - (ot == 0 ? cu : cv)) < dia * 0.8).Select(q => q[ax] - (ax == 0 ? cu : cv)).ToList();
                            if (row.Count == 0) continue;
                            double mn = row.Min(), mx = row.Max();
                            // só conta o que é desta âncora: até meio caminho da vizinha
                            double reach = Math.Abs(mn) > Math.Abs(mx) ? mn : mx;
                            if (Math.Abs(reach) > 1.8 * dia && Math.Abs(reach) < 12 * dia && Math.Abs(reach) > an.Leg)
                            { an.Leg = Math.Abs(reach) + dia / 2; an.Hook = true; an.HookDir = (ax == 0 ? u : v) * Math.Sign(reach); }
                        }
                        pl.Anchors.Add(an);
                    }
                }
                else pl.Normal = n;
                m.Plates.Add(pl);
            }
            m.Log.Insert(0, $"DXF 3D do CYPE: {pieces.Count} peças em malha → {m.Bars.Count} barras" + (fromStp > 0 ? $" ({fromStp} com perfil e material do STP)" : "") +
                $", {m.Plates.Count} chapa(s) de ancoragem com {m.Plates.Sum(q => q.Anchors.Count)} chumbador(es)." +
                (unknown > 0 ? $" {unknown} peça(s) sem perfil reconhecido." : ""));
            foreach (var s in m.Sections) m.Log.Add($"  {s.Count} × {s.Name} → {s.Mapped}");
            return m;
        }

        /// <summary>
        /// Função de cada barra pela geometria (o DXF não diz o que é o quê): U horizontal comprido = banzo (de cima ou de
        /// baixo pela cota), barra vertical entre banzos = montante, inclinada = diagonal; perfil I vertical = pilar.
        /// </summary>
        static void Classify(CisModel m)
        {
            V3 P(CisNode n) => new V3(n.X, n.Y, n.Z);
            var horizU = new List<CisBar>();
            foreach (var b in m.Bars)
            {
                var p = Catalog.Find(b.Section?.Mapped); V3 d = (P(b.N2) - P(b.N1)).Unit; double L = P(b.N1).Dist(P(b.N2));
                bool chan = p != null && (p.Shape == ShapeKind.U || p.Shape == ShapeKind.UD || p.Shape == ShapeKind.UE);
                bool ang = p != null && p.Shape == ShapeKind.L;
                if (Math.Abs(d.Z) > 0.98) b.Role = p != null && p.Shape == ShapeKind.I ? Roles.Pilar : Roles.Montante;
                else if (Math.Abs(d.Z) < 0.25 && chan && b.Multiple == 1 && L > 1500) { b.Role = "?banzo"; horizU.Add(b); }
                else if (ang || chan) b.Role = Roles.Diagonal;
                else b.Role = Math.Abs(d.Z) < 0.25 ? Roles.Viga : Roles.Barra;
            }
            // de cima ou de baixo: compara com a cota média das barras de alma ligadas ao mesmo plano
            var webs = m.Bars.Where(b => b.Role == Roles.Montante || b.Role == Roles.Diagonal).ToList();
            foreach (var b in horizU)
            {
                double zc = (b.N1.Z + b.N2.Z) / 2;
                var near = webs.Where(w => Math.Abs(w.N1.X - b.N1.X) < 200 || Math.Abs(w.N1.Y - b.N1.Y) < 200).ToList();
                if (near.Count == 0) { b.Role = Roles.Viga; continue; }
                double zm = near.Average(w => (w.N1.Z + w.N2.Z) / 2);
                b.Role = zc >= zm ? Roles.BanzoSup : Roles.BanzoInf;
            }
            // vão: direção em que os banzos correm
            var ch = m.Bars.Where(b => b.Role == Roles.BanzoSup || b.Role == Roles.BanzoInf).ToList();
            if (ch.Count > 0) m.SpanAlongY = ch.Sum(b => Math.Abs(b.N2.Y - b.N1.Y)) >= ch.Sum(b => Math.Abs(b.N2.X - b.N1.X));
        }
    }
}
