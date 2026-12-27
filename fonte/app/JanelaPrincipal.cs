// Otimizador Windows - logica da janela.
// Carrega o XAML, faz a abertura (le o PC enquanto o logo gira), mostra o inicio, dispara o
// script PowerShell embutido e desenha o progresso lendo a saida linha a linha. Cuida tambem
// dos menus, do painel "O que muda", das janelas de aviso e das cenas de teste (--cena=).
//
// Regra: o script nunca e interrompido no meio. O registro de desfazer (ledger) so e gravado
// no fim do modo Aplicar, entao matar o processo perderia o Desfazer. Fechar a janela durante
// a execucao so esconde a janela; o app sai sozinho quando o script termina.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Traco = System.Windows.Shapes.Path;

namespace Otimizador
{
    // disco fisico em 2 niveis (tipo+tamanho em cima, modelo embaixo) + letras das particoes linkadas (C:, X:, ...)
    class DiscoInfo
    {
        public string Titulo, Modelo;
        public List<string> Letras = new List<string>();
        public DiscoInfo(string titulo, string modelo) { Titulo = titulo; Modelo = modelo; }
    }

    // o que a abertura leu do PC (sempre em 2 niveis: valor limpo + sublinha discreta)
    class InfoPC
    {
        public string Cpu = "Processador", CpuSub = "", PlacaMae = "—", Gpu = "—", GpuSub = "", GpuTip = "",
                      Memoria = "—", MemoriaSub = "", Disco = "—", DiscoSub = "", Windows = "Windows", WindowsSub = "", Build = "";
        public int ExtraGpus;
        public List<DiscoInfo> Discos = new List<DiscoInfo>();
        public bool Notebook, Ledger;
    }

    // um chip pequeno (ponto colorido ou icone + texto)
    class Chip
    {
        public Brush Ponto;
        public string Icone, Texto;
        public Chip(Brush ponto, string icone, string texto) { Ponto = ponto; Icone = icone; Texto = texto; }
    }

    // conteudo de uma janela de aviso
    class Modal
    {
        public string Icone, Titulo, Texto, Primario, Secundario;
        public Brush Cor;
        public bool Visto;                 // desenha o check animado no lugar do icone
        public bool Deslizar;              // exige deslizar a pilula (GlassSlideToConfirm)
        public string TextoDeslize;        // texto dentro da pilula
        public List<Chip> Resumo;          // chips abaixo do texto
        public Action AoPrimario, AoSecundario;
    }

    public partial class JanelaPrincipal
    {
        public Window Janela;

        const string PastaRegistros = @"C:\OtimizadorWin11";
        const string ArquivoLedger = @"C:\OtimizadorWin11\undo-ledger.json";
        const int MinPasso = 260;          // ms minimos por passo da abertura (da tempo de ler)
        const double AlturaEtapa = 36;     // altura de cada linha da lista de etapas

        // a pasta como aparece nos textos: o U+2060 (word joiner) impede a quebra de linha em "C:" | "\..."
        const string PastaNoTexto = "C:\u2060\\OtimizadorWin11";
        const string InfoMostrar = "Nada é alterado. A lista completa fica salva em " + PastaNoTexto + ".";
        const string InfoDesfazer = "Reverte registro (incl. HKCR), serviços, tarefas e memória. Não reinstala apps nem reverte BCD/rede/energia.";

        static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
        static readonly Regex RxLinha = new Regex(@"^\[(\d\d:\d\d:\d\d)\] \[([^\]]+)\] (.*)$", RegexOptions.Compiled);
        static readonly Regex RxSecao = new Regex(@"^\[(\d+)\]\s+(.*)$", RegexOptions.Compiled);
        static readonly Regex RxOndeErro = new Regex(@"^(At|No|Em) .+:\d+", RegexOptions.Compiled);
        static readonly int[] Portateis = { 8, 9, 10, 11, 12, 14, 18, 21, 30, 31, 32 };

        // nome curto de cada secao [n] do script
        static readonly string[] Etapas =
        {
            "Ponto de restauração", "Limpando ajustes antigos", "Desligando a IA do Windows",
            "Telemetria e propaganda", "Serviços para Manual", "Energia e desempenho",
            "VBS / Integridade de memória", "GPU e jogos", "Memória e SSD", "Rede",
            "Interface e aparência", "Edge", "OneDrive e criptografia", "Removendo bloatware"
        };
        static readonly string[] FasesDesfazer = { "Lendo o registro de desfazer", "Voltando os ajustes", "Concluindo" };
        static readonly string[] Protegidos =
        {
            "Impressão", "Store base", "Instalador de Apps", "Codecs de vídeo/imagem",
            "Gaming Services", "WinUI / VCLibs", "Segurança do Windows", "Núcleo do shell"
        };

        static readonly Brush DegradeVerde = Degrade(0x5E, 0xE3, 0xA8, 0x16, 0xA3, 0x7A);
        static readonly Brush DegradeAmbar = Degrade(0xFC, 0xD3, 0x4D, 0xF5, 0x9E, 0x0B);
        static readonly Brush DegradeVermelho = Degrade(0xF8, 0x71, 0x71, 0xDC, 0x26, 0x26);
        static readonly IEasingFunction CurvaVooX = Congelar(new Curva(0.5, 0, 0.1, 1));   // sai devagar para o lado

        // ---------------------------------------------------------------- estado
        readonly bool _simular;
        readonly string _cena;
        string _modo = "Mostrar";              // Mostrar | Aplicar | Desfazer
        bool _rodando, _temLedger, _fecharNoFim, _concluiu, _depoisConcluido, _filtrar, _simErro;
        bool _naAbertura = true, _aberturaIniciada, _saiuAbertura, _modalAberto, _painelAberto;
        volatile bool _pularAbertura;
        int _ok, _avisos, _erro, _secaoAtual, _linhasSecao, _linhasAntes, _totalDesfazer, _feitosDesfazer, _fase;
        double _alvo;
        ItemLog _secaoPendente, _linhaMenu;
        Modal _modalAtual;
        object _dicaDesfazer;
        DateTime _inicio;
        DispatcherTimer _relogio, _timerAviso, _timerLive;
        bool _liveRodando;
        Animado _progresso, _rolagemSuave;
        RotateTransform _giro;
        ScaleTransform _escalaLogo;
        TranslateTransform _vooLogo;
        TaskbarItemInfo _barraTarefas;

        readonly ObservableCollection<ItemEtapa> _etapas = new ObservableCollection<ItemEtapa>();
        readonly ObservableCollection<ItemPasso> _passos = new ObservableCollection<ItemPasso>();
        ObservableCollection<ItemLog> _logs = new ObservableCollection<ItemLog>();   // o que aparece
        readonly List<ItemLog> _todos = new List<ItemLog>();                        // o registro inteiro
        readonly StringBuilder _logTexto = new StringBuilder();

        // ---------------------------------------------------------------- elementos
        Grid _raiz, _logoBarra, _paginaInicio, _colunaDireitaInicio, _cabecalho, _paginaExec,
             _camadaAbertura, _aberturaLogo, _camadaModal, _linhaDisco, _camadaOnda,
             _paginaControles, _cabecalhoControles, _paginaApps, _rodapeApps,
             _paginaMudancas, _cabecalhoMudancas, _painelSistemaExpandido;
        ScrollViewer _gridControles;
        DockPanel _colunaCompactaPC;
        Canvas _orbes;
        Border _tinta, _cartaoPC, _sidebarDireita, _spinnerExecHost, _rodape, _cartaoProgresso, _cartaoRegistro, _barraPreviaApps, _barraAcoesExec, _barraAcoesPrevia, _seloFiltro,
               _cartaoModal, _modalDeslizeHost, _aviso,
               _cartaoAppsLista, _cartaoMudancasEsq, _cartaoMudancasDir, _sisRamBarra,
               _pilulaGpus, _pilulaDiscos, _listaDiscosExtraWrap, _liveRamBarra, _liveGpuBarra, _liveDiscoBarra, _painelTelemetria, _dockPopover;
        Button _dockStatusPilula;
        int _dockNivel = 1;
        DeslizeConfirmar _deslize;
        StackPanel _marcaBarra, _registroVazio, _aberturaTextos, _listaDiscosExtra,
                   _rodapeControles, _cabecalhoApps, _sisListaGpus, _sisListaDiscos;
        Button _modoAplicar, _modoDesfazer, _modoViVe, _modoControles, _botaoDiagSistema,
               _botaoVoltarPrevia, _botaoEscolherAppsExec, _botaoOtimizarAgora,
               _navInicio, _navOtimizar, _navViVe, _navControles, _navApps, _navMudancas, _navDesfazer;
        ScaleTransform _escalaBotaoApps, _escalaBotaoOtimizar;
        Ellipse _pontoPassoApps;
        bool _estadoCacheOk, _cacheUpdTravado, _cacheDefOff, _cacheEdgeInst, _buscaGlobalAberta;
        int _estadoLendo;
        ManualResetEvent _evEstadoBoot;
        TextBlock _chipEdicaoWindows, _txtChipDefender, _txtChipUpdate;
        Button _cardInicioMudancas, _cardInicioDiagnostico, _cardInicioRegistro, _botaoBuscaGlobal;
        Grid _gridCardOtimizar, _orbeDockHost, _camadaBuscaGlobal;
        Border _fundoBuscaGlobal, _sheetBuscaGlobal;
        TextBox _inputBuscaGlobal;
        StackPanel _listaResultadosBusca;
        OrbeBotaoMais _orbeDock;
        ToggleButton _chaveDefender, _chaveUpdate, _chaveEdge, _chaveTeste;
        TextBlock _textoStatus, _infoCpu, _subCpu, _infoPlacaMae, _infoGpu, _subGpu, _textoMaisGpus,
                  _infoMem, _subMem, _infoDisco, _subDisco, _textoMaisDiscos, _setaDiscos, _iconeTipo, _infoWin, _subWin,
                  _liveRamTexto, _liveProcs, _liveSvcs, _iconeExpandirPC,
                  _tituloModoAplicar, _descModoAplicar, _tagModoAplicar,
                  _tituloModoDesfazer, _descModoDesfazer, _tagDesfazer,
                  _tituloModoControles, _descModoControles, _tagModoControles, _textoProtegidosRodape,
                  _tagPassoPrevia, _tituloPreviaApps, _listaPreviaApps, _textoVoltarPrevia, _textoBotaoAppsExec, _badgeQtdApps,
                  _textoPastaLogs, _textoCopiarLog, _textoVoltarExec, _textoOtimizarAgora,
                  _percentual, _titExec, _etapaAtual, _tempo,
                  _contagemEtapa, _contOk, _contAviso, _contErro, _aberturaMarca, _aberturaStatus,
                  _modalIcone, _modalTitulo, _modalTexto, _avisoIcone, _avisoTexto,
                  _contagemApps, _placeholderBuscaApps, _textoRemoverApps, _estadoUpdate, _estadoDefender, _estadoEdge, _estadoRede,
                  _heroLinha1, _heroLinha2, _heroSub, _tituloInicio, _subInicio, _textoBotaoMudancas,
                  _textoVoltarControles, _tituloControles, _subControles, _tituloModoTeste, _subModoTeste,
                  _rotuloTopicoSistema, _rotuloTopicoRede,
                  _textoVoltarApps, _tituloApps, _subApps,
                  _textoVoltarMudancas, _tituloMudancas, _subMudancas, _rotuloProtegidosMudancas, _descProtegidosMudancas, _tituloGarantiaMudancas, _textoGarantiaMudancas,
                  _tituloSistema, _subSistema, _textoDiagSistema,
                  _rotuloSisCpu, _rotuloSisPlaca, _rotuloSisGpu, _rotuloSisWin, _rotuloSisDiscos,
                  _sisCpu, _sisSubCpu, _sisPlacaMae, _sisSubPlacaMae, _sisIconeTipo, _sisWin, _sisSubWin,
                  _sisMemTitulo, _sisMemSub, _sisRamPct, _sisRamDetalhe, _sisProcs, _sisSvcs;
        InfoPC _infoPc;
        bool _sistemaAberto, _appsVeioExec, _appsRevisados;
        string _idioma = "pt";
        Ellipse _pontoStatus, _pontoOk, _aberturaBrilho, _aberturaTrilho, _modalBrilho, _modalCirculo,
                _pontoUpdate, _pontoDefender, _pontoEdge, _pontoRede;
        Traco _arco, _arcoBrilho, _aberturaArco, _modalVisto;
        Button _botaoMais, _botaoMin, _botaoFechar, _botaoVerMudancas, _botaoPasta, _botaoCopiar,
               _botaoIdiomaPT, _botaoIdiomaES, _botaoIdiomaEN,
               _botaoVoltar, _botaoFecharPainel, _modalPrimario, _modalSecundario,
               _botaoFecharControles,
               _botaoFecharApps, _botaoRemoverApps, _botaoMarcarApps, _botaoLimparApps, _botaoPadraoApps, _botaoLimparBuscaApps, _botaoRepararRede;
        TextBox _buscaApps;
        System.Windows.Data.ListCollectionView _viewApps;
        string _filtroAppsNorm = "";
        ContextMenu _menuMais, _menuRegistro;
        MenuItem _itemMudancas, _itemPasta, _itemLimparLogs, _itemDiagnostico, _itemSobre, _itemCopiarLinha, _itemCopiarTudo, _itemFiltro, _itemPastaRegistro,
                 _itemControles, _itemApps;
        ItemsControl _listaEtapas, _listaLog, _aberturaLista, _listaMudancas, _listaApps;
        readonly ObservableCollection<ItemApp> _apps = new ObservableCollection<ItemApp>();
        bool _controlesAberto, _appsAberto, _ajustandoControles, _acaoRodando, _modoTeste, _discosAberto, _temMaisDiscos;
        ScrollViewer _rolagemEtapas, _rolagemLog;
        WrapPanel _listaProtegidos, _modalResumo;

        // ================================================================ montagem
        public JanelaPrincipal(bool simular, string cena)
        {
            _cena = (cena ?? "").Trim().ToLowerInvariant();
            _simular = simular || _cena.Length > 0;               // cena de teste nunca roda o script de verdade
            _pularAbertura = _cena.Length > 0 && _cena != "abertura";

            using (Stream s = Recursos.Abrir("Janela.xaml"))
                Janela = (Window)XamlReader.Load(s);

            // Menus e dicas abrem em janelas proprias (popups), que nao enxergam os recursos da
            // janela. Copia estilos, cores e fontes tambem para os recursos do aplicativo.
            ResourceDictionary app = Application.Current.Resources;
            foreach (object k in Janela.Resources.Keys) app[k] = Janela.Resources[k];
            Fontes.Aplicar(Janela.Resources, app);

            Ligar();
            PrepararListas();
            PrepararApps();
            _dicaDesfazer = _modoDesfazer.ToolTip;
            ToolTipService.SetShowOnDisabled(_modoDesfazer, true);
            Eventos();

            _progresso = new Animado(delegate (double v)
            {
                Geometry g = Arco(64, 64, 57, v);
                _arco.Data = g;
                _arcoBrilho.Data = g;
                _percentual.Text = ((int)Math.Floor(v * 100 + 1e-6)).ToString(CultureInfo.InvariantCulture);
            }, 0);
            _rolagemSuave = new Animado(delegate (double v) { _rolagemEtapas.ScrollToVerticalOffset(v); }, 0);

            _barraTarefas = new TaskbarItemInfo();
            Janela.TaskbarItemInfo = _barraTarefas;

            if (!_pularAbertura) _orbes.Opacity = 0;   // as luzes do fundo acendem na abertura
        }

        T N<T>(string nome) where T : class
        {
            T t = Janela.FindName(nome) as T;
            if (t == null) throw new InvalidOperationException("A interface nao tem o elemento \"" + nome + "\" (" + typeof(T).Name + ").");
            return t;
        }

        void Ligar()
        {
            _raiz = N<Grid>("Raiz");
            _tinta = N<Border>("Tinta");
            _orbes = N<Canvas>("Orbes");
            if (_orbes != null)
            {
                FundoPrismaVivo fundoVivo = new FundoPrismaVivo();
                fundoVivo.Width = 1080;
                fundoVivo.Height = 720;
                _orbes.Children.Add(fundoVivo);
                _raiz.SizeChanged += delegate
                {
                    if (_raiz.ActualWidth > 0) fundoVivo.Width = _raiz.ActualWidth;
                    if (_raiz.ActualHeight > 0) fundoVivo.Height = _raiz.ActualHeight;
                };
            }
            _logoBarra = N<Grid>("LogoBarra");
            _marcaBarra = N<StackPanel>("MarcaBarra");
            _botaoMais = N<Button>("BotaoMais");
            _botaoIdiomaPT = N<Button>("BotaoIdiomaPT");
            _botaoIdiomaES = N<Button>("BotaoIdiomaES");
            _botaoIdiomaEN = N<Button>("BotaoIdiomaEN");
            _heroLinha1 = N<TextBlock>("HeroLinha1");
            _heroLinha2 = N<TextBlock>("HeroLinha2");
            _heroSub = N<TextBlock>("HeroSub");
            _tituloInicio = N<TextBlock>("TituloInicio");
            _subInicio = N<TextBlock>("SubInicio");
            _textoBotaoMudancas = N<TextBlock>("TextoBotaoMudancas");
            _menuMais = N<ContextMenu>("MenuMais");
            _itemMudancas = N<MenuItem>("ItemMudancas");
            _itemControles = N<MenuItem>("ItemControles");
            _itemApps = N<MenuItem>("ItemApps");
            _itemPasta = N<MenuItem>("ItemPasta");
            _itemLimparLogs = N<MenuItem>("ItemLimparLogs");
            _itemDiagnostico = N<MenuItem>("ItemDiagnostico");
            _itemSobre = N<MenuItem>("ItemSobre");
            _botaoMin = N<Button>("BotaoMinimizar");
            _botaoFechar = N<Button>("BotaoFechar");

            _paginaInicio = N<Grid>("PaginaInicio");
            _colunaDireitaInicio = N<Grid>("ColunaDireitaInicio");
            _cartaoPC = N<Border>("CartaoPC");
            _colunaCompactaPC = N<DockPanel>("ColunaCompactaPC");
            _iconeExpandirPC = N<TextBlock>("IconeExpandirPC");
            _painelSistemaExpandido = N<Grid>("PainelSistemaExpandido");
            _pontoStatus = N<Ellipse>("PontoStatus");
            _textoStatus = N<TextBlock>("TextoStatus");
            _infoCpu = N<TextBlock>("InfoCpu");
            _subCpu = N<TextBlock>("SubCpu");
            _infoPlacaMae = N<TextBlock>("InfoPlacaMae");
            _infoGpu = N<TextBlock>("InfoGpu");
            _subGpu = N<TextBlock>("SubGpu");
            _pilulaGpus = N<Border>("PilulaGpus");
            _textoMaisGpus = N<TextBlock>("TextoMaisGpus");
            _infoMem = N<TextBlock>("InfoMemoria");
            _subMem = N<TextBlock>("SubMemoria");
            _infoDisco = N<TextBlock>("InfoDisco");
            _subDisco = N<TextBlock>("SubDisco");
            _linhaDisco = N<Grid>("LinhaDisco");
            _pilulaDiscos = N<Border>("PilulaDiscos");
            _textoMaisDiscos = N<TextBlock>("TextoMaisDiscos");
            _setaDiscos = N<TextBlock>("SetaDiscos");
            _listaDiscosExtraWrap = N<Border>("ListaDiscosExtraWrap");
            _listaDiscosExtra = N<StackPanel>("ListaDiscosExtra");
            _iconeTipo = N<TextBlock>("IconeTipo");
            _infoWin = N<TextBlock>("InfoWindows");
            _subWin = N<TextBlock>("SubWindows");
            _liveRamTexto = N<TextBlock>("LiveRamTexto");
            _liveRamBarra = N<Border>("LiveRamBarra");
            _liveGpuBarra = Janela.FindName("LiveGpuBarra") as Border;
            _liveDiscoBarra = Janela.FindName("LiveDiscoBarra") as Border;
            _dockPopover = Janela.FindName("DockPopover") as Border;
            _dockStatusPilula = Janela.FindName("DockStatusPilula") as Button;
            _painelTelemetria = N<Border>("PainelTelemetria");
            _liveProcs = N<TextBlock>("LiveProcs");
            _liveSvcs = N<TextBlock>("LiveSvcs");
            _cabecalho = N<Grid>("Cabecalho");
            _botaoVerMudancas = N<Button>("BotaoVerMudancas");
            _camadaOnda = N<Grid>("CamadaOndaClique");
            _sidebarDireita = N<Border>("SidebarDireita");
            _spinnerExecHost = N<Border>("SpinnerExecHost");
            if (_spinnerExecHost != null) _spinnerExecHost.Child = new OrbeCromaticoVivo { Width = 92, Height = 92 };
            Border orbeHeroHost = Janela.FindName("OrbeHeroHost") as Border;
            if (orbeHeroHost != null) orbeHeroHost.Child = new OrbeCromaticoVivo { Width = 88, Height = 88 };
            CarregarLogosEmbutidos();
            _chipEdicaoWindows = N<TextBlock>("ChipEdicaoWindows");
            _txtChipDefender = N<TextBlock>("TxtChipDefender");
            _txtChipUpdate = N<TextBlock>("TxtChipUpdate");
            _gridCardOtimizar = N<Grid>("GridCardOtimizar");
            _cardInicioMudancas = N<Button>("CardInicioMudancas");
            _cardInicioDiagnostico = N<Button>("CardInicioDiagnostico");
            _cardInicioRegistro = N<Button>("CardInicioRegistro");
            _orbeDockHost = N<Grid>("OrbeDockHost");
            if (_orbeDockHost != null)
            {
                _orbeDock = new OrbeBotaoMais { Width = 48, Height = 48, Icone = "\uE710" };
                _orbeDockHost.Children.Add(_orbeDock);
            }
            _botaoBuscaGlobal = N<Button>("BotaoBuscaGlobal");
            _camadaBuscaGlobal = N<Grid>("CamadaBuscaGlobal");
            _fundoBuscaGlobal = N<Border>("FundoBuscaGlobal");
            _sheetBuscaGlobal = N<Border>("SheetBuscaGlobal");
            _inputBuscaGlobal = N<TextBox>("InputBuscaGlobal");
            _listaResultadosBusca = N<StackPanel>("ListaResultadosBusca");
            _navInicio = N<Button>("NavInicio");
            _navOtimizar = N<Button>("NavOtimizar");
            _navViVe = N<Button>("NavViVe");
            _navControles = N<Button>("NavControles");
            _navApps = N<Button>("NavApps");
            _navMudancas = N<Button>("NavMudancas");
            _navDesfazer = N<Button>("NavDesfazer");
            if (_sidebarDireita != null) VidroVivo.ConectarSpotlight(_sidebarDireita);
            _modoAplicar = N<Button>("ModoAplicar");
            _modoDesfazer = N<Button>("ModoDesfazer");
            _modoViVe = N<Button>("ModoViVe");
            _modoControles = N<Button>("ModoControles");
            _tituloModoAplicar = N<TextBlock>("TituloModoAplicar");
            _descModoAplicar = N<TextBlock>("DescModoAplicar");
            _tagModoAplicar = N<TextBlock>("TagModoAplicar");
            _tituloModoDesfazer = N<TextBlock>("TituloModoDesfazer");
            _descModoDesfazer = N<TextBlock>("DescModoDesfazer");
            _tagDesfazer = N<TextBlock>("TagDesfazer");
            _tituloModoControles = N<TextBlock>("TituloModoControles");
            _descModoControles = N<TextBlock>("DescModoControles");
            _tagModoControles = N<TextBlock>("TagModoControles");
            _textoProtegidosRodape = N<TextBlock>("TextoProtegidosRodape");
            _rodape = N<Border>("Rodape");

            _paginaExec = N<Grid>("PaginaExecucao");
            _cartaoProgresso = N<Border>("CartaoProgresso");
            _arcoBrilho = N<Traco>("ArcoBrilho");
            _arco = N<Traco>("ArcoProgresso");
            _percentual = N<TextBlock>("TextoPercentual");
            _titExec = N<TextBlock>("TituloExecucao");
            _etapaAtual = N<TextBlock>("TextoEtapaAtual");
            _tempo = N<TextBlock>("TextoTempo");
            _contagemEtapa = N<TextBlock>("TextoContagemEtapa");
            _rolagemEtapas = N<ScrollViewer>("RolagemEtapas");
            _listaEtapas = N<ItemsControl>("ListaEtapas");
            _cartaoRegistro = N<Border>("CartaoRegistro");
            _barraPreviaApps = N<Border>("BarraPreviaApps");
            _barraAcoesExec = N<Border>("BarraAcoesExec");
            _barraAcoesPrevia = N<Border>("BarraAcoesPrevia");
            _pontoPassoApps = N<Ellipse>("PontoPassoApps");
            _tagPassoPrevia = N<TextBlock>("TagPassoPrevia");
            _tituloPreviaApps = N<TextBlock>("TituloPreviaApps");
            _listaPreviaApps = N<TextBlock>("ListaPreviaApps");
            _botaoVoltarPrevia = N<Button>("BotaoVoltarPrevia");
            _textoVoltarPrevia = N<TextBlock>("TextoVoltarPrevia");
            _botaoEscolherAppsExec = N<Button>("BotaoEscolherAppsExec");
            _textoBotaoAppsExec = N<TextBlock>("TextoBotaoAppsExec");
            _badgeQtdApps = N<TextBlock>("BadgeQtdApps");
            _escalaBotaoApps = N<ScaleTransform>("EscalaBotaoApps");
            _escalaBotaoOtimizar = N<ScaleTransform>("EscalaBotaoOtimizar");
            _seloFiltro = N<Border>("SeloFiltro");
            _pontoOk = N<Ellipse>("PontoOk");
            _contOk = N<TextBlock>("ContOk");
            _contAviso = N<TextBlock>("ContAviso");
            _contErro = N<TextBlock>("ContErro");
            _rolagemLog = N<ScrollViewer>("RolagemLog");
            _menuRegistro = N<ContextMenu>("MenuRegistro");
            _itemCopiarLinha = N<MenuItem>("ItemCopiarLinha");
            _itemCopiarTudo = N<MenuItem>("ItemCopiarTudo");
            _itemFiltro = N<MenuItem>("ItemFiltro");
            _itemPastaRegistro = N<MenuItem>("ItemPastaRegistro");
            _listaLog = N<ItemsControl>("ListaLog");
            _registroVazio = N<StackPanel>("RegistroVazio");
            _botaoPasta = N<Button>("BotaoPastaLogs");
            _textoPastaLogs = N<TextBlock>("TextoPastaLogs");
            _botaoCopiar = N<Button>("BotaoCopiarLog");
            _textoCopiarLog = N<TextBlock>("TextoCopiarLog");
            _botaoVoltar = N<Button>("BotaoVoltar");
            _textoVoltarExec = N<TextBlock>("TextoVoltarExec");
            _botaoOtimizarAgora = N<Button>("BotaoOtimizarAgora");
            _textoOtimizarAgora = N<TextBlock>("TextoOtimizarAgora");

            _camadaAbertura = N<Grid>("CamadaAbertura");
            _aberturaMarca = N<TextBlock>("AberturaMarca");
            _aberturaBrilho = N<Ellipse>("AberturaBrilho");
            _aberturaTrilho = N<Ellipse>("AberturaTrilho");
            _aberturaArco = N<Traco>("AberturaArco");
            _aberturaLogo = N<Grid>("AberturaLogo");
            if (_aberturaLogo != null && _aberturaLogo.Parent is Grid)
            {
                Grid hostAbertura = (Grid)_aberturaLogo.Parent;
                OrbeCromaticoVivo orbeAbertura = new OrbeCromaticoVivo
                {
                    Width = 152,
                    Height = 152,
                    Opacity = 0.55,
                    IsHitTestVisible = false
                };
                hostAbertura.Children.Insert(0, orbeAbertura);
            }
            _aberturaTextos = N<StackPanel>("AberturaTextos");
            _aberturaLista = N<ItemsControl>("AberturaLista");
            _aberturaStatus = N<TextBlock>("AberturaStatus");

            // pagina cheia "O que muda"
            _paginaMudancas = N<Grid>("PaginaMudancas");
            _cabecalhoMudancas = N<Grid>("CabecalhoMudancas");
            _cartaoMudancasEsq = N<Border>("CartaoMudancasEsq");
            _cartaoMudancasDir = N<Border>("CartaoMudancasDir");
            _botaoFecharPainel = N<Button>("BotaoFecharPainel");
            _textoVoltarMudancas = N<TextBlock>("TextoVoltarMudancas");
            _tituloMudancas = N<TextBlock>("TituloMudancas");
            _subMudancas = N<TextBlock>("SubMudancas");
            _rotuloProtegidosMudancas = N<TextBlock>("RotuloProtegidosMudancas");
            _descProtegidosMudancas = N<TextBlock>("DescProtegidosMudancas");
            _tituloGarantiaMudancas = N<TextBlock>("TituloGarantiaMudancas");
            _textoGarantiaMudancas = N<TextBlock>("TextoGarantiaMudancas");
            _listaProtegidos = N<WrapPanel>("ListaProtegidos");
            _listaMudancas = N<ItemsControl>("ListaMudancas");

            // painel inline "Painel do Sistema" (dentro do CartaoPC expandido)
            _botaoDiagSistema = N<Button>("BotaoDiagSistema");
            _tituloSistema = N<TextBlock>("TituloSistema");
            _subSistema = N<TextBlock>("SubSistema");
            _textoDiagSistema = N<TextBlock>("TextoDiagSistema");
            _rotuloSisCpu = N<TextBlock>("RotuloSisCpu");
            _rotuloSisPlaca = N<TextBlock>("RotuloSisPlaca");
            _rotuloSisGpu = N<TextBlock>("RotuloSisGpu");
            _rotuloSisWin = N<TextBlock>("RotuloSisWin");
            _rotuloSisDiscos = N<TextBlock>("RotuloSisDiscos");
            _sisCpu = N<TextBlock>("SisCpu");
            _sisSubCpu = N<TextBlock>("SisSubCpu");
            _sisPlacaMae = N<TextBlock>("SisPlacaMae");
            _sisSubPlacaMae = N<TextBlock>("SisSubPlacaMae");
            _sisListaGpus = N<StackPanel>("SisListaGpus");
            _sisIconeTipo = N<TextBlock>("SisIconeTipo");
            _sisWin = N<TextBlock>("SisWin");
            _sisSubWin = N<TextBlock>("SisSubWin");
            _sisMemTitulo = N<TextBlock>("SisMemTitulo");
            _sisMemSub = N<TextBlock>("SisMemSub");
            _sisRamPct = N<TextBlock>("SisRamPct");
            _sisRamBarra = N<Border>("SisRamBarra");
            _sisRamDetalhe = N<TextBlock>("SisRamDetalhe");
            _sisProcs = N<TextBlock>("SisProcs");
            _sisSvcs = N<TextBlock>("SisSvcs");
            _sisListaDiscos = N<StackPanel>("SisListaDiscos");

            _camadaModal = N<Grid>("CamadaModal");
            _cartaoModal = N<Border>("CartaoModal");
            _modalBrilho = N<Ellipse>("ModalBrilho");
            _modalCirculo = N<Ellipse>("ModalCirculo");
            _modalVisto = N<Traco>("ModalVisto");
            _modalIcone = N<TextBlock>("ModalIcone");
            _modalTitulo = N<TextBlock>("ModalTitulo");
            _modalTexto = N<TextBlock>("ModalTexto");
            _modalResumo = N<WrapPanel>("ModalResumo");
            _modalDeslizeHost = N<Border>("ModalDeslizeHost");
            _deslize = new DeslizeConfirmar();
            _modalDeslizeHost.Child = _deslize;
            _modalSecundario = N<Button>("ModalSecundario");
            _modalPrimario = N<Button>("ModalPrimario");

            // Liquid Glass Spotlight especular na borda dos cartoes leves (evita flicker no registro e modal)
            VidroVivo.ConectarSpotlight(_cartaoPC);
            VidroVivo.ConectarSpotlight(_rodape);
            VidroVivo.ConectarSpotlight(_cartaoProgresso);

            _aviso = N<Border>("Aviso");
            _avisoIcone = N<TextBlock>("AvisoIcone");
            _avisoTexto = N<TextBlock>("AvisoTexto");

            // pagina cheia dos controles individuais (Update, Defender, Edge, Rede)
            _paginaControles = N<Grid>("PaginaControles");
            _cabecalhoControles = N<Grid>("CabecalhoControles");
            _gridControles = N<ScrollViewer>("GridControles");
            _rotuloTopicoSistema = N<TextBlock>("RotuloTopicoSistema");
            _rotuloTopicoRede = N<TextBlock>("RotuloTopicoRede");
            _rodapeControles = N<StackPanel>("RodapeControles");
            _botaoFecharControles = N<Button>("BotaoFecharControles");
            _textoVoltarControles = N<TextBlock>("TextoVoltarControles");
            _tituloControles = N<TextBlock>("TituloControles");
            _subControles = N<TextBlock>("SubControles");
            _tituloModoTeste = N<TextBlock>("TituloModoTeste");
            _subModoTeste = N<TextBlock>("SubModoTeste");
            _chaveUpdate = N<ToggleButton>("ChaveUpdate");
            _chaveDefender = N<ToggleButton>("ChaveDefender");
            _chaveEdge = N<ToggleButton>("ChaveEdge");
            _chaveTeste = N<ToggleButton>("ChaveTeste");
            _botaoRepararRede = N<Button>("BotaoRepararRede");
            _pontoRede = N<Ellipse>("PontoRede");
            _estadoRede = N<TextBlock>("EstadoRede");
            _pontoUpdate = N<Ellipse>("PontoUpdate");
            _pontoDefender = N<Ellipse>("PontoDefender");
            _pontoEdge = N<Ellipse>("PontoEdge");
            _estadoUpdate = N<TextBlock>("EstadoUpdate");
            _estadoDefender = N<TextBlock>("EstadoDefender");
            _estadoEdge = N<TextBlock>("EstadoEdge");

            // pagina cheia de escolher apps
            _paginaApps = N<Grid>("PaginaApps");
            _cabecalhoApps = N<StackPanel>("CabecalhoApps");
            _cartaoAppsLista = N<Border>("CartaoAppsLista");
            _rodapeApps = N<Grid>("RodapeApps");
            _botaoFecharApps = N<Button>("BotaoFecharApps");
            _textoVoltarApps = N<TextBlock>("TextoVoltarApps");
            _tituloApps = N<TextBlock>("TituloApps");
            _subApps = N<TextBlock>("SubApps");
            _listaApps = N<ItemsControl>("ListaApps");
            _contagemApps = N<TextBlock>("ContagemApps");
            _buscaApps = N<TextBox>("BuscaApps");
            _placeholderBuscaApps = N<TextBlock>("PlaceholderBuscaApps");
            _botaoLimparBuscaApps = N<Button>("BotaoLimparBuscaApps");
            _textoRemoverApps = N<TextBlock>("TextoRemoverApps");
            _botaoRemoverApps = N<Button>("BotaoRemoverApps");
            _botaoMarcarApps = N<Button>("BotaoMarcarApps");
            _botaoLimparApps = N<Button>("BotaoLimparApps");
            _botaoPadraoApps = N<Button>("BotaoPadraoApps");

            LigarViVe();
        }

