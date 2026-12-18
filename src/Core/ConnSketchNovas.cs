using System;
using System.Collections.Generic;

namespace HnMetal.Core
{
    /// <summary>Croquis e soluções das ligações da 2.2 (emendas, consolo, tubo com chapa, inserto).</summary>
    public static partial class ConnSketch
    {
        static void VariantsNovas(string type, Action<string, string, string, string> A)
        {
            switch (type)
            {
                case ConnectionDefs.SpliceL:
                    A(ConnectionDefs.SpliceLVars[0], "Talas nas duas abas", "Uma tala por dentro de cada aba. A emenda mais completa.", null);
                    A(ConnectionDefs.SpliceLVars[1], "Tala em uma aba", "Uma só tala, na aba vertical. Para barra pouco solicitada.", null);
                    A(ConnectionDefs.SpliceLVars[2], "Cantoneira de emenda", "Um pedaço de cantoneira por dentro, pegando as duas abas.", null);
                    break;
                case ConnectionDefs.TubePlate:
                    A(ConnectionDefs.TubePlateVars[0], "Chapa em rasgo no tubo", "O tubo é rasgado e a chapa entra no rasgo, soldada. Parafusada na gusset do apoio.", null);
                    A(ConnectionDefs.TubePlateVars[1], "Tampa e chapa sobreposta", "Tampa soldada na ponta do tubo e chapa soldada na tampa. Parafusada na gusset do apoio.", null);
                    A(ConnectionDefs.TubePlateVars[2], "Ponta amassada", "Só tubo redondo: a ponta é achatada e furada; não há chapa de ponta. Parafusada direto na gusset.", null);
                    break;
                case ConnectionDefs.Batten:
                    A(ConnectionDefs.BattenVars[0], "Presilhas", "Chapas soldadas nas faces dos dois perfis, a cada passo.", null);
                    A(ConnectionDefs.BattenVars[1], "Treliçado simples", "Diagonais de barra chata em ziguezague, com chapas nas pontas.", null);
                    A(ConnectionDefs.BattenVars[2], "Treliçado em X", "Duas diagonais cruzadas por painel, com chapas nas pontas.", null);
                    break;
            }
        }

        static void ForNovas(D d, string type, string v)
        {
            switch (type)
            {
                case ConnectionDefs.Splice: SpliceSk(d); break;
                case ConnectionDefs.SpliceL: SpliceLSk(d, v); break;
                case ConnectionDefs.SpliceTube: SpliceTubeSk(d, v); break;
                case ConnectionDefs.Bracket: BracketSk(d); break;
                case ConnectionDefs.TubePlate: TubePlateSk(d, v); break;
                case ConnectionDefs.Insert: InsertSk(d, v); break;
                case ConnectionDefs.StubBracket: StubBracketSk(d); break;
                case ConnectionDefs.BeamOnConcrete: BeamOnConcreteSk(d); break;
                case ConnectionDefs.Flange: FlangeSk(d); break;
                case ConnectionDefs.Batten: BattenSk(d, v); break;
                case ConnectionDefs.Stair: StairSk(d, v); break;
                case ConnectionDefs.Rail: RailSk(d); break;
                case ConnectionDefs.Eave: EaveSk(d, v); break;
                case ConnectionDefs.Cope: CopeSk(d, v); break;
                case ConnectionDefs.Notch: NotchSk(d, v); break;
                case ConnectionDefs.CurvedSheets: CurvedSk(d); break;
                case ConnectionDefs.FlatSheets: FlatSheetsSk(d); break;
                case ConnectionDefs.FlangePlates: FlangePlatesSk(d); break;
                case ConnectionDefs.XPlate: XPlateSk(d); break;
                case ConnectionDefs.Studs: StudsSk(d); break;
                case ConnectionDefs.ContourPlate: d.Line("plate", 50, 130, 50, 40); d.Line("plate", 50, 40, 110, 20); d.Line("plate", 110, 20, 170, 60); d.Line("plate", 170, 60, 150, 130); d.Line("plate", 150, 130, 50, 130); break;
                case ConnectionDefs.TaperBeam: d.Rect(30, 30, 160, 6, "plate"); d.Line("plate", 30, 126, 190, 76); d.Line("plate", 30, 120, 190, 70); d.Line("sec", 30, 36, 30, 120); d.Line("sec", 190, 36, 190, 70); break;
                case ConnectionDefs.LoosePlate: d.Rect(50, 20, 120, 110, "plate"); d.Bolt(80, 45); d.Bolt(140, 45); d.Bolt(80, 105); d.Bolt(140, 105); d.Line("sec", 50, 140, 170, 140); d.Line("sec", 36, 20, 36, 130); break;
            }
        }

