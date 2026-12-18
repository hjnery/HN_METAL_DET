using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace HnMetal.UI
{
    /// <summary>Família do comando: define a cor do ícone na faixa de opções, na paleta e nos menus.</summary>
    public enum Fam { Projeto, Assistente, Modelar, Travar, Ligar, Editar, Conferir, Desenhar, Vista }

    /// <summary>
    /// Ícones próprios do HN METAL DET, desenhados em vetor (nítidos em qualquer escala do Windows).
    /// Cada ícone é um quadro arredondado na cor da família com o desenho em branco.
    /// O desenho é escrito numa malha de 24 × 24: L = linha, P = contorno fechado, F = área cheia, R = retângulo,
    /// B = retângulo cheio, C = círculo, D = ponto cheio, A = arco (centro, raio, início, giro em graus).
    /// </summary>
    public static class Icons
    {
        public static Color FamColor(Fam f)
        {
            switch (f)
            {
                case Fam.Projeto: return Hex("#46525A");
                case Fam.Assistente: return Hex("#123F78");
                case Fam.Modelar: return Hex("#1D5FB0");
                case Fam.Travar: return Hex("#A86A12");
                case Fam.Ligar: return Hex("#6E4A9E");
                case Fam.Editar: return Hex("#5E6B73");
                case Fam.Conferir: return Hex("#B4532A");
                case Fam.Desenhar: return Hex("#0F6F6A");
                default: return Hex("#3D6E8C");
            }
        }

        public static string FamName(Fam f)
        {
            switch (f)
            {
                case Fam.Projeto: return "Projeto";
                case Fam.Assistente: return "Assistentes";
                case Fam.Modelar: return "Perfis";
                case Fam.Travar: return "Travamentos";
                case Fam.Ligar: return "Ligações";
                case Fam.Editar: return "Editar";
                case Fam.Conferir: return "Conferir";
                case Fam.Desenhar: return "Desenhos e pranchas";
                default: return "Vistas";
            }
        }

        static Color Hex(string h) => ColorTranslator.FromHtml(h);

        static readonly Dictionary<string, string> G = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // projeto
            ["obra"] = "P 6 4 14 4 18 8 18 20 6 20;L 14 4 14 8 18 8;L 9 12 15 12;L 9 15 15 15;L 9 18 13 18",
            ["eixos"] = "L 8 8 8 21;L 16 8 16 21;L 3 13 21 13;L 3 18 21 18;C 8 5.5 2.5;C 16 5.5 2.5",
            ["niveis"] = "L 3 8 21 8;L 3 14 21 14;L 3 20 21 20;F 14 8 19 8 16.5 4.5;F 14 14 19 14 16.5 10.5",
            ["bibliotecas"] = "R 4 5 4 15;R 8 5 4 15;P 13.5 7 17 6 20.5 19 17 20",
            ["importar"] = "L 12 3 12 14;L 8 10 12 14 16 10;L 4 14 4 20 20 20 20 14",
            ["config"] = "C 12 12 3;C 12 12 6.5;L 12 2.5 12 5.5;L 12 18.5 12 21.5;L 2.5 12 5.5 12;L 18.5 12 21.5 12;L 5.3 5.3 7.4 7.4;L 16.6 16.6 18.7 18.7;L 5.3 18.7 7.4 16.6;L 16.6 7.4 18.7 5.3",
            ["ajuda"] = "C 12 12 8.5;A 12 9.8 2.8 180 250;L 13 12.4 12 13.6 12 15;D 12 17.6 1.1",
            ["navegador"] = "B 4 3.5 6 4;L 6.5 7.5 6.5 18.5 11 18.5;L 6.5 12.5 11 12.5;B 11 10.5 5 4;B 11 16.5 5 4;L 17.5 12.5 21 12.5;L 17.5 18.5 21 18.5",
            ["modelo"] = "P 7 4 17 4 17 20 12 16 7 20",
            ["paleta"] = "R 4 4 16 16;L 9 4 9 20;L 11.5 8 17.5 8;L 11.5 12 17.5 12;L 11.5 16 15.5 16",
            // assistentes
            ["galpao"] = "L 4 20 4 10 12 5 20 10 20 20;L 2 20 22 20;L 4 10 20 10",
            ["cobertura"] = "P 3 17 12 7 21 17;L 7.5 17 7.5 12;L 12 17 12 7;L 16.5 17 16.5 12;L 7.5 12 12 17 16.5 12",
            ["escada"] = "L 3 21 8 21;L 8 21 8 16;L 8 16 13 16;L 13 16 13 11;L 13 11 18 11;L 18 11 18 6;L 18 6 22 6;L 3 21 3 14;L 3 14 18 1",
            ["recorte"] = "L 2 10 7 10;L 7 10 7 6;L 7 6 22 6;L 22 6 22 19;L 22 19 2 19;L 2 19 2 10;L 7 8.5 22 8.5;L 2 16.5 22 16.5",
            ["entalhe"] = "L 2 6 8 6;L 8 6 8 11;L 8 11 15 11;L 15 11 15 6;L 15 6 22 6;L 22 6 22 19;L 22 19 2 19;L 2 19 2 6;L 2 16.5 22 16.5",
            ["corteplano"] = "L 2 8 16 8;L 16 8 22 16;L 22 16 2 16;L 2 16 2 8;L 14 4 24 19",
            ["meiaesquadria"] = "L 3 21 3 3;L 3 3 21 3;L 21 3 21 9;L 21 9 9 9;L 9 9 9 21;L 9 21 3 21;L 3 3 9 9",
            ["bocadelobo"] = "L 2 9 13 9;L 2 15 13 15;L 2 9 2 15;L 13 9 15 12;L 15 12 13 15;L 20 2 20 22;L 16 2 16 22",
            ["ajustarponta"] = "L 2 9 15 9;L 15 9 15 15;L 15 15 2 15;L 2 15 2 9;L 17 12 22 12;L 20 10 22 12;L 22 12 20 14",
            ["apagarcortes"] = "L 2 8 16 8;L 16 8 22 16;L 22 16 2 16;L 2 16 2 8;L 8 9.5 14 14.5;L 14 9.5 8 14.5",
            ["apagarrecortes"] = "L 2 6 22 6;L 22 6 22 19;L 22 19 2 19;L 2 19 2 6;L 8 9 16 16;L 16 9 8 16",
            ["beiral"] = "L 2 9 22 15;L 2 12 22 18;L 14 13 14 22;L 16 14 16 22;L 2 9 2 12;L 14 22 7 15",
            ["telhas"] = "L 2 18 8 6;L 8 6 22 6;L 22 6 16 18;L 16 18 2 18;L 7 18 13 6;L 12 18 18 6",
            ["telhascurvas"] = "L 2 17 6 11;L 6 11 12 8;L 12 8 18 11;L 18 11 22 17;L 2 20 6 14;L 6 14 12 11;L 12 11 18 14;L 18 14 22 20",
            ["guardacorpo"] = "L 2 6 22 6;L 2 13 22 13;L 3 6 3 21;L 12 6 12 21;L 21 6 21 21;R 2 18 20 3",
            ["mezanino"] = "B 3 8 18 3;L 6 11 6 20;L 12 11 12 20;L 18 11 18 20;L 3 20 21 20;L 3 8 3 4;L 21 8 21 4;L 3 4 21 4",
            // perfis
            ["pilar"] = "L 7 3.5 17 3.5;L 7 17 17 17;L 12 3.5 12 17;B 4 19 16 2.2",
            ["viga"] = "R 3 8 18 5.5;F 3.5 14 8.5 14 6 18.5;F 15.5 14 20.5 14 18 18.5",
            ["barra"] = "L 5.5 18.5 18.5 5.5;D 5.5 18.5 2.2;D 18.5 5.5 2.2",
            ["cruzamentos"] = "L 8 3 8 21;L 16 3 16 21;L 3 8 21 8;L 3 16 21 16;B 6 6 4 4;B 14 6 4 4;B 6 14 4 4;B 14 14 4 4",
            // travamentos
            ["longarina"] = "L 16.5 8.5 16.5 5 7.5 5 7.5 19 16.5 19 16.5 15.5",
            ["agulha"] = "L 3 5 21 5;L 3 19 21 19;L 12 5 12 19;D 12 5 2;D 12 19 2",
            ["correntes"] = "L 3 5.5 21 5.5;L 3 12 21 12;L 3 18.5 21 18.5;L 9 5.5 9 12;L 15 12 15 18.5;D 9 5.5 1.5;D 9 12 1.5;D 15 12 1.5;D 15 18.5 1.5",
            ["contravento"] = "R 4 5 16 14;L 4 5 20 19;L 4 19 20 5",
            ["maofrancesa"] = "L 5 3 5 21;L 5 6 21 6;L 5 17 16 6",
            ["esticador"] = "L 2 12 7 12;L 17 12 22 12;P 7 9 17 9 17 15 7 15;L 10 12 14 12",
            // ligações
            ["ligacoes"] = "R 3.5 3.5 7.5 7.5;R 13 3.5 7.5 7.5;R 3.5 13 7.5 7.5;B 13 13 7.5 7.5",
            ["vigaviga"] = "L 6 3 6 21;L 9.5 3 9.5 21;R 9.5 8.5 11.5 7;D 13 12 1.2;D 16.5 12 1.2",
            ["vigapilar"] = "R 4 3 4.5 18;B 10 6.5 2 11;R 12 9 9 6",
            ["tercas"] = "L 4 4 4 20;L 12 4 12 20;L 20 4 20 20;L 2 7 22 7;L 2 12 22 12;L 2 17 22 17",
            ["contraventox"] = "L 4 3 4 21;L 20 3 20 21;L 4 20 20 4;L 4 4 10 10;L 14 14 20 20;F 9 12 12 9 15 12 12 15",
            ["talasmesa"] = "L 4 3 4 21;L 7 3 7 21;L 9 9 22 9;L 9 15 22 15;R 7 6.5 9 2.5;R 7 15 9 2.5;R 7 10.5 4 3",
            ["colisao"] = "L 3 12 21 12;L 12 3 12 21;R 9 9 6 6",
            ["planocorte"] = "R 3 5 18 4;R 3 11 18 4;R 3 17 18 4;L 10 5 10 9;L 16 5 16 9;L 8 11 8 15;L 14 17 14 21",
            ["compras"] = "L 3 4 6 4;L 6 4 8 15;L 8 15 19 15;L 19 15 21 7;L 21 7 7 7;R 9 18 2 2;R 16 18 2 2",
            ["nc1"] = "R 4 3 16 18;L 7 8 17 8;L 7 12 17 12;L 7 16 13 16",
            ["placabasedupla"] = "R 3 17 18 3;L 8 4 8 17;L 16 4 16 17;L 5 20 5 22;L 19 20 19 22",
            ["conectores"] = "R 3 15 18 3;L 12 18 12 22;L 7 9 7 15;L 12 9 12 15;L 17 9 17 15;L 5 9 9 9;L 10 9 14 9;L 15 9 19 9",
            ["caderno"] = "R 5 3 14 18;L 8 3 8 21;L 11 8 16 8;L 11 12 16 12",
            ["inverter"] = "L 4 8 20 8;L 16 4 20 8;L 16 12 20 8;L 20 16 4 16;L 8 12 4 16;L 8 20 4 16",
            ["unir"] = "R 3 9 7 6;R 14 9 7 6;L 10 12 14 12;L 12 10 12 14",
            ["quebrar"] = "R 3 9 7 6;R 14 9 7 6;L 11 5 13 19",
            ["copiarvaos"] = "L 5 4 5 20;L 12 4 12 20;L 19 4 19 20;L 5 12 9 12;L 12 12 16 12",
            ["chapa"] = "R 4 5 16 14;R 7 8 2 2;R 15 8 2 2;R 7 14 2 2;R 15 14 2 2",
            ["chapacontorno"] = "L 4 20 4 6;L 4 6 12 4;L 12 4 20 9;L 20 9 17 20;L 17 20 4 20",
            ["vigavariavel"] = "R 3 4 18 2;L 3 20 21 12;L 3 18 21 10;L 12 6 12 14",
            ["perfildobrado"] = "L 6 5 18 5;L 6 5 6 19;L 6 19 18 19;L 18 5 18 8;L 18 19 18 16",
            ["composto"] = "L 11 4 11 20;L 11 20 4 20;L 13 4 13 20;L 13 20 20 20",
            ["espelhar"] = "L 12 3 12 21;L 9 7 4 12;L 4 12 9 17;L 15 7 20 12;L 20 12 15 17",
            ["listafuros"] = "R 3 3 18 18;D 8 8 2;L 13 8 18 8;D 8 15 2;L 13 15 18 15",
            ["parafmontagem"] = "L 6 5 18 5;L 8 5 8 9;L 16 5 16 9;L 8 9 16 9;L 12 9 12 20;L 9 13 15 13;L 9 17 15 17",
            ["listaparafusos"] = "R 3 3 18 18;L 6 8 10 8;L 8 8 8 16;L 13 8 18 8;L 13 12 18 12;L 13 16 18 16",
            ["soldamontagem"] = "L 3 18 21 18;L 12 18 12 5;L 12 18 7 13;L 12 18 17 13;L 12 5 18 5",
            ["listasoldas"] = "R 3 3 18 18;L 6 16 11 16;L 8 16 8 9;L 8 16 6 13;L 13 8 18 8;L 13 12 18 12;L 13 16 18 16",
            ["movereixo"] = "L 8 3 8 21;L 16 3 16 21;L 10 12 14 12;L 12 10 14 12;L 12 14 14 12",
            ["listachapas"] = "R 3 3 18 18;R 6 7 5 3;L 13 8 18 8;R 6 13 5 3;L 13 14 18 14",
            ["trocarparafuso"] = "L 5 5 11 5;L 8 5 8 19;L 13 9 19 9;L 17 7 19 9;L 17 11 19 9;L 19 15 13 15;L 15 13 13 15;L 15 17 13 15",
            ["verobra"] = "D 12 12 7;D 12 12 2.5;L 12 2 12 5;L 12 19 12 22;L 2 12 5 12;L 19 12 22 12",
            ["refazerligacoes"] = "R 9 9 6 6;L 4 6 4 4;L 4 4 20 4;L 20 4 20 9;L 18 7 20 9;L 22 7 20 9;L 20 18 20 20;L 20 20 4 20;L 4 20 4 15;L 2 17 4 15;L 6 17 4 15",
            ["secundarias"] = "L 3 5 21 5;L 3 19 21 19;L 7 5 7 19;L 12 5 12 19;L 17 5 17 19",
            ["vistapeca"] = "L 3 16 15 16;L 3 20 15 20;L 9 16 9 20;D 18 7 3;L 16 9 12 13",
            ["tabelamarcas"] = "R 3 3 18 18;L 3 8 21 8;L 9 3 9 21;L 3 13 21 13;L 3 17 21 17",
            ["listapersonalizada"] = "R 3 3 18 18;L 6 8 9 8;L 12 8 18 8;L 6 12 9 12;L 12 12 18 12;L 6 16 9 16;L 12 16 15 16",
            ["filtrar"] = "L 3 5 21 5;L 3 5 10 13;L 21 5 14 13;L 10 13 10 20;L 14 13 14 18;L 10 20 14 18",
            ["exportarifc"] = "R 4 9 10 10;L 4 9 8 5;L 8 5 18 5;L 18 5 14 9;L 18 5 18 15;L 18 15 14 19;L 16 12 22 12;L 20 10 22 12;L 20 14 22 12",
            ["relatorioauditoria"] = "R 4 3 16 18;L 7 9 9 11;L 9 11 13 7;L 7 15 17 15;L 7 18 14 18",
            ["furo"] = "R 3 7 18 10;D 9 12 2;D 15 12 2",
            ["copiarfuros"] = "R 3 4 18 6;D 8 7 1.3;D 16 7 1.3;R 3 14 18 6;D 8 17 1.3;D 16 17 1.3;L 12 10 12 14",
            ["apagarfuros"] = "R 3 7 18 10;D 12 12 2;L 8 8 16 16;L 16 8 8 16",
            ["planificar"] = "L 3 6 9 6;L 9 6 9 12;L 9 12 3 12;L 12 9 21 9;L 12 15 21 15;L 12 9 12 15;L 21 9 21 15",
            ["comparar"] = "R 3 6 7 12;R 14 6 7 12;L 10 10 14 10;L 10 14 14 14",
            ["tabelafuros"] = "R 3 4 18 16;L 3 9 21 9;L 9 4 9 20;R 5 12 2 2;R 5 16 2 2",
            ["auditarchapas"] = "R 3 6 12 12;L 17 8 21 8;L 17 12 21 12;L 17 16 21 16",
            ["emenda"] = "L 2 8 22 8;L 2 16 22 16;L 12 8 12 16;R 7 5.5 10 2.5;R 7 16 10 2.5;R 9 10 6 4",
            ["consolo"] = "L 5 3 5 21;L 8 3 8 21;R 8 12 12 2;F 8 14 18 14 8 21;L 10 6 22 6;L 10 12 22 12",
            ["tubochapa"] = "L 4 3 4 21;F 4 10 4 20 9 20 14 13;L 11 15 20 4;L 14 18 22 7.5;L 20 4 22 7.5",
            ["vigaconcreto"] = "L 3 4 21 4;L 3 10 21 10;L 12 4 12 10;R 6 10 12 2;R 4 14 16 7;L 9 8 9 19;L 15 8 15 19",
            ["flange"] = "D 12 12 9;D 12 12 4;D 12 5.5 1;D 12 18.5 1;D 5.5 12 1;D 18.5 12 1",
            ["travejamento"] = "L 6 2 6 22;L 18 2 18 22;R 6 4 12 3;R 6 10.5 12 3;R 6 17 12 3",
            ["inserto"] = "R 3 3 7 18;R 10 7 2 10;L 10 9 5 9;L 5 9 5 11;L 10 15 5 15;L 5 15 5 17;L 13 9 22 9;L 13 15 22 15",
            ["gusset"] = "F 4 20 4 9 15 20;L 8.5 15.5 20 4",
            ["placabase"] = "L 9 3 9 14.5;L 15 3 15 14.5;B 4 14.5 16 2.6;L 7 17 7 21.5;L 17 17 17 21.5",
            ["chapatopo"] = "L 9 21 9 11.5;L 15 21 15 11.5;B 5 9 14 2.5;R 3 3.5 18 4",
            ["cumeeira"] = "L 2.5 16 10.8 7.7;L 21.5 16 13.2 7.7;B 11 4.5 2 9.5;D 7 15.5 1.1;D 17 15.5 1.1",
            ["suporteterca"] = "L 3 19.5 21 19.5;B 8.5 9 2.2 10.5;L 12.5 16 17 16;L 12.5 16 12.5 8;L 12.5 8 17 8",
            ["enrijecedor"] = "L 5 4 19 4;L 5 20 19 20;L 12 4 12 20;B 6.5 6 4 12;B 13.5 6 4 12",
            ["chapacontravento"] = "B 4 4 3 16;L 7 16.5 20.5 5.5;D 10 14 2",
            ["editarligacao"] = "P 5 19 5 15.5 15 5.5 18.5 9 8.5 19;L 12.5 8 16 11.5",
            ["propagar"] = "B 3.5 9 6 6;L 9.5 12 13 12;L 13 6 13 18;L 13 6 16 6;L 13 12 16 12;L 13 18 16 18;R 16 3.5 5 5;R 16 9.5 5 5;R 16 15.5 5 5",
            ["copiarligacao"] = "B 3.5 3.5 9 9;R 11.5 11.5 9 9;L 14 16 18 16;L 16 14 16 18",
            ["apagarligacao"] = "C 12 12 8.5;L 8.5 8.5 15.5 15.5;L 15.5 8.5 8.5 15.5",
            // editar
            ["propriedades"] = "L 3.5 7 20.5 7;L 3.5 12 20.5 12;L 3.5 17 20.5 17;D 9 7 2.2;D 15.5 12 2.2;D 7.5 17 2.2",
            ["copiarprop"] = "R 4 4 8.5 8.5;B 11.5 11.5 8.5 8.5;L 15 5 19 5 19 9",
            ["atualizar"] = "A 12 12 7 30 285;F 19.8 10.8 20.3 5.3 14.8 8.2",
            ["grupos"] = "R 3.5 3.5 10.5 10.5;R 10 10 10.5 10.5",
            ["agrupar"] = "R 3.5 7 7 10;R 13.5 7 7 10;L 8 12 16 12",
            ["desagrupar"] = "R 3.5 7 6 10;R 14.5 7 6 10;L 10.5 17 13.5 7",
            ["camadas"] = "P 12 4 20.5 8 12 12 3.5 8;L 3.5 12 12 16 20.5 12;L 3.5 16 12 20 20.5 16",
            // conferir
            ["lista"] = "R 3.5 4 17 16;L 3.5 9 20.5 9;L 3.5 14.5 20.5 14.5;L 9.5 4 9.5 20",
            ["marcas"] = "P 4 4 12 4 20.5 12.5 12.5 20.5 4 12;D 8 8 1.6",
            ["verificar"] = "C 12 12 8.5;L 7.8 12.2 10.8 15.2 16.4 9",
            ["verificarestrutura"] = "L 4 20 4 8 11 4 18 8 18 11;L 10.5 17 13.5 20 20.5 12.5",
            ["avisos"] = "P 12 3.5 21.5 19.5 2.5 19.5;L 12 9.5 12 14.5;D 12 17 1.1",
            // desenhos e pranchas
            ["desenho"] = "R 3 4.5 18 15;L 6 16 10 9.5 14 16;L 15.5 9 18.5 9;L 15.5 12 18.5 12",
            ["vista"] = "L 4 13 20 13;L 4 13 4 7;L 20 13 20 7;F 1.8 7.5 6.2 7.5 4 3.5;F 17.8 7.5 22.2 7.5 20 3.5;L 7 18 17 18",
            ["destrelica"] = "P 3 13 12 4.5 21 13;L 12 4.5 12 13;L 7.5 13 12 4.5 16.5 13;L 3 18.5 21 18.5;L 3 16.5 3 20.5;L 21 16.5 21 20.5",
            ["desligacoes"] = "C 10.5 10.5 7;L 15.5 15.5 21 21;D 8 8 1.2;D 13 8 1.2;D 8 13 1.2;D 13 13 1.2",
            ["despecas"] = "R 3 5 18 5.5;L 3 17 21 17;L 3 14.5 3 19.5;L 21 14.5 21 19.5;L 12 15.5 12 18.5",
            ["deschapas"] = "R 3.5 5 17 14;C 8 9.5 1.6;C 16 9.5 1.6;C 8 14.5 1.6;C 16 14.5 1.6",
            ["desgerais"] = "R 3 4 18 16;L 7 8 17 8;L 7 8 7 16;L 12 8 12 16;L 17 8 17 16;L 7 16 17 16",
            ["cotar"] = "L 4 9 20 9;F 4 9 8.5 6.8 8.5 11.2;F 20 9 15.5 6.8 15.5 11.2;L 4 5 4 20;L 20 5 20 20",
            ["legendas"] = "B 4 5 3.2 3.2;B 4 10.4 3.2 3.2;B 4 15.8 3.2 3.2;L 10 6.6 20 6.6;L 10 12 20 12;L 10 17.4 20 17.4",
            ["pranchas"] = "R 3 4.5 18 15;B 12.5 14 8.5 5.5;L 5.5 7 5.5 17;L 5.5 7 18.5 7",
            ["plotar"] = "R 3.5 9.5 17 7.5;R 7 3.5 10 6;B 7 14 10 6.5",
            ["auditarpranchas"] = "R 3 4.5 18 15;L 7.5 12 10.8 15.3 16.8 8.5",
            // vistas
            ["planta"] = "R 5 5 14 14;B 3.2 3.2 3.6 3.6;B 17.2 3.2 3.6 3.6;B 3.2 17.2 3.6 3.6;B 17.2 17.2 3.6 3.6",
            ["elevacao"] = "L 5 20 5 7 19 7 19 20;L 2.5 20 21.5 20;L 5 7 19 20",
            ["3d"] = "P 12 3 20 7.5 20 16.5 12 21 4 16.5 4 7.5;L 4 7.5 12 12 20 7.5;L 12 12 12 21",
            ["visib"] = "P 2 12 7 6.5 12 5 17 6.5 22 12 17 17.5 12 19 7 17.5;D 12 12 3",
            ["estilo"] = "C 12 12 8.5;F 12 3.5 12 20.5 8 19.5 5 16.5 3.5 12 5 7.5 8 4.5",
            ["janelas"] = "R 3 4 18 16;L 12 4 12 20;L 12 12 21 12",
            ["topo"] = "R 5 5 14 14;L 12 9 12 15;L 9 12 15 12",
            ["frente"] = "R 5 9 14 11;L 5 9 8 5 22 5 19 9;L 22 5 22 15 19 20",
        };

        public static bool Has(string key) => key != null && G.ContainsKey(key);
        public static IEnumerable<string> Keys => G.Keys;

        /// <summary>Só o desenho (sem o quadro), na cor pedida, dentro do retângulo.</summary>
        public static void Glyph(Graphics g, string key, RectangleF r, Color ink)
        {
            if (!G.TryGetValue(key ?? "", out string spec)) spec = "R 6 6 12 12";
            float k = Math.Min(r.Width, r.Height) / 24f, ox = r.X + (r.Width - 24 * k) / 2, oy = r.Y + (r.Height - 24 * k) / 2;
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(ink, Math.Max(1.15f, 1.7f * k)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var br = new SolidBrush(ink))
            {
                foreach (string part in spec.Split(';'))
                {
                    string[] t = part.Trim().Split(' ');
                    if (t.Length < 2) continue;
                    float[] v = new float[t.Length - 1];
                    for (int i = 1; i < t.Length; i++) v[i - 1] = float.Parse(t[i], CultureInfo.InvariantCulture);
                    PointF[] Pts() { var p = new PointF[v.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new PointF(ox + v[2 * i] * k, oy + v[2 * i + 1] * k); return p; }
                    switch (t[0])
                    {
                        case "L": g.DrawLines(pen, Pts()); break;
                        case "P": g.DrawPolygon(pen, Pts()); break;
                        case "F": g.FillPolygon(br, Pts()); break;
                        case "R": g.DrawRectangle(pen, ox + v[0] * k, oy + v[1] * k, v[2] * k, v[3] * k); break;
                        case "B": g.FillRectangle(br, ox + v[0] * k, oy + v[1] * k, v[2] * k, v[3] * k); break;
                        case "C": g.DrawEllipse(pen, ox + (v[0] - v[2]) * k, oy + (v[1] - v[2]) * k, 2 * v[2] * k, 2 * v[2] * k); break;
                        case "D": g.FillEllipse(br, ox + (v[0] - v[2]) * k, oy + (v[1] - v[2]) * k, 2 * v[2] * k, 2 * v[2] * k); break;
                        case "A": g.DrawArc(pen, ox + (v[0] - v[2]) * k, oy + (v[1] - v[2]) * k, 2 * v[2] * k, 2 * v[2] * k, v[3], v[4]); break;
                    }
                }
            }
            g.SmoothingMode = old;
        }

        /// <summary>Ícone completo: quadro arredondado na cor da família e desenho em branco.</summary>
        public static void Tile(Graphics g, string key, Fam fam, RectangleF r, bool enabled = true)
        {
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            Color c = enabled ? FamColor(fam) : Color.FromArgb(150, 160, 165);
            float rad = Math.Max(2f, r.Width * 0.19f);
            using (var path = Round(r, rad)) using (var br = new SolidBrush(c)) g.FillPath(br, path);
            float m = r.Width * 0.12f;
            Glyph(g, key, new RectangleF(r.X + m, r.Y + m, r.Width - 2 * m, r.Height - 2 * m), Color.White);
            g.SmoothingMode = old;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        /// <summary>Ícone em bitmap (para a faixa de opções e os menus do ZWCAD).</summary>
        public static Bitmap Bitmap(string key, Fam fam, int px)
        {
            var b = new Bitmap(px, px);
            using (var g = Graphics.FromImage(b)) { g.Clear(Color.Transparent); Tile(g, key, fam, new RectangleF(0.5f, 0.5f, px - 1, px - 1)); }
            return b;
        }
    }
}