        void PrepararListas()
        {
            _listaEtapas.ItemsSource = _etapas;
            _listaLog.ItemsSource = _logs;

            foreach (string n in new[] { "Processador", "Memória", "Armazenamento", "Sistema", "Desfazer" })
                _passos.Add(new ItemPasso { Nome = n });
            _aberturaLista.ItemsSource = _passos;

            List<ItemMudanca> m = new List<ItemMudanca>();
            m.Add(new ItemMudanca(1, "\uE777", "Ponto de restauração",
                "Cria um ponto de restauração e salva uma cópia da configuração de inicialização (BCD) e dos serviços antes de mudar qualquer coisa."));
            m.Add(new ItemMudanca(2, "\uEA99", "Limpa ajustes antigos",
                "Apaga restos de otimizadores antigos que mais atrapalham do que ajudam: a regra de firewall StopThrottling, chaves de rede e memória da era do XP e timers de boot forçados."));
            m.Add(new ItemMudanca(3, "\uE99A", "IA do Windows",
                "Remove o Recall e desliga Click to Do, Copilot e o agente de IA das Configurações. Também tira a IA do Paint e do Bloco de Notas."));
            m.Add(new ItemMudanca(4, "\uE9D9", "Telemetria e propaganda",
                "Telemetria no mínimo, sem ID de propaganda nem apps sugeridos. A pesquisa fica só local (sem Bing), 13 tarefas de coleta param e o Update não reinicia o PC com você usando."));
            m.Add(new ItemMudanca(5, "\uE9F5", "Serviços para Manual",
                "Serviços de telemetria e de recursos que quase ninguém usa (DiagTrack, mapas, demonstração de loja, registro remoto, fax) passam para Manual: só ligam se algo precisar. Impressão, Store, Busca, Windows Update e Xbox ficam como o Windows deixou; se um otimizador antigo desativou algum, ele volta."));
            m.Add(new ItemMudanca(6, "\uEC4A", "Energia e desempenho",
                "Plano Desempenho Máximo, sem economia de energia no USB e no PCIe e sem limitação de processos. Em desktop, hibernação e inicialização rápida desligam; em notebook ficam como estão."));
            m.Add(new ItemMudanca(7, "\uE730", "VBS e Integridade de Memória",
                "Desliga a segurança baseada em virtualização e a Integridade de Memória, que pesam em jogos. O hypervisor fica intacto: WSL2, Docker e emuladores continuam funcionando."));
            m.Add(new ItemMudanca(8, "\uE7FC", "GPU e jogos",
                "Liga o agendamento de GPU por hardware, o Modo de Jogo e a otimização para jogos em janela. A Game Bar e a gravação com Win+Alt+R continuam; só a gravação passiva em segundo plano desliga."));
            m.Add(new ItemMudanca(9, "\uE964", "Memória e SSD",
                "Menos processos svchost, mais cache para o NTFS e TRIM garantido. Com SSD e 16 GB ou mais, o SysMain desliga; a compressão de memória só desliga com 32 GB ou mais."));
            m.Add(new ItemMudanca(10, "\uE968", "Rede",
                "Ajuste automático da janela TCP no normal (não limita fibra), RSS ligado, RSC desligado, EEE/economia de energia da placa off, limpeza de sobras antigas (SizReqBuf/IRPStackSize) e descarga de DNS."));
            m.Add(new ItemMudanca(11, "\uE790", "Interface e aparência",
                "Menus e programas na inicialização sem atraso, aceleração do mouse desligada, extensões de arquivo visíveis, Explorer abrindo em Este Computador e sem o botão de Visão de Tarefas. Garante o Win+V."));
            m.Add(new ItemMudanca(12, "\uE774", "Edge",
                "O Edge continua instalado, mas para de rodar escondido: sem modo em segundo plano, sem pré-carregamento, sem barra lateral, sem Copilot nas páginas e sem coleta de dados."));
            m.Add(new ItemMudanca(13, "\uE753", "OneDrive e criptografia",
                "Desinstala o OneDrive sem apagar suas pastas e impede que ele volte. Também impede que o Windows criptografe o disco sozinho (não mexe em discos já criptografados)."));
            m.Add(new ItemMudanca(14, "\uE74D", "Bloatware",
                "Remove os apps que você marcou em “Escolher apps” e os Widgets. Sem escolher, usa a lista padrão (Clipchamp, notícias e clima do Bing, Paint, Câmera, Terminal e outros). Store, Instalador de Apps, Busca e o núcleo do Windows nunca são tocados."));
            _listaMudancas.ItemsSource = m;

            foreach (string p in Protegidos)
                _listaProtegidos.Children.Add(CriarChip(new Chip(null, "\uE73E", p), new Thickness(0, 0, 6, 6), Pinceis.Verde));
        }