        /// <summary>Duas vigas de topo, em vista lateral, com talas nas mesas e na alma.</summary>
        static void SpliceSk(D d)
        {
            d.Beam(14, 108, 40, 70, "main"); d.Beam(112, 206, 40, 70, "main");
            d.Rect(62, 35, 96, 5, "plate"); d.Rect(62, 110, 96, 5, "plate");            // talas de mesa
            d.Rect(84, 56, 52, 38, "plate");                                              // tala de alma
            foreach (double x in new[] { 72.0, 90, 130, 148 }) { d.BoltV(x, 35, 44); d.BoltV(x, 106, 115); }
            foreach (double x in new[] { 94.0, 126 }) foreach (double y in new[] { 64.0, 75, 86 }) d.Bolt(x, y);
        }

        /// <summary>Duas cantoneiras de topo (vista pela aba vertical) e o corte da seção à direita.</summary>
        static void SpliceLSk(D d, string v)
        {
            d.Rect(12, 60, 74, 30, "main"); d.Rect(90, 60, 74, 30, "main"); d.Line("main", 12, 86, 86, 86); d.Line("main", 90, 86, 164, 86);
            d.Rect(50, 64, 76, 18, "plate");
            foreach (double x in new[] { 60.0, 76, 100, 116 }) d.Bolt(x, 73);
            // seção: abas e talas por dentro
            d.Poly("main", 180, 50, 184, 50, 184, 96, 212, 96, 212, 100, 180, 100);
            bool cant = v.StartsWith("Cantoneira"), uma = v.Contains("uma aba");
            if (cant) d.Poly("plate", 184, 58, 187, 58, 187, 93, 208, 93, 208, 96, 184, 96);
            else { d.Rect(184, 58, 3, 36, "plate"); if (!uma) d.Rect(188, 93, 22, 3, "plate"); }
            d.BoltH(178, 189, 74); if (!uma) d.BoltV(200, 91, 102);
        }

        /// <summary>Dois tubos de topo com flanges parafusados (nervuras opcionais).</summary>
        static void SpliceTubeSk(D d, string v)
        {
            d.Rect(12, 58, 92, 34, "main"); d.Rect(116, 58, 92, 34, "main");
            d.Rect(104, 36, 6, 78, "plate"); d.Rect(110, 36, 6, 78, "plate");
            d.BoltH(101, 119, 45); d.BoltH(101, 119, 105);
            d.Weld(104, 58, -1, -1); d.Weld(104, 92, -1, 1); d.Weld(116, 58, 1, -1); d.Weld(116, 92, 1, 1);
            if (v.Contains("nervura") || v.StartsWith("Com"))
            { d.Poly("plate", 104, 52, 104, 58, 84, 58); d.Poly("plate", 104, 98, 104, 92, 84, 92); d.Poly("plate", 116, 52, 116, 58, 136, 58); d.Poly("plate", 116, 98, 116, 92, 136, 92); }
        }

