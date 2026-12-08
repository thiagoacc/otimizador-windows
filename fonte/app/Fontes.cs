// Fontes da interface. Usa a familia Hideout se os arquivos existirem no PC (pasta
// "Fontes" ao lado do .exe, D:\APP\FONTES ou a pasta de fontes do Windows). A Hideout e
// comercial (Monotype), entao NAO vai embutida no .exe. Sem ela, cai na Segoe UI Variable,
// que vem em todo Windows 11.
//
// Cada papel (Display, Titulo, Forte...) aponta para UM arquivo e recebe o peso real
// daquele arquivo. Os arquivos da Hideout tem nomes internos fora do padrao ("Hideout ☞",
// "Hideout-CondensedBlack ☞"), por isso a familia e lida direto do arquivo, nunca por nome.
//
// A Hideout desenha o "1" igual a um "I" (Windows 11 vira "Windows II"), e nenhum conjunto
// estilistico dela troca isso. Por isso cada papel vira uma familia composta: os digitos
// 0-9 vem de uma fonte do Windows com o mesmo peso (Segoe UI Variable; Bahnschrift
// condensada nos papeis condensados) e todo o resto vem da Hideout.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;

namespace Otimizador
{
    public static class Fontes
    {
        class Papel
        {
            public string Chave, Arquivo, Digitos, Reserva;
            public FontWeight PesoReserva;
            public Papel(string chave, string arquivo, string digitos, string reserva, FontWeight pesoReserva)
            { Chave = chave; Arquivo = arquivo; Digitos = digitos; Reserva = reserva; PesoReserva = pesoReserva; }
        }

        const string Display = "Segoe UI Variable Display, Segoe UI";
        const string Texto = "Segoe UI Variable Text, Segoe UI";
        const string Pequena = "Segoe UI Variable Small, Segoe UI";

        static readonly Papel[] Papeis =
        {
            new Papel("Display", "Hideout Condensed Black.otf",       "Bahnschrift Bold Condensed",     Display, FontWeights.Bold),     // titulo grande
            new Papel("Titulo",  "Hideout Black.otf",                 "Segoe UI Variable Display",      Display, FontWeights.Bold),     // nome do app, modais
            new Papel("Forte",   "Hideout Bold.otf",                  "Segoe UI Variable Display",      Display, FontWeights.SemiBold), // titulos e botoes
            new Papel("Media",   "Hideout SemiBold.otf",              "Segoe UI Variable Text",         Texto,   FontWeights.SemiBold), // menus, destaques
            new Papel("Texto",   "Hideout Regular.otf",               "Segoe UI Variable Text",         Texto,   FontWeights.Normal),   // chips, rotulos curtos
            new Papel("Rotulo",  "Hideout Condensed Semi Bold.otf",   "Bahnschrift SemiBold Condensed", Pequena, FontWeights.SemiBold), // rotulos em caixa alta
            new Papel("Marca",   "Hideout Ghost Condensed Black.otf", "Bahnschrift Bold Condensed",     Display, FontWeights.Bold),     // marca d'agua (so letras)
        };

        public static bool TemHideout { get; private set; }
        public static string Pasta { get; private set; }

        // Grava FonteX (FontFamily) e PesoX (FontWeight) para cada papel nos dicionarios,
        // mais o tamanho do titulo grande (a Hideout Condensed cabe maior que a Segoe).
        public static void Aplicar(params ResourceDictionary[] destinos)
        {
            Pasta = AcharPasta();
            foreach (Papel p in Papeis)
            {
                FontWeight peso = p.PesoReserva;
                FontFamily ff = null;
                if (Pasta != null)
                {
                    FontFamily h = Abrir(Path.Combine(Pasta, p.Arquivo), out peso);
                    if (h != null) { ff = Compor(h, p.Digitos); TemHideout = true; }
                }
                if (ff == null) { ff = new FontFamily(p.Reserva); peso = p.PesoReserva; }
                foreach (ResourceDictionary r in destinos)
                {
                    r["Fonte" + p.Chave] = ff;
                    r["Peso" + p.Chave] = peso;
                }
            }
            foreach (ResourceDictionary r in destinos)
            {
                r["TamanhoDisplay"] = TemHideout ? 50.0 : 40.0;
                r["AlturaDisplay"] = TemHideout ? 48.0 : 46.0;
            }
        }

        // Familia composta: digitos de uma fonte do Windows, o resto da Hideout.
        static FontFamily Compor(FontFamily hideout, string digitos)
        {
            try
            {
                FontFamily c = new FontFamily();
                FontFamilyMap d = new FontFamilyMap();
                d.Unicode = "0030-0039";
                d.Target = digitos;
                FontFamilyMap resto = new FontFamilyMap();
                resto.Unicode = "0000-10FFFF";
                resto.Target = hideout.Source;
                c.FamilyMaps.Add(d);
                c.FamilyMaps.Add(resto);
                return c;
            }
            catch { return hideout; }
        }

        // Familia do arquivo + o peso da face real (sem negrito/italico simulados).
        static FontFamily Abrir(string caminho, out FontWeight peso)
        {
            peso = FontWeights.Normal;
            if (!File.Exists(caminho)) return null;
            try
            {
                foreach (FontFamily ff in Fonts.GetFontFamilies(caminho))
                {
                    foreach (Typeface tf in ff.GetTypefaces())
                    {
                        GlyphTypeface gt;
                        if (tf.Style == FontStyles.Normal && tf.TryGetGlyphTypeface(out gt) &&
                            gt.StyleSimulations == StyleSimulations.None)
                        {
                            peso = tf.Weight;
                            return ff;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        static string AcharPasta()
        {
            List<string> locais = new List<string>();
            try
            {
                string aoLado = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                locais.Add(Path.Combine(aoLado, "Fontes"));
                locais.Add(aoLado);
            }
            catch { }
            locais.Add(@"D:\APP\FONTES");
            try { locais.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts")); } catch { }
            try { locais.Add(Environment.GetFolderPath(Environment.SpecialFolder.Fonts)); } catch { }

            foreach (string dir in locais)
            {
                try
                {
                    if (File.Exists(Path.Combine(dir, "Hideout Regular.otf")) &&
                        File.Exists(Path.Combine(dir, "Hideout Bold.otf")))
                        return dir;
                }
                catch { }
            }
            return null; // usa a Segoe
        }
    }
}