        void Eventos()
        {
            _botaoFechar.Click += delegate { PedirParaFechar(); };
            // clique em CartaoPC abre o Painel do Sistema completo (com todos os discos e volumes)
            _botaoMin.Click += delegate { Janela.WindowState = WindowState.Minimized; };
            _botaoMais.Click += delegate { AbrirMenuMais(); };
            _botaoIdiomaPT.Click += delegate { AplicarIdioma("pt", true); };
            _botaoIdiomaES.Click += delegate { AplicarIdioma("es", true); };
            _botaoIdiomaEN.Click += delegate { AplicarIdioma("en", true); };
            AplicarIdioma(CarregarIdioma(), false);
            _itemMudancas.Click += delegate { AbrirPainel(); };
            _itemPasta.Click += delegate { AbrirPasta(); };
            _itemLimparLogs.Click += delegate { ConfirmarLimparLogs(); };
            _itemDiagnostico.Click += delegate { MostrarDiagnostico(); };
            _cartaoPC.PreviewMouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
            {
                if (VeioDeControleInterativo(e.OriginalSource as DependencyObject)) return;
                AlternarSistema();
                e.Handled = true;
            };
            _botaoDiagSistema.Click += delegate { MostrarDiagnostico(); };
            _itemSobre.Click += delegate { MostrarSobre(); };
            _botaoVerMudancas.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _botaoVerMudancas, Color.FromRgb(0xE5, 0xE7, 0xEB)); AbrirPainel(); };
            _itemControles.Click += delegate { AbrirControles(); };
            _itemApps.Click += delegate { AbrirApps(); };
            _botaoVoltarPrevia.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _botaoVoltarPrevia, Color.FromRgb(0xE5, 0xE7, 0xEB)); VoltarInicio(null); };
            _botaoEscolherAppsExec.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _botaoEscolherAppsExec, Color.FromRgb(0xE5, 0xE7, 0xEB)); AbrirApps(); };
            _botaoOtimizarAgora.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _botaoOtimizarAgora, Color.FromRgb(0x7C, 0xC4, 0xFF)); ConfirmarOtimizar(); };

            // v3 cards nao-redundantes + busca global (SubjanelaVidro) + OrbeBotaoMais
            if (_cardInicioMudancas != null) _cardInicioMudancas.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _cardInicioMudancas, Color.FromRgb(0xE5, 0xE7, 0xEB)); AbrirPainel(); };
            if (_cardInicioDiagnostico != null) _cardInicioDiagnostico.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _cardInicioDiagnostico, Color.FromRgb(0xE5, 0xE7, 0xEB)); MostrarDiagnostico(); };
            if (_cardInicioRegistro != null) _cardInicioRegistro.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _cardInicioRegistro, Color.FromRgb(0xE5, 0xE7, 0xEB)); AbrirPasta(); };
            if (_orbeDock != null) _orbeDock.AoClicar += delegate
            {
                if (_dockNivel == 1) DefinirNivelDock(2);
                else DefinirNivelDock(1);
            };
            if (_dockStatusPilula != null) _dockStatusPilula.Click += delegate
            {
                DefinirNivelDock(_dockNivel == 3 ? 2 : 3);
            };
            Button popOt = Janela.FindName("PopOtimizar") as Button;
            if (popOt != null) popOt.Click += delegate { DefinirNivelDock(1); if (_modoAplicar != null) _modoAplicar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); };
            Button popVv = Janela.FindName("PopViVe") as Button;
            if (popVv != null) popVv.Click += delegate { DefinirNivelDock(1); if (_navViVe != null) _navViVe.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); };
            Button popCt = Janela.FindName("PopControles") as Button;
            if (popCt != null) popCt.Click += delegate { DefinirNivelDock(1); if (_navControles != null) _navControles.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); };
            Button popAp = Janela.FindName("PopApps") as Button;
            if (popAp != null) popAp.Click += delegate { DefinirNivelDock(1); if (_navApps != null) _navApps.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); };
            Button popDg = Janela.FindName("PopDiag") as Button;
            if (popDg != null) popDg.Click += delegate { DefinirNivelDock(1); if (_itemDiagnostico != null) _itemDiagnostico.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); };
            if (_botaoBuscaGlobal != null) _botaoBuscaGlobal.Click += delegate { AbrirBuscaGlobal(); };
            if (_fundoBuscaGlobal != null) _fundoBuscaGlobal.MouseLeftButtonDown += delegate { FecharBuscaGlobal(); };
            if (_inputBuscaGlobal != null) _inputBuscaGlobal.TextChanged += delegate { AtualizarResultadosBusca(); };

            // controles individuais: cada chave dispara sua acao (ou a reversao)
            _chaveUpdate.Click += delegate { VarreduraPrismaCartao.Disparar(_gridCardOtimizar, 22); AoVirarControle("Update", _chaveUpdate); };
            _chaveDefender.Click += delegate { VarreduraPrismaCartao.Disparar(_gridCardOtimizar, 22); AoVirarControle("Defender", _chaveDefender); };
            _chaveEdge.Click += delegate { VarreduraPrismaCartao.Disparar(_gridCardOtimizar, 22); AoVirarControle("Edge", _chaveEdge); };
            _botaoRepararRede.Click += delegate { AoClicarRepararRede(); };
            _chaveTeste.Click += delegate { AoVirarTeste(); };
            _botaoFecharControles.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _botaoFecharControles, Color.FromRgb(0xE5, 0xE7, 0xEB)); FecharControles(); };

            // escolher apps
            _botaoFecharApps.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _botaoFecharApps, Color.FromRgb(0xE5, 0xE7, 0xEB)); FecharApps(); };
            _buscaApps.TextChanged += delegate { AtualizarFiltroApps(); };
            _botaoLimparBuscaApps.Click += delegate { _buscaApps.Text = ""; _buscaApps.Focus(); };
            _botaoRemoverApps.Click += delegate { RemoverAppsAgora(); };
            _botaoMarcarApps.Click += delegate { MarcarApps(true); };
            _botaoLimparApps.Click += delegate { MarcarApps(false); };
            _botaoPadraoApps.Click += delegate { MarcarPadraoApps(); };

            EventosViVe();

            if (_navInicio != null) _navInicio.Click += delegate { NavegarSidebar("inicio", _navInicio); };
            if (_navOtimizar != null) _navOtimizar.Click += delegate { NavegarSidebar("otimizar", _navOtimizar); };
            if (_navViVe != null) _navViVe.Click += delegate { NavegarSidebar("vive", _navViVe); };
            if (_navControles != null) _navControles.Click += delegate { NavegarSidebar("controles", _navControles); };
            if (_navApps != null) _navApps.Click += delegate { NavegarSidebar("apps", _navApps); };
            if (_navMudancas != null) _navMudancas.Click += delegate { NavegarSidebar("mudancas", _navMudancas); };
            if (_navDesfazer != null) _navDesfazer.Click += delegate { NavegarSidebar("desfazer", _navDesfazer); };

            _modoAplicar.Click += delegate
            {
                if (_rodando || _naAbertura || _modalAberto || _acaoRodando || _viveRodando) return;
                VarreduraPrismaCartao.Disparar(_gridCardOtimizar, 22);
                OndaCliqueTela.Disparar(_camadaOnda, _modoAplicar, Color.FromRgb(0x7C, 0xC4, 0xFF));
                _modo = "Mostrar";
                Executar();
            };
            _modoDesfazer.Click += delegate
            {
                if (_rodando || _naAbertura || _modalAberto || _acaoRodando || _viveRodando || !_temLedger) return;
                OndaCliqueTela.Disparar(_camadaOnda, _modoDesfazer, Color.FromRgb(0xE5, 0xE7, 0xEB));
                _modo = "Desfazer";
                ConfirmarDesfazer();
            };
            _modoViVe.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _modoViVe, Color.FromRgb(0x7C, 0xC4, 0xFF)); AbrirViVe(); };
            _modoControles.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _modoControles, Color.FromRgb(0xE5, 0xE7, 0xEB)); AbrirControles(); };

            _botaoVoltar.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _botaoVoltar, Color.FromRgb(0xE5, 0xE7, 0xEB)); VoltarInicio(null); };
            _botaoPasta.Click += delegate { AbrirPasta(); };
            _botaoCopiar.Click += delegate { CopiarTudo(); };
            _rolagemLog.ContextMenuOpening += AoAbrirMenuRegistro;
            _itemCopiarLinha.Click += delegate
            {
                if (_linhaMenu != null && Copiar(_linhaMenu.ToString())) MostrarAviso("\uE73E", Pinceis.Verde, "Linha copiada");
            };
            _itemCopiarTudo.Click += delegate { CopiarTudo(); };
            _itemFiltro.Click += delegate { AplicarFiltro(_itemFiltro.IsChecked); };
            _itemPastaRegistro.Click += delegate { AbrirPasta(); };

            _botaoFecharPainel.Click += delegate { OndaCliqueTela.Disparar(_camadaOnda, _botaoFecharPainel, Color.FromRgb(0xE5, 0xE7, 0xEB)); FecharPainel(); };

            _modalPrimario.Click += delegate { Modal m = _modalAtual; FecharModal(m != null ? m.AoPrimario : null); };
            _modalSecundario.Click += delegate { Modal m = _modalAtual; FecharModal(m != null ? m.AoSecundario : null); };

            _camadaAbertura.MouseLeftButtonDown += delegate { _pularAbertura = true; };

            Janela.SourceInitialized += delegate { Vidro.Aplicar(Janela, _tinta); };
            Janela.Loaded += delegate { LigarLuz(_modoAplicar); LigarLuz(_modoViVe); LigarLuz(_modoDesfazer); LigarLuz(_modoControles); };
            Janela.ContentRendered += delegate { IniciarAbertura(); };
            Janela.PreviewKeyDown += AoTeclar;
            Janela.Closing += AoFechar;

            _relogio = new DispatcherTimer();
            _relogio.Interval = TimeSpan.FromSeconds(1);
            _relogio.Tick += delegate { AtualizarTempo(); };
            _timerAviso = new DispatcherTimer();
            _timerAviso.Interval = TimeSpan.FromSeconds(2.2);
            _timerAviso.Tick += delegate { EsconderAviso(); };
        }

        // ================================================================ abertura
        // O unico momento coreografado do app: o logo aparece, o anel gira enquanto o PC e
        // lido passo a passo, e no fim o logo voa para o canto da barra de titulo.
        void IniciarAbertura()
        {
            if (_aberturaIniciada) return;
            _aberturaIniciada = true;

            if (_pularAbertura || Animar.Reduzir)
            {
                // sem coreografia: tudo aparece de uma vez (ou num fade curto, com movimento reduzido)
                double s = _pularAbertura ? 0 : 0.3;
                foreach (UIElement p in new UIElement[] { _aberturaLogo, _aberturaTrilho, _aberturaTextos, _aberturaLista, _aberturaStatus, _orbes })
                    Mostrar(p, 1, s);
                Mostrar(_aberturaBrilho, 0.5, s);
                Mostrar(_aberturaMarca, 0.05, s);
                if (!Animar.Reduzir) { Mostrar(_aberturaArco, 1, s); GirarArco(); }   // cada passo ja tem o proprio indicador
                ThreadPool.QueueUserWorkItem(delegate { LerPC(); });
                return;
            }

            Animar.Opacidade(_orbes, 1, 1.6, 0);

            _escalaLogo = new ScaleTransform(0.86, 0.86);
            _vooLogo = new TranslateTransform();
            TransformGroup g = new TransformGroup();
            g.Children.Add(_escalaLogo);
            g.Children.Add(_vooLogo);
            _aberturaLogo.RenderTransform = g;
            _aberturaLogo.BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 1, 0.5, Animar.Chegada, 0.1));
            _escalaLogo.BeginAnimation(ScaleTransform.ScaleXProperty, Animar.De(0.86, 1, 1.0, Animar.Chegada, 0.1));
            _escalaLogo.BeginAnimation(ScaleTransform.ScaleYProperty, Animar.De(0.86, 1, 1.0, Animar.Chegada, 0.1));

            _aberturaBrilho.BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 0.5, 1.4, Animar.Chegada, 0.2));
            _aberturaTrilho.BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 1, 0.6, Animar.Chegada, 0.4));
            _aberturaArco.BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 1, 0.6, Animar.Chegada, 0.4));
            GirarArco();
            _aberturaMarca.BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 0.05, 2.0, Animar.Chegada, 0.3));
            Animar.Entrar(_aberturaTextos, 0.38, 14);
            Animar.Entrar(_aberturaLista, 0.55, 10);
            _aberturaStatus.BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 1, 0.5, Animar.Chegada, 0.7));

            Depois(0.65, delegate { ThreadPool.QueueUserWorkItem(delegate { LerPC(); }); });
        }

        void GirarArco()
        {
            RotateTransform rt = _aberturaArco.RenderTransform as RotateTransform;
            if (rt == null || rt.IsFrozen) { rt = new RotateTransform(); _aberturaArco.RenderTransform = rt; }
            DoubleAnimation a = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1));
            a.RepeatBehavior = RepeatBehavior.Forever;
            rt.BeginAnimation(RotateTransform.AngleProperty, a);
            _giro = rt;
        }

        // le o PC em segundo plano, um passo de cada vez (+ pre-varredura paralela dos Controles p/ zero delay!)
        void LerPC()
        {
            _evEstadoBoot = new ManualResetEvent(false);
            ThreadPool.QueueUserWorkItem(delegate { LerEstadoControlesSilencioso(); });
            PrecarregarDiagnosticoViVe();
            InfoPC i = new InfoPC();
            try
            {
                if (!Passo(0, delegate { LerCpu(i); return i.Cpu; })) return;
                if (!Passo(1, delegate { LerMemoria(i); return i.Memoria; })) return;
                if (!Passo(2, delegate { LerDisco(i); return i.Disco; })) return;
                if (!Passo(3, delegate { LerSistema(i); return i.Windows + " · " + (i.Notebook ? "Notebook" : "Desktop"); })) return;
                if (!Passo(4, delegate { i.Ledger = File.Exists(ArquivoLedger); return i.Ledger ? "Disponível" : "Nada aplicado ainda"; })) return;
            }
            catch { }
            try { if (_evEstadoBoot != null) _evEstadoBoot.WaitOne(2200); } catch { }
            UI(delegate { FimDaLeitura(i); });
        }

        bool Passo(int n, Func<string> ler)
        {
            UI(delegate { _passos[n].Estado = "atual"; });
            if (_cena == "abertura" && n == 3) return false;   // cena de teste: fica girando neste passo
            Stopwatch sw = Stopwatch.StartNew();
            string v;
            try { v = ler(); } catch { v = "—"; }
            if (string.IsNullOrEmpty(v)) v = "—";
            int falta = (_pularAbertura ? 0 : MinPasso) - (int)sw.ElapsedMilliseconds;
            if (falta > 0) Thread.Sleep(falta);
            UI(delegate { _passos[n].Valor = v; _passos[n].Estado = "feito"; });
            return true;
        }

        void DefinirNivelDock(int nivel)
        {
            _dockNivel = nivel;
            if (_sidebarDireita != null) _sidebarDireita.Visibility = nivel == 1 ? Visibility.Visible : Visibility.Collapsed;
            if (_dockStatusPilula != null) _dockStatusPilula.Visibility = nivel >= 2 ? Visibility.Visible : Visibility.Collapsed;
            if (_orbeDock != null) _orbeDock.Icone = nivel == 1 ? "\uE710" : "\uE72B";
            if (_dockPopover != null)
            {
                if (nivel == 3)
                {
                    _dockPopover.Visibility = Visibility.Visible;
                    if (Animar.Reduzir) { _dockPopover.Opacity = 1; }
                    else
                    {
                        _dockPopover.BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 1, 0.22, Animar.Chegada, 0));
                        TranslateTransform tt = _dockPopover.RenderTransform as TranslateTransform;
                        if (tt != null) tt.BeginAnimation(TranslateTransform.YProperty, Animar.De(12, 0, 0.26, Animar.Chegada, 0));
                    }
                }
                else
                {
                    _dockPopover.Visibility = Visibility.Collapsed;
                    _dockPopover.Opacity = 0;
                }
            }
        }

        void AtualizarBarrasGpuDisco(InfoPC i)
        {
            try
            {
                if (_liveDiscoBarra != null)
                {
                    double pctDisco = 0.0;
                    string raizSys = System.IO.Path.GetPathRoot(Environment.SystemDirectory);
                    System.IO.DriveInfo di = new System.IO.DriveInfo(raizSys);
                    if (di.IsReady && di.TotalSize > 0)
                        pctDisco = Math.Max(0.05, Math.Min(1.0, (double)(di.TotalSize - di.AvailableFreeSpace) / (double)di.TotalSize));
                    double largD = (_liveDiscoBarra.Parent as FrameworkElement) != null ? ((FrameworkElement)_liveDiscoBarra.Parent).ActualWidth : 0;
                    if (largD <= 0) largD = 260;
                    double alvoD = largD * pctDisco;
                    if (Animar.Reduzir) _liveDiscoBarra.Width = alvoD;
                    else _liveDiscoBarra.BeginAnimation(FrameworkElement.WidthProperty, Animar.Para(alvoD, 0.45, Animar.Chegada, 0));
                }
            }
            catch { }

            try
            {
                if (_liveGpuBarra != null)
                {
                    double pctGpu = 0.34;
                    if (i != null && !string.IsNullOrEmpty(i.GpuSub))
                    {
                        System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(i.GpuSub, @"(\d+(?:[.,]\d+)?)\s*GB", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        double gb;
                        if (m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out gb))
                        {
                            pctGpu = Math.Max(0.22, Math.Min(0.95, gb / 24.0));
                        }
                    }
                    double largG = (_liveGpuBarra.Parent as FrameworkElement) != null ? ((FrameworkElement)_liveGpuBarra.Parent).ActualWidth : 0;
                    if (largG <= 0) largG = 260;
                    double alvoG = largG * pctGpu;
                    if (Animar.Reduzir) _liveGpuBarra.Width = alvoG;
                    else _liveGpuBarra.BeginAnimation(FrameworkElement.WidthProperty, Animar.Para(alvoG, 0.45, Animar.Chegada, 0));
                }
            }
            catch { }
        }

        void FimDaLeitura(InfoPC i)
        {
            _infoPc = i;
            _infoCpu.Text = i.Cpu; _infoCpu.ToolTip = i.Cpu;
            _subCpu.Text = i.CpuSub; _subCpu.Visibility = i.CpuSub.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

            _infoPlacaMae.Text = i.PlacaMae; _infoPlacaMae.ToolTip = i.PlacaMae;

            _infoGpu.Text = i.Gpu; _infoGpu.ToolTip = i.GpuTip.Length > 0 ? i.GpuTip : i.Gpu;
            _subGpu.Text = i.GpuSub; _subGpu.Visibility = i.GpuSub.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (i.ExtraGpus > 0)
            {
                _textoMaisGpus.Text = "+" + i.ExtraGpus;
                _pilulaGpus.Visibility = Visibility.Visible;
                _pilulaGpus.ToolTip = i.GpuTip;
            }
            else _pilulaGpus.Visibility = Visibility.Collapsed;

            _infoMem.Text = i.Memoria; _infoMem.ToolTip = i.Memoria;
            _subMem.Text = i.MemoriaSub; _subMem.Visibility = i.MemoriaSub.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

            _infoDisco.Text = i.Disco;
            _subDisco.Text = i.DiscoSub; _subDisco.Visibility = i.DiscoSub.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            AtualizarBarrasGpuDisco(i);

            _iconeTipo.Text = i.Notebook ? "\uE770" : "\uE7F4";
            _infoWin.Text = i.Windows; _infoWin.ToolTip = i.Windows;
            _subWin.Text = i.WindowsSub; _subWin.Visibility = i.WindowsSub.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_chipEdicaoWindows != null && !string.IsNullOrEmpty(i.Windows)) _chipEdicaoWindows.Text = i.Windows;

            _listaDiscosExtra.Children.Clear();
            _discosAberto = false;
            _listaDiscosExtraWrap.Visibility = Visibility.Collapsed;
            RotateTransform rt = _setaDiscos.RenderTransform as RotateTransform;
            if (rt != null) rt.Angle = 0;

            _temMaisDiscos = i.Discos.Count > 1;
            if (_temMaisDiscos)
            {
                _textoMaisDiscos.Text = "+" + (i.Discos.Count - 1);
                _pilulaDiscos.Visibility = Visibility.Visible;
                _linhaDisco.Cursor = Cursors.Hand;
                _linhaDisco.ToolTip = "Clique para ver os outros " + (i.Discos.Count - 1) + " discos";
                for (int idx = 1; idx < i.Discos.Count; idx++)
                {
                    DiscoInfo d = i.Discos[idx];
                    StackPanel sp = new StackPanel();
                    sp.Margin = new Thickness(0, 0, 0, idx < i.Discos.Count - 1 ? 6 : 0);
                    TextBlock t1 = new TextBlock();
                    t1.Text = d.Titulo;
                    t1.FontSize = 12;
                    t1.FontWeight = FontWeights.SemiBold;
                    t1.Foreground = Pinceis.Texto2;
                    t1.TextTrimming = TextTrimming.CharacterEllipsis;
                    sp.Children.Add(t1);
                    if (!string.IsNullOrEmpty(d.Modelo))
                    {
                        TextBlock t2 = new TextBlock();
                        t2.Text = d.Modelo;
                        t2.FontSize = 10.5;
                        t2.Foreground = Pinceis.Texto3;
                        t2.TextTrimming = TextTrimming.CharacterEllipsis;
                        t2.ToolTip = d.Modelo;
                        sp.Children.Add(t2);
                    }
                    _listaDiscosExtra.Children.Add(sp);
                }
            }
            else
            {
                _pilulaDiscos.Visibility = Visibility.Collapsed;
                _linhaDisco.Cursor = Cursors.Arrow;
                _linhaDisco.ToolTip = i.Discos.Count == 1 ? i.Discos[0].Titulo + " — " + i.Discos[0].Modelo : i.Disco;
            }

            DefinirLedger(i.Ledger);
            _pontoStatus.Fill = Pinceis.Verde;
            _textoStatus.Text = i.Ledger ? "Pronto · já existe um ponto de desfazer" : "Pronto para otimizar";
            TrocarTexto(_aberturaStatus, "Tudo pronto");
            IniciarTelemetria();
            Depois(_pularAbertura || Animar.Reduzir ? 0.05 : 0.55, SairDaAbertura);
        }

        void IniciarTelemetria()
        {
            if (_timerLive != null) { AtualizarTelemetria(); return; }
            AtualizarTelemetria();
            _timerLive = new DispatcherTimer();
            _timerLive.Interval = TimeSpan.FromSeconds(3);
            _timerLive.Tick += delegate { AtualizarTelemetria(); };
            _timerLive.Start();
        }

        void AtualizarTelemetria()
        {
            bool visivelInicio = _paginaInicio.Visibility == Visibility.Visible && !_painelAberto && !_controlesAberto && !_appsAberto && !_viveAberto && !_sistemaAberto;
            if (_liveRodando || Janela.WindowState == WindowState.Minimized || _modalAberto || (!visivelInicio && !_sistemaAberto)) return;
            _liveRodando = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                double ramU, ramT; int procs, svcs;
                bool ok = LerSnapshot(out ramU, out ramT, out procs, out svcs);
                UI(delegate
                {
                    _liveRodando = false;
                    if (!ok || ramT <= 0) return;
                    double pct = Math.Max(0, Math.Min(1, ramU / ramT));
                    Brush corBarra = pct < 0.60 ? Pinceis.Verde : (pct < 0.80 ? Pinceis.Ambar : Pinceis.Vermelho);
                    _liveRamTexto.Text = ramU.ToString("0.0", PtBr) + " / " + ramT.ToString("0", PtBr) + " GB";
                    double larg = (_liveRamBarra.Parent as FrameworkElement) != null ? ((FrameworkElement)_liveRamBarra.Parent).ActualWidth : 0;
                    if (larg <= 0) larg = 260;
                    double alvo = larg * pct;
                    if (Animar.Reduzir) _liveRamBarra.Width = alvo;
                    else _liveRamBarra.BeginAnimation(FrameworkElement.WidthProperty, Animar.Para(alvo, 0.35, Animar.Chegada, 0));
                    string txtProcs = procs + (_idioma == "en" ? " processes" : (_idioma == "es" ? " procesos" : " processos"));
                    string txtSvcs = svcs + (_idioma == "en" ? " active services" : (_idioma == "es" ? " servicios activos" : " serviços ativos"));
                    _liveProcs.Text = txtProcs;
                    _liveSvcs.Text = txtSvcs;

                    if (_sisRamBarra != null)
                    {
                        int pctInt = (int)Math.Round(pct * 100);
                        double livre = Math.Max(0, ramT - ramU);
                        _sisRamPct.Text = pctInt + "%";
                        _sisRamPct.Foreground = corBarra;
                        double largS = (_sisRamBarra.Parent as FrameworkElement) != null ? ((FrameworkElement)_sisRamBarra.Parent).ActualWidth : 0;
                        if (largS <= 0) largS = 440;
                        double alvoS = largS * pct;
                        if (Animar.Reduzir) _sisRamBarra.Width = alvoS;
                        else _sisRamBarra.BeginAnimation(FrameworkElement.WidthProperty, Animar.Para(alvoS, 0.4, Animar.Chegada, 0));
                        _sisRamDetalhe.Text = _idioma == "en"
                            ? (ramU.ToString("0.0", PtBr) + " GB used · " + livre.ToString("0.0", PtBr) + " GB free (" + ramT.ToString("0", PtBr) + " GB total)")
                            : (_idioma == "es"
                            ? (ramU.ToString("0.0", PtBr) + " GB en uso · " + livre.ToString("0.0", PtBr) + " GB libres (" + ramT.ToString("0", PtBr) + " GB total)")
                            : (ramU.ToString("0.0", PtBr) + " GB em uso · " + livre.ToString("0.0", PtBr) + " GB livres (" + ramT.ToString("0", PtBr) + " GB total)"));
                        _sisProcs.Text = txtProcs;
                        _sisSvcs.Text = txtSvcs;
                    }
                });
            });
        }

        void AlternarDiscos()
        {
            if (!_temMaisDiscos) return;
            _discosAberto = !_discosAberto;
            RotateTransform rt = _setaDiscos.RenderTransform as RotateTransform;
            if (rt != null)
            {
                if (Animar.Reduzir) rt.Angle = _discosAberto ? 180 : 0;
                else rt.BeginAnimation(RotateTransform.AngleProperty, Animar.Para(_discosAberto ? 180 : 0, 0.2, Animar.Chegada, 0));
            }
            if (_discosAberto)
            {
                _listaDiscosExtraWrap.Visibility = Visibility.Visible;
                Animar.Entrar(_listaDiscosExtraWrap, 0, 6);
            }
            else
            {
                Animar.Sair(_listaDiscosExtraWrap, 0.14, -4, null);
            }
        }

        void SairDaAbertura()
        {
            if (_saiuAbertura) return;
            _saiuAbertura = true;
            _camadaAbertura.IsHitTestVisible = false;

            if (_pularAbertura || Animar.Reduzir || _vooLogo == null)
            {
                DoubleAnimation some = Animar.Para(0, _pularAbertura ? 0.15 : 0.3, Animar.Partida, 0);
                some.Completed += delegate { FecharAbertura(); };
                _camadaAbertura.BeginAnimation(UIElement.OpacityProperty, some);
                Animar.Opacidade(_logoBarra, 1, 0.3, 0);
                Animar.Opacidade(_marcaBarra, 1, 0.3, 0.05);
                MostrarInicio(0.05);
                Depois(0.5, delegate { if (_naAbertura) FecharAbertura(); });
                return;
            }

            // o logo voa ate o canto da barra de titulo e vira o icone dela
            Point de = _aberturaLogo.TranslatePoint(new Point(_aberturaLogo.ActualWidth / 2, _aberturaLogo.ActualHeight / 2), _raiz);
            Point para = _logoBarra.TranslatePoint(new Point(_logoBarra.ActualWidth / 2, _logoBarra.ActualHeight / 2), _raiz);
            double k = _logoBarra.ActualWidth / Math.Max(1, _aberturaLogo.ActualWidth);
            const double voo = 0.8;

            DoubleAnimation ax = Animar.Para(para.X - de.X, voo, CurvaVooX, 0);
            DoubleAnimation ay = Animar.Para(para.Y - de.Y, voo, Animar.Enfase, 0);
            DoubleAnimation ae = Animar.Para(k, voo, Animar.Enfase, 0);
            ae.Completed += delegate
            {
                _logoBarra.Opacity = 1;          // o logo da barra assume exatamente onde o outro pousou
                FecharAbertura();
            };
            Depois(voo + 0.15, delegate { if (_naAbertura) { _logoBarra.Opacity = 1; FecharAbertura(); } });
            _vooLogo.BeginAnimation(TranslateTransform.XProperty, ax);
            _vooLogo.BeginAnimation(TranslateTransform.YProperty, ay);
            _escalaLogo.BeginAnimation(ScaleTransform.ScaleXProperty, ae);
            _escalaLogo.BeginAnimation(ScaleTransform.ScaleYProperty, Animar.Para(k, voo, Animar.Enfase, 0));

            foreach (UIElement p in new UIElement[] { _aberturaBrilho, _aberturaTrilho, _aberturaArco, _aberturaTextos, _aberturaLista, _aberturaStatus, _aberturaMarca })
                p.BeginAnimation(UIElement.OpacityProperty, Animar.Para(0, 0.28, Animar.Partida, 0));

            // o nome entra na barra quando o logo esta chegando
            TranslateTransform tm = new TranslateTransform(-10, 0);
            _marcaBarra.RenderTransform = tm;
            _marcaBarra.BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 1, 0.4, Animar.Chegada, voo - 0.2));
            tm.BeginAnimation(TranslateTransform.XProperty, Animar.De(-10, 0, 0.6, Animar.Chegada, voo - 0.2));

            MostrarInicio(0.32);
        }

        void FecharAbertura()
        {
            if (_giro != null) _giro.BeginAnimation(RotateTransform.AngleProperty, null);
            _camadaAbertura.Visibility = Visibility.Collapsed;
            _naAbertura = false;
            if (_orbeDock != null) _orbeDock.AnimarEntradaDeBaixo(42);
            if (_cena.Length > 0) Depois(0.9, AplicarCena);
        }

        void MostrarInicio(double atraso)
        {
            Restaurar(_paginaInicio);
            FrameworkElement[] ordem = FilhosInicio();
            for (int n = 0; n < ordem.Length; n++) Animar.Entrar(ordem[n], atraso + n * 0.055, 18);
        }

        // ---------------------------------------------------------------- leitura do PC (WMI)
        static void LerCpu(InfoPC i)
        {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher("select Name, NumberOfCores, NumberOfLogicalProcessors from Win32_Processor"))
                foreach (ManagementObject o in s.Get())
                {
                    i.Cpu = CpuCurta(Convert.ToString(o["Name"]));
                    int cores = 0, threads = 0;
                    try { cores = Convert.ToInt32(o["NumberOfCores"] ?? 0); } catch { }
                    try { threads = Convert.ToInt32(o["NumberOfLogicalProcessors"] ?? 0); } catch { }
                    if (cores > 0 && threads > 0) i.CpuSub = cores + " núcleos · " + threads + " threads";
                    break;
                }
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("select Manufacturer, Product from Win32_BaseBoard"))
                    foreach (ManagementObject o in s.Get())
                    {
                        string fab = (Convert.ToString(o["Manufacturer"]) ?? "").Trim();
                        fab = Regex.Replace(fab, @"\s+(Technology|Computer|Corporation|Corp\.?|Inc\.?|Co\.?,?\s*Ltd\.?)$", "", RegexOptions.IgnoreCase).Trim();
                        string mod = (Convert.ToString(o["Product"]) ?? "").Trim();
                        string junta = (fab.Length > 0 && mod.Length > 0 && mod.IndexOf(fab, StringComparison.OrdinalIgnoreCase) < 0)
                            ? fab + " " + mod : (mod.Length > 0 ? mod : fab);
                        if (junta.Length > 0) i.PlacaMae = junta;
                        break;
                    }
            }
            catch { }
            try
            {
                List<string> gpus = new List<string>();
                string primNome = "", primVram = "";
                Dictionary<string, ulong> vramReg = LerVramRegistro();
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("select Name, AdapterRAM from Win32_VideoController"))
                    foreach (ManagementObject o in s.Get())
                    {
                        string n = (Convert.ToString(o["Name"]) ?? "").Trim();
                        if (n.Length == 0) continue;
                        ulong vram = 0;
                        ulong regVal;
                        if (vramReg.TryGetValue(n, out regVal) && regVal > 0) vram = regVal;
                        else { try { vram = Convert.ToUInt64(o["AdapterRAM"] ?? 0UL); } catch { } }
                        string vt = "";
                        if (vram >= 536870912UL)
                        {
                            double gbRaw = vram / 1073741824.0;
                            double gb = gbRaw >= 2.0 ? Math.Round(gbRaw) : Math.Round(gbRaw, 1);
                            vt = gb.ToString("0.#", PtBr) + " GB VRAM";
                        }
                        if (primNome.Length == 0) { primNome = n; primVram = vt; }
                        gpus.Add(vt.Length > 0 ? n + " (" + vt + ")" : n);
                    }
                if (primNome.Length > 0)
                {
                    i.Gpu = primNome;
                    i.GpuSub = primVram.Length > 0 ? primVram : "Placa de vídeo";
                    i.ExtraGpus = Math.Max(0, gpus.Count - 1);
                    i.GpuTip = string.Join("\n", gpus.ToArray());
                }
            }
            catch { }
        }

        // Win32_VideoController.AdapterRAM e uint32 (trunca em 4 GB). O registro guarda 64 bits em HardwareInformation.qwMemorySize.
        static Dictionary<string, ulong> LerVramRegistro()
        {
            Dictionary<string, ulong> mapa = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (Microsoft.Win32.RegistryKey baseKey = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (baseKey == null) return mapa;
                    foreach (string sub in baseKey.GetSubKeyNames())
                    {
                        if (sub.Length != 4) continue;
                        try
                        {
                            using (Microsoft.Win32.RegistryKey k = baseKey.OpenSubKey(sub))
                            {
                                if (k == null) continue;
                                string desc = (Convert.ToString(k.GetValue("DriverDesc")) ?? "").Trim();
                                if (desc.Length == 0) continue;
                                object qw = k.GetValue("HardwareInformation.qwMemorySize");
                                ulong bytes = 0;
                                if (qw is long) bytes = (ulong)(long)qw;
                                else if (qw is ulong) bytes = (ulong)qw;
                                else if (qw is int) bytes = (ulong)(uint)(int)qw;
                                else if (qw is byte[])
                                {
                                    byte[] b = (byte[])qw;
                                    if (b.Length >= 8) bytes = BitConverter.ToUInt64(b, 0);
                                    else if (b.Length >= 4) bytes = BitConverter.ToUInt32(b, 0);
                                }
                                if (bytes > 0 && (!mapa.ContainsKey(desc) || bytes > mapa[desc]))
                                    mapa[desc] = bytes;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return mapa;
        }

        static void LerMemoria(InfoPC i)
        {
            ulong total = 0;
            int tipo = 0, mts = 0, pentes = 0;
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "select Capacity, SMBIOSMemoryType, ConfiguredClockSpeed, Speed from Win32_PhysicalMemory"))
                    foreach (ManagementObject o in s.Get())
                    {
                        try { ulong cap = Convert.ToUInt64(o["Capacity"] ?? 0UL); total += cap; if (cap > 0) pentes++; } catch { }
                        try { int t = Convert.ToInt32(o["SMBIOSMemoryType"] ?? 0); if (t > 0) tipo = t; } catch { }
                        try
                        {
                            int c = Convert.ToInt32(o["ConfiguredClockSpeed"] ?? 0);
                            if (c <= 0) c = Convert.ToInt32(o["Speed"] ?? 0);
                            if (c > mts) mts = c;
                        }
                        catch { }
                    }
            }
            catch { }
            if (total == 0)
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("select TotalPhysicalMemory from Win32_ComputerSystem"))
                    foreach (ManagementObject o in s.Get()) { total = Convert.ToUInt64(o["TotalPhysicalMemory"] ?? 0UL); break; }
            int gb = (int)Math.Round(total / 1073741824.0);
            if (gb <= 0) return;
            string ddr = tipo == 24 ? "DDR3" : tipo == 26 ? "DDR4" : tipo == 34 ? "DDR5" : tipo == 30 ? "LPDDR4" : tipo == 35 ? "LPDDR5" : "";
            i.Memoria = ddr.Length > 0 ? gb + " GB " + ddr : gb + " GB";
            List<string> sub = new List<string>();
            if (mts > 0) sub.Add(mts + " MT/s");
            if (pentes > 0) sub.Add(Plural(pentes, "pente", "pentes"));
            i.MemoriaSub = string.Join(" · ", sub.ToArray());
        }

        // todos os discos fisicos com suas letras de unidade linkadas (disco do Windows vem primeiro)
        static void LerDisco(InfoPC i)
        {
            ManagementScope esc = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            esc.Connect();
            string numero = null;
            string sysRoot = (System.IO.Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\").TrimEnd('\\').ToUpperInvariant();
            Dictionary<string, List<string>> letrasPorDisco = new Dictionary<string, List<string>>();
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(esc, new ObjectQuery("select DiskNumber, DriveLetter, IsBoot from MSFT_Partition")))
                    foreach (ManagementObject o in s.Get())
                    {
                        string dn = Convert.ToString(o["DiskNumber"], CultureInfo.InvariantCulture);
                        if (string.IsNullOrEmpty(dn)) continue;

                        bool isBoot = false;
                        try { isBoot = o["IsBoot"] != null && Convert.ToBoolean(o["IsBoot"]); } catch { }
                        if (isBoot && numero == null) numero = dn;

                        object dl = o["DriveLetter"];
                        char ch = '\0';
                        if (dl is char) ch = (char)dl;
                        else if (dl != null) { try { ch = (char)Convert.ToUInt16(dl); } catch { } }
                        if (char.IsLetter(ch))
                        {
                            string letra = char.ToUpperInvariant(ch) + ":";
                            List<string> lista;
                            if (!letrasPorDisco.TryGetValue(dn, out lista))
                            {
                                lista = new List<string>();
                                letrasPorDisco[dn] = lista;
                            }
                            if (!lista.Contains(letra)) lista.Add(letra);
                            if (letra == sysRoot && numero == null) numero = dn;
                        }
                    }
                foreach (List<string> lista in letrasPorDisco.Values) lista.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch { }

            DiscoInfo boot = null;
            List<DiscoInfo> outros = new List<DiscoInfo>();
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(esc, new ObjectQuery("select DeviceId, FriendlyName, MediaType, BusType, Size from MSFT_PhysicalDisk")))
                foreach (ManagementObject o in s.Get())
                {
                    string devId = Convert.ToString(o["DeviceId"], CultureInfo.InvariantCulture) ?? "";
                    bool este = numero != null && devId == numero;
                    int mt = o["MediaType"] != null ? Convert.ToInt32(o["MediaType"]) : 0;
                    int bt = o["BusType"] != null ? Convert.ToInt32(o["BusType"]) : 0;
                    ulong tam = o["Size"] != null ? Convert.ToUInt64(o["Size"]) : 0;
                    string mod = (Convert.ToString(o["FriendlyName"]) ?? "").Trim();
                    string tipo = bt == 17 ? "SSD NVMe" : mt == 4 ? "SSD" : mt == 3 ? "HD" : "Disco";
                    string titulo = tam > 0 ? tipo + " · " + Tamanho(tam) : tipo;
                    DiscoInfo d = new DiscoInfo(titulo, mod);
                    List<string> letras;
                    if (letrasPorDisco.TryGetValue(devId, out letras)) d.Letras.AddRange(letras);
                    if (este || d.Letras.Contains(sysRoot)) boot = d;
                    else outros.Add(d);
                }

            outros.Sort(delegate (DiscoInfo a, DiscoInfo b)
            {
                string la = a.Letras.Count > 0 ? a.Letras[0] : "ZZ:";
                string lb = b.Letras.Count > 0 ? b.Letras[0] : "ZZ:";
                return StringComparer.OrdinalIgnoreCase.Compare(la, lb);
            });

            i.Discos.Clear();
            if (boot != null) i.Discos.Add(boot);
            foreach (DiscoInfo o in outros) i.Discos.Add(o);
            if (i.Discos.Count > 0)
            {
                i.Disco = i.Discos[0].Titulo;
                i.DiscoSub = i.Discos[0].Modelo;
            }
        }

        static void LerSistema(InfoPC i)
        {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher("select Caption, BuildNumber from Win32_OperatingSystem"))
                foreach (ManagementObject o in s.Get())
                {
                    string c = Regex.Replace(Convert.ToString(o["Caption"]) ?? "", @"\s+", " ").Trim();
                    if (c.StartsWith("Microsoft ")) c = c.Substring(10);
                    if (c.Length > 0) i.Windows = c;
                    i.Build = Convert.ToString(o["BuildNumber"]) ?? "";
                    break;
                }
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("select ChassisTypes from Win32_SystemEnclosure"))
                    foreach (ManagementObject o in s.Get())
                    {
                        ushort[] ct = o["ChassisTypes"] as ushort[];
                        if (ct != null) foreach (ushort c in ct) if (Array.IndexOf(Portateis, (int)c) >= 0) i.Notebook = true;
                    }
            }
            catch { }
            i.WindowsSub = (i.Notebook ? "Notebook" : "Desktop") + (i.Build.Length > 0 ? " · Build " + i.Build : "");
        }

        static string CpuCurta(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "Processador";
            s = s.Replace("(R)", "").Replace("(TM)", "").Replace("(tm)", "");
            s = Regex.Replace(s, @"\s+with\s+Radeon.*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+\d+-Core\s+Processor.*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+CPU\s+@.*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+Processor\s*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s.Length > 0 ? s : "Processador";
        }

        static string Tamanho(ulong bytes)
        {
            double gb = bytes / 1e9;
            if (gb >= 950)
            {
                double tb = gb / 1000.0;
                return (tb >= 9.95 ? Math.Round(tb).ToString(PtBr) : Math.Round(tb, 1).ToString("0.#", PtBr)) + " TB";
            }
            return Math.Round(gb).ToString(PtBr) + " GB";
        }

        // ================================================================ inicio
        void DefinirLedger(bool tem)
        {
            _temLedger = tem;
            _modoDesfazer.IsEnabled = tem;
            if (_navDesfazer != null) { _navDesfazer.IsEnabled = tem; _navDesfazer.Opacity = tem ? 1.0 : 0.4; }
            _tagDesfazer.Text = tem
                ? (_idioma == "en" ? "Reverts tweaks" : (_idioma == "es" ? "Revierte ajustes" : "Reverte ajustes"))
                : (_idioma == "en" ? "Nothing applied yet" : (_idioma == "es" ? "Nada aplicado aún" : "Nada aplicado ainda"));
            if (tem) _modoDesfazer.ToolTip = _dicaDesfazer;
            else
            {
                TextBlock dica = new TextBlock();
                dica.TextWrapping = TextWrapping.Wrap;
                dica.Text = _idioma == "en"
                    ? "Nothing to undo on this PC yet. Undo becomes available after your first optimization."
                    : (_idioma == "es"
                    ? "Aún no hay nada que deshacer en este PC. Deshacer estará disponible tras la primera optimización."
                    : "Ainda não há o que desfazer neste PC. O Desfazer fica disponível depois da primeira otimização.");
                _modoDesfazer.ToolTip = dica;
            }
        }

        // o brilho do cartao de modo segue o mouse
        static void LigarLuz(Control rb)
        {
            rb.ApplyTemplate();
            Border luz = rb.Template != null ? rb.Template.FindName("Luz", rb) as Border : null;
            if (luz == null) return;
            RadialGradientBrush modelo = luz.Background as RadialGradientBrush;
            if (modelo == null) return;
            RadialGradientBrush b = modelo.Clone();    // o do modelo vem congelado
            luz.Background = b;
            double ultLX = -999, ultLY = -999;
            rb.MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (Animar.Reduzir || luz.ActualWidth <= 0 || luz.ActualHeight <= 0) return;
                Point p = e.GetPosition(luz);
                if (Math.Abs(p.X - ultLX) < 3 && Math.Abs(p.Y - ultLY) < 3) return;
                ultLX = p.X; ultLY = p.Y;
                Point c = new Point(Math.Max(0, Math.Min(1, p.X / luz.ActualWidth)), Math.Max(0, Math.Min(1, p.Y / luz.ActualHeight)));
                b.Center = c;
                b.GradientOrigin = c;
            };
        }

        void ConfirmarOtimizar()
        {
            if (_rodando || _naAbertura || _modalAberto) return;
            int rem = ContarRemover();
            AbrirModal(new Modal
            {
                Icone = "\uE945", Cor = R("Acento"),
                Titulo = _idioma == "en" ? "Optimize Windows now?" : (_idioma == "es" ? "¿Optimizar Windows ahora?" : "Otimizar o Windows agora?"),
                Texto = "Vou criar um ponto de restauração e aplicar os ajustes das 14 etapas, removendo " +
                        Plural(rem, "app marcado", "apps marcados") + ". Tudo pode ser desfeito depois." +
                        " Windows Update, Defender e Edge não entram aqui: ficam nos controles individuais.",
                Primario = _idioma == "en" ? "Optimize" : (_idioma == "es" ? "Optimizar" : "Otimizar"),
                Secundario = _idioma == "en" ? "Cancel" : "Cancelar",
                Deslizar = true,
                TextoDeslize = _idioma == "en" ? "Slide to optimize Windows" : (_idioma == "es" ? "Desliza para optimizar Windows" : "Deslize para otimizar o Windows"),
                AoPrimario = delegate { _modo = "Aplicar"; Executar(); }
            });
        }

        void ConfirmarDesfazer()
        {
            if (_rodando || _naAbertura || _modalAberto) return;
            AbrirModal(new Modal
            {
                Icone = "\uE7A7", Cor = R("AcentoDesfazer"),
                Titulo = _idioma == "en" ? "Undo changes?" : (_idioma == "es" ? "¿Deshacer los cambios?" : "Desfazer as alterações?"),
                Texto = "Vou devolver cada ajuste ao valor que existia antes da otimização. Apps removidos não voltam sozinhos: reinstale pela Microsoft Store se precisar.",
                Primario = _idioma == "en" ? "Undo" : (_idioma == "es" ? "Deshacer" : "Desfazer"),
                Secundario = _idioma == "en" ? "Cancel" : "Cancelar",
                Deslizar = true,
                TextoDeslize = _idioma == "en" ? "Slide to undo tweaks" : (_idioma == "es" ? "Desliza para deshacer ajustes" : "Deslize para desfazer os ajustes"),
                AoPrimario = delegate { _modo = "Desfazer"; Executar(); }
            });
        }

        void VoltarInicio(string modo)
        {
            if (_rodando) return;
            _appsVeioExec = false;
            _appsRevisados = false;
            PararPulsosPrevia();
            _barraPreviaApps.Visibility = Visibility.Collapsed;
            _barraAcoesPrevia.Visibility = Visibility.Collapsed;
            _barraAcoesExec.Visibility = Visibility.Visible;
            AtualizarSidebarAtiva("inicio");
            IrPara(_paginaExec, _paginaInicio, FilhosInicio());
        }

        void IniciarPulsoBotao(ScaleTransform escala, Button botao)
        {
            PararPulsosPrevia();
            if (escala != null)
            {
                DoubleAnimation pulse = new DoubleAnimation(1.0, 1.032, TimeSpan.FromSeconds(0.85))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                escala.BeginAnimation(ScaleTransform.ScaleXProperty, pulse);
                escala.BeginAnimation(ScaleTransform.ScaleYProperty, pulse);
            }
            if (botao != null)
            {
                botao.ApplyTemplate();
                Border brilho = botao.Template != null ? botao.Template.FindName("Brilho", botao) as Border : null;
                if (brilho != null)
                {
                    DoubleAnimation glow = new DoubleAnimation(0.38, 0.95, TimeSpan.FromSeconds(0.85))
                    {
                        AutoReverse = true,
                        RepeatBehavior = RepeatBehavior.Forever,
                        EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                    };
                    brilho.BeginAnimation(UIElement.OpacityProperty, glow);
                }
            }
            if (_pontoPassoApps != null)
            {
                DoubleAnimation dot = new DoubleAnimation(1.0, 0.25, TimeSpan.FromSeconds(0.75))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                _pontoPassoApps.BeginAnimation(UIElement.OpacityProperty, dot);
            }
        }

        void PararPulsosPrevia()
        {
            if (_escalaBotaoApps != null)
            {
                _escalaBotaoApps.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                _escalaBotaoApps.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                _escalaBotaoApps.ScaleX = 1;
                _escalaBotaoApps.ScaleY = 1;
            }
            if (_escalaBotaoOtimizar != null)
            {
                _escalaBotaoOtimizar.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                _escalaBotaoOtimizar.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                _escalaBotaoOtimizar.ScaleX = 1;
                _escalaBotaoOtimizar.ScaleY = 1;
            }
            foreach (Button b in new Button[] { _botaoEscolherAppsExec, _botaoOtimizarAgora })
            {
                if (b == null || b.Template == null) continue;
                Border brilho = b.Template.FindName("Brilho", b) as Border;
                if (brilho != null) { brilho.BeginAnimation(UIElement.OpacityProperty, null); brilho.Opacity = 0.4; }
            }
            if (_pontoPassoApps != null)
            {
                _pontoPassoApps.BeginAnimation(UIElement.OpacityProperty, null);
                _pontoPassoApps.Opacity = 1;
            }
        }

        void AtualizarTagPassoPrevia()
        {
            if (_tagPassoPrevia == null) return;
            if (_appsRevisados)
                _tagPassoPrevia.Text = _idioma == "en" ? "READY TO APPLY" : (_idioma == "es" ? "LISTO PARA APLICAR" : "PRONTO PARA APLICAR");
            else
                _tagPassoPrevia.Text = _idioma == "en" ? "NEXT STEP" : (_idioma == "es" ? "SIGUIENTE PASO" : "PRÓXIMO PASSO");
        }

        void AtualizarStatus(bool ok)
        {
            if (!ok) { _pontoStatus.Fill = Pinceis.Vermelho; _textoStatus.Text = "A última execução parou antes do fim"; return; }
            if (_modo == "Mostrar") { _pontoStatus.Fill = R("Laranja"); _textoStatus.Text = "Prévia feita · nada foi alterado"; }
            else if (_modo == "Aplicar") { _pontoStatus.Fill = Pinceis.Verde; _textoStatus.Text = "Otimizado · reinicie para concluir"; }
            else { _pontoStatus.Fill = Pinceis.Rosa; _textoStatus.Text = "Desfeito · reinicie para concluir"; }
        }

        // ================================================================ execucao
        void Executar()
        {
            AtualizarSidebarAtiva(_modo == "Desfazer" ? "desfazer" : "otimizar");
            if (_rodando) return;
            _rodando = true;
            _fecharNoFim = false; _concluiu = false; _depoisConcluido = false;
            _ok = _avisos = _erro = 0;
            _secaoAtual = 0; _linhasSecao = 0; _linhasAntes = 0;
            _totalDesfazer = 0; _feitosDesfazer = 0; _fase = 0; _alvo = 0;
            _todos.Clear(); _logTexto.Length = 0; _secaoPendente = null;
            _filtrar = false;
            _itemFiltro.IsChecked = false;
            _seloFiltro.Visibility = Visibility.Collapsed;
            _logs = new ObservableCollection<ItemLog>();
            _listaLog.ItemsSource = _logs;
            AtualizarVazio();

            _etapas.Clear();
            string[] nomes = _modo == "Desfazer" ? FasesDesfazer : Etapas;
            for (int i = 0; i < nomes.Length; i++)
                _etapas.Add(new ItemEtapa { Numero = (i + 1).ToString(CultureInfo.InvariantCulture), Nome = nomes[i] });
            _etapas[0].Estado = "atual";

            _titExec.Text = _modo == "Desfazer" ? "Desfazendo" : (_modo == "Aplicar" ? "Otimizando" : "Gerando a prévia");
            _etapaAtual.Text = "Preparando…";
            _contagemEtapa.Text = _modo == "Desfazer" ? "Lendo o registro" : "Etapa 1 de " + Etapas.Length;
            _pontoOk.Fill = _modo == "Mostrar" ? R("Laranja") : Pinceis.Verde;
            AtualizarContadores();
            _progresso.Definir(0);
            _rolagemSuave.Definir(0);
            _tempo.Text = "00:00";
            _botaoVoltar.IsEnabled = false;
            _appsRevisados = false;
            PararPulsosPrevia();
            _barraPreviaApps.Visibility = Visibility.Collapsed;
            _barraPreviaApps.Opacity = 0;
            _barraAcoesPrevia.Visibility = Visibility.Collapsed;
            _barraAcoesPrevia.Opacity = 0;
            _barraAcoesExec.Visibility = Visibility.Visible;
            _barraTarefas.ProgressState = TaskbarItemProgressState.Normal;
            _barraTarefas.ProgressValue = 0;

            if (_spinnerExecHost != null) _spinnerExecHost.Visibility = Visibility.Visible;
            ColapsarSistemaImediato();
            Grid origemExec = PaginaAtual();
            ZerarPaginasSecundarias();
            if (_paginaExec.Visibility != Visibility.Visible)
                IrPara(origemExec, _paginaExec, new FrameworkElement[] { _cartaoProgresso, _cartaoRegistro });
            else
            {
                Animar.Entrar(_cartaoProgresso, 0, 10);
                Animar.Entrar(_cartaoRegistro, 0.05, 10);
            }

            _inicio = DateTime.Now;
            _relogio.Start();
            string modo = _modo;
            string config = modo != "Desfazer" ? EscreverConfig() : null;
            bool comErro = _simErro;
            if (_simular) ThreadPool.QueueUserWorkItem(delegate { Simular(modo, comErro); });
            else ThreadPool.QueueUserWorkItem(delegate { Rodar(modo, config); });
        }

        // roda o script de verdade (thread de fundo)
        void Rodar(string modo, string config)
        {
            int codigo = -1;
            try
            {
                string args = "-NoProfile -ExecutionPolicy Bypass -File \"" + Recursos.CaminhoScript + "\" -Modo " + modo + " -SemPausa";
                if (config != null) args += " -Config \"" + config + "\"";

                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) Linha(e.Data); };
                    p.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e) { LinhaErro(e.Data); };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    p.WaitForExit();               // sem tempo limite: espera tambem a saida terminar de chegar
                    codigo = p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                Linha("[" + DateTime.Now.ToString("HH:mm:ss") + "] [ERRO] Não consegui iniciar o PowerShell: " + ex.Message);
            }
            int fim = codigo;
            UI(delegate { Terminar(fim); });
        }

        void Linha(string bruta) { UI(delegate { Processar(bruta); }); }

        // erros do PowerShell chegam em blocos de varias linhas; so a primeira conta como erro
        void LinhaErro(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return;
            bool continuacao = s.StartsWith(" ") || s.StartsWith("\t") || s.StartsWith("+") || RxOndeErro.IsMatch(s);
            Linha("[" + DateTime.Now.ToString("HH:mm:ss") + "] [" + (continuacao ? "INFO" : "ERRO") + "] " + s.Trim());
        }

        // interpreta uma linha de saida do script (thread da interface)
        void Processar(string bruta)
        {
            _logTexto.AppendLine(bruta);
            string t = bruta.Trim();
            if (t.Length == 0 || t.StartsWith("====") || t.IndexOf("OTIMIZADOR WINDOWS", StringComparison.Ordinal) >= 0) return;

            Match m = RxLinha.Match(t);
            if (m.Success)
            {
                string hora = m.Groups[1].Value;
                string nivel = m.Groups[2].Value.Trim().ToUpperInvariant();
                string texto = m.Groups[3].Value.Trim();
                if (texto.StartsWith("MODO MOSTRAR")) return;   // a tela ja diz que nada e alterado
                // aviso que e so informacao: a escolha do proprio usuario
                if (nivel == "AVISO" && texto.StartsWith("Defender mantido")) nivel = "INFO";
                if (_depoisConcluido && texto.StartsWith("Para reverter")) return;   // o app tem o proprio Desfazer
                string brutaLinha = texto;
                texto = Frase(texto, nivel);
                string detalhe = null;
                texto = TraduzirAcao(texto, out detalhe);
                if (!_depoisConcluido)
                {
                    Contar(nivel);
                    if (_secaoAtual > 0 || _fase > 0) _linhasSecao++; else _linhasAntes++;
                    if (_modo == "Desfazer" && _fase == 1 && (nivel == "OK" || nivel == "AVISO" || nivel == "ERRO"))
                    {
                        _feitosDesfazer++;
                        _contagemEtapa.Text = Math.Min(_feitosDesfazer, _totalDesfazer) + " de " + Plural(_totalDesfazer, "item", "itens");
                    }
                    if (nivel != "INFO") _etapaAtual.Text = Curta(texto);
                }
                Adicionar(ItemLog.De(nivel, hora, texto, detalhe, brutaLinha));
                Progredir();
                return;
            }

            Match sec = RxSecao.Match(t);
            if (sec.Success && _modo != "Desfazer")
            {
                int n = int.Parse(sec.Groups[1].Value, CultureInfo.InvariantCulture);
                string titulo = n >= 1 && n <= Etapas.Length ? Etapas[n - 1] : sec.Groups[2].Value;
                _secaoAtual = n;
                _linhasSecao = 0;
                for (int i = 0; i < _etapas.Count; i++) _etapas[i].Estado = i < n - 1 ? "feito" : (i == n - 1 ? "atual" : "espera");
                _contagemEtapa.Text = "Etapa " + n + " de " + Etapas.Length;
                _etapaAtual.Text = titulo;
                RolarEtapas(n - 1);
                Adicionar(ItemLog.Secao(n.ToString(CultureInfo.InvariantCulture), titulo));
                Progredir();
                return;
            }

            if (t.StartsWith("Revertendo pelo ledger"))
            {
                Match q = Regex.Match(t, @"\((\d+)");
                _totalDesfazer = q.Success ? int.Parse(q.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
                _fase = 1;
                _linhasSecao = 0;
                Fase(1);
                _contagemEtapa.Text = "0 de " + Plural(_totalDesfazer, "item", "itens");
                _etapaAtual.Text = "Voltando os ajustes";
                Adicionar(ItemLog.Marco("Revertendo " + Plural(_totalDesfazer, "ajuste", "ajustes")));
                Progredir();
                return;
            }
            if (t.StartsWith("Desfazer concluido"))
            {
                _fase = 2;
                Fase(2);
                _concluiu = true; _depoisConcluido = true;
                _etapaAtual.Text = "Concluindo";
                Adicionar(ItemLog.Marco("Desfazer concluído"));
                Progredir();
                return;
            }
            if (t.StartsWith("CONCLUIDO"))
            {
                _concluiu = true; _depoisConcluido = true;
                foreach (ItemEtapa e in _etapas) e.Estado = "feito";
                Adicionar(ItemLog.Marco(_modo == "Mostrar" ? "Prévia concluída" : "Otimização concluída"));
                Progredir();
                return;
            }

            // qualquer outra coisa que o PowerShell tenha escrito
            Adicionar(ItemLog.De("INFO", DateTime.Now.ToString("HH:mm:ss"), t));
        }

        void Fase(int f)
        {
            for (int i = 0; i < _etapas.Count; i++) _etapas[i].Estado = i < f ? "feito" : (i == f ? "atual" : "espera");
            RolarEtapas(f);
        }

        void Contar(string nivel)
        {
            if (nivel == "AVISO") _avisos++;
            else if (nivel == "ERRO") _erro++;
            else if (_modo == "Mostrar" ? nivel == "MOSTRAR" : nivel == "OK") _ok++;
            else return;
            AtualizarContadores();
        }

        void AtualizarContadores()
        {
            _contOk.Text = _modo == "Mostrar" ? Plural(_ok, "item", "itens") : Plural(_ok, "feito", "feitos");
            _contAviso.Text = Plural(_avisos, "aviso", "avisos");
            _contErro.Text = Plural(_erro, "erro", "erros");
        }

        // o anel anda por etapa e, dentro dela, se aproxima da proxima a cada linha
        void Progredir()
        {
            double alvo;
            if (_depoisConcluido) alvo = 0.98;
            else if (_modo == "Desfazer")
                alvo = _fase == 0 ? 0.04 * (1 - Math.Pow(0.8, _linhasAntes + 1))
                                  : 0.05 + 0.9 * (_totalDesfazer > 0 ? Math.Min(1.0, _feitosDesfazer / (double)_totalDesfazer) : 0.5);
            else if (_secaoAtual == 0) alvo = 0.03 * (1 - Math.Pow(0.8, _linhasAntes));
            else alvo = (_secaoAtual - 1 + (1 - Math.Pow(0.8, _linhasSecao))) / Etapas.Length;
            if (alvo <= _alvo) return;
            _alvo = alvo;
            _progresso.Ir(alvo, 0.7);
            _barraTarefas.ProgressValue = alvo;
        }

        void RolarEtapas(int idx)
        {
            double alvo = Math.Max(0, (idx - 2) * AlturaEtapa);
            double max = Math.Max(0, _rolagemEtapas.ExtentHeight - _rolagemEtapas.ViewportHeight);
            _rolagemSuave.Definir(_rolagemEtapas.VerticalOffset);
            _rolagemSuave.Ir(Math.Min(alvo, max), 0.6);
        }

        void AtualizarTempo()
        {
            TimeSpan t = DateTime.Now - _inicio;
            _tempo.Text = ((int)t.TotalMinutes).ToString("00", CultureInfo.InvariantCulture) + ":" +
                          t.Seconds.ToString("00", CultureInfo.InvariantCulture);
        }

        void Terminar(int codigo)
        {
            _rodando = false;
            if (_spinnerExecHost != null) _spinnerExecHost.Visibility = Visibility.Collapsed;
            _relogio.Stop();
            AtualizarTempo();
            bool ok = _concluiu;
            if (ok)
            {
                foreach (ItemEtapa e in _etapas) e.Estado = "feito";
                _alvo = 1;
                _progresso.Ir(1, 0.6);
                _contagemEtapa.Text = _modo == "Desfazer"
                    ? _totalDesfazer + " de " + Plural(_totalDesfazer, "item", "itens")
                    : Etapas.Length + " de " + Etapas.Length + " etapas";
            }
            else if (codigo != 0)
                Adicionar(ItemLog.De("INFO", DateTime.Now.ToString("HH:mm:ss"), "O PowerShell terminou com o código " + codigo + "."));
            // o titulo deixa de dizer "Otimizando" e passa a dizer como terminou
            if (ok)
            {
                TrocarTexto(_titExec, _modo == "Mostrar" ? "Prévia pronta"
                                    : _modo == "Desfazer" ? "Tudo desfeito"
                                    : _erro > 0 ? "Concluído com " + Plural(_erro, "erro", "erros") : "Windows otimizado");
                TrocarTexto(_etapaAtual, _modo == "Mostrar" ? "Nada foi alterado" : "Reinicie o PC para concluir");
            }
            else
            {
                TrocarTexto(_titExec, "Parou antes do fim");
                TrocarTexto(_etapaAtual, "Veja o registro ao lado");
            }
            _botaoVoltar.IsEnabled = true;
            _barraTarefas.ProgressValue = 1;
            _barraTarefas.ProgressState = !ok ? TaskbarItemProgressState.Error
                                        : _erro > 0 ? TaskbarItemProgressState.Paused : TaskbarItemProgressState.None;

            if (_fecharNoFim) { Application.Current.Shutdown(); return; }   // a janela ja estava escondida

            if (_modo == "Aplicar" && ok && !_simular) DefinirLedger(File.Exists(ArquivoLedger));
            AtualizarStatus(ok);

            if (_cena == "registro") { Depois(0.7, AbrirMenuRegistroCena); return; }
            if (_cena == "filtro") { Depois(0.7, delegate { AplicarFiltro(true); }); return; }
            Depois(Animar.Reduzir ? 0.3 : 0.85, delegate { MostrarFinal(ok); });
        }

        void MostrarFinal(bool ok)
        {
            if (!ok)
            {
                string texto = _modo == "Aplicar"
                    ? "O PowerShell parou antes do fim. O ponto de restauração criado no início continua disponível. Veja no registro o que aconteceu."
                    : _modo == "Desfazer"
                        ? "O PowerShell parou antes do fim. Veja no registro o que aconteceu e tente de novo."
                        : "O PowerShell parou antes do fim. Nada foi alterado. Veja no registro o que aconteceu.";
                AbrirModal(new Modal
                {
                    Icone = "\uE7BA", Cor = DegradeVermelho, Titulo = "Parou antes do fim", Texto = texto,
                    Primario = "Ver registro", Secundario = "Fechar", AoPrimario = delegate { AplicarFiltro(true); }
                });
                return;
            }

            if (_modo == "Mostrar")
            {
                _appsRevisados = false;
                AtualizarResumoApps();
                AtualizarTagPassoPrevia();
                _barraAcoesExec.Visibility = Visibility.Collapsed;
                _barraPreviaApps.Visibility = Visibility.Visible;
                Animar.Entrar(_barraPreviaApps, 0.04, 12);
                _barraAcoesPrevia.Visibility = Visibility.Visible;
                Animar.Entrar(_barraAcoesPrevia, 0.10, 12);
                Depois(0.32, delegate
                {
                    if (_barraAcoesPrevia.Visibility == Visibility.Visible && !_appsRevisados)
                        IniciarPulsoBotao(_escalaBotaoApps, _botaoEscolherAppsExec);
                });
                MostrarAviso("\uE930", Pinceis.Verde,
                    _idioma == "en" ? "Preview ready · click Choose apps or Optimize now below"
                    : (_idioma == "es" ? "Vista previa lista · pulsa Elegir apps u Optimizar ahora abajo"
                    : "Prévia pronta · clique em Escolher apps ou Otimizar agora abaixo"));
            }
            else if (_modo == "Aplicar" && _erro == 0)
                AbrirModal(new Modal
                {
                    Visto = true, Cor = DegradeVerde, Titulo = "Windows otimizado",
                    Texto = "Reinicie o computador para aplicar todas as mudanças.",
                    Resumo = Resumo(), Primario = "Reiniciar agora", Secundario = "Mais tarde", AoPrimario = Reiniciar
                });
            else if (_modo == "Aplicar")
                AbrirModal(new Modal
                {
                    Icone = "\uE7BA", Cor = DegradeAmbar, Titulo = "Concluído com " + Plural(_erro, "erro", "erros"),
                    Texto = "A maior parte foi aplicada. Veja no registro o que ficou marcado em vermelho.",
                    Resumo = Resumo(), Primario = "Reiniciar agora", Secundario = "Ver registro",
                    AoPrimario = Reiniciar, AoSecundario = delegate { AplicarFiltro(true); }
                });
            else
                AbrirModal(new Modal
                {
                    Icone = "\uE7A7", Cor = R("AcentoDesfazer"), Titulo = "Tudo desfeito",
                    Texto = "Os ajustes voltaram ao valor anterior. Reinicie o PC para concluir.",
                    Resumo = Resumo(), Primario = "Reiniciar agora", Secundario = "Mais tarde", AoPrimario = Reiniciar
                });
        }

        List<Chip> Resumo()
        {
            List<Chip> r = new List<Chip>();
            if (_modo == "Mostrar") r.Add(new Chip(R("Laranja"), null, Plural(_ok, "item", "itens")));
            else if (_modo == "Desfazer") r.Add(new Chip(Pinceis.Verde, null, Plural(_ok, "restaurado", "restaurados")));
            else r.Add(new Chip(Pinceis.Verde, null, Plural(_ok, "ajuste", "ajustes")));
            r.Add(new Chip(Pinceis.Ambar, null, Plural(_avisos, "aviso", "avisos")));
            r.Add(new Chip(Pinceis.Vermelho, null, Plural(_erro, "erro", "erros")));
            r.Add(new Chip(null, "\uE916", _tempo.Text));
            return r;
        }

        void Reiniciar()
        {
            if (_simular) { MostrarAviso("\uE946", R("Laranja"), "Simulação: o PC não foi reiniciado."); return; }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("shutdown.exe", "/r /t 20 /c \"O Otimizador vai reiniciar o PC em 20 segundos para concluir.\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                Process.Start(psi);
            }
            catch { }
            Application.Current.Shutdown();
        }

        // ================================================================ registro
        void Adicionar(ItemLog it)
        {
            _todos.Add(it);
            bool colado = _rolagemLog.VerticalOffset >= _rolagemLog.ScrollableHeight - 30;   // so segue se ja estava no fim
            Exibir(it, _logs);
            AtualizarVazio();
            if (colado) _rolagemLog.ScrollToEnd();
        }

        // filtro: so avisos e erros, com o titulo da etapa onde apareceram
        void Exibir(ItemLog it, IList<ItemLog> destino)
        {
            if (!_filtrar) { destino.Add(it); return; }
            if (it.Tipo != "linha") { _secaoPendente = it; return; }
            if (it.Nivel != "AVISO" && it.Nivel != "ERRO") return;
            if (_secaoPendente != null) { destino.Add(_secaoPendente); _secaoPendente = null; }
            destino.Add(it);
        }

        void AplicarFiltro(bool ligar)
        {
            _filtrar = ligar;
            _itemFiltro.IsChecked = ligar;
            _seloFiltro.Visibility = ligar ? Visibility.Visible : Visibility.Collapsed;
            _secaoPendente = null;
            ObservableCollection<ItemLog> nova = new ObservableCollection<ItemLog>();
            foreach (ItemLog it in _todos) Exibir(it, nova);
            _logs = nova;
            _listaLog.ItemsSource = nova;
            AtualizarVazio();
            if (ligar) _rolagemLog.ScrollToHome(); else _rolagemLog.ScrollToEnd();
        }

        void AtualizarVazio()
        {
            _registroVazio.Visibility = _filtrar && _logs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void AoAbrirMenuRegistro(object s, ContextMenuEventArgs e)
        {
            object dc = null;
            FrameworkElement fe = e.OriginalSource as FrameworkElement;
            if (fe != null) dc = fe.DataContext;
            else
            {
                FrameworkContentElement fc = e.OriginalSource as FrameworkContentElement;
                if (fc != null) dc = fc.DataContext;
            }
            _linhaMenu = dc as ItemLog;
            _itemCopiarLinha.IsEnabled = _linhaMenu != null;
            _itemCopiarTudo.IsEnabled = _logTexto.Length > 0;
        }

        void CopiarTudo()
        {
            if (_logTexto.Length == 0) { MostrarAviso("\uE946", Pinceis.Ambar, "O registro ainda está vazio."); return; }
            if (Copiar(_logTexto.ToString())) MostrarAviso("\uE73E", Pinceis.Verde, "Registro copiado");
        }

        bool Copiar(string texto)
        {
            try { Clipboard.SetText(texto); return true; }
            catch { MostrarAviso("\uE7BA", Pinceis.Ambar, "Não consegui copiar agora. Tente de novo."); return false; }
        }

        void AbrirPasta()
        {
            if (!Directory.Exists(PastaRegistros))
            {
                MostrarAviso("\uE946", Pinceis.Ambar, "Ainda não há registros: rode a prévia primeiro.");
                return;
            }
            try { Process.Start("explorer.exe", "\"" + PastaRegistros + "\""); } catch { }
        }

        // ================================================================ menu "mais"
        void AbrirMenuMais()
        {
            if (_naAbertura) return;
            _menuMais.PlacementTarget = _botaoMais;
            _menuMais.Placement = PlacementMode.Custom;
            _menuMais.CustomPopupPlacementCallback = PosicaoMenu;
            _menuMais.IsOpen = true;
        }

        // A caixa do menu tem 12 de margem dos lados (sombra): alinha a borda direita visivel com a
        // do botao, logo abaixo dele. Os tamanhos podem vir em pixels do monitor: k corrige a escala.
        CustomPopupPlacement[] PosicaoMenu(Size popup, Size alvo, Point deslocamento)
        {
            double k = _botaoMais.ActualWidth > 0 ? alvo.Width / _botaoMais.ActualWidth : 1;
            return new CustomPopupPlacement[]
            {
                new CustomPopupPlacement(new Point(alvo.Width - popup.Width + 12 * k, alvo.Height + 2 * k), PopupPrimaryAxis.Horizontal)
            };
        }

        static string CaminhoDiagBase()
        {
            return System.IO.Path.Combine(PastaRegistros, "diagnostico-base.json");
        }

        // Snapshot leve: RAM em uso (GB), processos ativos e servicos em execucao (sem dependencias extras).
        static bool LerSnapshot(out double ramUsadaGB, out double ramTotalGB, out int processos, out int servicos)
        {
            ramUsadaGB = 0; ramTotalGB = 0; processos = 0; servicos = 0;
            try
            {
                processos = Process.GetProcesses().Length;
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        double totalKB = Convert.ToDouble(o["TotalVisibleMemorySize"]);
                        double livreKB = Convert.ToDouble(o["FreePhysicalMemory"]);
                        ramTotalGB = totalKB / (1024.0 * 1024.0);
                        ramUsadaGB = (totalKB - livreKB) / (1024.0 * 1024.0);
                        break;
                    }
                }
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name FROM Win32_Service WHERE State='Running'"))
                {
                    servicos = s.Get().Count;
                }
                return true;
            }
            catch { return false; }
        }

        static string DeltaTxt(double diff, string sufixo)
        {
            if (Math.Abs(diff) < 0.05) return " (=)";
            return diff < 0 ? " (" + diff.ToString("0.0", PtBr) + sufixo + ")" : " (+" + diff.ToString("0.0", PtBr) + sufixo + ")";
        }

        static string DeltaInt(int diff)
        {
            if (diff == 0) return " (=)";
            return diff < 0 ? " (" + diff + ")" : " (+" + diff + ")";
        }

        static bool LerBase(out double ramGB, out int procs, out int svcs, out string dataTxt)
        {
            ramGB = 0; procs = 0; svcs = 0; dataTxt = "";
            try
            {
                string f = CaminhoDiagBase();
                if (!File.Exists(f)) return false;
                string txt = File.ReadAllText(f);
                Match mr = Regex.Match(txt, "\"ram\":\\s*([0-9.,]+)");
                Match mp = Regex.Match(txt, "\"procs\":\\s*([0-9]+)");
                Match ms = Regex.Match(txt, "\"svcs\":\\s*([0-9]+)");
                Match md = Regex.Match(txt, "\"data\":\\s*\"([^\"]+)\"");
                if (!mr.Success || !mp.Success || !ms.Success) return false;
                ramGB = double.Parse(mr.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
                procs = int.Parse(mp.Groups[1].Value, CultureInfo.InvariantCulture);
                svcs = int.Parse(ms.Groups[1].Value, CultureInfo.InvariantCulture);
                dataTxt = md.Success ? md.Groups[1].Value : "";
                return true;
            }
            catch { return false; }
        }

        static void SalvarBase(double ramGB, int procs, int svcs)
        {
            try
            {
                Directory.CreateDirectory(PastaRegistros);
                string data = DateTime.Now.ToString("dd/MM/yyyy HH:mm", PtBr);
                string json = "{\"ram\":" + ramGB.ToString("0.00", CultureInfo.InvariantCulture)
                    + ",\"procs\":" + procs
                    + ",\"svcs\":" + svcs
                    + ",\"data\":\"" + data + "\"}";
                File.WriteAllText(CaminhoDiagBase(), json, new UTF8Encoding(false));
            }
            catch { }
        }

        void ConfirmarLimparLogs()
        {
            if (_simular)
            {
                MostrarAviso("", R("Laranja"), "Simulação: removeria pastas run_* antigas (nada foi apagado).");
                return;
            }
            if (!Directory.Exists(PastaRegistros))
            {
                MostrarAviso("", Pinceis.Texto2, "Nenhuma pasta de logs encontrada.");
                return;
            }
            string[] pastas = Directory.GetDirectories(PastaRegistros, "run_*");
            if (pastas.Length == 0)
            {
                MostrarAviso("", Pinceis.Verde, "Já está limpo: não há logs antigos (run_*).");
                return;
            }
            AbrirModal(new Modal
            {
                Icone = "\uE74D", Cor = DegradeAmbar, Titulo = "Limpar logs antigos?",
                Texto = "Vou apagar " + Plural(pastas.Length, "pasta de log antiga", "pastas de logs antigas") + " em " + PastaNoTexto + ". O ponto de desfazer (undo-ledger.json) e a base do diagnóstico ficam intactos.",
                Primario = "Limpar agora", Secundario = "Cancelar",
                AoPrimario = delegate
                {
                    int ok = 0;
                    foreach (string p in pastas)
                        try { Directory.Delete(p, true); ok++; } catch { }
                    MostrarAviso("", Pinceis.Verde, Plural(ok, "pasta removida", "pastas removidas") + ". Undo e diagnóstico preservados.");
                },
                AoSecundario = delegate { }
            });
        }

        void MostrarDiagnostico()
        {
            if (_simular)
            {
                List<Chip> rs = new List<Chip>();
                rs.Add(new Chip(Pinceis.Verde, null, "RAM 4,1 GB (-0,9 GB)"));
                rs.Add(new Chip(Pinceis.Verde, null, "142 processos (-31)"));
                rs.Add(new Chip(Pinceis.Verde, null, "89 serviços (-14)"));
                AbrirModal(new Modal
                {
                    Icone = "\uE9D9", Cor = R("Acento"), Titulo = "Diagnóstico (antes e depois)",
                    Texto = "Simulação de comparação contra a base salva em " + PastaNoTexto + ".",
                    Resumo = rs, Primario = "Fechar"
                });
                return;
            }
            double ramAgora, ramTotal; int procsAgora, svcsAgora;
            if (!LerSnapshot(out ramAgora, out ramTotal, out procsAgora, out svcsAgora))
            {
                MostrarAviso("", Pinceis.Ambar, "Não consegui ler o estado atual do sistema.");
                return;
            }
            double ramBase; int procsBase, svcsBase; string dataBase;
            bool temBase = LerBase(out ramBase, out procsBase, out svcsBase, out dataBase);
            if (!temBase)
            {
                SalvarBase(ramAgora, procsAgora, svcsAgora);
                List<Chip> r0 = new List<Chip>();
                r0.Add(new Chip(R("Laranja"), null, "RAM " + ramAgora.ToString("0.0", PtBr) + " / " + ramTotal.ToString("0.0", PtBr) + " GB"));
                r0.Add(new Chip(null, null, procsAgora + " processos"));
                r0.Add(new Chip(null, null, svcsAgora + " serviços"));
                AbrirModal(new Modal
                {
                    Icone = "\uE9D9", Cor = R("Acento"), Titulo = "Base de diagnóstico salva",
                    Texto = "Salvei a leitura atual como referência em " + PastaNoTexto + ". Depois de otimizar e reiniciar, abra este menu novamente para comparar.",
                    Resumo = r0, Primario = "Fechar"
                });
                return;
            }
            double dRam = ramAgora - ramBase;
            int dProc = procsAgora - procsBase;
            int dSvc = svcsAgora - svcsBase;
            List<Chip> r = new List<Chip>();
            r.Add(new Chip(dRam <= 0 ? Pinceis.Verde : Pinceis.Ambar, null, "RAM " + ramAgora.ToString("0.0", PtBr) + " GB" + DeltaTxt(dRam, " GB")));
            r.Add(new Chip(dProc <= 0 ? Pinceis.Verde : Pinceis.Ambar, null, procsAgora + " processos" + DeltaInt(dProc)));
            r.Add(new Chip(dSvc <= 0 ? Pinceis.Verde : Pinceis.Ambar, null, svcsAgora + " serviços" + DeltaInt(dSvc)));
            AbrirModal(new Modal
            {
                Icone = "\uE9D9", Cor = R("Acento"), Titulo = "Diagnóstico (antes e depois)",
                Texto = "Comparando agora com a base salva" + (dataBase.Length > 0 ? " em " + dataBase : "") + ".",
                Resumo = r, Primario = "Fechar", Secundario = "Atualizar base",
                AoSecundario = delegate
                {
                    SalvarBase(ramAgora, procsAgora, svcsAgora);
                    MostrarAviso("", Pinceis.Verde, "Base de diagnóstico atualizada.");
                }
            });
        }

        void MostrarSobre()
        {
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            List<Chip> r = new List<Chip>();
            r.Add(new Chip(R("Laranja"), null, "Versão " + v.Major + "." + v.Minor + "." + v.Build));
            r.Add(new Chip(null, "\uE8FD", "14 etapas"));
            r.Add(new Chip(Fontes.TemHideout ? Pinceis.Verde : Pinceis.Texto3, null, Fontes.TemHideout ? "Fonte Hideout" : "Fonte Segoe UI Variable"));
            AbrirModal(new Modal
            {
                Icone = "\uE945", Cor = R("Acento"), Titulo = "Otimizador Windows",
                Texto = "Otimização segura para Windows, com prévia antes e desfazer depois. Os registros e o ponto de desfazer ficam em " + PastaNoTexto + "." +
                        (Fontes.TemHideout ? "" : " A fonte Hideout não foi encontrada neste PC, então a interface usa a Segoe UI Variable."),
                Resumo = r, Primario = "Fechar"
            });
        }

        // ================================================================ pagina cheia "O que muda" & "Painel do Sistema"
        Grid PaginaAtual()
        {
            if (_viveAberto) return _paginaViVe;
            if (_controlesAberto) return _paginaControles;
            if (_appsAberto) return _paginaApps;
            if (_painelAberto) return _paginaMudancas;
            if (_paginaExec.Visibility == Visibility.Visible) return _paginaExec;
            return _paginaInicio;
        }

        void ZerarPaginasSecundarias()
        {
            _controlesAberto = false;
            _appsAberto = false;
            _viveAberto = false;
            _painelAberto = false;
            ColapsarSistemaImediato();
        }

        FrameworkElement[] FilhosInicio()
        {
            return new FrameworkElement[] { _cartaoPC, _cabecalho, _modoAplicar, _cardInicioMudancas, _cardInicioDiagnostico, _cardInicioRegistro, _modoDesfazer, _rodape };
        }

        bool VeioDeControleInterativo(DependencyObject src)
        {
            DependencyObject cur = src;
            while (cur != null && cur != _cartaoPC)
            {
                if (cur is ButtonBase || cur is System.Windows.Controls.Primitives.ScrollBar) return true;
                if (cur is System.Windows.Media.Visual || cur is System.Windows.Media.Media3D.Visual3D)
                    cur = VisualTreeHelper.GetParent(cur);
                else
                    cur = LogicalTreeHelper.GetParent(cur);
            }
            return false;
        }

        void AlternarSistema()
        {
            if (_sistemaAberto) FecharSistema();
            else AbrirSistema();
        }

        void ColapsarSistemaImediato()
        {
            if (!_sistemaAberto) return;
            _sistemaAberto = false;
            _iconeExpandirPC.Text = "\uE740";
            _cartaoPC.BeginAnimation(FrameworkElement.WidthProperty, null);
            _cartaoPC.Width = 310;
            _painelSistemaExpandido.BeginAnimation(UIElement.OpacityProperty, null);
            _painelSistemaExpandido.Visibility = Visibility.Collapsed;
            _painelSistemaExpandido.Opacity = 0;
            _colunaCompactaPC.BeginAnimation(UIElement.OpacityProperty, null);
            _colunaCompactaPC.Visibility = Visibility.Visible;
            _colunaCompactaPC.Opacity = 1;
            _colunaDireitaInicio.BeginAnimation(UIElement.OpacityProperty, null);
            _colunaDireitaInicio.Opacity = 1;
            _colunaDireitaInicio.IsHitTestVisible = true;
        }

        void AbrirPainel()
        {
            if (_painelAberto || _naAbertura || _modalAberto || _rodando || _acaoRodando || _viveRodando || _paginaExec.Visibility == Visibility.Visible) return;
            Grid origem = PaginaAtual();
            ZerarPaginasSecundarias();
            _painelAberto = true;
            AtualizarSidebarAtiva("mudancas");
            IrPara(origem, _paginaMudancas, new FrameworkElement[] { _cabecalhoMudancas, _cartaoMudancasEsq, _cartaoMudancasDir });
        }

        void FecharPainel()
        {
            if (!_painelAberto) return;
            _painelAberto = false;
            AtualizarSidebarAtiva("inicio");
            IrPara(_paginaMudancas, _paginaInicio, FilhosInicio());
        }

        void AbrirSistema()
        {
            if (_sistemaAberto || _naAbertura || _modalAberto || _rodando || _acaoRodando || _viveRodando || _paginaInicio.Visibility != Visibility.Visible) return;
            _sistemaAberto = true;
            PreencherSistema();

            // esconde a coluna compacta e os cartoes da direita para ZERO redundancia
            _colunaDireitaInicio.IsHitTestVisible = false;
            _colunaDireitaInicio.BeginAnimation(UIElement.OpacityProperty, Animar.Para(0, 0.18, Animar.Partida, 0));
            Animar.Sair(_colunaCompactaPC, 0.14, -8, delegate
            {
                if (_sistemaAberto) _colunaCompactaPC.Visibility = Visibility.Collapsed;
            });

            // expande CartaoPC inline ocupando 100% da largura
            double alvo = _paginaInicio.ActualWidth > 400 ? _paginaInicio.ActualWidth : 908;
            _cartaoPC.BeginAnimation(FrameworkElement.WidthProperty, Animar.Para(alvo, 0.40, Animar.Chegada, 0));

            // revela o painel completo em 2 colunas sem nada duplicado
            _painelSistemaExpandido.Visibility = Visibility.Visible;
            Animar.Entrar(_painelSistemaExpandido, 0.10, 16);
            Depois(0.22, AtualizarTelemetria);
        }

        void NavegarSidebar(string alvo, Button origem)
        {
            if (_rodando || _naAbertura || _modalAberto || _acaoRodando || _viveRodando) return;
            if (alvo == "desfazer" && !_temLedger) return;
            OndaCliqueTela.Disparar(_camadaOnda, origem, Color.FromRgb(0xFF, 0x8A, 0x3D));
            if (_sistemaAberto) FecharSistema();
            if (alvo == "inicio")
            {
                if (_paginaExec.Visibility == Visibility.Visible) VoltarInicio(null);
                else if (_controlesAberto) FecharControles();
                else if (_appsAberto) FecharApps();
                else if (_painelAberto) FecharPainel();
                else if (_viveAberto) FecharViVe();
                AtualizarSidebarAtiva("inicio");
                return;
            }
            if (alvo == "otimizar")
            {
                if (_paginaExec.Visibility == Visibility.Visible) return;
                _modo = "Mostrar";
                Executar();
                return;
            }
            if (alvo == "vive") { PrepararSaidaDeExecParaSidebar(); AbrirViVe(); return; }
            if (alvo == "controles") { PrepararSaidaDeExecParaSidebar(); AbrirControles(); return; }
            if (alvo == "apps") { PrepararSaidaDeExecParaSidebar(); AbrirApps(); return; }
            if (alvo == "mudancas") { PrepararSaidaDeExecParaSidebar(); AbrirPainel(); return; }
            if (alvo == "desfazer")
            {
                ZerarPaginasSecundarias();
                _modo = "Desfazer";
                ConfirmarDesfazer();
                return;
            }
        }

        void PrepararSaidaDeExecParaSidebar()
        {
            if (_paginaExec.Visibility == Visibility.Visible && !_rodando)
            {
                PararPulsosPrevia();
                _barraPreviaApps.Visibility = Visibility.Collapsed;
                _barraAcoesPrevia.Visibility = Visibility.Collapsed;
                _barraAcoesExec.Visibility = Visibility.Visible;
                _paginaExec.Visibility = Visibility.Collapsed;
                _paginaExec.Opacity = 0;
            }
        }

        void AtualizarSidebarAtiva(string chave)
        {
            Button[] btns = new Button[] { _navInicio, _navOtimizar, _navViVe, _navControles, _navApps, _navMudancas, _navDesfazer };
            string[] chaves = new string[] { "inicio", "otimizar", "vive", "controles", "apps", "mudancas", "desfazer" };
            Brush ativoBg = Pinceis.Ca(0x32, 0xFF, 0xFF, 0xFF);
            Brush ativoBd = Pinceis.Ca(0x5A, 0xFF, 0xFF, 0xFF);
            Brush ativoIc = Pinceis.C(0xFF, 0xFF, 0xFF);
            Brush ativoTx = Pinceis.C(0xFF, 0xFF, 0xFF);
            Brush inativo = Pinceis.C(0xB8, 0xBC, 0xC8);
            for (int k = 0; k < btns.Length; k++)
            {
                if (btns[k] == null) continue;
                bool ativo = chaves[k] == chave;
                btns[k].Background = ativo ? ativoBg : Brushes.Transparent;
                btns[k].BorderBrush = ativo ? ativoBd : Brushes.Transparent;
                StackPanel sp = btns[k].Content as StackPanel;
                if (sp != null && sp.Children.Count >= 2)
                {
                    TextBlock ic = sp.Children[0] as TextBlock;
                    TextBlock tx = sp.Children[1] as TextBlock;
                    if (ic != null) ic.Foreground = ativo ? ativoIc : inativo;
                    if (tx != null) tx.Foreground = ativo ? ativoTx : inativo;
                }
            }
        }

        void FecharSistema()
        {
            if (!_sistemaAberto) return;
            _sistemaAberto = false;

            Animar.Sair(_painelSistemaExpandido, 0.16, -8, delegate
            {
                if (!_sistemaAberto) _painelSistemaExpandido.Visibility = Visibility.Collapsed;
            });

            _cartaoPC.BeginAnimation(FrameworkElement.WidthProperty, Animar.Para(400, 0.38, Animar.Chegada, 0));

            _colunaCompactaPC.Visibility = Visibility.Visible;
            Restaurar(_colunaCompactaPC);
            Animar.Entrar(_colunaCompactaPC, 0.12, 10);

            _colunaDireitaInicio.IsHitTestVisible = true;
            _colunaDireitaInicio.BeginAnimation(UIElement.OpacityProperty, Animar.Para(1, 0.28, Animar.Chegada, 0.14));
        }

        void PreencherSistema()
        {
            InfoPC i = _infoPc;
            if (i != null)
            {
                _sisCpu.Text = i.Cpu;
                _sisSubCpu.Text = i.CpuSub;
                _sisPlacaMae.Text = i.PlacaMae;
                _sisIconeTipo.Text = i.Notebook ? "\uE770" : "\uE7F4";
                _sisWin.Text = i.Windows;
                _sisSubWin.Text = i.WindowsSub;
                _sisMemTitulo.Text = i.Memoria;
                _sisMemSub.Text = i.MemoriaSub;

                _sisListaGpus.Children.Clear();
                string gpusRaw = !string.IsNullOrEmpty(i.GpuTip) ? i.GpuTip : i.Gpu;
                string[] linhasGpu = (gpusRaw ?? "—").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int g = 0; g < linhasGpu.Length; g++)
                {
                    TextBlock tg = new TextBlock();
                    tg.Text = linhasGpu[g].Trim();
                    tg.FontSize = g == 0 ? 14.5 : 12.5;
                    tg.FontWeight = g == 0 ? FontWeights.SemiBold : FontWeights.Normal;
                    tg.Foreground = g == 0 ? Pinceis.Texto : Pinceis.Texto2;
                    tg.TextWrapping = TextWrapping.Wrap;
                    if (g > 0) tg.Margin = new Thickness(0, 5, 0, 0);
                    _sisListaGpus.Children.Add(tg);
                }
                if (!string.IsNullOrEmpty(i.GpuSub) && linhasGpu.Length == 1)
                {
                    TextBlock ts = new TextBlock();
                    ts.Text = i.GpuSub;
                    ts.FontSize = 12;
                    ts.Foreground = Pinceis.Texto3;
                    ts.Margin = new Thickness(0, 4, 0, 0);
                    _sisListaGpus.Children.Add(ts);
                }
            }

            _sisListaDiscos.Children.Clear();
            Dictionary<string, DriveInfo> volumes = new Dictionary<string, DriveInfo>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (DriveInfo dr in DriveInfo.GetDrives())
                {
                    if (!dr.IsReady || dr.DriveType != DriveType.Fixed || dr.TotalSize <= 0) continue;
                    string key = dr.Name.TrimEnd('\\').ToUpperInvariant();
                    volumes[key] = dr;
                }
            }
            catch { }

            HashSet<string> mostrados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Discos fisicos (SSDs / NVMe / HDs) com seus volumes logicos (C:, D:, X:...) linkados logo abaixo no mesmo cartao
            if (i != null && i.Discos.Count > 0)
            {
                for (int d = 0; d < i.Discos.Count; d++)
                {
                    DiscoInfo di = i.Discos[d];
                    Border card = new Border();
                    card.Background = Pinceis.Ca(0x10, 0xFF, 0xFF, 0xFF);
                    card.BorderBrush = Pinceis.Ca(0x1E, 0xFF, 0xFF, 0xFF);
                    card.BorderThickness = new Thickness(1);
                    card.CornerRadius = new CornerRadius(12);
                    card.Padding = new Thickness(11, 8, 11, 9);
                    card.Margin = new Thickness(0, 0, 0, 7);

                    StackPanel cardBody = new StackPanel();

                    Grid header = new Grid();
                    header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    StackPanel spTitle = new StackPanel();
                    TextBlock t1 = new TextBlock { Text = di.Titulo, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Pinceis.Texto };
                    spTitle.Children.Add(t1);
                    if (!string.IsNullOrEmpty(di.Modelo))
                    {
                        TextBlock t2 = new TextBlock { Text = di.Modelo, FontSize = 11, Foreground = Pinceis.Texto3, Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
                        spTitle.Children.Add(t2);
                    }
                    Grid.SetColumn(spTitle, 0);
                    header.Children.Add(spTitle);

                    if (d == 0)
                    {
                        Border badge = new Border
                        {
                            Background = Pinceis.Ca(0x24, 0x34, 0xD3, 0x99),
                            CornerRadius = new CornerRadius(7),
                            Padding = new Thickness(7, 2, 7, 2),
                            VerticalAlignment = VerticalAlignment.Top
                        };
                        badge.Child = new TextBlock
                        {
                            Text = _idioma == "en" ? "System drive" : (_idioma == "es" ? "Disco del sistema" : "Disco do Windows"),
                            FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Pinceis.Verde
                        };
                        Grid.SetColumn(badge, 1);
                        header.Children.Add(badge);
                    }
                    cardBody.Children.Add(header);

                    // Volumes vinculados diretamente a este disco fisico
                    if (di.Letras != null && di.Letras.Count > 0)
                    {
                        StackPanel volList = new StackPanel();
                        foreach (string letra in di.Letras)
                        {
                            DriveInfo dr;
                            if (!volumes.TryGetValue(letra, out dr)) continue;
                            mostrados.Add(letra);
                            volList.Children.Add(CriarBlocoVolume(dr, volList.Children.Count > 0));
                        }
                        if (volList.Children.Count > 0)
                        {
                            Border linkBox = new Border
                            {
                                BorderBrush = d == 0 ? Pinceis.Ca(0x70, 0x34, 0xD3, 0x99) : Pinceis.Ca(0x36, 0xFF, 0xFF, 0xFF),
                                BorderThickness = new Thickness(2, 0, 0, 0),
                                Margin = new Thickness(3, 6, 0, 0),
                                Padding = new Thickness(9, 1, 0, 1),
                                Child = volList
                            };
                            cardBody.Children.Add(linkBox);
                        }
                    }

                    card.Child = cardBody;
                    _sisListaDiscos.Children.Add(card);
                }
            }

            // Fallback: volumes fixos que nao puderam ser associados a um disco fisico (ex.: VHD/RAID)
            foreach (KeyValuePair<string, DriveInfo> kv in volumes)
            {
                if (mostrados.Contains(kv.Key)) continue;
                Border card = new Border();
                card.Background = Pinceis.Ca(0x0C, 0xFF, 0xFF, 0xFF);
                card.BorderBrush = Pinceis.Ca(0x18, 0xFF, 0xFF, 0xFF);
                card.BorderThickness = new Thickness(1);
                card.CornerRadius = new CornerRadius(12);
                card.Padding = new Thickness(11, 8, 11, 9);
                card.Margin = new Thickness(0, 0, 0, 7);
                card.Child = CriarBlocoVolume(kv.Value, false);
                _sisListaDiscos.Children.Add(card);
            }
        }

        UIElement CriarBlocoVolume(DriveInfo dr, bool comMargemTopo)
        {
            double totGb = dr.TotalSize / 1073741824.0;
            double livreGb = dr.AvailableFreeSpace / 1073741824.0;
            double usadoGb = Math.Max(0, totGb - livreGb);
            double frac = Math.Max(0, Math.Min(1, usadoGb / totGb));
            Brush cor = frac < 0.72 ? Pinceis.Verde : (frac < 0.88 ? Pinceis.Ambar : Pinceis.Vermelho);

            StackPanel sp = new StackPanel();
            if (comMargemTopo) sp.Margin = new Thickness(0, 6, 0, 0);

            Grid top = new Grid();
            string letra = dr.Name.TrimEnd('\\');
            string nomeVol = string.IsNullOrWhiteSpace(dr.VolumeLabel)
                ? (_idioma == "en" ? ("Local Disk (" + letra + ")") : (_idioma == "es" ? ("Disco local (" + letra + ")") : ("Disco local " + letra)))
                : (letra + " · " + dr.VolumeLabel);
            top.Children.Add(new TextBlock { Text = nomeVol, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Pinceis.Texto });
            string esp = _idioma == "en"
                ? (livreGb.ToString("0.0", PtBr) + " GB free / " + totGb.ToString("0", PtBr) + " GB")
                : (_idioma == "es"
                ? (livreGb.ToString("0.0", PtBr) + " GB libres / " + totGb.ToString("0", PtBr) + " GB")
                : (livreGb.ToString("0.0", PtBr) + " GB livres / " + totGb.ToString("0", PtBr) + " GB"));
            top.Children.Add(new TextBlock { Text = esp, FontSize = 11, Foreground = Pinceis.Texto2, HorizontalAlignment = HorizontalAlignment.Right });
            sp.Children.Add(top);

            Grid track = new Grid { Height = 4, Margin = new Thickness(0, 5, 0, 0) };
            track.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = Pinceis.Ca(0x1F, 0xFF, 0xFF, 0xFF) });
            Grid barGrid = new Grid();
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.02, frac), GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, 1.0 - frac), GridUnitType.Star) });
            Border fill = new Border { CornerRadius = new CornerRadius(2), Background = cor };
            Grid.SetColumn(fill, 0);
            barGrid.Children.Add(fill);
            track.Children.Add(barGrid);
            sp.Children.Add(track);
            return sp;
        }

        // ================================================================ apps (lista por PC)
        void PrepararApps()
        {
            const string ESS = "ESSENCIAIS — MANTIDOS POR PADRÃO";
            const string LIMP = "LIMPEZA — REMOVIDOS POR PADRÃO";
            const string PARC = "APPS DE PARCEIROS (vêm no Windows)";
            Cat(ESS, false, "Fotos", "Windows.Photos", "Visualizador de fotos e imagens do Windows.");
            Cat(ESS, false, "Calculadora", "WindowsCalculator", "A calculadora do Windows.");
            Cat(ESS, false, "Bloco de Notas", "WindowsNotepad", "Editor de texto simples.");
            Cat(ESS, false, "Ferramenta de Captura", "ScreenSketch", "Print de tela e recorte (Win+Shift+S).");
            Cat(ESS, false, "Media Player", "ZuneMusic", "Tocador de música e vídeo do Windows.");
            Cat(ESS, false, "Xbox", "GamingApp", "App do Xbox e Game Pass.");
            Cat(ESS, false, "Game Bar", "XboxGamingOverlay", "Barra de jogos (Win+G) e gravação Win+Alt+R.");
            Cat(ESS, false, "Novo Outlook", "OutlookForWindows", "O novo app de e-mail da Microsoft.");

            Cat(LIMP, true, "Paint", "Paint", "O Paint do Windows.");
            Cat(LIMP, true, "Filmes e TV", "ZuneVideo", "Loja e player de filmes da Microsoft.");
            Cat(LIMP, true, "Câmera", "WindowsCamera", "App de câmera do Windows.");
            Cat(LIMP, true, "Notas Autoadesivas", "MicrosoftStickyNotes", "Post-its na área de trabalho.");
            Cat(LIMP, true, "Terminal", "WindowsTerminal", "Terminal do Windows (PowerShell/CMD).");
            Cat(LIMP, true, "Clipchamp", "Clipchamp", "Editor de vídeo da Microsoft.");
            Cat(LIMP, true, "Notícias", "BingNews", "Notícias do Bing.");
            Cat(LIMP, true, "Clima", "BingWeather", "Previsão do tempo do Bing.");
            Cat(LIMP, true, "Finanças (Bing)", "Microsoft.BingFinance", "Notícias financeiras do Bing.");
            Cat(LIMP, true, "Esportes (Bing)", "Microsoft.BingSports", "Notícias esportivas do Bing.");
            Cat(LIMP, true, "Busca Bing", "Microsoft.BingSearch", "App de pesquisa do Bing.");
            Cat(LIMP, true, "Mapas", "WindowsMaps", "Mapas do Windows.");
            Cat(LIMP, true, "Solitaire", "SolitaireCollection", "Coleção de jogos de cartas com anúncios.");
            Cat(LIMP, true, "Gravador de Som", "WindowsSoundRecorder", "Gravador de voz.");
            Cat(LIMP, true, "Alarmes e Relógio", "WindowsAlarms", "Alarmes, timer e cronômetro.");
            Cat(LIMP, true, "Obter Ajuda", "GetHelp", "Assistente de suporte da Microsoft.");
            Cat(LIMP, true, "Dicas", "Getstarted", "Dicas e primeiros passos do Windows.");
            Cat(LIMP, true, "Hub de Comentários", "WindowsFeedbackHub", "Envio de feedback à Microsoft.");
            Cat(LIMP, true, "Vincular ao Celular", "YourPhone", "Conecta o PC ao celular.");
            Cat(LIMP, true, "Experiência entre Dispositivos", "CrossDevice", "Continuar tarefas entre aparelhos.");
            Cat(LIMP, true, "Microsoft Teams (pessoal)", "MSTeams", "Chat pessoal do Teams.");
            Cat(LIMP, true, "Microsoft Teams (clássico)", "MicrosoftTeams", "Versão antiga do Teams pré-instalada.");
            Cat(LIMP, true, "Pessoas", "People", "Agenda de contatos antiga.");
            Cat(LIMP, true, "Assistência Rápida", "QuickAssist", "Acesso remoto de suporte.");
            Cat(LIMP, true, "Power Automate", "PowerAutomate", "Automação de tarefas.");
            Cat(LIMP, true, "Dev Home", "DevHome", "Painel para desenvolvedores.");
            Cat(LIMP, true, "Copilot", "Copilot", "App do Copilot (IA).");
            Cat(LIMP, true, "Microsoft 365 (Office)", "MicrosoftOfficeHub", "Atalho/hub do Office.");
            Cat(LIMP, true, "To Do", "Todos", "Lista de tarefas Microsoft To Do.");
            Cat(LIMP, true, "Skype", "SkypeApp", "Skype pré-instalado.");
            Cat(LIMP, true, "Family Safety", "MicrosoftCorporationII.MicrosoftFamily", "Controle parental da Microsoft.");
            Cat(LIMP, true, "Start Experiences", "Microsoft.StartExperiencesApp", "Feed e recomendações do Menu Iniciar.");
            Cat(LIMP, true, "Realidade Mista", "Microsoft.MixedReality.Portal", "Portal legado de realidade mista.");
            Cat(LIMP, true, "Visualizador 3D", "Microsoft.Microsoft3DViewer", "Visualizador legado de modelos 3D.");
            Cat(LIMP, true, "Carteira", "Microsoft.Wallet", "Carteira digital legada do Windows.");
            Cat(LIMP, true, "Email e Calendário (legado)", "Microsoft.WindowsCommunicationsApps", "App antigo de e-mail e calendário.");
            Cat(LIMP, true, "Whiteboard", "Microsoft.Whiteboard", "Quadro branco colaborativo.");
            Cat(LIMP, true, "Journal", "Microsoft.MicrosoftJournal", "Caderno digital da Microsoft.");
            Cat(LIMP, true, "Cortana (residual)", "Microsoft.549981C3F5F10", "Sobra da Cortana em PCs atualizados.");
            Cat(LIMP, true, "OneNote (Windows 10)", "Microsoft.Office.OneNote", "Versão Store antiga do OneNote.");
            Cat(LIMP, true, "Mensagens (legado)", "Microsoft.Messaging", "App legado de mensagens.");

            Cat(PARC, true, "Spotify", "Spotify", "Atalho promocional que vem no Windows.");
            Cat(PARC, true, "LinkedIn", "LinkedIn", "Atalho promocional que vem no Windows.");
            Cat(PARC, true, "Prime Video", "PrimeVideo", "Atalho promocional que vem no Windows.");
            Cat(PARC, true, "Disney+", "Disney", "Atalho promocional que vem no Windows.");
            Cat(PARC, true, "Netflix", "Netflix", "Atalho promocional que vem no Windows.");
            Cat(PARC, true, "TikTok", "BytedancePte.Ltd.TikTok", "Atalho promocional que vem em imagens OEM.");
            Cat(PARC, true, "Instagram", "Facebook.Instagram", "Atalho promocional que vem em imagens OEM.");
            Cat(PARC, true, "Facebook", "Facebook.Facebook", "Atalho promocional que vem em imagens OEM.");
            Cat(PARC, true, "Candy Crush", "king.com.CandyCrush", "Jogo promocional pré-instalado.");
            Cat(PARC, true, "Bubble Witch", "king.com.BubbleWitch", "Jogo promocional pré-instalado.");

            CarregarApps();   // aplica a seleção salva deste PC, se houver

            _viewApps = new System.Windows.Data.ListCollectionView(_apps);
            _viewApps.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription("Grupo"));
            _viewApps.Filter = FiltrarApp;
            _listaApps.ItemsSource = _viewApps;
            foreach (ItemApp a in _apps) a.PropertyChanged += delegate { AtualizarContagemApps(); };
            AtualizarContagemApps();
        }

        static string SemAcentos(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string d = s.Normalize(NormalizationForm.FormD);
            StringBuilder b = new StringBuilder(d.Length);
            foreach (char c in d)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    b.Append(c);
            return b.ToString().ToLowerInvariant();
        }

        bool FiltrarApp(object obj)
        {
            if (_filtroAppsNorm.Length == 0) return true;
            ItemApp a = obj as ItemApp;
            if (a == null) return false;
            return SemAcentos(a.Nome).Contains(_filtroAppsNorm)
                || SemAcentos(a.Token).Contains(_filtroAppsNorm)
                || SemAcentos(a.Descricao).Contains(_filtroAppsNorm);
        }

        void AtualizarFiltroApps()
        {
            string txt = _buscaApps != null ? _buscaApps.Text.Trim() : "";
            _filtroAppsNorm = SemAcentos(txt);
            if (_placeholderBuscaApps != null)
                _placeholderBuscaApps.Visibility = txt.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_botaoLimparBuscaApps != null)
                _botaoLimparBuscaApps.Visibility = txt.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (_viewApps != null) _viewApps.Refresh();
            AtualizarContagemApps();
        }

        void Cat(string grupo, bool remover, string nome, string token, string desc)
        {
            _apps.Add(new ItemApp { Grupo = grupo, PadraoRemover = remover, Remover = remover, Nome = nome, Token = token, Descricao = desc });
        }

        int ContarRemover() { int n = 0; foreach (ItemApp a in _apps) if (a.Remover) n++; return n; }

        void AtualizarContagemApps()
        {
            int rem = ContarRemover();
            if (_contagemApps != null)
            {
                string baseTxt = rem + " de " + _apps.Count + " marcados";
                if (_filtroAppsNorm.Length > 0 && _viewApps != null)
                    baseTxt += " · " + _viewApps.Count + " visíveis";
                _contagemApps.Text = baseTxt;
            }
            AtualizarResumoApps();
        }

        void AtualizarResumoApps()
        {
            List<string> nomes = new List<string>();
            foreach (ItemApp a in _apps) if (a.Remover) nomes.Add(a.Nome);
            int rem = nomes.Count;
            if (_badgeQtdApps != null)
                _badgeQtdApps.Text = rem.ToString(CultureInfo.InvariantCulture);
            if (_tituloPreviaApps != null)
            {
                _tituloPreviaApps.Text = rem == 0
                    ? (_idioma == "en" ? "No apps will be removed" : (_idioma == "es" ? "No se quitará ninguna app" : "Nenhum app será removido"))
                    : (_idioma == "en" ? ("Apps to remove (" + rem + ")") : (_idioma == "es" ? ("Apps que se quitarán (" + rem + ")") : ("Apps que vão sair (" + rem + ")")));
            }
            if (_listaPreviaApps != null)
            {
                _listaPreviaApps.Text = rem == 0
                    ? (_idioma == "en" ? "Click the button below to select built-in Windows apps to keep or remove."
                        : (_idioma == "es" ? "Pulsa el botón de abajo para elegir qué apps de Windows mantener o quitar."
                        : "Clique no botão abaixo para escolher quais aplicativos do Windows manter ou remover."))
                    : string.Join(", ", nomes.ToArray());
            }
        }

        void MarcarApps(bool v)
        {
            if (_filtroAppsNorm.Length > 0 && _viewApps != null)
                foreach (ItemApp a in _viewApps) a.Remover = v;
            else
                foreach (ItemApp a in _apps) a.Remover = v;
            AtualizarContagemApps();
        }
        void MarcarPadraoApps() { foreach (ItemApp a in _apps) a.Remover = a.PadraoRemover; AtualizarContagemApps(); }

        void SetAppsBotoesEnabled(bool v)
        {
            _botaoRemoverApps.IsEnabled = _botaoMarcarApps.IsEnabled =
                _botaoLimparApps.IsEnabled = _botaoPadraoApps.IsEnabled = v;
            if (_listaApps != null) _listaApps.IsEnabled = v;
            if (_buscaApps != null) _buscaApps.IsEnabled = v;
            if (_botaoLimparBuscaApps != null) _botaoLimparBuscaApps.IsEnabled = v;
        }

        // Limpeza avulsa: remove AGORA só os apps marcados, sem rodar a otimização completa.
        // Independente como os controles (Update/Defender/Edge). Apps voltam pela Microsoft Store.
        void RemoverAppsAgora()
        {
            if (_acaoRodando) { MostrarAviso("", Pinceis.Ambar, "Espere a ação anterior terminar."); return; }
            int n = ContarRemover();
            if (n == 0) { MostrarAviso("", Pinceis.Ambar, "Marque ao menos um app para remover."); return; }
            string corpo = "Vou remover agora " + Plural(n, "app marcado", "apps marcados") +
                ", sem rodar a otimização completa. Eles voltam pela Microsoft Store se você precisar. " +
                "Os apps que você instalou e o núcleo do Windows nunca são tocados.";
            AbrirModal(new Modal
            {
                Icone = "", Cor = DegradeAmbar, Titulo = "Remover os apps marcados agora?",
                Texto = corpo, Primario = "Remover agora", Secundario = "Cancelar",
                Deslizar = true, TextoDeslize = "Deslize para remover " + Plural(n, "app", "apps"),
                AoPrimario = delegate { string caminho = EscreverConfig(); RodarLimparApps(caminho, n); },
                AoSecundario = delegate { }
            });
        }

        void RodarLimparApps(string caminho, int n)
        {
            string rotulo = "Removendo " + Plural(n, "app", "apps");
            if (_simular)
            {
                MostrarAviso("", R("Laranja"), "Simulação: " + rotulo.ToLower(PtBr) + " (nada foi alterado).");
                return;
            }
            _acaoRodando = true;
            SetAppsBotoesEnabled(false);
            if (_textoRemoverApps != null) _textoRemoverApps.Text = "Removendo…";
            MostrarAviso("", R("Acento"), rotulo + "…");
            string caminhoF = caminho;
            ThreadPool.QueueUserWorkItem(delegate
            {
                int cod = -1;
                try { cod = SaidaCodigo("-Acao LimparApps -Config \"" + caminhoF + "\" -SemPausa"); }
                finally
                {
                    bool bom = cod == 0;
                    UI(delegate
                    {
                        _acaoRodando = false;
                        if (_textoRemoverApps != null)
                        {
                            _textoRemoverApps.Text = bom ? "✓ Removidos" : "Remover agora";
                            if (bom) Depois(2.5, delegate { if (!_acaoRodando && _textoRemoverApps != null) _textoRemoverApps.Text = "Remover agora"; });
                        }
                        SetAppsBotoesEnabled(true);
                        if (bom) MostrarAviso("", Pinceis.Verde, "Apps removidos. Voltam pela Microsoft Store se precisar.");
                        else MostrarAviso("", Pinceis.Ambar, "Não consegui remover tudo. Veja a pasta de logs.");
                    });
                }
            });
        }

        static string CaminhoConfig()
        {
            string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OtimizadorWin11App");
            Directory.CreateDirectory(dir);
            return System.IO.Path.Combine(dir, "apps.json");
        }

        string EscreverConfig() { SalvarApps(); return CaminhoConfig(); }

        // grava { "Apps": [tokens] } (UTF-8 sem BOM; o script le com ConvertFrom-Json)
        void SalvarApps()
        {
            StringBuilder b = new StringBuilder();
            b.Append("{\"Apps\":[");
            bool primeiro = true;
            foreach (ItemApp a in _apps)
                if (a.Remover) { if (!primeiro) b.Append(','); b.Append('"').Append(a.Token).Append('"'); primeiro = false; }
            b.Append("]}");
            try { File.WriteAllText(CaminhoConfig(), b.ToString(), new UTF8Encoding(false)); } catch { }
        }

        void CarregarApps()
        {
            try
            {
                string f = CaminhoConfig();
                if (!File.Exists(f)) return;
                string txt = File.ReadAllText(f);
                int i = txt.IndexOf('['), j = txt.LastIndexOf(']');
                if (i < 0 || j < i) return;
                HashSet<string> sel = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Match m in Regex.Matches(txt.Substring(i, j - i), "\"([^\"]+)\"")) sel.Add(m.Groups[1].Value);
                _ajustandoControles = true;
                foreach (ItemApp a in _apps) a.Remover = sel.Contains(a.Token);
                _ajustandoControles = false;
            }
            catch { }
        }

        // ================================================================ paginas cheias (controles e apps)
        void AbrirApps()
        {
            if (_appsAberto || _naAbertura || _modalAberto || _rodando || _acaoRodando || _viveRodando) return;
            bool veioExec = _paginaExec.Visibility == Visibility.Visible;
            Grid origem = veioExec ? _paginaExec : PaginaAtual();
            ZerarPaginasSecundarias();
            _appsVeioExec = veioExec;
            _appsAberto = true;
            AtualizarSidebarAtiva("apps");
            IrPara(origem, _paginaApps, new FrameworkElement[] { _cabecalhoApps, _cartaoAppsLista, _rodapeApps });
        }
        void FecharApps()
        {
            if (!_appsAberto || _acaoRodando) return;
            _appsAberto = false;
            SalvarApps();
            AtualizarResumoApps();
            if (_appsVeioExec)
            {
                _appsVeioExec = false;
                _appsRevisados = true;
                AtualizarTagPassoPrevia();
                AtualizarSidebarAtiva("otimizar");
                IrPara(_paginaApps, _paginaExec, new FrameworkElement[] { _cartaoProgresso, _cartaoRegistro });
                Depois(0.38, delegate
                {
                    if (_barraAcoesPrevia.Visibility == Visibility.Visible)
                        IniciarPulsoBotao(_escalaBotaoOtimizar, _botaoOtimizarAgora);
                });
            }
            else
            {
                AtualizarSidebarAtiva("inicio");
                IrPara(_paginaApps, _paginaInicio, FilhosInicio());
            }
        }

        void AbrirControles()
        {
            if (_controlesAberto || _naAbertura || _modalAberto || _rodando || _acaoRodando || _viveRodando || _paginaExec.Visibility == Visibility.Visible) return;
            Grid origem = PaginaAtual();
            ZerarPaginasSecundarias();
            _controlesAberto = true;
            AtualizarSidebarAtiva("controles");
            _modoTeste = false;                      // cada abertura começa agindo de verdade
            _ajustandoControles = true;
            _chaveTeste.IsChecked = false;
            _ajustandoControles = false;
            IrPara(origem, _paginaControles, new FrameworkElement[] { _cabecalhoControles, _gridControles, _rodapeControles });
            if (_estadoCacheOk)
            {
                AplicarEstadoControles(_cacheUpdTravado, _cacheDefOff, _cacheEdgeInst);
                ThreadPool.QueueUserWorkItem(delegate { LerEstadoControlesSilencioso(); });
            }
            else
            {
                SetControlesEnabled(false);
                LerEstadoControles();
            }
        }
        void FecharControles()
        {
            if (!_controlesAberto || _acaoRodando) return;
            _controlesAberto = false;
            AtualizarSidebarAtiva("inicio");
            IrPara(_paginaControles, _paginaInicio, FilhosInicio());
        }

        void AbrirGaveta(Grid camada, Border fundo, Border gaveta, Button foco)
        {
            camada.Visibility = Visibility.Visible;
            TranslateTransform tt = gaveta.RenderTransform as TranslateTransform;
            double durF = Animar.Reduzir ? 0.1 : 0.24;
            double durG = Animar.Reduzir ? 0.1 : 0.2;
            fundo.BeginAnimation(UIElement.OpacityProperty, Animar.Para(1, durF, Animar.Chegada, 0));
            gaveta.BeginAnimation(UIElement.OpacityProperty, Animar.Para(1, durG, Animar.Chegada, 0));
            if (tt != null)
            {
                if (Animar.Reduzir) { tt.BeginAnimation(TranslateTransform.XProperty, null); tt.X = 0; }
                else tt.BeginAnimation(TranslateTransform.XProperty, Animar.De(40, 0, 0.34, Animar.Chegada, 0));
            }
            if (foco != null) foco.Focus();
        }

        void FecharGaveta(Grid camada, Border fundo, Border gaveta, Func<bool> aindaAberto)
        {
            TranslateTransform tt = gaveta.RenderTransform as TranslateTransform;
            double dur = Animar.Reduzir ? 0.08 : 0.18;
            DoubleAnimation f = Animar.Para(0, dur, Animar.Partida, 0);
            f.Completed += delegate { if (!aindaAberto()) camada.Visibility = Visibility.Collapsed; };
            fundo.BeginAnimation(UIElement.OpacityProperty, f);
            gaveta.BeginAnimation(UIElement.OpacityProperty, Animar.Para(0, dur, Animar.Partida, 0));
            if (tt != null && !Animar.Reduzir) tt.BeginAnimation(TranslateTransform.XProperty, Animar.Para(24, dur, Animar.Partida, 0));
        }

        // ================================================================ controles individuais
        // le o estado real (Update/Defender/Edge) rodando o script em -Acao Estado (so leitura)
        void LerEstadoControles()
        {
            if (_simular) { AplicarEstadoControles(false, false, true); return; }   // teste: nunca roda o script
            _estadoUpdate.Text = _estadoDefender.Text = _estadoEdge.Text = "Verificando…";
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool upd = false, def = false, edge = true, ok = false;
                try
                {
                    string saida = SaidaDe("-Acao Estado");
                    Match m = Regex.Match(saida ?? "", @"ESTADO\s+(\{.*\})");
                    if (m.Success)
                    {
                        string j = m.Groups[1].Value;
                        upd = Regex.IsMatch(j, "\"UpdateTravado\"\\s*:\\s*true", RegexOptions.IgnoreCase);
                        def = Regex.IsMatch(j, "\"DefenderOff\"\\s*:\\s*true", RegexOptions.IgnoreCase);
                        edge = !Regex.IsMatch(j, "\"EdgeInstalado\"\\s*:\\s*false", RegexOptions.IgnoreCase);
                        ok = true;
                    }
                }
                catch { }
                bool fu = upd, fd = def, fe = edge, fok = ok;
                UI(delegate { if (fok) AplicarEstadoControles(fu, fd, fe); else EstadoDesconhecido(); });
            });
        }

        void LerEstadoControlesSilencioso()
        {
            if (Interlocked.Exchange(ref _estadoLendo, 1) == 1) return;
            try
            {
                if (_simular)
                {
                    _cacheUpdTravado = false; _cacheDefOff = false; _cacheEdgeInst = true; _estadoCacheOk = true;
                    UI(delegate { AplicarChipsEstadoInicio(_cacheUpdTravado, _cacheDefOff); });
                    return;
                }
                string saida = SaidaDe("-Acao Estado");
                Match m = Regex.Match(saida ?? "", @"ESTADO\s+(\{.*\})");
                if (m.Success)
                {
                    string j = m.Groups[1].Value;
                    _cacheUpdTravado = Regex.IsMatch(j, "\"UpdateTravado\"\\s*:\\s*true", RegexOptions.IgnoreCase);
                    _cacheDefOff = Regex.IsMatch(j, "\"DefenderOff\"\\s*:\\s*true", RegexOptions.IgnoreCase);
                    _cacheEdgeInst = !Regex.IsMatch(j, "\"EdgeInstalado\"\\s*:\\s*false", RegexOptions.IgnoreCase);
                    _estadoCacheOk = true;
                    bool fu = _cacheUpdTravado, fd = _cacheDefOff, fe = _cacheEdgeInst;
                    UI(delegate
                    {
                        AplicarChipsEstadoInicio(fu, fd);
                        if (_controlesAberto) AplicarEstadoControles(fu, fd, fe);
                    });
                }
            }
            catch { }
            finally
            {
                Interlocked.Exchange(ref _estadoLendo, 0);
                try { if (_evEstadoBoot != null) _evEstadoBoot.Set(); } catch { }
            }
        }

        void AplicarChipsEstadoInicio(bool updTravado, bool defOff)
        {
            if (_txtChipDefender != null)
            {
                _txtChipDefender.Text = "Defender: " + (defOff ? "Desligado" : "Ativo");
                _txtChipDefender.Foreground = defOff ? Pinceis.Ambar : Pinceis.Verde;
            }
            if (_txtChipUpdate != null)
            {
                _txtChipUpdate.Text = "Update: " + (updTravado ? "Travado" : "Ativo");
                _txtChipUpdate.Foreground = updTravado ? Pinceis.Ambar : Pinceis.Verde;
            }
        }

        void AplicarEstadoControles(bool updTravado, bool defOff, bool edgeInst)
        {
            _cacheUpdTravado = updTravado; _cacheDefOff = defOff; _cacheEdgeInst = edgeInst; _estadoCacheOk = true;
            AplicarChipsEstadoInicio(updTravado, defOff);
            SetControlesEnabled(true);
            _ajustandoControles = true;
            _chaveUpdate.IsChecked = updTravado;
            _chaveDefender.IsChecked = defOff;
            _chaveEdge.IsChecked = !edgeInst;    // chave ligada = Edge desinstalado
            _ajustandoControles = false;
            PintarEstado(_pontoUpdate, _estadoUpdate, updTravado, updTravado ? "Travado" : "Ativo (padrão do Windows)");
            PintarEstado(_pontoDefender, _estadoDefender, defOff, defOff ? "Desligado" : "Ativo (protegendo o PC)");
            PintarEstado(_pontoEdge, _estadoEdge, !edgeInst, edgeInst ? "Instalado" : "Desinstalado");
        }

        void EstadoDesconhecido()
        {
            SetControlesEnabled(true);
            foreach (TextBlock t in new[] { _estadoUpdate, _estadoDefender, _estadoEdge }) { t.Text = "Não consegui ler o estado agora"; t.Foreground = Pinceis.Ambar; }
            foreach (Ellipse e in new[] { _pontoUpdate, _pontoDefender, _pontoEdge }) e.Fill = Pinceis.Ambar;
        }

        // ativo = estado modificado (travado/desligado/desinstalado): ambar; padrao do Windows: verde
        void PintarEstado(Ellipse ponto, TextBlock txt, bool ativo, string texto)
        {
            ponto.Fill = ativo ? Pinceis.Ambar : Pinceis.Verde;
            txt.Foreground = Pinceis.Texto2;
            txt.Text = texto;
        }

        void SetControlesEnabled(bool v)
        {
            _chaveUpdate.IsEnabled = _chaveDefender.IsEnabled = _chaveEdge.IsEnabled = v;
            if (_botaoRepararRede != null) _botaoRepararRede.IsEnabled = v;
        }

        void AoClicarRepararRede()
        {
            if (_acaoRodando) { MostrarAviso("", Pinceis.Ambar, "Espere a ação anterior terminar."); return; }
            string explicacao = "Remove sobras de otimizadores (StopThrottling, SizReqBuf, IRPStackSize), limpa rotas, reseta Winsock e pilha TCP/IP, e renova IP/DNS.\n\nAs regras do Firewall e seu IP fixo/DNS NÃO são apagados.";
            if (_modoTeste)
            {
                _acaoRodando = true;
                SetControlesEnabled(false);
                _estadoRede.Text = "Testando…";
                _pontoRede.Fill = Pinceis.Ambar;
                MostrarAviso("", R("Laranja"), "Modo de teste: conferindo o reparo de rede…");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string saida = SaidaDe("-Modo Mostrar -Acao RepararRede");
                    int n = 0;
                    if (saida != null) foreach (Match mm in Regex.Matches(saida, @"\[MOSTRAR\]")) n++;
                    bool rodou = saida != null;
                    int nF = n;
                    UI(delegate
                    {
                        _acaoRodando = false;
                        SetControlesEnabled(true);
                        _estadoRede.Text = "Pronto para usar";
                        _pontoRede.Fill = Pinceis.Verde;
                        string corpo = explicacao + "\n\n";
                        if (!rodou) corpo += "Não consegui rodar a prévia agora — nada foi alterado.";
                        else corpo += "Prévia do teste: " + nF + " etapa(s) de rede seriam executadas. Nada foi mexido no PC.";
                        AbrirModal(new Modal { Icone = "\uE839", Cor = R("Laranja"), Titulo = "Modo de teste · Rede", Texto = corpo, Primario = "Entendi" });
                    });
                });
                return;
            }
            AbrirModal(new Modal
            {
                Icone = "\uE839", Cor = DegradeAmbar, Titulo = "Executar reparo profundo de rede?",
                Texto = explicacao + "\n\nA conexão cai por alguns segundos e será necessário reiniciar o PC depois.",
                Primario = "Reparar agora", Secundario = "Cancelar",
                Deslizar = true, TextoDeslize = "Deslize para reparar a rede",
                AoPrimario = delegate { RodarRepararRede(); },
                AoSecundario = delegate { }
            });
        }

        void RodarRepararRede()
        {
            if (_simular)
            {
                _estadoRede.Text = "Simulando…";
                _pontoRede.Fill = Pinceis.Ambar;
                MostrarAviso("", R("Laranja"), "Simulação: reparo profundo de rede (nada foi alterado).");
                Depois(0.6, delegate { _estadoRede.Text = "Pronto para usar"; _pontoRede.Fill = Pinceis.Verde; });
                return;
            }
            _acaoRodando = true;
            SetControlesEnabled(false);
            _estadoRede.Text = "Reparando…";
            _pontoRede.Fill = Pinceis.Ambar;
            MostrarAviso("", R("Acento"), "Reparando rede…");
            ThreadPool.QueueUserWorkItem(delegate
            {
                int cod = -1;
                try { cod = SaidaCodigo("-Acao RepararRede -SemPausa"); }
                finally
                {
                    bool bom = cod == 0;
                    UI(delegate
                    {
                        _acaoRodando = false;
                        SetControlesEnabled(true);
                        if (bom)
                        {
                            _estadoRede.Text = "Concluído — reinicie o PC";
                            _pontoRede.Fill = Pinceis.Verde;
                            _botaoRepararRede.Content = "✓ Pronto";
                            Depois(2.5, delegate { if (!_acaoRodando && _botaoRepararRede != null) _botaoRepararRede.Content = "Reparar"; });
                            MostrarAviso("", Pinceis.Verde, "Reparo de rede concluído. Reinicie o PC para finalizar.");
                        }
                        else
                        {
                            _estadoRede.Text = "Falha — veja os logs";
                            _pontoRede.Fill = Pinceis.Ambar;
                            MostrarAviso("", Pinceis.Ambar, "Não consegui concluir o reparo de rede.");
                        }
                    });
                }
            });
        }

        void ReverterChave(ToggleButton chave, bool para)
        {
            _ajustandoControles = true;
            chave.IsChecked = para;
            _ajustandoControles = false;
        }

        // a chave virou: pergunta antes e, no sim, roda a acao; no nao, volta a chave
        void AoVirarControle(string qual, ToggleButton chave)
        {
            if (_ajustandoControles) return;
            bool ligar = chave.IsChecked == true;   // ligar = aplicar o estado mais agressivo
            if (_acaoRodando) { ReverterChave(chave, !ligar); MostrarAviso("", Pinceis.Ambar, "Espere a ação anterior terminar."); return; }

            string acao, titulo, texto, prim;
            Brush cor;
            switch (qual)
            {
                case "Update":
                    acao = ligar ? "TravarUpdate" : "DestravarUpdate";
                    titulo = ligar ? "Travar o Windows Update?" : "Destravar o Windows Update?";
                    texto = ligar ? "O Windows para de baixar e instalar atualizações sozinho, até você destravar aqui. É independente do Otimizar e do Desfazer."
                                  : "O Windows Update volta ao padrão e pode baixar e instalar atualizações de novo.";
                    prim = ligar ? "Travar" : "Destravar"; cor = R("Acento"); break;
                case "Defender":
                    acao = ligar ? "DesativarDefender" : "AtivarDefender";
                    titulo = ligar ? "Desligar o Windows Defender?" : "Religar o Windows Defender?";
                    texto = ligar ? "Seu PC fica sem antivírus até você religar aqui. Faça isto só se tiver outra proteção. Usa o defendnot, baixado do GitHub."
                                  : "Remove o defendnot e liga o Defender de novo, voltando à proteção padrão do Windows.";
                    prim = ligar ? "Desligar mesmo assim" : "Religar"; cor = ligar ? DegradeAmbar : DegradeVerde; break;
                default:
                    acao = ligar ? "RemoverEdge" : "InstalarEdge";
                    titulo = ligar ? "Desinstalar o Microsoft Edge?" : "Instalar o Edge de novo?";
                    texto = ligar ? "Remove o Edge do Windows. Dá para instalar de novo por aqui quando quiser."
                                  : "Baixa e instala o Edge de novo (winget ou instalador oficial da Microsoft). Precisa de internet.";
                    prim = ligar ? "Desinstalar" : "Instalar"; cor = R("Acento"); break;
            }
            string acaoF = acao; ToggleButton chaveF = chave; bool ligarF = ligar;
            if (_modoTeste && !_simular) { PreverControle(acaoF, chaveF, ligarF, texto); return; }
            AbrirModal(new Modal
            {
                Icone = "", Cor = cor, Titulo = titulo, Texto = texto,
                Primario = prim, Secundario = "Cancelar",
                AoPrimario = delegate { RodarAcaoControle(acaoF, chaveF, ligarF); },
                AoSecundario = delegate { ReverterChave(chaveF, !ligarF); }
            });
        }

        // liga/desliga o modo de teste: com ele ligado, os controles só mostram o que fariam
        void AoVirarTeste()
        {
            if (_ajustandoControles) return;
            _modoTeste = _chaveTeste.IsChecked == true;
            if (_modoTeste) MostrarAviso("", Pinceis.Verde, "Modo de teste ligado — nada no PC será alterado.");
            else MostrarAviso("", Pinceis.Ambar, "Modo de teste desligado — os controles passam a agir de verdade.");
        }

        void MarcarControleStatus(string acao, string texto, Brush cor)
        {
            if (acao.Contains("Update")) { _estadoUpdate.Text = texto; _pontoUpdate.Fill = cor; }
            else if (acao.Contains("Defender")) { _estadoDefender.Text = texto; _pontoDefender.Fill = cor; }
            else if (acao.Contains("Edge")) { _estadoEdge.Text = texto; _pontoEdge.Fill = cor; }
        }

        // modo de teste: roda o script só em prévia (-Modo Mostrar), conta o que faria e não mexe em nada
        void PreverControle(string acao, ToggleButton chave, bool ligar, string explicacao)
        {
            ReverterChave(chave, !ligar);          // teste não altera nada: a chave volta
            _acaoRodando = true;
            SetControlesEnabled(false);
            MarcarControleStatus(acao, "Testando…", Pinceis.Ambar);
            MostrarAviso("", R("Laranja"), "Modo de teste: conferindo o que faria…");
            string acaoF = acao, expF = explicacao;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string saida = SaidaDe("-Modo Mostrar -Acao " + acaoF);
                int n = 0;
                if (saida != null) foreach (Match mm in Regex.Matches(saida, @"\[MOSTRAR\]")) n++;
                bool rodou = saida != null;
                int nF = n;
                UI(delegate
                {
                    _acaoRodando = false;
                    SetControlesEnabled(true);
                    LerEstadoControles();
                    string corpo = expF + "\n\n";
                    if (!rodou) corpo += "Não consegui rodar a prévia agora — mas nada foi alterado no PC.";
                    else if (nF > 0) corpo += "Prévia do teste: " + nF + (nF == 1 ? " mudança seria feita no PC." : " mudanças seriam feitas no PC.") + " Como é teste, nada foi mexido.";
                    else corpo += "Prévia do teste: nada precisaria mudar agora. Nada foi mexido no PC.";
                    AbrirModal(new Modal
                    {
                        Icone = "", Cor = R("Laranja"),
                        Titulo = "Modo de teste", Texto = corpo,
                        Primario = "Entendi", Secundario = ""
                    });
                });
            });
        }

        void RodarAcaoControle(string acao, ToggleButton chave, bool ligar)
        {
            string rotulo = RotuloAcao(acao);
            if (_simular)
            {
                MarcarControleStatus(acao, "Simulando…", Pinceis.Ambar);
                MostrarAviso("", R("Laranja"), "Simulação: " + rotulo.ToLower(PtBr) + " (nada foi alterado).");
                Depois(0.25, LerEstadoControles);
                return;
            }
            _acaoRodando = true;
            SetControlesEnabled(false);
            MarcarControleStatus(acao, "Aplicando…", Pinceis.Ambar);
            MostrarAviso("", R("Acento"), rotulo + "…");
            string acaoF = acao;
            ThreadPool.QueueUserWorkItem(delegate
            {
                int cod = SaidaCodigo("-Acao " + acaoF + " -SemPausa -ConfirmarDownload");
                bool bom = cod == 0;
                UI(delegate
                {
                    _acaoRodando = false;
                    if (bom) MostrarAviso("", Pinceis.Verde, rotulo + " — pronto. Reinicie o PC para concluir.");
                    else MostrarAviso("", Pinceis.Ambar, rotulo + ": algo não deu certo. Veja a Segurança do Windows.");
                    LerEstadoControles();   // reconfirma e corrige a chave pelo estado real
                });
            });
        }

        static string RotuloAcao(string a)
        {
            switch (a)
            {
                case "TravarUpdate": return "Travando o Windows Update";
                case "DestravarUpdate": return "Destravando o Windows Update";
                case "DesativarDefender": return "Desligando o Defender";
                case "AtivarDefender": return "Religando o Defender";
                case "RemoverEdge": return "Desinstalando o Edge";
                case "InstalarEdge": return "Instalando o Edge";
                default: return "Aplicando";
            }
        }

        // roda o script e devolve a saida inteira (para -Acao Estado / -Modo Mostrar)
        static string SaidaDe(string args)
        {
            return SaidaDe(args, 30000);
        }
        static string SaidaDe(string args, int timeoutMs)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe",
                    "-NoProfile -ExecutionPolicy Bypass -File \"" + Recursos.CaminhoScript + "\" " + args);
                psi.UseShellExecute = false; psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                using (Process p = Process.Start(psi))
                {
                    StringBuilder sb = new StringBuilder();
                    p.OutputDataReceived += delegate (object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) lock (sb) sb.AppendLine(e.Data);
                    };
                    p.ErrorDataReceived += delegate { };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        return null;
                    }
                    p.WaitForExit(); // garante descarga dos buffers assincronos
                    lock (sb) return sb.ToString();
                }
            }
            catch { return null; }
        }

        // roda o script e devolve so o codigo de saida (para as acoes)
        static int SaidaCodigo(string args)
        {
            return SaidaCodigo(args, 180000);
        }
        static int SaidaCodigo(string args, int timeoutMs)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe",
                    "-NoProfile -ExecutionPolicy Bypass -File \"" + Recursos.CaminhoScript + "\" " + args);
                psi.UseShellExecute = false; psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    p.OutputDataReceived += delegate { };
                    p.ErrorDataReceived += delegate { };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        return -1;
                    }
                    p.WaitForExit();
                    return p.ExitCode;
                }
            }
            catch { return -1; }
        }

        // ================================================================ janela de aviso
        void AbrirModal(Modal m)
        {
            if (_painelAberto) FecharPainel();
            _modalAtual = m;
            _modalCirculo.Fill = m.Cor;
            _modalBrilho.Fill = m.Cor;
            if (m.Visto)
            {
                _modalIcone.Visibility = Visibility.Collapsed;
                _modalVisto.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
                _modalVisto.StrokeDashOffset = 9;
                _modalVisto.Visibility = Visibility.Visible;
            }
            else
            {
                _modalVisto.Visibility = Visibility.Collapsed;
                _modalIcone.Text = m.Icone;
                _modalIcone.Visibility = Visibility.Visible;
            }
            _modalTitulo.Text = m.Titulo;
            _modalTexto.Text = m.Texto;
            _modalResumo.Children.Clear();
            if (m.Resumo != null && m.Resumo.Count > 0)
            {
                foreach (Chip c in m.Resumo) _modalResumo.Children.Add(CriarChip(c, new Thickness(3, 0, 3, 6), Pinceis.Texto3));
                _modalResumo.Visibility = Visibility.Visible;
            }
            else _modalResumo.Visibility = Visibility.Collapsed;
            _modalPrimario.Content = m.Primario;
            _modalSecundario.Content = m.Secundario;
            _modalSecundario.Visibility = string.IsNullOrEmpty(m.Secundario) ? Visibility.Collapsed : Visibility.Visible;
            if (m.Deslizar)
            {
                _modalPrimario.Visibility = Visibility.Collapsed;
                _modalDeslizeHost.Visibility = Visibility.Visible;
                _deslize.Configurar(m.TextoDeslize, delegate { Modal mm = _modalAtual; FecharModal(mm != null ? mm.AoPrimario : null); });
            }
            else
            {
                _modalDeslizeHost.Visibility = Visibility.Collapsed;
                _modalPrimario.Visibility = Visibility.Visible;
            }
            if (m.Deslizar) _modalSecundario.Margin = new Thickness(0);
            else _modalSecundario.Margin = new Thickness(0, 0, 12, 0);

            bool jaAberto = _modalAberto;
            _modalAberto = true;
            if (!jaAberto || _camadaModal.Visibility != Visibility.Visible)
                Animar.AbrirModal(_camadaModal, _cartaoModal, m.Visto ? _modalVisto : null);
            else if (m.Visto)
                _modalVisto.BeginAnimation(Shape.StrokeDashOffsetProperty, Animar.De(9, 0, Animar.Reduzir ? 0.01 : 0.5, Animar.Enfase, 0.1));
            Janela.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate
            {
                if (m.Deslizar) { if (_modalSecundario.Visibility == Visibility.Visible) _modalSecundario.Focus(); }
                else _modalPrimario.Focus();
            }));
        }

        void FecharModal(Action depois)
        {
            if (!_modalAberto) return;
            _modalAberto = false;
            Animar.FecharModal(_camadaModal, _cartaoModal, delegate
            {
                if (_modalAberto) _camadaModal.Visibility = Visibility.Visible;   // outro aviso abriu no meio
                if (depois != null) depois();
            });
        }

        // fechar durante a execucao: so esconde a janela, o script termina sozinho
        void PedirParaFechar()
        {
            if (!_rodando) { Janela.Close(); return; }
            string oque = _modo == "Mostrar" ? "a prévia" : (_modo == "Desfazer" ? "o desfazer" : "a otimização");
            AbrirModal(new Modal
            {
                Icone = "\uE916", Cor = DegradeAmbar, Titulo = "Ainda estou trabalhando",
                Texto = "Se fechar agora, a janela some, mas " + oque + " termina em segundo plano e o Otimizador fecha sozinho no fim." +
                        (_modo == "Mostrar" ? "" : " Não desligue o PC até lá."),
                Primario = "Continuar vendo", Secundario = "Fechar a janela",
                AoSecundario = delegate
                {
                    if (!_rodando) { Janela.Close(); return; }
                    _fecharNoFim = true;
                    Janela.Hide();
                }
            });
        }

        void AoFechar(object s, CancelEventArgs e)
        {
            if (!_rodando) return;
            e.Cancel = true;
            if (_fecharNoFim) Janela.Hide(); else PedirParaFechar();
        }

        void CarregarLogosEmbutidos()
        {
            try
            {
                Stream st = typeof(JanelaPrincipal).Assembly.GetManifestResourceStream("Logo.png");
                if (st == null) return;
                System.Windows.Media.Imaging.BitmapImage bmp = new System.Windows.Media.Imaging.BitmapImage();
                bmp.BeginInit();
                bmp.StreamSource = st;
                bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                Image img1 = Janela.FindName("LogoBarraImg") as Image;
                Image img2 = Janela.FindName("AberturaLogoImg") as Image;
                if (img1 != null) img1.Source = bmp;
                if (img2 != null) img2.Source = bmp;
            }
            catch { }
        }

        void AbrirBuscaGlobal()
        {
            if (_camadaBuscaGlobal == null || _buscaGlobalAberta || _naAbertura) return;
            _buscaGlobalAberta = true;
            if (_inputBuscaGlobal != null) _inputBuscaGlobal.Text = "";
            AtualizarResultadosBusca();
            SubjanelaVidro.Abrir(_fundoBuscaGlobal, _sheetBuscaGlobal);
            _camadaBuscaGlobal.Visibility = Visibility.Visible;
            Depois(0.08, delegate { if (_inputBuscaGlobal != null) _inputBuscaGlobal.Focus(); });
        }

        void FecharBuscaGlobal()
        {
            if (_camadaBuscaGlobal == null || !_buscaGlobalAberta) return;
            _buscaGlobalAberta = false;
            SubjanelaVidro.Fechar(_fundoBuscaGlobal, _sheetBuscaGlobal, delegate { _camadaBuscaGlobal.Visibility = Visibility.Collapsed; });
        }

        void AtualizarResultadosBusca()
        {
            if (_listaResultadosBusca == null) return;
            _listaResultadosBusca.Children.Clear();
            string q = (_inputBuscaGlobal != null ? _inputBuscaGlobal.Text : "").Trim().ToLowerInvariant();
            string[][] itens = new string[][] {
                new string[] { "Otimizar Windows", "Analisa o PC e mostra prévia antes de aplicar", "otimizar", "\uE945" },
                new string[] { "Funções Novas (Win 11)", "Flags e recursos extras com ViVeTool", "vive", "\uE771" },
                new string[] { "Controles Individuais", "Windows Update, Defender, Edge e Rede", "controles", "\uE713" },
                new string[] { "Apps", "Escolha quais apps remover do Windows", "apps", "\uECAA" },
                new string[] { "O que muda", "Lista das 14 etapas de otimização", "mudancas", "\uE8FD" },
                new string[] { "Diagnóstico", "Compara memória, disco e processos antes/depois", "diag", "\uE9D9" },
                new string[] { "Registro", "Abre a pasta de logs e alterações", "registro", "\uE81C" },
                new string[] { "Desfazer tudo", "Reverte cada ajuste ao valor anterior", "desfazer", "\uE7A7" }
            };
            for (int idx = 0; idx < itens.Length; idx++)
            {
                string[] it = itens[idx];
                if (q.Length > 0 && it[0].ToLowerInvariant().IndexOf(q) < 0 && it[1].ToLowerInvariant().IndexOf(q) < 0) continue;
                Border row = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 10, 12, 10), Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 2) };
                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(new TextBlock { Text = it[3], FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 15, Foreground = Pinceis.Texto, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
                StackPanel txt = new StackPanel();
                txt.Children.Add(new TextBlock { Text = it[0], FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Pinceis.Texto });
                txt.Children.Add(new TextBlock { Text = it[1], FontSize = 11.5, Foreground = Pinceis.Texto3 });
                sp.Children.Add(txt);
                row.Child = sp;
                string acao = it[2];
                row.MouseEnter += delegate { row.Background = Pinceis.Ca(0x16, 0xFF, 0xFF, 0xFF); };
                row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
                row.MouseLeftButtonUp += delegate
                {
                    FecharBuscaGlobal();
                    if (acao == "otimizar") { if (!_rodando && !_modalAberto) { _modo = "Mostrar"; Executar(); } }
                    else if (acao == "vive") AbrirViVe();
                    else if (acao == "controles") AbrirControles();
                    else if (acao == "apps") AbrirApps();
                    else if (acao == "mudancas") AbrirPainel();
                    else if (acao == "diag") MostrarDiagnostico();
                    else if (acao == "registro") AbrirPasta();
                    else if (acao == "desfazer" && _temLedger) { _modo = "Desfazer"; ConfirmarDesfazer(); }
                };
                _listaResultadosBusca.Children.Add(row);
            }
        }

        void AoTeclar(object s, KeyEventArgs e)
        {
            if (_naAbertura) { _pularAbertura = true; return; }
            if (_buscaGlobalAberta)
            {
                if (e.Key == Key.Escape) { FecharBuscaGlobal(); e.Handled = true; }
                return;
            }
            if (e.Key == Key.K && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && !_modalAberto)
            {
                AbrirBuscaGlobal();
                e.Handled = true;
                return;
            }
            if (_modalAberto)
            {
                if (e.Key == Key.Escape) { FecharModal(null); e.Handled = true; }
                else if (e.Key == Key.Enter && !(Keyboard.FocusedElement is ButtonBase) && (_modalAtual == null || !_modalAtual.Deslizar))
                {
                    Modal m = _modalAtual;
                    FecharModal(m != null ? m.AoPrimario : null);
                    e.Handled = true;
                }
                else if (e.Key == Key.F1) e.Handled = true;
                return;
            }
            if (_controlesAberto)
            {
                if (e.Key == Key.Escape) { FecharControles(); e.Handled = true; }
                return;
            }
            if (_appsAberto)
            {
                if (e.Key == Key.Escape) { FecharApps(); e.Handled = true; }
                return;
            }
            if (_viveAberto)
            {
                if (e.Key == Key.Escape) { FecharViVe(); e.Handled = true; }
                return;
            }
            if (_sistemaAberto)
            {
                if (e.Key == Key.Escape) { FecharSistema(); e.Handled = true; }
                return;
            }
            if (_painelAberto)
            {
                if (e.Key == Key.Escape || e.Key == Key.F1) { FecharPainel(); e.Handled = true; }
                return;
            }
            if (e.Key == Key.F1) { AbrirPainel(); e.Handled = true; }
        }

        // ================================================================ aviso rapido (toast)
        void MostrarAviso(string icone, Brush cor, string texto)
        {
            _avisoIcone.Text = icone;
            _avisoIcone.Foreground = cor;
            _avisoTexto.Text = texto;
            TranslateTransform tt = _aviso.RenderTransform as TranslateTransform;
            bool estava = _aviso.Visibility == Visibility.Visible;
            _aviso.Visibility = Visibility.Visible;
            _aviso.BeginAnimation(UIElement.OpacityProperty, estava ? Animar.Para(1, 0.15, Animar.Chegada, 0) : Animar.De(0, 1, 0.2, Animar.Chegada, 0));
            if (tt != null && !Animar.Reduzir)
                tt.BeginAnimation(TranslateTransform.YProperty, estava ? Animar.Para(0, 0.3, Animar.Chegada, 0) : Animar.De(14, 0, 0.45, Animar.Chegada, 0));
            _timerAviso.Stop();
            _timerAviso.Start();
        }

        void EsconderAviso()
        {
            _timerAviso.Stop();
            TranslateTransform tt = _aviso.RenderTransform as TranslateTransform;
            DoubleAnimation o = Animar.Para(0, 0.25, Animar.Partida, 0);
            o.Completed += delegate { if (!_timerAviso.IsEnabled) _aviso.Visibility = Visibility.Collapsed; };
            _aviso.BeginAnimation(UIElement.OpacityProperty, o);
            if (tt != null && !Animar.Reduzir) tt.BeginAnimation(TranslateTransform.YProperty, Animar.Para(8, 0.25, Animar.Partida, 0));
        }

        // ================================================================ ajudantes
        void UI(Action a) { Janela.Dispatcher.BeginInvoke(DispatcherPriority.Normal, a); }

        static void Depois(double seg, Action a)
        {
            DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Normal);
            t.Interval = TimeSpan.FromSeconds(Math.Max(0.001, seg));
            t.Tick += delegate { t.Stop(); a(); };
            t.Start();
        }

        Brush R(string chave) { return (Brush)Janela.FindResource(chave); }

        static Brush Degrade(byte r1, byte g1, byte b1, byte r2, byte g2, byte b2)
        {
            LinearGradientBrush g = new LinearGradientBrush(Color.FromRgb(r1, g1, b1), Color.FromRgb(r2, g2, b2), new Point(0, 0), new Point(1, 1));
            g.Freeze();
            return g;
        }

        static IEasingFunction Congelar(Curva c) { c.Freeze(); return c; }

        static string Plural(int n, string um, string varios) { return n + " " + (n == 1 ? um : varios); }

        static Dictionary<string, string> Pares(params string[] kv)
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
            return d;
        }

        static string CaminhoIdioma()
        {
            string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OtimizadorWin11App");
            Directory.CreateDirectory(dir);
            return System.IO.Path.Combine(dir, "idioma.txt");
        }

        static string CarregarIdioma()
        {
            try
            {
                string f = CaminhoIdioma();
                if (File.Exists(f))
                {
                    string v = File.ReadAllText(f).Trim().ToLowerInvariant();
                    if (v == "pt" || v == "es" || v == "en") return v;
                }
            }
            catch { }
            return "pt";
        }

        void AplicarIdioma(string cod, bool salvar)
        {
            if (cod != "es" && cod != "en") cod = "pt";
            _idioma = cod;
            if (salvar) { try { File.WriteAllText(CaminhoIdioma(), cod); } catch { } }

            Brush ativoBg = Pinceis.Ca(0x2E, 0xFF, 0xFF, 0xFF);
            Brush neutroBg = Brushes.Transparent;
            _botaoIdiomaPT.Background = cod == "pt" ? ativoBg : neutroBg;
            _botaoIdiomaPT.Foreground = cod == "pt" ? Brushes.White : Pinceis.Texto2;
            _botaoIdiomaES.Background = cod == "es" ? ativoBg : neutroBg;
            _botaoIdiomaES.Foreground = cod == "es" ? Brushes.White : Pinceis.Texto2;
            _botaoIdiomaEN.Background = cod == "en" ? ativoBg : neutroBg;
            _botaoIdiomaEN.Foreground = cod == "en" ? Brushes.White : Pinceis.Texto2;

            if (cod == "es")
            {
                _heroLinha1.Text = "Tu Windows,";
                _heroLinha2.Text = "más ligero.";
                _heroSub.Text = "Optimización segura para Windows, con vista previa antes y deshacer después.";
                _tituloInicio.Text = "¿Qué hacemos hoy?";
                _subInicio.Text = "Haz clic en cualquier tarjeta para empezar — Optimizar genera la vista previa automática.";
                _tituloModoAplicar.Text = "Optimizar";
                _descModoAplicar.Text = "Analiza tu PC primero y muestra todo antes de aplicar.";
                _tagModoAplicar.Text = "Vista previa automática";
                _tituloModoDesfazer.Text = "Deshacer";
                _descModoDesfazer.Text = "Devuelve cada ajuste al valor que existía antes.";
                _tituloModoControles.Text = "Controles";
                _descModoControles.Text = "Ajustes individuales y reversibles: Update, Defender, Edge y Red.";
                _tagModoControles.Text = "Update · Defender · Edge";
                _textoProtegidosRodape.Text = "Nunca eliminados: impresión, Store, Instalador de Apps, Búsqueda y el núcleo de Windows.";
                _textoBotaoAppsExec.Text = "Elegir apps";
                _textoPastaLogs.Text = "Carpeta";
                _textoCopiarLog.Text = "Copiar";
                _textoVoltarExec.Text = "Volver";
                _textoVoltarPrevia.Text = "Volver";
                _textoOtimizarAgora.Text = "Optimizar ahora";
                _textoBotaoMudancas.Text = "Qué cambia";
                _itemMudancas.Header = "Qué cambia en tu PC";
                _itemControles.Header = "Controles individuales";
                _itemApps.Header = "Elegir apps para quitar";
                _itemDiagnostico.Header = "Diagnóstico (antes y después)";
                _itemPasta.Header = "Carpeta de registros";
                _itemLimparLogs.Header = "Limpiar logs antiguos";
                _itemSobre.Header = "Acerca del Optimizador";
                _textoVoltarControles.Text = "Volver";
                _tituloControles.Text = "Controles individuales";
                _subControles.Text = "Cada ajuste actúa al instante y es independiente de Optimizar y Deshacer. Toca de nuevo para revertir.";
                _tituloModoTeste.Text = "Modo de prueba";
                _subModoTeste.Text = "Simula sin cambiar nada";
                _rotuloTopicoSistema.Text = "SISTEMA Y SEGURIDAD";
                _rotuloTopicoRede.Text = "OPCIONES DE REPARACIÓN";
                _textoVoltarApps.Text = "Volver";
                _tituloApps.Text = "Elegir apps para quitar";
                _subApps.Text = "Solo apps integradas de Windows — lo que instalaste nunca se toca.";
                _textoVoltarMudancas.Text = "Volver";
                _tituloMudancas.Text = "Qué cambia en tu PC";
                _subMudancas.Text = "Las 14 etapas en el orden en que se ejecutan. Todo guarda el valor anterior para Deshacer.";
                _rotuloProtegidosMudancas.Text = "SIEMPRE PROTEGIDOS";
                _descProtegidosMudancas.Text = "Estos componentes esenciales de Windows nunca se desactivan ni eliminan:";
                _tituloGarantiaMudancas.Text = "Completamente reversible";
                _textoGarantiaMudancas.Text = "Antes de aplicar, se crea un Punto de Restauración y un registro de deshacer. Las apps vuelven desde Microsoft Store.";
                _tituloSistema.Text = "Panel del Sistema";
                _subSistema.Text = "Hardware completo, discos y uso en tiempo real · clic para contraer";
                _textoDiagSistema.Text = "Diagnóstico antes/después";
                _rotuloSisCpu.Text = "PROCESADOR";
                _rotuloSisPlaca.Text = "PLACA BASE";
                _rotuloSisGpu.Text = "TARJETA GRÁFICA";
                _rotuloSisWin.Text = "WINDOWS";
                _rotuloSisDiscos.Text = "ALMACENAMIENTO (SSDs, HDDs y VOLÚMENES)";
            }
            else if (cod == "en")
            {
                _heroLinha1.Text = "Your Windows,";
                _heroLinha2.Text = "lighter.";
                _heroSub.Text = "Safe Windows optimization, with preview before and undo after.";
                _tituloInicio.Text = "What are we doing today?";
                _subInicio.Text = "Click any card to begin — Optimize runs an automatic preview first.";
                _tituloModoAplicar.Text = "Optimize";
                _descModoAplicar.Text = "Scans your PC first and previews every change before applying.";
                _tagModoAplicar.Text = "Auto preview";
                _tituloModoDesfazer.Text = "Undo";
                _descModoDesfazer.Text = "Restores every tweak back to its previous value.";
                _tituloModoControles.Text = "Controls";
                _descModoControles.Text = "Individual reversible toggles: Update, Defender, Edge and Network.";
                _tagModoControles.Text = "Update · Defender · Edge";
                _textoProtegidosRodape.Text = "Never removed: printing, Store, App Installer, Search, and Windows core.";
                _textoBotaoAppsExec.Text = "Choose apps";
                _textoPastaLogs.Text = "Folder";
                _textoCopiarLog.Text = "Copy";
                _textoVoltarExec.Text = "Back";
                _textoVoltarPrevia.Text = "Back";
                _textoOtimizarAgora.Text = "Optimize now";
                _textoBotaoMudancas.Text = "What changes";
                _itemMudancas.Header = "What changes on your PC";
                _itemControles.Header = "Individual controls";
                _itemApps.Header = "Choose apps to remove";
                _itemDiagnostico.Header = "Diagnostics (before & after)";
                _itemPasta.Header = "Logs folder";
                _itemLimparLogs.Header = "Clean old logs";
                _itemSobre.Header = "About Optimizer";
                _textoVoltarControles.Text = "Back";
                _tituloControles.Text = "Individual controls";
                _subControles.Text = "Each toggle acts immediately and is independent of Optimize and Undo. Toggle again to revert.";
                _tituloModoTeste.Text = "Test mode";
                _subModoTeste.Text = "Simulates without changes";
                _rotuloTopicoSistema.Text = "SYSTEM & SECURITY";
                _rotuloTopicoRede.Text = "REPAIR OPTIONS";
                _textoVoltarApps.Text = "Back";
                _tituloApps.Text = "Choose apps to remove";
                _subApps.Text = "Built-in Windows apps only — apps you installed are never touched.";
                _textoVoltarMudancas.Text = "Back";
                _tituloMudancas.Text = "What changes on your PC";
                _subMudancas.Text = "All 14 steps in execution order. Everything saves its previous value for Undo.";
                _rotuloProtegidosMudancas.Text = "ALWAYS PROTECTED";
                _descProtegidosMudancas.Text = "These core Windows components are never disabled or removed:";
                _tituloGarantiaMudancas.Text = "Fully reversible";
                _textoGarantiaMudancas.Text = "Before applying, a Restore Point and undo ledger are saved. Removed apps can be reinstalled from Microsoft Store.";
                _tituloSistema.Text = "System Dashboard";
                _subSistema.Text = "Full hardware specs, drives and live usage · click to collapse";
                _textoDiagSistema.Text = "Before/after diagnostics";
                _rotuloSisCpu.Text = "PROCESSOR";
                _rotuloSisPlaca.Text = "MOTHERBOARD";
                _rotuloSisGpu.Text = "GRAPHICS";
                _rotuloSisWin.Text = "WINDOWS";
                _rotuloSisDiscos.Text = "STORAGE (SSDs, HDDs & VOLUMES)";
            }
            else
            {
                _heroLinha1.Text = "Seu Windows,";
                _heroLinha2.Text = "mais leve.";
                _heroSub.Text = "Otimização segura para o Windows, com prévia antes e desfazer depois.";
                _tituloInicio.Text = "O que vamos fazer hoje?";
                _subInicio.Text = "Clique em qualquer cartão para começar — Otimizar já gera a prévia automática.";
                _tituloModoAplicar.Text = "Otimizar";
                _descModoAplicar.Text = "Analisa o seu PC primeiro e mostra tudo antes de aplicar.";
                _tagModoAplicar.Text = "Prévia automática";
                _tituloModoDesfazer.Text = "Desfazer";
                _descModoDesfazer.Text = "Volta cada ajuste para o valor que existia antes.";
                _tituloModoControles.Text = "Controles";
                _descModoControles.Text = "Ajustes individuais e reversíveis: Update, Defender, Edge e Rede.";
                _tagModoControles.Text = "Update · Defender · Edge";
                _textoProtegidosRodape.Text = "Nunca removidos: impressão, Store, Instalador de Apps, Busca e o núcleo do Windows.";
                _textoBotaoAppsExec.Text = "Escolher apps";
                _textoPastaLogs.Text = "Pasta";
                _textoCopiarLog.Text = "Copiar";
                _textoVoltarExec.Text = "Voltar";
                _textoVoltarPrevia.Text = "Voltar";
                _textoOtimizarAgora.Text = "Otimizar agora";
                _textoBotaoMudancas.Text = "O que muda";
                _itemMudancas.Header = "O que muda no seu PC";
                _itemControles.Header = "Controles individuais";
                _itemApps.Header = "Escolher apps para remover";
                _itemDiagnostico.Header = "Diagnóstico (antes e depois)";
                _itemPasta.Header = "Pasta dos registros";
                _itemLimparLogs.Header = "Limpar logs antigos";
                _itemSobre.Header = "Sobre o Otimizador";
                _textoVoltarControles.Text = "Voltar";
                _tituloControles.Text = "Controles individuais";
                _subControles.Text = "Cada ajuste age na hora e é independente do Otimizar e do Desfazer. Toque de novo para reverter.";
                _tituloModoTeste.Text = "Modo de teste";
                _subModoTeste.Text = "Simula sem alterar o PC";
                _rotuloTopicoSistema.Text = "SISTEMA E SEGURANÇA";
                _rotuloTopicoRede.Text = "OPÇÕES DE REPARO";
                _textoVoltarApps.Text = "Voltar";
                _tituloApps.Text = "Escolher apps para remover";
                _subApps.Text = "Só apps que já vêm no Windows — o que você instalou nunca é tocado.";
                _textoVoltarMudancas.Text = "Voltar";
                _tituloMudancas.Text = "O que muda no seu PC";
                _subMudancas.Text = "As 14 etapas na ordem em que rodam. Tudo guarda o valor anterior para o Desfazer.";
                _rotuloProtegidosMudancas.Text = "SEMPRE PROTEGIDOS";
                _descProtegidosMudancas.Text = "Estes componentes essenciais do Windows nunca são desativados nem removidos:";
                _tituloGarantiaMudancas.Text = "Reversível por completo";
                _textoGarantiaMudancas.Text = "Antes de aplicar, um Ponto de Restauração e um registro de desfazer são gravados. Apps removidos voltam pela Microsoft Store.";
                _tituloSistema.Text = "Painel do Sistema";
                _subSistema.Text = "Hardware completo, discos e uso em tempo real · clique para recolher";
                _textoDiagSistema.Text = "Diagnóstico antes/depois";
                _rotuloSisCpu.Text = "PROCESSADOR";
                _rotuloSisPlaca.Text = "PLACA-MÃE";
                _rotuloSisGpu.Text = "PLACA DE VÍDEO";
                _rotuloSisWin.Text = "WINDOWS";
                _rotuloSisDiscos.Text = "ARMAZENAMENTO (SSDs, HDs e VOLUMES)";
            }
            AtualizarResumoApps();
            AtualizarTagPassoPrevia();
            DefinirLedger(_temLedger);
            AplicarIdiomaViVe(cod);
        }

        // Traduz TODAS as chaves tecnicas (registro, servicos, tarefas) para portugues claro,
        // indicando explicitamente se Desativa / Ativa / Remove / Manual e o efeito real.
        static readonly Dictionary<string, string> Descricoes = Pares(
            // IA do Windows
            "DisableAIDataAnalysis", "Desativa: análise de dados por IA no Windows",
            "AllowRecallEnablement", "Desativa: bloqueia ativação do Windows Recall",
            "TurnOffSavingSnapshots", "Desativa: impede captura contínua de telas (Recall)",
            "DisableClickToDo", "Desativa: recurso Click to Do (IA)",
            "RemoveMicrosoftCopilotApp", "Remove: marca o app Copilot para desinstalação",
            "DisableSettingsAgent", "Desativa: agente de IA na busca das Configurações",
            "TurnOffWindowsCopilot", "Desativa: Windows Copilot",
            "ShowCopilotButton", "Desativa: oculta o botão do Copilot na barra de tarefas",
            "DisableCocreator", "Desativa: Cocreator (IA) no Paint",
            "DisableGenerativeFill", "Desativa: preenchimento generativo (IA) no Paint",
            "DisableImageCreator", "Desativa: criador de imagens (IA) no Paint",
            "DisableAIFeatures", "Desativa: recursos de IA no Bloco de Notas",
            // Telemetria, propaganda e ContentDeliveryManager
            "AllowTelemetry", "Desativa: reduz telemetria do Windows ao mínimo",
            "MaxTelemetryAllowed", "Desativa: limita nível máximo de dados enviados à Microsoft",
            "DoNotShowFeedbackNotifications", "Desativa: pedidos de feedback do Windows",
            "DisableWindowsConsumerFeatures", "Desativa: instalação automática de apps promocionais",
            "DisableSoftLanding", "Desativa: dicas e telas promocionais de boas-vindas",
            "DisabledByGroupPolicy", "Desativa: ID de propaganda do Windows por política",
            "AdvertisingInfo\\Enabled", "Desativa: rastreamento por ID de propaganda do usuário",
            "ContentDeliveryAllowed", "Desativa: entrega automática de apps/anúncios no sistema",
            "OemPreInstalledAppsEnabled", "Desativa: reinstalação de apps promocionais de fabricante (OEM)",
            "PreInstalledAppsEnabled", "Desativa: instalação silenciosa de apps pré-instalados pela Store",
            "SilentInstalledAppsEnabled", "Desativa: instalação automática de apps em segundo plano",
            "SystemPaneSuggestionsEnabled", "Desativa: sugestões e propagandas no painel do Menu Iniciar",
            "SoftLandingEnabled", "Desativa: dicas e pop-ups de recursos do Windows",
            "SubscribedContent-338388Enabled", "Desativa: apps sugeridos no Menu Iniciar",
            "SubscribedContent-338389Enabled", "Desativa: dicas e truques no Windows",
            "SubscribedContent-338393Enabled", "Desativa: sugestões nas Configurações do Windows",
            "SubscribedContent-353694Enabled", "Desativa: conteúdo promocional nas Configurações",
            "SubscribedContent-353696Enabled", "Desativa: sugestões extras nas Configurações",
            "SubscribedContent-353698Enabled", "Desativa: recomendações e anúncios nas Configurações",
            "Start_IrisRecommendations", "Desativa: recomendações de apps no Menu Iniciar",
            // Pesquisa, Update e Delivery Optimization
            "BingSearchEnabled", "Desativa: resultados do Bing na busca (pesquisa local continua)",
            "CortanaConsent", "Desativa: consentimento e coleta da Cortana",
            "DisableSearchBoxSuggestions", "Desativa: sugestões online na barra de pesquisa",
            "DisableWebSearch", "Desativa: pesquisa na web pelo Menu Iniciar",
            "ConnectedSearchUseWeb", "Desativa: impede busca local de consultar a internet",
            "DODownloadMode", "Desativa: compartilhamento P2P de atualizações do Windows",
            "NoAutoRebootWithLoggedOnUsers", "Ativa: impede reinício automático com sessão aberta",
            // Restos de otimizadores antigos
            "SecondLevelDataCache", "Remove: chave obsoleta de cache L2 (era Windows XP)",
            "ThirdLevelDataCache", "Remove: chave obsoleta de cache L3 (era Windows XP)",
            "IoPageLockLimit", "Remove: chave obsoleta de memória (era Windows 2000/XP)",
            "SystemPages", "Remove: chave obsoleta de paginação (era Windows XP)",
            "LargeSystemCache", "Remove: chave que pode reduzir RAM livre em desktop",
            "GlobalMaxTcpWindowSize", "Remove: limite TCP fixo que prejudica banda em fibra",
            "TcpWindowSize", "Remove: janela TCP fixa (Windows gerencia melhor sozinho)",
            "Tcp1323Opts", "Remove: configuração TCP antiga",
            "TcpMaxDataRetransmissions", "Remove: valor manual antigo de retransmissão TCP",
            "\\MTU ", "Remove: tamanho MTU fixo que pode causar perda de pacotes",
            "\\MSS ", "Remove: tamanho MSS fixo antigo",
            "Ndu\\Start", "Remove: bloqueio antigo do monitor de uso de dados (Ndu)",
            "SizReqBuf", "Remove: sobra antiga de otimizador de servidor de arquivos",
            "IRPStackSize", "Remove: sobra antiga de otimizador de servidor de arquivos",
            "EnableActiveProbing", "Ativa: garante detecção correta de conexão com a internet",
            // Energia e VBS
            "PowerThrottlingOff", "Ativa: desliga limitação de energia de processos (desktop)",
            "HibernateEnabled", "Desativa: hibernação do Windows (economiza espaço em SSD)",
            "HiberbootEnabled", "Desativa: inicialização rápida (boot limpo no desktop)",
            "EnableVirtualizationBasedSecurity", "Desativa: VBS (reduz overhead em jogos, menor isolamento)",
            "HypervisorEnforcedCodeIntegrity", "Desativa: Integridade de Memória (mais FPS, menor proteção)",
            // GPU e jogos
            "HwSchMode", "Ativa: agendamento de GPU por hardware (HAGS)",
            "AutoGameModeEnabled", "Ativa: Modo de Jogo automático do Windows",
            "AllowAutoGameMode", "Ativa: permite ativação do Modo de Jogo",
            "GameDVR_Enabled", "Ativa: mantém captura manual da Game Bar (Win+G)",
            "AppCaptureEnabled", "Ativa: mantém gravação manual (Win+Alt+R)",
            "HistoricalCaptureEnabled", "Desativa: gravação passiva contínua em segundo plano",
            "DirectXUserGlobalSettings", "Ativa: otimizações para jogos em janela",
            "TdrDelay", "Ativa: aumenta folga (10 s) antes de reiniciar o driver de vídeo",
            "SystemResponsiveness", "Ativa: reserva menos CPU (10%) para segundo plano",
            "NetworkThrottlingIndex", "Desativa: remove limitação de rede durante multimídia",
            "EnableUlps", "Desativa: economia extrema de energia da GPU AMD (ULPS)",
            // Memória e SSD
            "SvcHostSplitThresholdInKB", "Ativa: agrupa processos svchost conforme a RAM",
            "NtfsDisable8dot3NameCreation", "Desativa: criação de nomes curtos antigos (8.3) no NTFS",
            "NtfsDisableLastAccessUpdate", "Desativa: gravação da data de último acesso em arquivos",
            "NtfsMemoryUsage", "Ativa: amplia cache de metadados do NTFS para SSD",
            "NonBestEffortLimit", "Desativa: libera reserva de banda QoS do Windows",
            // Interface e acessibilidade
            "StartupDelayInMSec", "Desativa: remove atraso na abertura de programas ao iniciar",
            "MenuShowDelay", "Desativa: remove atraso visual ao abrir menus",
            "WaitToKillAppTimeout", "Ativa: reduz espera (2 s) ao fechar apps no desligamento",
            "WaitToKillServiceTimeout", "Ativa: reduz espera (2 s) ao parar serviços no desligamento",
            "MouseSpeed", "Desativa: aceleração do mouse (movimento mais preciso)",
            "MouseThreshold1", "Desativa: 1º limite de aceleração do mouse",
            "MouseThreshold2", "Desativa: 2º limite de aceleração do mouse",
            "StickyKeys", "Desativa: atalho de Teclas de Aderência (5× Shift)",
            "ToggleKeys", "Desativa: atalho sonoro de Teclas de Alternância",
            "Keyboard Response", "Desativa: atalho de Teclas de Filtragem",
            "MouseKeys", "Desativa: atalho de Teclas do Mouse",
            "LaunchTo", "Ativa: abre o Explorador de Arquivos em Este Computador",
            "ShowTaskViewButton", "Desativa: oculta botão Visão de Tarefas da barra",
            "HideFileExt", "Ativa: exibe extensões de arquivos (.exe, .zip, .ps1…)",
            "ShowSyncProviderNotifications", "Desativa: anúncios do OneDrive no Explorador",
            "AllowClipboardHistory", "Remove: bloqueio antigo do histórico Win+V",
            "EnableClipboardHistory", "Ativa: histórico da área de transferência (Win+V)",
            "cbdhsvc\\Start", "Ativa: serviço do histórico Win+V em modo Manual",
            "GlobalUserDisabled", "Desativa: impede apps UWP de rodar em segundo plano",
            "Otimizar Unidades", "Ativa: atalho Otimizar Unidades no clique direito do disco",
            // Edge e OneDrive
            "BackgroundModeEnabled", "Desativa: impede Edge de continuar aberto em segundo plano",
            "StartupBoostEnabled", "Desativa: pré-carregamento do Edge no boot",
            "HubsSidebarEnabled", "Desativa: barra lateral do Edge",
            "EdgeShoppingAssistantEnabled", "Desativa: assistente de compras do Edge",
            "ShowRecommendationsEnabled", "Desativa: recomendações e promoções no Edge",
            "CopilotPageContext", "Desativa: leitura de páginas pelo Copilot no Edge",
            "CopilotCDPPageContext", "Desativa: contexto CDP do Copilot no Edge",
            "PersonalizationReportingEnabled", "Desativa: envio de uso/personalização do Edge",
            "DiagnosticData", "Desativa: envio de dados de diagnóstico do Edge",
            "DisableFileSyncNGSC", "Desativa: bloqueia sincronização automática do OneDrive",
            "PreventDeviceEncryption", "Desativa: impede criptografia automática do disco",
            // Serviços
            "DiagTrack", "Serviço de telemetria e diagnóstico",
            "dmwappushservice", "Serviço de envio de dados (push/WAP)",
            "diagnosticshub.standardcollector.service", "Coletor de diagnóstico da Microsoft",
            "diagsvc", "Execução de diagnóstico do Windows",
            "MapsBroker", "Serviço de mapas offline",
            "RetailDemo", "Serviço de demonstração de loja",
            "RemoteRegistry", "Acesso remoto ao Registro",
            "Fax", "Serviço de fax",
            "wisvc", "Serviço Windows Insider",
            "WMPNetworkSvc", "Compartilhamento do Media Player",
            "WerSvc", "Relatórios de erro do Windows",
            "WSAIFabricSvc", "Serviço de IA do Windows",
            "SysMain", "Superfetch/SysMain (desnecessário em SSD com 16 GB+)",
            // Tarefas agendadas
            "Microsoft Compatibility Appraiser", "Desativa tarefa: telemetria de compatibilidade",
            "ProgramDataUpdater", "Desativa tarefa: inventário de programas enviados à Microsoft",
            "StartupAppTask", "Desativa tarefa: coleta de dados de inicialização",
            "Autochk\\Proxy", "Desativa tarefa: envio de relatório de checagem de disco",
            "Consolidator", "Desativa tarefa: programa de aperfeiçoamento (CEIP)",
            "UsbCeip", "Desativa tarefa: coleta de dados de uso USB (CEIP)",
            "DmClientOnScenarioDownload", "Desativa tarefa: feedback de cenários à Microsoft",
            "DmClient", "Desativa tarefa: envio de feedback à Microsoft",
            "QueueReporting", "Desativa tarefa: envio de relatórios de erro",
            "PcaPatchDbTask", "Desativa tarefa: banco de compatibilidade (telemetria)",
            "Microsoft-Windows-DiskDiagnosticDataCollector", "Desativa tarefa: coleta de diagnóstico de disco",
            "MapsUpdateTask", "Desativa tarefa: atualização automática de mapas",
            "MapsToastTask", "Desativa tarefa: notificações de mapas"
        );

        static string TraduzirAcao(string texto, out string detalhe)
        {
            detalhe = null;
            if (string.IsNullOrEmpty(texto)) return texto;
            if (texto.IndexOf("HKLM:\\", StringComparison.OrdinalIgnoreCase) >= 0
                || texto.IndexOf("HKCU:\\", StringComparison.OrdinalIgnoreCase) >= 0
                || texto.IndexOf("HKCR:\\", StringComparison.OrdinalIgnoreCase) >= 0
                || texto.IndexOf("\\Microsoft\\Windows\\", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                detalhe = texto;
                foreach (KeyValuePair<string, string> kv in Descricoes)
                {
                    if (texto.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                        return kv.Value;
                }
                if (texto.StartsWith("Desativar tarefa", StringComparison.OrdinalIgnoreCase))
                    return "Desativa tarefa: " + Curta(texto.Substring(16)).Trim();
                if (texto.StartsWith("Definir ", StringComparison.OrdinalIgnoreCase))
                    return "Modifica chave: " + Curta(texto.Substring(8)).Trim();
                if (texto.StartsWith("Remover valor ", StringComparison.OrdinalIgnoreCase))
                    return "Remove chave antiga: " + Curta(texto.Substring(14)).Trim();
            }
            if (texto.StartsWith("Serviço ", StringComparison.OrdinalIgnoreCase))
            {
                foreach (KeyValuePair<string, string> kv in Descricoes)
                {
                    if (texto.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        detalhe = texto;
                        string modoSvc = texto.IndexOf("Manual", StringComparison.OrdinalIgnoreCase) >= 0 ? " → Manual"
                            : (texto.IndexOf("Disabled", StringComparison.OrdinalIgnoreCase) >= 0 ? " → Desativado" : "");
                        return kv.Value + modoSvc;
                    }
                }
            }
            return texto;
        }

        // "OK HKLM:\..." perde o "OK" repetido (o selo ja diz), ganha acentos e comeca com maiuscula
        static string Frase(string t, string nivel)
        {
            if (nivel == "OK" && t.StartsWith("OK ")) t = t.Substring(3);
            t = Acentuar(t);
            // "REINICIE o computador", "FALHA ao gravar": a palavra gritada vira normal
            t = RxGrito.Replace(t, delegate (Match m) { return m.Value.Substring(0, 1) + m.Value.Substring(1).ToLower(PtBr); });
            if (t.Length > 0 && char.IsLower(t[0])) t = char.ToUpper(t[0], PtBr) + t.Substring(1);
            return t;
        }

        static readonly Regex RxGrito = new Regex(@"^[A-ZÀ-Ý]{4,}(?= [a-zà-ý]|: )", RegexOptions.Compiled);

        // Linha de status embaixo do titulo: so o nome do valor, sem o caminho inteiro do registro
        // ("Definir HKLM:\...\PowerThrottling\PowerThrottlingOff = 1" -> "Definir PowerThrottlingOff = 1").
        static readonly Regex RxCaminho = new Regex(@"HK[A-Z]{2,4}:\\(?:[^\\]*\\)*|(?<=tarefa )\\(?:[^\\]*\\)*", RegexOptions.Compiled);
        static string Curta(string t) { return RxCaminho.Replace(t, ""); }

        // O script escreve sem acento (ASCII, por causa do console). Na tela, as palavras comuns
        // ganham o acento de volta e "->" vira seta. So palavras inteiras: caminhos do registro,
        // nomes de servico e de app sao em ingles e nao batem. "Copiar tudo" continua igual ao script.
        static readonly Regex RxPalavra = new Regex(@"\b[A-Za-z]+\b", RegexOptions.Compiled);
        static readonly Dictionary<string, string> Acentos = Dicionario(
            "nao|não voce|você ja|já ate|até sera|será tera|terá tambem|também previa|prévia " +
            "servico|serviço servicos|serviços restauracao|restauração configuracao|configuração configuracoes|configurações " +
            "inicializacao|inicialização concluido|concluído concluida|concluída memoria|memória compressao|compressão " +
            "automatica|automática automatico|automático aparencia|aparência protecao|proteção sugestoes|sugestões " +
            "padrao|padrão maximo|máximo minimo|mínimo notificacoes|notificações versao|versão execucao|execução " +
            "alteracao|alteração alteracoes|alterações opcao|opção opcoes|opções funcao|função explicita|explícita " +
            "historico|histórico conteudo|conteúdo usuario|usuário diagnostico|diagnóstico experiencia|experiência " +
            "localizacao|localização informacoes|informações grafico|gráfico graficos|gráficos necessario|necessário " +
            "possivel|possível disponivel|disponível rapida|rápida rapido|rápido pagina|página paginas|páginas " +
            "seguranca|segurança virtualizacao|virtualização remocao|remoção instalacao|instalação desinstalacao|desinstalação " +
            "atualizacao|atualização atualizacoes|atualizações reinicio|reinício ultima|última ultimo|último codigo|código " +
            "numero|número critico|crítico transmissao|transmissão permissao|permissão sessao|sessão conexao|conexão " +
            "aplicacao|aplicação aplicacoes|aplicações integracao|integração otimizacao|otimização otimizacoes|otimizações " +
            "metodo|método dinamico|dinâmico hibernacao|hibernação politicas|políticas violacao|violação virus|vírus mao|mão");

        static Dictionary<string, string> Dicionario(string pares)
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string p in pares.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int i = p.IndexOf('|');
                d[p.Substring(0, i)] = p.Substring(i + 1);
            }
            return d;
        }

        static string Acentuar(string t)
        {
            t = RxPalavra.Replace(t, delegate (Match m)
            {
                string w = m.Value, a;
                if (!Acentos.TryGetValue(w, out a)) return w;
                if (w.Length > 1 && w.ToUpperInvariant() == w) return a.ToUpper(PtBr);   // NAO -> NÃO
                if (char.IsUpper(w[0])) return char.ToUpper(a[0], PtBr) + a.Substring(1);
                return a;
            });
            return t.Replace(" -> ", " → ").Replace(" a mão", " à mão");
        }

        static void Mostrar(UIElement e, double opacidade, double seg)
        {
            if (seg <= 0) { e.BeginAnimation(UIElement.OpacityProperty, null); e.Opacity = opacidade; }
            else e.BeginAnimation(UIElement.OpacityProperty, Animar.Para(opacidade, seg, Animar.Chegada, 0));
        }

        // devolve um elemento ao estado normal (sem animacao segurando opacidade, escala ou deslocamento)
        static void Restaurar(FrameworkElement e)
        {
            e.BeginAnimation(UIElement.OpacityProperty, null);
            e.Opacity = 1;
            e.Visibility = Visibility.Visible;
            TranslateTransform tt = e.RenderTransform as TranslateTransform;
            if (tt != null && !tt.IsFrozen) { tt.BeginAnimation(TranslateTransform.YProperty, null); tt.Y = 0; }
            TransformGroup tg = e.RenderTransform as TransformGroup;
            if (tg != null && !tg.IsFrozen)
            {
                foreach (Transform t in tg.Children)
                {
                    ScaleTransform st = t as ScaleTransform;
                    if (st != null && !st.IsFrozen)
                    {
                        st.BeginAnimation(ScaleTransform.ScaleXProperty, null); st.ScaleX = 1;
                        st.BeginAnimation(ScaleTransform.ScaleYProperty, null); st.ScaleY = 1;
                    }
                    TranslateTransform tt2 = t as TranslateTransform;
                    if (tt2 != null && !tt2.IsFrozen) { tt2.BeginAnimation(TranslateTransform.YProperty, null); tt2.Y = 0; }
                }
            }
        }

        // troca de pagina: a atual recua suavemente e colapsa, os cartoes da nova entram em cascata com zoom Liquid Glass
        static void IrPara(FrameworkElement sai, FrameworkElement entra, FrameworkElement[] filhos)
        {
            Animar.Sair(sai, 0.16, -12, delegate
            {
                if (sai != null && sai != entra) { sai.Opacity = 0; sai.Visibility = Visibility.Collapsed; }
                Restaurar(entra);
                for (int n = 0; n < filhos.Length; n++) Animar.Entrar(filhos[n], n * 0.045, 22);
            });
        }

        static void Fixar(TextBlock t, string texto)
        {
            t.BeginAnimation(UIElement.OpacityProperty, null);
            t.Opacity = 1;
            t.Text = texto;
        }

        static void TrocarTexto(TextBlock t, string novo)
        {
            if (t.Text == novo) return;
            if (Animar.Reduzir) { t.Text = novo; return; }
            DoubleAnimation sai = Animar.Para(0, 0.1, Animar.Partida, 0);
            sai.Completed += delegate
            {
                t.Text = novo;
                t.BeginAnimation(UIElement.OpacityProperty, Animar.Para(1, 0.22, Animar.Chegada, 0));
            };
            t.BeginAnimation(UIElement.OpacityProperty, sai);
        }

        FrameworkElement CriarChip(Chip c, Thickness margem, Brush corIcone)
        {
            Border b = new Border();
            b.Style = (Style)Janela.FindResource("Chip");
            b.Margin = margem;
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            if (c.Ponto != null)
            {
                Ellipse p = new Ellipse();
                p.Width = 6; p.Height = 6; p.Fill = c.Ponto;
                p.VerticalAlignment = VerticalAlignment.Center;
                p.Margin = new Thickness(0, 0, 7, 0);
                sp.Children.Add(p);
            }
            if (c.Icone != null)
            {
                TextBlock i = new TextBlock();
                i.Text = c.Icone;
                i.FontFamily = (FontFamily)Janela.FindResource("Icones");
                i.FontSize = 10.5;
                i.Foreground = corIcone ?? Pinceis.Texto3;
                i.VerticalAlignment = VerticalAlignment.Center;
                i.Margin = new Thickness(0, 0, 6, 0);
                sp.Children.Add(i);
            }
            TextBlock t = new TextBlock();
            t.Text = c.Texto;
            t.FontSize = 12;
            t.Foreground = Pinceis.Texto2;
            t.VerticalAlignment = VerticalAlignment.Center;
            t.SetResourceReference(TextBlock.FontFamilyProperty, "FonteTexto");
            t.SetResourceReference(TextBlock.FontWeightProperty, "PesoTexto");
            sp.Children.Add(t);
            b.Child = sp;
            return b;
        }

        static Geometry Arco(double cx, double cy, double r, double frac)
        {
            if (frac <= 0.0005) return Geometry.Empty;
            if (frac >= 0.9995)
            {
                EllipseGeometry el = new EllipseGeometry(new Point(cx, cy), r, r);
                el.Freeze();
                return el;
            }
            double ang = frac * 360.0;
            double rad = (ang - 90) * Math.PI / 180.0;
            PathFigure f = new PathFigure();
            f.StartPoint = new Point(cx, cy - r);
            f.IsClosed = false;
            f.Segments.Add(new ArcSegment(new Point(cx + r * Math.Cos(rad), cy + r * Math.Sin(rad)), new Size(r, r), 0, ang > 180, SweepDirection.Clockwise, true));
            PathGeometry g = new PathGeometry();
            g.Figures.Add(f);
            g.Freeze();
            return g;
        }

        // ================================================================ cenas de teste (--cena=)
        // Abrem o app direto numa tela, sempre em simulacao, para conferir o visual.
        void AplicarCena()
        {
            switch (_cena)
            {
                case "menu": AbrirMenuMais(); break;
                case "painel": AbrirPainel(); break;
                case "sistema": AbrirSistema(); break;
                case "controles": AbrirControles(); break;
                case "apps": AbrirApps(); break;
                case "vive": AbrirViVe(); break;
                case "sobre": MostrarSobre(); break;
                case "otimizar": _modo = "Mostrar"; Executar(); break;
                case "confirmar": Depois(0.5, ConfirmarOtimizar); break;
                case "desfazer": DefinirLedger(true); Depois(0.5, ConfirmarDesfazer); break;
                case "exec": case "final": _modo = "Mostrar"; Executar(); break;
                case "exec-aplicar": case "final-aplicar": case "registro":
                    _modo = "Aplicar"; Depois(0.35, Executar); break;
                case "final-erro": case "filtro":
                    _simErro = true; _modo = "Aplicar"; Depois(0.35, Executar); break;
                case "exec-desfazer": case "final-desfazer":
                    DefinirLedger(true); _modo = "Desfazer"; Depois(0.35, Executar); break;
                case "fechar": Executar(); Depois(2.5, PedirParaFechar); break;
            }
        }

        void AbrirMenuRegistroCena()
        {
            _linhaMenu = _todos.Count > 4 ? _todos[_todos.Count - 4] : null;
            _itemCopiarLinha.IsEnabled = _linhaMenu != null;
            _itemCopiarTudo.IsEnabled = true;
            _menuRegistro.PlacementTarget = _rolagemLog;
            _menuRegistro.Placement = PlacementMode.Relative;
            _menuRegistro.HorizontalOffset = 250;
            _menuRegistro.VerticalOffset = 150;
            _menuRegistro.IsOpen = true;
        }

        // ================================================================ simulacao (--simular)
        // Mesma saida do script de verdade (mesmo formato), sem tocar no PC.
        void Simular(string modo, bool comErro)
        {
            foreach (string l in Roteiro(modo, comErro))
            {
                int pausa = l.Length == 0 ? 0
                          : (l.StartsWith("====") || l.StartsWith("  OTIMIZADOR")) ? 15
                          : (l.StartsWith("[") && !RxSecao.IsMatch(l)) ? 60 : 230;
                if (pausa > 0) Thread.Sleep(pausa);
                Linha(l);
            }
            Thread.Sleep(250);
            UI(delegate { Terminar(0); });
        }

        static string Fmt(ref DateTime h, string nivel, string texto)
        {
            h = h.AddMilliseconds(650);
            return "[" + h.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "] [" + nivel + "] " + texto;
        }

        // R: registro (caminho\nome=valor)  S: servico (nome=inicio)  T: tarefa  M: texto previa|texto aplicado
        // W: aviso so no Aplicar   E: erro so no Aplicar com erro   D: linha do Defender
        static readonly string[][] SimSecoes =
        {
            new[] { "[1] Ponto de restauracao e backup",
                "M:criaria ponto de restauracao + backup de BCD/Services|ponto de restauracao criado: Otimizador Windows",
                "M:|backup do BCD e dos servicos salvo" },
            new[] { "[2] Limpando restos de ajustes antigos (mitos/quebras)",
                "M:apagaria regra de firewall StopThrottling e chaves TCP/memoria da era XP|regra de firewall StopThrottling removida",
                "M:removeria useplatformclock/tick e devolveria dynamictick ao padrao|dynamictick devolvido ao padrao" },
            new[] { "[3] Desligando IA do Windows (Recall, Copilot, Click to Do)",
                @"R:HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI\DisableAIDataAnalysis=1",
                @"R:HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI\DisableClickToDo=1",
                @"R:HKCU:\Software\Policies\Microsoft\Windows\WindowsCopilot\TurnOffWindowsCopilot=1",
                @"R:HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI\DisableSettingsAgent=1",
                "M:removeria o componente Recall (Disable-WindowsOptionalFeature)|componente Recall removido" },
            new[] { "[4] Telemetria, propaganda e sugestoes",
                @"R:HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection\AllowTelemetry=0",
                @"R:HKCU:\Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo\Enabled=0",
                @"R:HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\SilentInstalledAppsEnabled=0",
                @"R:HKCU:\Software\Policies\Microsoft\Windows\Explorer\DisableSearchBoxSuggestions=1",
                @"T:\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
                @"T:\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
                "W:tarefa UsbCeip falhou: O sistema nao pode encontrar o arquivo especificado." },
            new[] { "[5] Servicos de telemetria e lixo -> Manual",
                "S:DiagTrack=Manual", "S:dmwappushservice=Manual", "S:MapsBroker=Manual", "S:RetailDemo=Manual",
                "S:RemoteRegistry=Manual", "S:Fax=Manual" },
            new[] { "[6] Energia e desempenho",
                "M:ativaria Desempenho Maximo e desligaria economia USB/PCIe|plano Desempenho Maximo ativo; economia USB/PCIe desligada",
                @"R:HKLM:\SYSTEM\CurrentControlSet\Control\Power\PowerThrottling\PowerThrottlingOff=1",
                @"R:HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power\HiberbootEnabled=0" },
            new[] { "[7] VBS / Integridade de Memoria OFF (virtualizacao preservada)",
                @"R:HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\EnableVirtualizationBasedSecurity=0",
                @"R:HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity\Enabled=0" },
            new[] { "[8] GPU e jogos",
                @"R:HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\HwSchMode=2",
                @"R:HKCU:\Software\Microsoft\GameBar\AutoGameModeEnabled=1",
                @"R:HKCU:\Software\Microsoft\DirectX\UserGpuPreferences\DirectXUserGlobalSettings=SwapEffectUpgradeEnable=1;",
                @"R:HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\TdrDelay=10" },
            new[] { "[9] Memoria e SSD",
                @"R:HKLM:\SYSTEM\CurrentControlSet\Control\SvcHostSplitThresholdInKB=16777216",
                @"R:HKLM:\SYSTEM\CurrentControlSet\Control\FileSystem\NtfsMemoryUsage=2",
                @"E:FALHA ao gravar HKLM:\SYSTEM\CurrentControlSet\Control\FileSystem\NtfsDisableLastAccessUpdate : Acesso negado.",
                "M:SvcHost ajustado; SysMain/compressao conforme hardware; TRIM garantido|TRIM garantido (DisableDeleteNotify = 0)" },
            new[] { "[10] Rede",
                "M:autotuning normal, rss on, rsc off, economia da placa de rede off|autotuning normal, RSS ligado, RSC desligado",
                @"R:HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\NetworkThrottlingIndex=4294967295" },
            new[] { "[11] Interface e aparencia",
                @"R:HKCU:\Control Panel\Desktop\MenuShowDelay=0",
                @"R:HKCU:\Control Panel\Mouse\MouseSpeed=0",
                @"R:HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\HideFileExt=0",
                @"R:HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\LaunchTo=1",
                @"R:HKCU:\Software\Microsoft\Clipboard\EnableClipboardHistory=1" },
            new[] { "[12] Edge sem segundo plano",
                @"R:HKLM:\SOFTWARE\Policies\Microsoft\Edge\BackgroundModeEnabled=0",
                @"R:HKLM:\SOFTWARE\Policies\Microsoft\Edge\StartupBoostEnabled=0",
                @"R:HKLM:\SOFTWARE\Policies\Microsoft\Edge\HubsSidebarEnabled=0" },
            new[] { "[13] OneDrive e criptografia automatica",
                "M:desinstalaria o OneDrive (sem apagar suas pastas)|OneDrive desinstalado (suas pastas continuam)",
                @"R:HKLM:\SYSTEM\CurrentControlSet\Control\BitLocker\PreventDeviceEncryption=1" },
            new[] { "[14] Removendo bloatware (lista explicita)",
                "M:removeria: Clipchamp.Clipchamp, Microsoft.BingNews, Microsoft.BingWeather, Microsoft.MicrosoftSolitaireCollection|removido: Clipchamp.Clipchamp",
                "M:|removido: Microsoft.BingNews",
                "M:|removido: Microsoft.BingWeather",
                "W:App nao encontrado: Microsoft.MicrosoftSolitaireCollection (ja tinha sido removido)" },
        };

        static readonly string[] SimDesfazer =
        {
            @"OK|restaurado HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection\AllowTelemetry = 1",
            @"OK|removido (era criado) HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI\DisableAIDataAnalysis",
            @"OK|removido (era criado) HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI\DisableClickToDo",
            @"OK|removido (era criado) HKCU:\Software\Policies\Microsoft\Windows\WindowsCopilot\TurnOffWindowsCopilot",
            @"OK|restaurado HKCU:\Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo\Enabled = 1",
            @"OK|restaurado HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power\HiberbootEnabled = 1",
            @"OK|restaurado HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\EnableVirtualizationBasedSecurity = 1",
            @"OK|restaurado HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\HwSchMode = 1",
            @"OK|removido (era criado) HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\TdrDelay",
            @"OK|restaurado HKCU:\Control Panel\Desktop\MenuShowDelay = 400",
            @"OK|restaurado HKCU:\Control Panel\Mouse\MouseSpeed = 1",
            @"OK|restaurado HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\HideFileExt = 1",
            @"OK|removido (era criado) HKLM:\SOFTWARE\Policies\Microsoft\Edge\BackgroundModeEnabled",
            @"OK|removido (era criado) HKLM:\SOFTWARE\Policies\Microsoft\Edge\StartupBoostEnabled",
            "OK|servico DiagTrack -> Automatic",
            "OK|servico dmwappushservice -> Manual",
            "OK|servico MapsBroker -> Automatic",
            "OK|servico SysMain -> Automatic",
            "OK|tarefa reativada Microsoft Compatibility Appraiser",
            "OK|tarefa reativada Consolidator",
            "OK|compressao de memoria religada",
            "AVISO|App removido: Clipchamp.Clipchamp (reinstale pela Microsoft Store se precisar)",
            "AVISO|App removido: Microsoft.BingNews (reinstale pela Microsoft Store se precisar)",
            "AVISO|App removido: Microsoft.BingWeather (reinstale pela Microsoft Store se precisar)",
        };

        static string[] Roteiro(string modo, bool comErro)
        {
            List<string> l = new List<string>();
            DateTime h = DateTime.Now;
            bool previa = modo == "Mostrar";
            l.Add("===============================================================================");
            l.Add("  OTIMIZADOR WINDOWS  —  MODO: " + modo.ToUpperInvariant());
            l.Add("===============================================================================");
            l.Add(Fmt(ref h, "INFO", "Windows Microsoft Windows 11 Home build 26300.7309 | RAM 16GB | Notebook=False | SSD=True"));
            l.Add(Fmt(ref h, "INFO", @"Pasta desta execucao: C:\OtimizadorWin11\" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture)));
            if (previa) l.Add(Fmt(ref h, "AVISO", "MODO MOSTRAR: nada sera alterado. Use -Modo Aplicar para valer."));

            if (modo == "Desfazer")
            {
                l.Add("");
                l.Add("Revertendo pelo ledger (" + SimDesfazer.Length + " itens)...");
                foreach (string d in SimDesfazer)
                {
                    int p = d.IndexOf('|');
                    l.Add(Fmt(ref h, d.Substring(0, p), d.Substring(p + 1)));
                }
                l.Add("");
                l.Add("Desfazer concluido. Reinicie o PC. O ponto de restauracao tambem continua disponivel.");
                return l.ToArray();
            }

            foreach (string[] sec in SimSecoes)
            {
                l.Add("");
                l.Add(sec[0]);
                for (int n = 1; n < sec.Length; n++)
                {
                    string it = sec[n];
                    char tipo = it[0];
                    string corpo = it.Length > 2 ? it.Substring(2) : "";
                    if (tipo == 'R')
                    {
                        int eq = corpo.IndexOf('=');
                        string alvo = corpo.Substring(0, eq), valor = corpo.Substring(eq + 1);
                        bool texto = valor.Contains(";");
                        l.Add(previa ? Fmt(ref h, "MOSTRAR", "definir " + alvo + " = " + valor + (texto ? " (String)" : " (DWord)"))
                                     : Fmt(ref h, "OK", "OK " + alvo + " = " + valor));
                    }
                    else if (tipo == 'S')
                    {
                        int eq = corpo.IndexOf('=');
                        l.Add(Fmt(ref h, previa ? "MOSTRAR" : "OK", "servico " + corpo.Substring(0, eq) + " -> " + corpo.Substring(eq + 1)));
                    }
                    else if (tipo == 'T')
                    {
                        l.Add(previa ? Fmt(ref h, "MOSTRAR", "desativar tarefa " + corpo)
                                     : Fmt(ref h, "OK", "tarefa desativada: " + corpo.Substring(corpo.LastIndexOf('\\') + 1)));
                    }
                    else if (tipo == 'M')
                    {
                        int p = corpo.IndexOf('|');
                        string txt = previa ? corpo.Substring(0, p) : corpo.Substring(p + 1);
                        if (txt.Length > 0) l.Add(Fmt(ref h, previa ? "MOSTRAR" : "OK", txt));
                    }
                    else if (tipo == 'W') { if (!previa) l.Add(Fmt(ref h, "AVISO", corpo)); }
                    else if (tipo == 'E') { if (!previa && comErro) l.Add(Fmt(ref h, "ERRO", corpo)); }
                }
            }
            l.Add("");
            l.Add("CONCLUIDO (" + modo + ").");
            if (!previa)
            {
                l.Add(Fmt(ref h, "OK", @"Ledger de desfazer: C:\OtimizadorWin11\undo-ledger.json"));
                l.Add(Fmt(ref h, "OK", "Para reverter: rode o Otimizador-Windows.bat e escolha Desfazer (ou -Modo Desfazer)."));
                l.Add(Fmt(ref h, "AVISO", "REINICIE o computador para aplicar tudo."));
            }
            return l.ToArray();
        }
    }
}