        /// <summary>Pilar à esquerda, viga apoiada no assento do consolo, nervura por baixo.</summary>
        static void BracketSk(D d)
        {
            d.Rect(20, 8, 6, 134, "main"); d.Rect(54, 8, 6, 134, "main"); d.Line("main", 26, 8, 54, 8);
            d.Beam(66, 208, 30, 60, "main");
            d.Rect(60, 90, 70, 5, "plate");                                               // assento
            d.Poly("plate", 60, 95, 122, 95, 60, 134);                                    // nervura
            d.BoltV(88, 84, 97); d.BoltV(110, 84, 97);
            d.Weld(60, 90, 1, -1); d.Weld(60, 134, 1, 1);
        }

        /// <summary>Tubo inclinado chegando no pilar: chapa de ponta no tubo, gusset soldada no apoio.</summary>
        static void TubePlateSk(D d, string v)
        {
            d.Rect(20, 10, 6, 130, "main"); d.Rect(52, 10, 6, 130, "main"); d.Line("main", 26, 10, 52, 10);
            d.Poly("plate", 58, 62, 58, 126, 84, 126, 124, 86, 104, 62);                  // gusset
            d.Poly("sec", 118, 96, 134, 112, 212, 34, 196, 18);                            // tubo
            if (v.StartsWith("Ponta amassada"))
            {
                d.Poly("sec", 118, 96, 134, 112, 122, 100, 100, 122, 92, 114, 114, 92);    // transição + ponta achatada (vista de lado)
                d.Bolt(102, 108); d.Bolt(112, 98);
                d.Weld(58, 62, 1, -1); d.Weld(58, 126, 1, 1);
                return;
            }
            d.Poly("plate", 92, 112, 100, 120, 134, 86, 126, 78);                          // chapa de ponta
            if (v.StartsWith("Chapa sobreposta") || v.StartsWith("Tampa")) d.Poly("plate", 114, 92, 138, 116, 141, 113, 117, 89);
            else d.Line("thin", 126, 104, 146, 84);                                        // rasgo no tubo
            d.Bolt(102, 108); d.Bolt(112, 98);
            d.Weld(58, 62, 1, -1); d.Weld(58, 126, 1, 1);
        }

        /// <summary>Pilar à esquerda, toco de perfil I soldado e a viga apoiada em cima, parafusada na mesa.</summary>
        static void StubBracketSk(D d)
        {
            d.Rect(20, 8, 6, 134, "main"); d.Rect(54, 8, 6, 134, "main"); d.Line("main", 26, 8, 54, 8);
            d.Beam(66, 208, 26, 56, "main");
            d.Beam(60, 132, 82, 44, "plate");                                              // toco
            d.Rect(112, 86, 3, 36, "plate");                                               // enrijecedor do toco
            d.BoltV(82, 76, 88); d.BoltV(100, 76, 88);
            d.Weld(60, 82, 1, -1); d.Weld(60, 126, 1, 1);
        }

        /// <summary>Viga em vista lateral sobre o concreto: chapa de apoio, graute e chumbadores pela mesa de baixo.</summary>
        static void BeamOnConcreteSk(D d)
        {
            d.Beam(40, 210, 22, 52, "main");
            d.Rect(34, 74, 76, 5, "plate");                                                // chapa de apoio
            d.Rect(28, 79, 88, 5, "thin");                                                 // graute
            d.Rect(14, 84, 116, 58, "thin");
            for (double x = 22; x < 126; x += 18) d.Line("thin", x, 142, x + 14, 126);     // hachura do concreto
            foreach (double x in new[] { 56.0, 88 }) { d.Line("rod", x, 62, x, 128); d.Line("rod", x, 128, x + 8, 128); d.Rect(x - 3.2, 64, 6.4, 3, "bolt"); }
        }

        /// <summary>Tubo em vista lateral com o flange na ponta e, à direita, o flange de frente com a furação.</summary>
        static void FlangeSk(D d)
        {
            d.Rect(10, 58, 80, 34, "main");
            d.Rect(90, 34, 6, 82, "plate");
            d.Weld(90, 58, -1, -1); d.Weld(90, 92, -1, 1);
            d.Circ(160, 75, 44, "plate"); d.Circ(160, 75, 17, "main");
            for (int i = 0; i < 8; i++) { double a = Math.PI * (i + 0.5) / 4; d.Bolt(160 + 32 * Math.Cos(a), 75 + 32 * Math.Sin(a)); }
        }

