// Otimizador Windows 11 26H2 - ponto de entrada, recursos embutidos e fontes.
// Compilado pelo Montar-Exe.ps1 com o csc.exe do .NET Framework 4.8 (C# 5).
using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;

[assembly: AssemblyTitle("Otimizador Windows 11 26H2")]
[assembly: AssemblyProduct("Otimizador Windows 11 26H2")]
[assembly: AssemblyCompany("Thiago")]
[assembly: AssemblyCopyright("Thiago 2026")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace Otimizador
{
    public static class Programa
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // --simular: roda tudo de mentira (nao toca no PC)
            // --cena=X: abre direto numa tela para conferir o visual (sempre simulado)
            bool simular = false;
            string cena = "";
            foreach (string a in args)
            {
                if (a == "--simular") simular = true;
                else if (a.StartsWith("--cena=")) cena = a.Substring(7);
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.DispatcherUnhandledException += delegate (object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
            {
                Falha(e.Exception); e.Handled = true;
            };
            try
            {
                Recursos.Preparar();
                app.Exit += delegate { Recursos.Limpar(); };
                JanelaPrincipal j = new JanelaPrincipal(simular, cena);
                app.Run(j.Janela);
            }
            catch (Exception ex) { Falha(ex); }
        }

        static void Falha(Exception ex)
        {
            string arq = Path.Combine(Path.GetTempPath(), "OtimizadorWin11-erro.txt");
            try { File.WriteAllText(arq, DateTime.Now + Environment.NewLine + ex); } catch { }
            MessageBox.Show("Ocorreu um erro inesperado.\n\n" + ex.Message + "\n\nDetalhes em:\n" + arq,
                "Otimizador", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // Arquivos embutidos no .exe e a pasta temporaria onde o script roda.
    public static class Recursos
    {
        public static string PastaTemp;
        public static string CaminhoScript;

        public static Stream Abrir(string nome)
        {
            Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome);
            if (s == null) throw new FileNotFoundException("Recurso embutido ausente: " + nome);
            return s;
        }

        public static void Preparar()
        {
            string raiz = Path.Combine(Path.GetTempPath(), "OtimizadorWin11App");
            Directory.CreateDirectory(raiz);
            foreach (string d in Directory.GetDirectories(raiz))
                try { Directory.Delete(d, true); } catch { }

            PastaTemp = Path.Combine(raiz, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(PastaTemp);

            CaminhoScript = Path.Combine(PastaTemp, "Otimizador-Win11-26H2.ps1");
            string texto;
            using (Stream s = Abrir("Script.ps1"))
            using (StreamReader r = new StreamReader(s, Encoding.UTF8, true))
                texto = r.ReadToEnd();
            File.WriteAllText(CaminhoScript, texto, new UTF8Encoding(true)); // BOM p/ PowerShell 5.1
        }

        public static void Limpar()
        {
            try { if (PastaTemp != null) Directory.Delete(PastaTemp, true); } catch { }
        }
    }
}
