using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Função de cada peça na estrutura. Decide a camada (cor, liga/desliga na aba Visibilidade),
    /// os agrupamentos sugeridos e o tipo de ligação proposta ao lançar.
    /// </summary>
    public static class Roles
    {
        public const string Pilar = "Pilar", PilarTrel = "Pilar treliçado", PilarOitao = "Pilar de oitão", Viga = "Viga",
            BanzoSup = "Banzo superior", BanzoInf = "Banzo inferior", Diagonal = "Diagonal", Montante = "Montante",
            Terca = "Terça", Frechal = "Frechal", Longarina = "Longarina", Corrente = "Corrente", Tirante = "Tirante",
            Agulha = "Agulha", Contravento = "Contravento", MaoFrancesa = "Mão-francesa", Barra = "Barra",
            Escada = "Escada", GuardaCorpo = "Guarda-corpo";

        public static readonly string[] All =
        {
            Pilar, PilarTrel, PilarOitao, Viga, BanzoSup, BanzoInf, Diagonal, Montante, Terca, Frechal, Longarina,
            Corrente, Tirante, Agulha, Contravento, MaoFrancesa, Barra, Escada, GuardaCorpo
        };

        /// <summary>Peças das macros de acesso (escada e guarda-corpo): ficam fora das regras de estrutura da auditoria.</summary>
        public static bool Acesso(string role) => role == Escada || role == GuardaCorpo;

        // camadas
        public const string LyPilares = "HN_PILARES", LyPilaresTrel = "HN_PILARES_TRELICADOS", LyOitao = "HN_PILARES_OITAO",
            LyVigas = "HN_VIGAS", LyTrelicas = "HN_TRELICAS", LyTercas = "HN_TERCAS", LyFrechais = "HN_FRECHAIS",
            LyLongarinas = "HN_LONGARINAS", LyCorrentes = "HN_CORRENTES", LyAgulhas = "HN_AGULHAS",
            LyContraventos = "HN_CONTRAVENTOS", LyMaos = "HN_MAOS_FRANCESAS", LyBarras = "HN_BARRAS",
            LyTelhasFech = "HN_TELHAS_FECHAMENTO", LyPresilhas = "HN_CHAPAS";

        public static string Layer(string role)
        {
            switch (role)
            {
                case Pilar: return LyPilares;
                case PilarTrel: return LyPilaresTrel;
                case PilarOitao: return LyOitao;
                case Viga: return LyVigas;
                case BanzoSup: case BanzoInf: case Diagonal: case Montante: return LyTrelicas;
                case Terca: return LyTercas;
                case Frechal: return LyFrechais;
                case Longarina: return LyLongarinas;
                case Corrente: case Tirante: return LyCorrentes;
                case Agulha: return LyAgulhas;
                case Contravento: return LyContraventos;
                case MaoFrancesa: return LyMaos;
                default: return LyBarras;
            }
        }

        /// <summary>
        /// Paleta HN v0.6 — a cor diz a FAMÍLIA da peça e a intensidade diz a importância:
        /// vermelho = pilares (principal vertical) · azul = vigas e treliças (principal horizontal) ·
        /// verde = terças e frechais (cobertura) · oliva = longarinas (fechamento) ·
        /// roxo/magenta = travamentos (contraventos, correntes, agulhas, mãos-francesas) · aço-escuro = chapas e parafusos ·
        /// cinza = concreto. Tons saturados para ler bem no PDF colorido e contrastar no fundo branco.
        /// </summary>
        public static readonly Dictionary<string, byte[]> LayerColors = new Dictionary<string, byte[]>
        {
            [LyPilares] = new byte[] { 200, 55, 45 }, [LyPilaresTrel] = new byte[] { 170, 40, 40 }, [LyOitao] = new byte[] { 230, 110, 80 },
            [LyVigas] = new byte[] { 30, 95, 185 }, [LyTrelicas] = new byte[] { 20, 140, 210 }, [LyTercas] = new byte[] { 40, 150, 75 },
            [LyFrechais] = new byte[] { 20, 110, 60 }, [LyLongarinas] = new byte[] { 140, 150, 30 }, [LyCorrentes] = new byte[] { 130, 80, 190 },
            [LyAgulhas] = new byte[] { 95, 55, 165 }, [LyContraventos] = new byte[] { 190, 30, 130 }, [LyMaos] = new byte[] { 160, 100, 210 },
            [LyBarras] = new byte[] { 70, 150, 180 }, [LyTelhasFech] = new byte[] { 185, 200, 212 }
        };

        /// <summary>Cores da v0.5 (para atualizar desenhos antigos sem mexer em camadas que o usuário recoloriu).</summary>
        public static readonly Dictionary<string, byte[]> LegacyColors = new Dictionary<string, byte[]>
        {
            [LyPilares] = new byte[] { 226, 172, 160 }, [LyPilaresTrel] = new byte[] { 214, 150, 140 }, [LyOitao] = new byte[] { 236, 190, 170 },
            [LyVigas] = new byte[] { 150, 208, 150 }, [LyTrelicas] = new byte[] { 120, 196, 214 }, [LyTercas] = new byte[] { 198, 160, 200 },
            [LyFrechais] = new byte[] { 176, 150, 206 }, [LyLongarinas] = new byte[] { 222, 196, 120 }, [LyCorrentes] = new byte[] { 90, 120, 200 },
            [LyAgulhas] = new byte[] { 60, 150, 170 }, [LyContraventos] = new byte[] { 210, 90, 90 }, [LyMaos] = new byte[] { 150, 110, 190 },
            [LyBarras] = new byte[] { 120, 196, 214 }, [LyTelhasFech] = new byte[] { 196, 206, 214 },
            ["HN_CHAPAS"] = new byte[] { 165, 165, 172 }, ["HN_PARAFUSOS"] = new byte[] { 95, 95, 110 }, ["HN_CHUMBADORES"] = new byte[] { 196, 140, 80 },
            ["HN_CONCRETO"] = new byte[] { 214, 204, 178 }, ["HN_TELHAS"] = new byte[] { 176, 192, 208 }
        };

        /// <summary>Função gravada ou deduzida (desenhos antigos: pela observação e pelo tipo/perfil).</summary>
        public static string Of(MemberData m)
        {
            if (!string.IsNullOrEmpty(m.Role)) return m.Role;
            string n = (m.Note ?? "").ToLowerInvariant();
            if (n.Contains("oitão") || n.Contains("oitao")) return PilarOitao;
            if (n.Contains("pilar treli")) return PilarTrel;
            if (n.Contains("banzos sup") || n.Contains("banzo sup")) return BanzoSup;
            if (n.Contains("banzos inf") || n.Contains("banzo inf")) return BanzoInf;
            if (n.Contains("diagona")) return Diagonal;
            if (n.Contains("montante")) return Montante;
            if (n.Contains("terça") || n.Contains("terca")) return Terca;
            if (n.Contains("frechal") || n.Contains("frechais")) return Frechal;
            if (n.Contains("longarina")) return Longarina;
            if (n.Contains("tirante")) return Tirante;
            if (n.Contains("corrente")) return n.Contains("rígid") || n.Contains("rigid") ? Agulha : Corrente;
            if (n.Contains("agulha") || n.Contains("escora")) return Agulha;
            if (n.Contains("contravent")) return Contravento;
            if (n.Contains("mão") || n.Contains("mao")) return MaoFrancesa;
            if (m.Kind == MemberKind.Pilar) return Pilar;
            if (m.Kind == MemberKind.Viga)
            {
                var p = Catalog.Find(m.Profile);
                if (p != null && (p.Shape == ShapeKind.UE || p.Shape == ShapeKind.UD)) return Terca;
                return Viga;
            }
            return Barra;
        }

        public static MemberKind KindFor(string role) =>
            role == Pilar || role == PilarOitao || role == PilarTrel ? MemberKind.Pilar
            : role == Viga || role == Terca || role == Frechal || role == Longarina || role == BanzoSup || role == BanzoInf ? MemberKind.Viga
            : MemberKind.Barra;

        /// <summary>Categorias da aba Visibilidade: rótulo → camadas.</summary>
        public static readonly List<Tuple<string, string[]>> Visibility = new List<Tuple<string, string[]>>
        {
            Tuple.Create("Pilares", new[] { LyPilares, LyPilaresTrel }),
            Tuple.Create("Pilares de oitão", new[] { LyOitao }),
            Tuple.Create("Vigas", new[] { LyVigas }),
            Tuple.Create("Treliças", new[] { LyTrelicas }),
            Tuple.Create("Terças", new[] { LyTercas }),
            Tuple.Create("Frechais", new[] { LyFrechais }),
            Tuple.Create("Longarinas", new[] { LyLongarinas }),
            Tuple.Create("Correntes e tirantes", new[] { LyCorrentes }),
            Tuple.Create("Agulhas / escoras", new[] { LyAgulhas }),
            Tuple.Create("Contraventos", new[] { LyContraventos }),
            Tuple.Create("Mãos-francesas", new[] { LyMaos }),
            Tuple.Create("Outras barras", new[] { LyBarras }),
            Tuple.Create("Chapas e presilhas", new[] { "HN_CHAPAS" }),
            Tuple.Create("Parafusos e esticadores", new[] { "HN_PARAFUSOS" }),
            Tuple.Create("Chumbadores e concreto", new[] { "HN_CHUMBADORES", "HN_CONCRETO" }),
            Tuple.Create("Telhas da cobertura", new[] { "HN_TELHAS" }),
            Tuple.Create("Telhas do fechamento", new[] { LyTelhasFech }),
            Tuple.Create("Eixos", new[] { "HN_EIXOS", "HN_EIXOS_TEXTO" }),
            Tuple.Create("Malha 3D de referência", new[] { "HN_REF_NIVEIS", "HN_REF_VERTICAIS", "HN_REF_TEXTO" }),
        };

        /// <summary>Estrutura principal (botão "Só estrutura principal" da aba Visibilidade).</summary>
        public static readonly string[] MainStructure = { "Pilares", "Pilares de oitão", "Vigas", "Treliças", "Eixos" };
    }
}