        /// <summary>Dois perfis paralelos em pé, com presilhas ou diagonais entre eles.</summary>
        /// <summary>Escada: vista lateral da reta; planta da escada em L e em U.</summary>
        static void StairSk(D d, string v)
        {
            v = v ?? "";
            if (v.StartsWith("Reta") || v == "")
            {
                d.Line("thin", 20, 138, 200, 138);                                             // piso de baixo
                d.Poly("main", 40, 138, 58, 138, 172, 44, 154, 44);                            // longarina
                for (int i = 1; i <= 6; i++) d.Line("plate", 40 + i * 17, 138 - i * 14.5 + 6, 62 + i * 17, 138 - i * 14.5 + 6);
                d.Rect(166, 40, 40, 8, "plate");                                               // piso de cima
                foreach (double x in new[] { 52.0, 105, 158 })
                {
                    double y = 138 - (x - 40) * 0.825;
                    d.Line("rod", x, y, x, y - 36);                                            // montante
                }
                d.Line("rod", 52, 92.1, 158, 4.6); d.Line("rod", 52, 108.1, 158, 20.6);         // corrimão e travessa
                d.Text(22, 150, "desnível / ângulo");
                return;
            }
            bool u = v.EndsWith("U");
            // planta: primeiro lance sobe para a direita, patamar, segundo lance
            d.Rect(20, 96, 100, 30, "main"); for (double x = 32; x < 120; x += 12) d.Line("plate", x, 96, x, 126);
            if (u)
            {
                d.Rect(120, 58, 40, 68, "plate");
                d.Rect(20, 58, 100, 30, "main"); for (double x = 32; x < 120; x += 12) d.Line("plate", x, 58, x, 88);
                d.Text(24, 140, "sobe →"); d.Text(24, 52, "← sobe");
            }
            else
            {
                d.Rect(120, 96, 34, 30, "plate");
                d.Rect(124, 16, 30, 80, "main"); for (double y = 28; y < 96; y += 12) d.Line("plate", 124, y, 154, y);
                d.Text(24, 140, "sobe →"); d.Text(160, 60, "↑ sobe");
            }
            d.Text(126, 140, "patamar");
        }

        /// <summary>Guarda-corpo em vista: montantes, corrimão, travessa e rodapé.</summary>
        static void CopeSk(D d, string v)
        {
            bool cima = v.StartsWith("Em cima"), baixo = v.EndsWith("mbaixo");
            d.Rect(14, 20, 40, 6, "thin"); d.Rect(31, 26, 6, 98, "thin"); d.Rect(14, 124, 40, 6, "thin");     // viga de apoio em corte
            double yt = 28, yb = 122, x0 = 42, x1 = 206, c = 30, h = 20;
            var p = new List<double> { x0, cima ? yt + h : yt };
            if (cima) { p.AddRange(new[] { x0 + c, yt + h, x0 + c, yt }); }
            p.AddRange(new[] { x1, yt, x1, yb });
            if (baixo) { p.AddRange(new[] { x0 + c, yb, x0 + c, yb - h, x0, yb - h }); } else p.AddRange(new[] { x0, yb });
            d.Poly("main", p.ToArray());
            d.Line("thin", cima ? x0 + c : x0, yt + 6, x1, yt + 6); d.Line("thin", baixo ? x0 + c : x0, yb - 6, x1, yb - 6);
            d.Text(84, 60, "comprimento × altura"); d.Text(84, 74, "na ponta clicada");
        }

        static void NotchSk(D d, string v)
        {
            bool baixo = v.StartsWith("Emb");
            double yt = 34, yb = 116;
            if (!baixo) d.Poly("main", 14, yt, 84, yt, 84, yt + 24, 136, yt + 24, 136, yt, 206, yt, 206, yb, 14, yb);
            else d.Poly("main", 14, yt, 206, yt, 206, yb, 136, yb, 136, yb - 24, 84, yb - 24, 84, yb, 14, yb);
            d.Line("thin", 14, baixo ? yt - 8 : yb + 8, 84, baixo ? yt - 8 : yb + 8);
            d.Text(30, baixo ? yt - 12 : yb + 22, "posição"); d.Text(88, 78, "entalhe");
        }

