using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>Escolhe o leitor certo para os arquivos exportados do CYPE 3D.
    /// STP (CIS/2) traz perfil e aço exatos, mas só as barras simples; o DXF 3D traz TODAS as peças
    /// (cantoneiras duplas, chapas, chumbadores) como malha. Juntos dão o modelo completo.</summary>
    public static class CypeInput
    {
        static readonly string[] StpExt = { ".stp", ".step", ".cis", ".p21" };
        public static bool IsStp(string f) => StpExt.Contains(Path.GetExtension(f).ToLowerInvariant());
        public static bool IsDxf(string f) => Path.GetExtension(f).ToLowerInvariant() == ".dxf";

        /// <summary>Procura, na mesma pasta, o par (STP para um DXF, DXF para um STP). Mesmo nome primeiro; senão, o único da pasta.</summary>
        public static string FindPair(string file)
        {
            try
            {
                string dir = Path.GetDirectoryName(file); if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
                bool wantDxf = IsStp(file);
                if (!wantDxf && !IsDxf(file)) return null;
                var cands = Directory.GetFiles(dir).Where(f => wantDxf ? IsDxf(f) : IsStp(f)).ToList();
                if (wantDxf) cands = cands.Where(f => { try { return CypeDxf.LooksLike(f); } catch { return false; } }).ToList();
                string stem = Path.GetFileNameWithoutExtension(file);
                var same = cands.FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f), stem, StringComparison.OrdinalIgnoreCase));
                if (same != null) return same;
                return cands.Count == 1 ? cands[0] : null;
            }
            catch { return null; }
        }

        /// <summary>Lê um ou dois arquivos escolhidos. Devolve o modelo e, em <paramref name="hint"/>, o que faltou para ficar completo.</summary>
        public static CisModel Read(IList<string> files, out string hint)
        {
            hint = "";
            string html = files.FirstOrDefault(f => !IsStp(f) && !IsDxf(f) && CypeReport.LooksLike(f));
            if (html != null) return CypeReport.Read(html);
            string stp = files.FirstOrDefault(IsStp), dxf = files.FirstOrDefault(IsDxf);
            if (dxf != null && !CypeDxf.LooksLike(dxf))
            {
                hint = "O DXF escolhido não é o DXF 3D do CYPE (sem malhas 3D). No CYPE 3D use Arquivo › Exportar › DXF 3D.";
                dxf = null;
            }
            CisModel ms = null;
            if (stp != null) ms = CisModel.Read(stp);
            if (dxf != null)
            {
                if (ms == null) hint = "Só o DXF 3D: perfis reconhecidos pela geometria e aço padrão. Junte o STP (CIS/2) do mesmo modelo para perfil e aço exatos.";
                return CypeDxf.Read(dxf, ms);
            }
            if (ms != null)
            {
                if (hint == "") hint = "Só o STP: o CIS/2 do CYPE não traz cantoneiras duplas, chapas nem chumbadores. Junte o DXF 3D do mesmo modelo para vir a estrutura inteira.";
                return ms;
            }
            if (files.Count > 0) return CisModel.Read(files[0]);
            return new CisModel();
        }
    }
}
