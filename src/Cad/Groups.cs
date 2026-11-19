using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;

namespace HnMetal.Cad
{
    /// <summary>Uma sugestão de agrupamento (aba Grupos / HN_GRUPOS).</summary>
    public class GroupSuggestion
    {
        public string Category = "", Name = "", Description = "";
        public List<string> Handles = new List<string>();
        /// <summary>handle → nome do grupo a gravar (num conjunto, cada função vira um subgrupo).</summary>
        public Dictionary<string, string> Assign = new Dictionary<string, string>();
        public bool Informative;   // ligações: só informa (são editadas em lote pelo Editar ligação)
        public bool Selected = true;
    }

    /// <summary>
    /// Grupos de peças iguais: ao alterar uma peça agrupada o programa pergunta se aplica às demais.
    /// As sugestões procuram treliças/pórticos iguais (subgrupos por função), pilares iguais,
    /// peças soltas iguais (função + perfil + comprimento) e ligações iguais.
    /// </summary>
    public static class Groups
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Todas as peças de um grupo.</summary>
        public static List<ObjectId> Members(Database db, Transaction tr, string group)
        {
            var r = new List<ObjectId>();
            if (string.IsNullOrEmpty(group)) return r;
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                if (br == null) continue;
                var m = DwgStore.ReadMember(br, tr);
                if (m != null && m.Group == group) r.Add(id);
            }
            return r;
        }

        /// <summary>
        /// Acrescenta à seleção as outras peças dos grupos envolvidos, se o usuário confirmar.
        /// ask(mensagem) → true para incluir.
        /// </summary>
        public static List<ObjectId> Expand(Database db, List<ObjectId> ids, Func<string, bool> ask)
        {
            var extra = new List<ObjectId>();
            var names = new List<string>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var set = new HashSet<ObjectId>(ids);
                var groups = new HashSet<string>();
                foreach (var id in ids)
                {
                    var m = DwgStore.ReadMember((Entity)tr.GetObject(id, OpenMode.ForRead), tr);
                    if (m != null && !string.IsNullOrEmpty(m.Group)) groups.Add(m.Group);
                }
                foreach (var g in groups)
                {
                    var others = Members(db, tr, g).Where(x => !set.Contains(x)).ToList();
                    if (others.Count == 0) continue;
                    extra.AddRange(others);
                    names.Add($"{g} (+{others.Count})");
                }
                tr.Commit();
            }
            if (extra.Count == 0) return ids;
            string msg = $"As peças selecionadas pertencem a grupo(s) de peças iguais:\n\n  {string.Join("\n  ", names.Take(8))}\n\n" +
                         $"Aplicar a alteração também às outras {extra.Count} peça(s) do grupo?";
            return ask(msg) ? ids.Concat(extra).Distinct().ToList() : ids;
        }

        public static int SetGroup(Database db, IEnumerable<KeyValuePair<string, string>> assign)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var kv in assign)
                {
                    var id = AuditRunner.IdOf(db, kv.Key);
                    if (id.IsNull) continue;
                    var br = tr.GetObject(id, OpenMode.ForWrite) as BlockReference;
                    var m = br == null ? null : DwgStore.ReadMember(br, tr);
                    if (m == null) continue;
                    m.Group = kv.Value ?? "";
                    DwgStore.WriteMember(br, tr, m);
                    n++;
                }
                tr.Commit();
            }
            return n;
        }

        // ------------------------------------------------------------------ sugestões

        public static List<GroupSuggestion> Suggest(ModelSnapshot snap)
        {
            var r = new List<GroupSuggestion>();
            var used = new HashSet<string>();
            var ms = snap.Members;

            // 1) conjuntos planos iguais (treliças, pórticos, pilares treliçados): peças num mesmo plano vertical X = cte ou Y = cte
            foreach (int axis in new[] { 0, 1 })
            {
                var planar = ms.Where(m => IsAssemblyRole(Roles.Of(m.Data)) &&
                    Math.Abs((axis == 0 ? m.X1 - m.X2 : m.Y1 - m.Y2)) < 5).ToList();
                var byPlane = planar.GroupBy(m => Math.Round((axis == 0 ? m.X1 : m.Y1) / 10.0) * 10.0)
                                    .Where(g => g.Count() >= 3).ToList();
                var sigs = byPlane.Select(g => Tuple.Create(g.Key, g.ToList(), Signature(g.ToList(), axis))).ToList();
                int k = 1;
                foreach (var same in sigs.GroupBy(t => t.Item3).Where(g => g.Count() >= 2))
                {
                    var planes = same.ToList();
                    if (planes.SelectMany(p => p.Item2).Any(m => used.Contains(m.Handle))) continue;
                    bool truss = planes[0].Item2.Any(m => { var ro = Roles.Of(m.Data); return ro == Roles.BanzoSup || ro == Roles.Diagonal; });
                    string baseName = (truss ? "TR" : "PO") + k++;
                    var s = new GroupSuggestion
                    {
                        Category = truss ? "Treliças iguais" : "Pórticos iguais",
                        Name = baseName,
                        Description = $"{planes.Count} conjuntos iguais em {(axis == 0 ? "X" : "Y")} = " +
                                      string.Join(", ", planes.Take(6).Select(p => (p.Item1 / 1000).ToString("0.00", Inv) + " m")) +
                                      (planes.Count > 6 ? "…" : "") + ". Cada função (banzo superior, diagonais…) vira um subgrupo."
                    };
                    foreach (var p in planes)
                        foreach (var m in p.Item2)
                        {
                            s.Handles.Add(m.Handle);
                            s.Assign[m.Handle] = $"{baseName} · {Roles.Of(m.Data)}";
                            used.Add(m.Handle);
                        }
                    r.Add(s);
                }
            }

            // 2) pilares iguais
            foreach (var g in ms.Where(m => !used.Contains(m.Handle) && Roles.Of(m.Data) == Roles.Pilar)
                                .GroupBy(m => m.Data.Profile + "|" + Math.Round(m.Data.Length / 10) + "|" + m.Data.RotationDeg.ToString("0", Inv))
                                .Where(g => g.Count() >= 2))
            {
                var f = g.First().Data;
                var s = new GroupSuggestion
                {
                    Category = "Pilares iguais", Name = $"P {f.Profile} L{f.Length:0}",
                    Description = $"{g.Count()} pilares {f.Profile} com {f.Length / 1000:0.00} m."
                };
                foreach (var m in g) { s.Handles.Add(m.Handle); s.Assign[m.Handle] = s.Name; used.Add(m.Handle); }
                r.Add(s);
            }

            // 3) peças soltas iguais (função + perfil + comprimento)
            foreach (var g in ms.Where(m => !used.Contains(m.Handle))
                                .GroupBy(m => Roles.Of(m.Data) + "|" + m.Data.Profile + "|" + Math.Round(m.Data.Length / 10))
                                .Where(g => g.Count() >= 3)
                                .OrderByDescending(g => g.Count()))
            {
                var f = g.First().Data;
                string role = Roles.Of(f);
                var s = new GroupSuggestion
                {
                    Category = "Peças soltas iguais", Name = $"{role} {f.Profile} L{f.Length:0}",
                    Description = $"{g.Count()} × {role.ToLowerInvariant()} {f.Profile} com {f.Length / 1000:0.000} m."
                };
                foreach (var m in g) { s.Handles.Add(m.Handle); s.Assign[m.Handle] = s.Name; }
                r.Add(s);
            }

            // 4) ligações iguais (informativo: Editar ligação oferece aplicar a todas)
            foreach (var g in snap.Parts.Where(p => p.Data.Hosts.Length > 0 && p.Data.Params.Length > 3 && ConnectionDefs.Get(p.Data.ConnType) != null)
                                        .GroupBy(p => p.Data.ConnType + "|" + PublicKey(ConnParams.Parse(p.Data.Params)))
                                        .Where(g => g.Count() >= 2))
            {
                var f = g.First().Data;
                r.Add(new GroupSuggestion
                {
                    Category = "Ligações iguais", Name = ConnectionDefs.TitleOf(f.ConnType), Informative = true, Selected = false,
                    Description = $"{g.Count()} ligações com os mesmos parâmetros. Ao usar Editar ligação em uma delas, o programa oferece aplicar a todas.",
                    Handles = g.Select(p => p.Handle).ToList()
                });
            }
            return r;
        }

        static bool IsAssemblyRole(string role) =>
            role == Roles.BanzoSup || role == Roles.BanzoInf || role == Roles.Diagonal || role == Roles.Montante ||
            role == Roles.Pilar || role == Roles.PilarTrel || role == Roles.Viga;

        /// <summary>Assinatura geométrica do conjunto no plano (coordenadas no plano, perfil e função), independente da posição.</summary>
        static string Signature(List<MemberSnap> ms, int axis)
        {
            double Along(MemberSnap m, int end) => axis == 0 ? (end == 0 ? m.Y1 : m.Y2) : (end == 0 ? m.X1 : m.X2);
            var parts = ms.Select(m =>
            {
                double a1 = Along(m, 0), a2 = Along(m, 1), z1 = m.Z1, z2 = m.Z2;
                if (a1 > a2 || (Math.Abs(a1 - a2) < 1 && z1 > z2)) { var t = a1; a1 = a2; a2 = t; t = z1; z1 = z2; z2 = t; }
                return $"{Roles.Of(m.Data)}:{m.Data.Profile}:{Math.Round(a1 / 5)}:{Math.Round(z1 / 5)}:{Math.Round(a2 / 5)}:{Math.Round(z2 / 5)}";
            }).OrderBy(x => x);
            return string.Join(";", parts);
        }

        /// <summary>Parâmetros "públicos" da ligação (os que começam com _ são do local: perfil hospedeiro, ponta...).</summary>
        public static string PublicKey(ConnParams p) =>
            string.Join(";", p.Values.Keys.Where(k => !k.StartsWith("_")).OrderBy(k => k).Select(k => k + "=" + p[k]));
    }
}