        static void EaveSk(D d, string v)
        {
            d.Rect(128, 60, 12, 86, "main");                                                   // pilar
            d.Poly("main", 20, 36, 140, 60, 140, 70, 20, 46);                                  // viga existente... e o balanço
            d.Poly(v.StartsWith("Toco") ? "plate" : "main", 140, 60, 200, 72, 200, 82, 140, 70);
            if (v.EndsWith("mão-francesa")) d.Line("rod", 140, 112, 184, 78);
            d.Rect(188, 60, 8, 10, "thin");                                                    // terça do balanço
            d.Line("thin", 140, 96, 140, 104); d.Line("thin", 200, 96, 200, 104); d.Line("thin", 140, 100, 200, 100);
            d.Text(150, 112, "balanço"); d.Text(24, 30, "viga da borda"); d.Text(176, 54, "terça");
        }

        static void FlatSheetsSk(D d)
        {
            d.Poly("plate", 40, 250, 250, 250, 290, 70, 40, 70);          // pano
            foreach (double y in new[] { 230.0, 180, 130, 90 })
                d.Line("main", 50, y, 244 + (250 - y) * 0.2, y);            // terças
            d.Line("thin", 60, 60, 60, 262); d.Line("thin", 160, 60, 160, 262);   // apoios
            d.Text(70, 50, "telha"); d.Text(196, 280, "terças");
        }

        static void CurvedSk(D d)
        {
            double cx = 110, cy = 300, R = 240;
            var p = new List<double>();
            for (int i = 0; i <= 12; i++) { double a = (-112 + 44.0 * i / 12) * Math.PI / 180; p.Add(cx + R * Math.Cos(a)); p.Add(cy + R * Math.Sin(a)); }
            d.Line("main", p.ToArray());
            for (int i = 1; i <= 11; i += 2)
            {
                double a = (-112 + 44.0 * i / 12) * Math.PI / 180;
                d.Rect(cx + (R - 7) * Math.Cos(a) - 3, cy + (R - 7) * Math.Sin(a) - 3, 6, 6, "plate");   // terças
            }
            d.Line("thin", cx, 130, cx - 40, 78); d.Text(cx - 8, 112, "R");
            d.Text(70, 52, "telha calandrada"); d.Text(84, 96, "terças");
        }

        static void RailSk(D d)
        {
            d.Rect(14, 124, 192, 12, "thin");                                                  // piso ou viga
            d.Rect(14, 30, 192, 5, "main");                                                    // corrimão
            foreach (double x in new[] { 16.0, 78, 140, 200 }) d.Rect(x, 35, 4, 89, "main");
            d.Line("rod", 20, 66, 200, 66);                                                    // travessa
            d.Rect(20, 106, 180, 18, "plate");                                                 // rodapé
            d.Text(70, 22, "corrimão"); d.Text(84, 60, "travessa"); d.Text(90, 118, "rodapé");
        }

        static void BattenSk(D d, string v)
        {
            d.Rect(70, 6, 12, 138, "main"); d.Rect(138, 6, 12, 138, "main");
            d.Rect(74, 10, 72, 14, "plate"); d.Rect(74, 126, 72, 14, "plate");             // chapas de extremidade
            if (v.StartsWith("Treli"))
            {
                double[] ys = { 24, 58, 92, 126 };
                for (int i = 0; i < 3; i++)
                {
                    bool ida = i % 2 == 0;
                    d.Line("plate", ida ? 76 : 144, ys[i], ida ? 144 : 76, ys[i + 1]);
                    if (v.EndsWith("em X")) d.Line("plate", ida ? 144 : 76, ys[i], ida ? 76 : 144, ys[i + 1]);
                }
            }
            else foreach (double y in new[] { 52.0, 86 }) d.Rect(74, y, 72, 12, "plate");
        }

        /// <summary>Peça de concreto à esquerda, inserto com barras e a viga na chapa simples ou no consolo.</summary>
        static void InsertSk(D d, string v)
        {
            d.Rect(10, 8, 60, 134, "thin");
            for (double y = 20; y < 140; y += 16) d.Line("thin", 10, y + 10, 26, y);       // hachura do concreto
            d.Rect(70, 32, 5, 86, "plate");                                                // inserto
            foreach (double y in new[] { 46.0, 104 }) { d.Line("rod", 70, y, 28, y); d.Line("rod", 28, y, 28, y + 10); }
            d.Beam(86, 208, 44, 62, "main");
            if (v.StartsWith("Consolo")) { d.Rect(75, 106, 60, 5, "plate"); d.Poly("plate", 75, 111, 126, 111, 75, 136); d.BoltV(100, 100, 113); d.BoltV(118, 100, 113); d.Weld(75, 106, 1, -1); }
            else { d.Rect(75, 56, 34, 38, "plate"); d.Bolt(98, 64); d.Bolt(98, 75); d.Bolt(98, 86); d.Weld(75, 56, 1, -1); d.Weld(75, 94, 1, 1); }
        }

        /// <summary>Pilar à esquerda com enrijecedores; viga com talas nas duas mesas e chapa simples na alma.</summary>
        static void FlangePlatesSk(D d)
        {
            d.Rect(20, 8, 6, 134, "main"); d.Rect(54, 8, 6, 134, "main"); d.Line("main", 26, 8, 54, 8);
            d.Beam(66, 208, 44, 62, "main");
            d.Rect(60, 39, 78, 5, "plate"); d.Rect(60, 106, 78, 5, "plate");            // talas de mesa
            d.Rect(60, 58, 34, 34, "plate");                                              // chapa de alma
            d.Rect(26, 44, 28, 4, "plate"); d.Rect(26, 102, 28, 4, "plate");            // enrijecedores do pilar
            foreach (double x in new[] { 86.0, 104, 122 }) { d.BoltV(x, 39, 50); d.BoltV(x, 100, 111); }
            foreach (double y in new[] { 65.0, 75, 85 }) d.Bolt(82, y);
            d.Weld(60, 39, 1, -1); d.Weld(60, 111, 1, 1); d.Weld(60, 58, 1, -1);
        }

        /// <summary>X de cantoneiras: uma passa inteira, a outra é cortada e parafusa na chapa central.</summary>
        static void XPlateSk(D d)
        {
            d.Poly("plate", 78, 60, 110, 44, 142, 60, 148, 90, 110, 106, 72, 90);
            d.Poly("sec", 14, 128, 22, 138, 206, 22, 198, 12);                             // diagonal inteira
            d.Poly("sec", 14, 22, 22, 12, 96, 59, 88, 69);                                 // metade de cima
            d.Poly("sec", 124, 91, 132, 81, 206, 128, 198, 138);                           // metade de baixo
            d.Bolt(102, 80); d.Bolt(118, 70); d.Bolt(80, 59); d.Bolt(92, 66); d.Bolt(128, 84); d.Bolt(140, 91);
        }

        /// <summary>Viga de lado com os pinos na mesa de cima e a laje tracejada.</summary>
        static void StudsSk(D d)
        {
            d.Rect(14, 92, 192, 6, "main"); d.Rect(14, 134, 192, 6, "main"); d.Line("main", 14, 98, 14, 134); d.Line("main", 206, 98, 206, 134);
            for (double x = 30; x <= 190; x += 20) { d.Rect(x - 2, 66, 4, 26, "plate"); d.Rect(x - 5, 62, 10, 4, "plate"); }
            d.Line("sec", 8, 52, 212, 52); d.Line("sec", 8, 92, 14, 92); d.Line("sec", 206, 92, 212, 92);
        }
    }
}
