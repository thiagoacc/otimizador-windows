// Logica da gaveta Recursos Win 11 & ViVeTool (Zero Manutencao - 2 Pilares).
// C# 5 estrito (.NET Framework 4.8, csc.exe). Sem DLLs extras.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Otimizador
{
    public partial class JanelaPrincipal
    {
        MenuItem _itemViVe;
        Button _botaoVoltarViVe, _botaoSalvarCfr, _botaoRepararShellViVe, _botaoResetViVe, _botaoAplicarViVe,
               _botaoMarcarTodosViVe, _botaoLimparViVe;
        Grid _paginaViVe, _rodapeViVe;
        StackPanel _cabecalhoViVe;
        ScrollViewer _cartaoViVeEsq;
        Border _cartaoViVeDir, _bordaChipCanal, _bannerViVe;
        TextBlock _tituloModoViVe, _descModoViVe, _tagModoViVe, _textoVoltarViVe, _notaSegurancaViVe,
                  _tituloViVe, _subViVe,
                  _textoChipCanal, _textoChipFerramenta, _textoChipOverrides, _textoBannerViVe,
                  _tituloPilar1, _subPilar1, _rotuloCfrCi, _rotuloCfrTe, _avisoCfrUpdate,
                  _tituloPacoteVisual, _subPacoteVisual, _tituloPilar2, _subPilar2,
                  _placeholderIdsViVe, _textoValidacaoIds, _rotuloPersistencia, _rotuloOperacao, _textoAplicarViVe;
        ToggleButton _chaveCfrCi, _chaveCfrTe;
        TextBox _entradaIdsViVe;
        RadioButton _modoViVeRuntime, _modoViVeBoth, _acaoViVeAtivar, _acaoViVeResetar;
        ItemsControl _listaViVe;

        readonly ObservableCollection<ItemViVe> _itensViVe = new ObservableCollection<ItemViVe>();
        readonly HashSet<long> _viveBlacklist = new HashSet<long>();
        bool _viveAberto, _viveRodando, _viveToolInstalado, _viveUpdateTravado;
        string _viveJsonCache;
        int _viveLendo;
        string _viveCanal = "Retail";
        int _viveBuild = 26300, _viveUbr = 0, _viveOverrides8 = 0;

        static readonly long[] ViVeBlacklistPadrao = new long[]
        {
            44860385, 46591190, 47080059, 47508383, 47443885, 48789334, 50910371,
            49124644, 49559611, 51960011, 37634385, 29785184,
            49381526, 49082522, 48525682, 46560374, 42490626, 39894504, 43340570,
            52580348, 54621264, 54621188, 57751666, 57751687, 52799658,
            735209102, 1853569164, 156965516, 35681102, 3800498,
            38016753, 38029549, 38042933, 38042981, 38043368,
            61161244, 61160789, 61161304, 57048216, 57048237, 58988972, 58989177
        };

        void LigarViVe()
        {
            _itemViVe = N<MenuItem>("ItemViVe");
            _tituloModoViVe = N<TextBlock>("TituloModoViVe");
            _descModoViVe = N<TextBlock>("DescModoViVe");
            _tagModoViVe = N<TextBlock>("TagModoViVe");

            _paginaViVe = N<Grid>("PaginaViVe");
            _cabecalhoViVe = N<StackPanel>("CabecalhoViVe");
            _cartaoViVeEsq = N<ScrollViewer>("CartaoViVeEsq");
            _cartaoViVeDir = N<Border>("CartaoViVeDir");
            _rodapeViVe = N<Grid>("RodapeViVe");
            _botaoVoltarViVe = N<Button>("BotaoVoltarViVe");
            _textoVoltarViVe = N<TextBlock>("TextoVoltarViVe");
            _notaSegurancaViVe = N<TextBlock>("NotaSegurancaViVe");
            _tituloViVe = N<TextBlock>("TituloViVe");
            _subViVe = N<TextBlock>("SubViVe");
            _bordaChipCanal = N<Border>("BordaChipCanal");
            _textoChipCanal = N<TextBlock>("TextoChipCanal");
            _textoChipFerramenta = N<TextBlock>("TextoChipFerramenta");
            _textoChipOverrides = N<TextBlock>("TextoChipOverrides");
            _bannerViVe = N<Border>("BannerViVe");
            _textoBannerViVe = N<TextBlock>("TextoBannerViVe");

            _tituloPilar1 = N<TextBlock>("TituloPilar1");
            _subPilar1 = N<TextBlock>("SubPilar1");
            _rotuloCfrCi = N<TextBlock>("RotuloCfrCi");
            _rotuloCfrTe = N<TextBlock>("RotuloCfrTe");
            _chaveCfrCi = N<ToggleButton>("ChaveCfrCi");
            _chaveCfrTe = N<ToggleButton>("ChaveCfrTe");
            _avisoCfrUpdate = N<TextBlock>("AvisoCfrUpdate");
            _botaoSalvarCfr = N<Button>("BotaoSalvarCfr");

            _tituloPacoteVisual = N<TextBlock>("TituloPacoteVisual");
            _subPacoteVisual = N<TextBlock>("SubPacoteVisual");
            _botaoMarcarTodosViVe = N<Button>("BotaoMarcarTodosViVe");
            _botaoLimparViVe = N<Button>("BotaoLimparViVe");
            _listaViVe = N<ItemsControl>("ListaViVe");
            _listaViVe.ItemsSource = _itensViVe;

            _tituloPilar2 = N<TextBlock>("TituloPilar2");
            _subPilar2 = N<TextBlock>("SubPilar2");
            _placeholderIdsViVe = N<TextBlock>("PlaceholderIdsViVe");
            _entradaIdsViVe = N<TextBox>("EntradaIdsViVe");
            _textoValidacaoIds = N<TextBlock>("TextoValidacaoIds");
            _rotuloPersistencia = N<TextBlock>("RotuloPersistencia");
            _rotuloOperacao = N<TextBlock>("RotuloOperacao");
            _modoViVeRuntime = N<RadioButton>("ModoViVeRuntime");
            _modoViVeBoth = N<RadioButton>("ModoViVeBoth");
            _acaoViVeAtivar = N<RadioButton>("AcaoViVeAtivar");
            _acaoViVeResetar = N<RadioButton>("AcaoViVeResetar");

            _botaoRepararShellViVe = N<Button>("BotaoRepararShellViVe");
            _botaoResetViVe = N<Button>("BotaoResetViVe");
            _botaoAplicarViVe = N<Button>("BotaoAplicarViVe");
            _textoAplicarViVe = N<TextBlock>("TextoAplicarViVe");

            foreach (long id in ViVeBlacklistPadrao) _viveBlacklist.Add(id);
        }

        void EventosViVe()
        {
            _itemViVe.Click += delegate { AbrirViVe(); };
            _botaoVoltarViVe.Click += delegate { FecharViVe(); };
            _botaoMarcarTodosViVe.Click += delegate { MarcarReceitasViVe(true); };
            _botaoLimparViVe.Click += delegate { MarcarReceitasViVe(false); };
            _botaoSalvarCfr.Click += delegate { AoClicarSalvarCfr(); };
            _entradaIdsViVe.TextChanged += delegate
            {
                _placeholderIdsViVe.Visibility = string.IsNullOrEmpty(_entradaIdsViVe.Text) ? Visibility.Visible : Visibility.Collapsed;
                AtualizarValidacaoViVe();
            };
            _modoViVeRuntime.Checked += delegate { AtualizarValidacaoViVe(); };
            _modoViVeBoth.Checked += delegate { AtualizarValidacaoViVe(); };
            _acaoViVeAtivar.Checked += delegate { AtualizarValidacaoViVe(); };
            _acaoViVeResetar.Checked += delegate { AtualizarValidacaoViVe(); };
            _botaoAplicarViVe.Click += delegate { AoClicarAplicarViVe(); };
            _botaoResetViVe.Click += delegate { AoClicarResetViVe(); };
            _botaoRepararShellViVe.Click += delegate { AoClicarRepararShellViVe(); };
        }

        void MarcarReceitasViVe(bool marcar)
        {
            if (_viveRodando) return;
            int limite = _viveCanal == "Beta" ? 3 : 20;
            HashSet<long> usados = new HashSet<long>();
            foreach (ItemViVe it in _itensViVe)
            {
                if (!marcar || !it.PodeMarcar) { it.Marcado = false; continue; }
                HashSet<long> teste = new HashSet<long>(usados);
                if (it.PrereqIds != null) foreach (long p in it.PrereqIds) teste.Add(p);
                if (it.Ids != null) foreach (long f in it.Ids) teste.Add(f);
                if (teste.Count <= limite)
                {
                    it.Marcado = true;
                    usados = teste;
                }
                else it.Marcado = false;
            }
            AtualizarValidacaoViVe();
        }

        string TextoBotaoPrincipalPorModo(string modo)
        {
            if (_idioma == "es")
            {
                if (modo == "Aplicar") return "Optimizar ahora";
                if (modo == "Desfazer") return "Deshacer ahora";
                return "Ver vista previa";
            }
            if (_idioma == "en")
            {
                if (modo == "Aplicar") return "Optimize now";
                if (modo == "Desfazer") return "Undo now";
                return "View preview";
            }
            if (modo == "Aplicar") return "Otimizar agora";
            if (modo == "Desfazer") return "Desfazer agora";
            return "Ver prévia";
        }

        void AbrirViVe()
        {
            if (_viveAberto || _naAbertura || _modalAberto || _rodando || _acaoRodando || _paginaExec.Visibility == Visibility.Visible) return;
            Grid origem = PaginaAtual();
            ZerarPaginasSecundarias();
            _viveAberto = true;
            AtualizarSidebarAtiva("vive");
            IrPara(origem, _paginaViVe,
                new FrameworkElement[] { _cabecalhoViVe, _cartaoViVeEsq, _cartaoViVeDir, _rodapeViVe });
            if (!string.IsNullOrEmpty(_viveJsonCache))
            {
                AplicarDiagnosticoViVe(_viveJsonCache);
                PrecarregarDiagnosticoViVe();
            }
            else
            {
                CarregarDiagnosticoViVe();
            }
        }

        void PrecarregarDiagnosticoViVe()
        {
            if (Interlocked.Exchange(ref _viveLendo, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (_simular)
                    {
                        _viveJsonCache = "{\"Ambiente\":{\"Build\":26300,\"Ubr\":10253,\"DisplayVersion\":\"26H2\",\"Canal\":\"Retail\",\"CfrContinuousInnovation\":true,\"CfrTempEnterpriseControl\":true,\"UpdateTravado\":false,\"Overrides8Count\":0,\"ViVeToolInstalado\":false},\"Receitas\":[" +
                            "{\"Id\":\"start_26h2_custom\",\"Grupo\":\"iniciar\",\"Ids\":[61754985,61225604,61596616,61596617,61596618,61596619],\"PrereqIds\":[],\"Risco\":\"baixo-medio\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                            "{\"Id\":\"explorer_dark_extra\",\"Grupo\":\"explorer\",\"Ids\":[62261462,61372722],\"PrereqIds\":[],\"Risco\":\"baixo\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                            "{\"Id\":\"taskbar_compacta\",\"Grupo\":\"barra\",\"Ids\":[61090762],\"PrereqIds\":[],\"Risco\":\"baixo-medio\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                            "{\"Id\":\"taskbar_animacoes\",\"Grupo\":\"barra\",\"Ids\":[60511437],\"PrereqIds\":[],\"Risco\":\"baixo\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                            "{\"Id\":\"contexto_limpo_gerenciar\",\"Grupo\":\"contexto\",\"Ids\":[58423575,59764273],\"PrereqIds\":[],\"Risco\":\"baixo\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                            "{\"Id\":\"explorer_propriedades_winui\",\"Grupo\":\"explorer\",\"Ids\":[61483244,60490208],\"PrereqIds\":[],\"Risco\":\"baixo-medio\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                            "{\"Id\":\"taskbar_bateria_pct\",\"Grupo\":\"barra\",\"Ids\":[56328729],\"PrereqIds\":[],\"Risco\":\"baixo\",\"Aplicavel\":false,\"JaNativo\":false,\"Motivo\":\"Apenas dispositivos com bateria\"}," +
                            "{\"Id\":\"start_unificado_24h2\",\"Grupo\":\"iniciar\",\"Ids\":[47205210,49221331],\"PrereqIds\":[48433719],\"Risco\":\"baixo\",\"Aplicavel\":false,\"JaNativo\":true,\"Motivo\":\"Ja nativo nesta build\"}" +
                            "],\"BlacklistIds\":[]}";
                        return;
                    }
                    string saida = SaidaDe("-Acao DiagnosticarViVe -SemPausa", 45000);
                    string json = null;
                    if (!string.IsNullOrEmpty(saida))
                    {
                        foreach (string l in saida.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (l.StartsWith("VIVE_ESTADO ")) { json = l.Substring(12).Trim(); break; }
                        }
                    }
                    if (!string.IsNullOrEmpty(json))
                    {
                        _viveJsonCache = json;
                        string j = json;
                        UI(delegate { if (_viveAberto && !_viveRodando) AplicarDiagnosticoViVe(j); });
                    }
                }
                catch { }
                finally
                {
                    Interlocked.Exchange(ref _viveLendo, 0);
                }
            });
        }

        void FecharViVe()
        {
            if (!_viveAberto || _viveRodando) return;
            _viveAberto = false;
            AtualizarSidebarAtiva("inicio");
            IrPara(_paginaViVe, _paginaInicio, FilhosInicio());
        }

        void SetViVeBotoesEnabled(bool ativo)
        {
            bool podeCfr = ativo && _viveCanal != "Win10";
            bool podeExec = ativo && _viveCanal != "Win10" && _viveCanal != "Experimental";
            _chaveCfrCi.IsEnabled = podeCfr;
            _chaveCfrTe.IsEnabled = podeCfr;
            _botaoSalvarCfr.IsEnabled = podeCfr;
            _entradaIdsViVe.IsEnabled = podeExec;
            _botaoMarcarTodosViVe.IsEnabled = podeExec;
            _botaoLimparViVe.IsEnabled = podeExec;
            _modoViVeRuntime.IsEnabled = podeExec;
            _modoViVeBoth.IsEnabled = podeExec;
            _acaoViVeAtivar.IsEnabled = podeExec;
            _acaoViVeResetar.IsEnabled = podeExec;
            _botaoRepararShellViVe.IsEnabled = ativo;
            _botaoResetViVe.IsEnabled = ativo && _viveCanal != "Win10";
            if (!ativo) _botaoAplicarViVe.IsEnabled = false;
            else AtualizarValidacaoViVe();
        }

        void CarregarDiagnosticoViVe()
        {
            SetViVeBotoesEnabled(false);
            _textoChipCanal.Text = _idioma == "en" ? "Detecting build…" : (_idioma == "es" ? "Detectando compilación…" : "Detectando build…");

            if (_simular)
            {
                string fake = "{\"Ambiente\":{\"Build\":26300,\"Ubr\":10253,\"DisplayVersion\":\"26H2\",\"Canal\":\"Retail\",\"CfrContinuousInnovation\":true,\"CfrTempEnterpriseControl\":true,\"UpdateTravado\":false,\"Overrides8Count\":0,\"ViVeToolInstalado\":false},\"Receitas\":[" +
                    "{\"Id\":\"start_26h2_custom\",\"Grupo\":\"iniciar\",\"Ids\":[61754985,61225604,61596616,61596617,61596618,61596619],\"PrereqIds\":[],\"Risco\":\"baixo-medio\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                    "{\"Id\":\"explorer_dark_extra\",\"Grupo\":\"explorer\",\"Ids\":[62261462,61372722],\"PrereqIds\":[],\"Risco\":\"baixo\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                    "{\"Id\":\"taskbar_compacta\",\"Grupo\":\"barra\",\"Ids\":[61090762],\"PrereqIds\":[],\"Risco\":\"baixo-medio\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                    "{\"Id\":\"taskbar_animacoes\",\"Grupo\":\"barra\",\"Ids\":[60511437],\"PrereqIds\":[],\"Risco\":\"baixo\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                    "{\"Id\":\"contexto_limpo_gerenciar\",\"Grupo\":\"contexto\",\"Ids\":[58423575,59764273],\"PrereqIds\":[],\"Risco\":\"baixo\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                    "{\"Id\":\"explorer_propriedades_winui\",\"Grupo\":\"explorer\",\"Ids\":[61483244,60490208],\"PrereqIds\":[],\"Risco\":\"baixo-medio\",\"Aplicavel\":true,\"JaNativo\":false,\"Motivo\":\"\"}," +
                    "{\"Id\":\"taskbar_bateria_pct\",\"Grupo\":\"barra\",\"Ids\":[56328729],\"PrereqIds\":[],\"Risco\":\"baixo\",\"Aplicavel\":false,\"JaNativo\":false,\"Motivo\":\"Apenas dispositivos com bateria\"}," +
                    "{\"Id\":\"start_unificado_24h2\",\"Grupo\":\"iniciar\",\"Ids\":[47205210,49221331],\"PrereqIds\":[48433719],\"Risco\":\"baixo\",\"Aplicavel\":false,\"JaNativo\":true,\"Motivo\":\"Ja nativo nesta build\"}" +
                    "],\"BlacklistIds\":[]}";
                AplicarDiagnosticoViVe(fake);
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                string saida = SaidaDe("-Acao DiagnosticarViVe -SemPausa", 45000);
                string json = null;
                if (!string.IsNullOrEmpty(saida))
                {
                    foreach (string l in saida.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (l.StartsWith("VIVE_ESTADO ")) { json = l.Substring(12).Trim(); break; }
                    }
                }
                UI(delegate
                {
                    if (!string.IsNullOrEmpty(json)) _viveJsonCache = json;
                    AplicarDiagnosticoViVe(json);
                });
            });
        }

        void AplicarDiagnosticoViVe(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                _textoChipCanal.Text = _idioma == "en" ? "Read failed" : (_idioma == "es" ? "Error al leer" : "Falha na leitura");
                _textoChipCanal.Foreground = Pinceis.Ambar;
                SetViVeBotoesEnabled(true);
                return;
            }

            _viveBuild = JsonInt(json, "Build", 26300);
            _viveUbr = JsonInt(json, "Ubr", 0);
            _viveCanal = JsonStr(json, "Canal", "Retail");
            _viveOverrides8 = JsonInt(json, "Overrides8Count", 0);
            _viveToolInstalado = JsonBool(json, "ViVeToolInstalado", false);
            _viveUpdateTravado = JsonBool(json, "UpdateTravado", false);
            bool cfrCi = JsonBool(json, "CfrContinuousInnovation", false);
            bool cfrTe = JsonBool(json, "CfrTempEnterpriseControl", false);

            _chaveCfrCi.IsChecked = cfrCi;
            _chaveCfrTe.IsChecked = cfrTe;

            // Blacklist recebida do backend (soma com fallback)
            Match mBl = Regex.Match(json, "\"BlacklistIds\"\\s*:\\s*\\[([^\\]]*)\\]");
            if (mBl.Success)
            {
                foreach (Match nm in Regex.Matches(mBl.Groups[1].Value, "\\d+"))
                {
                    long v;
                    if (long.TryParse(nm.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                        _viveBlacklist.Add(v);
                }
            }

            // Chips de status
            string canalTxt = _viveCanal == "Win10" ? "Windows 10" : ("Win 11 " + _viveBuild + "." + _viveUbr + " · " + _viveCanal);
            _textoChipCanal.Text = canalTxt;
            if (_viveCanal == "Retail")
            {
                _bordaChipCanal.Background = Pinceis.Ca(0x24, 0x34, 0xD3, 0x99);
                _textoChipCanal.Foreground = Pinceis.Verde;
            }
            else if (_viveCanal == "ReleasePreview" || _viveCanal == "Beta")
            {
                _bordaChipCanal.Background = Pinceis.Ca(0x28, 0xFB, 0xBF, 0x24);
                _textoChipCanal.Foreground = Pinceis.Ambar;
            }
            else
            {
                _bordaChipCanal.Background = Pinceis.Ca(0x2A, 0xF8, 0x71, 0x71);
                _textoChipCanal.Foreground = Pinceis.Vermelho;
            }

            _textoChipOverrides.Text = "Overrides\\8: " + _viveOverrides8;
            AtualizarTextoChipsViVe();

            // Banner contextual por canal / Update
            string banner = "";
            if (_viveCanal == "Win10")
                banner = _idioma == "en" ? "Module exclusive to Windows 11. Actions are disabled on Windows 10." :
                         (_idioma == "es" ? "Módulo exclusivo de Windows 11. Acciones bloqueadas en Windows 10." :
                         "Módulo exclusivo do Windows 11. Ações bloqueadas no Windows 10.");
            else if (_viveCanal == "Experimental")
                banner = _idioma == "en" ? "Experimental channel detected: read-only & rescue mode. Applying new flags is blocked." :
                         (_idioma == "es" ? "Canal Experimental detectado: solo lectura y rescate. Aplicar flags nuevas está bloqueado." :
                         "Canal Experimental detectado: somente consulta e resgate. Aplicação de novas flags bloqueada.");
            else if (_viveCanal == "Beta")
                banner = _idioma == "en" ? "Beta channel detected: limited to 3 IDs per run with mandatory backup." :
                         (_idioma == "es" ? "Canal Beta detectado: máximo 3 IDs por ejecución con respaldo obligatorio." :
                         "Canal Beta detectado: limite de 3 IDs por execução com backup obrigatório.");

            _bannerViVe.Visibility = string.IsNullOrEmpty(banner) ? Visibility.Collapsed : Visibility.Visible;
            _textoBannerViVe.Text = banner;

            _avisoCfrUpdate.Text = _viveUpdateTravado
                ? (_idioma == "en" ? "Windows Update is locked; unlock it to receive official updates." :
                  (_idioma == "es" ? "Windows Update está bloqueado; desbloquéalo para recibir novedades oficiales." :
                   "Windows Update travado: destrave para receber novidades oficiais."))
                : "";

            // Popular receitas visuais (seguras e compativeis ja vem pre-marcadas dentro do limite do canal)
            _itensViVe.Clear();
            int limitePre = _viveCanal == "Beta" ? 3 : 20;
            HashSet<long> preIds = new HashSet<long>();
            Match mRec = Regex.Match(json, "\"Receitas\"\\s*:\\s*\\[(.*)\\]\\s*,\\s*\"BlacklistIds\"");
            if (mRec.Success)
            {
                foreach (Match obj in Regex.Matches(mRec.Groups[1].Value, "\\{[^\\}]+\\}"))
                {
                    string s = obj.Value;
                    string id = JsonStr(s, "Id", "");
                    if (string.IsNullOrEmpty(id)) continue;
                    string grupo = JsonStr(s, "Grupo", "");
                    string risco = JsonStr(s, "Risco", "baixo");
                    bool aplic = JsonBool(s, "Aplicavel", false);
                    bool nativo = JsonBool(s, "JaNativo", false);
                    string motivo = JsonStr(s, "Motivo", "");
                    long[] ids = JsonLongArray(s, "Ids");
                    long[] prereqs = JsonLongArray(s, "PrereqIds");

                    ItemViVe item = new ItemViVe();
                    item.Id = id;
                    item.Grupo = grupo;
                    item.Risco = risco;
                    item.Ids = ids;
                    item.PrereqIds = prereqs;
                    item.IdsTexto = "IDs: " + FormatarIds(ids, prereqs);
                    item.Aplicavel = aplic;
                    item.JaNativo = nativo;
                    item.Motivo = motivo;
                    item.PodeMarcar = aplic && _viveCanal != "Win10" && _viveCanal != "Experimental";
                    item.OpacidadeItem = item.PodeMarcar ? 1.0 : 0.56;
                    if (item.PodeMarcar)
                    {
                        HashSet<long> teste = new HashSet<long>(preIds);
                        if (prereqs != null) foreach (long p in prereqs) teste.Add(p);
                        if (ids != null) foreach (long f in ids) teste.Add(f);
                        if (teste.Count <= limitePre)
                        {
                            item.Marcado = true;
                            preIds = teste;
                        }
                    }
                    AplicarTextoReceitaViVe(item);
                    item.PropertyChanged += delegate (object sender, PropertyChangedEventArgs e)
                    {
                        if (e.PropertyName == "Marcado") AtualizarValidacaoViVe();
                    };
                    _itensViVe.Add(item);
                }
            }

            SetViVeBotoesEnabled(true);
            AtualizarValidacaoViVe();
        }

        void AtualizarTextoChipsViVe()
        {
            if (_textoChipFerramenta == null) return;
            if (_viveToolInstalado)
                _textoChipFerramenta.Text = _idioma == "en" ? "ViVeTool v0.3.4: ready" : (_idioma == "es" ? "ViVeTool v0.3.4: listo" : "ViVeTool v0.3.4: pronto");
            else
                _textoChipFerramenta.Text = _idioma == "en" ? "ViVeTool: on demand (GitHub)" : (_idioma == "es" ? "ViVeTool: bajo demanda (GitHub)" : "ViVeTool: sob demanda (GitHub)");
        }

        void AplicarTextoReceitaViVe(ItemViVe item)
        {
            string nome = item.Id, desc = "";
            if (_idioma == "en")
            {
                switch (item.Id)
                {
                    case "start_26h2_custom": nome = "Customizable Start Menu (26H2)"; desc = "Small/Large/Auto layout, Pinned/Recent toggles and hide profile picture."; break;
                    case "explorer_dark_extra": nome = "Extra Dark Mode"; desc = "Dark theme in Task Manager 'Run new task' and white-flash fix in Open/Save."; break;
                    case "taskbar_compacta": nome = "Compact Taskbar"; desc = "Smaller buttons on the Windows 11 taskbar."; break;
                    case "taskbar_animacoes": nome = "Smooth Taskbar Thumbnail Animations"; desc = "Updated preview transitions when hovering taskbar icons."; break;
                    case "contexto_limpo_gerenciar": nome = "Clean Context Menu ('Manage')"; desc = "Groups secondary options under Manage and refreshes 'Open with' icons."; break;
                    case "explorer_propriedades_winui": nome = "WinUI File Properties"; desc = "Modern File Properties dialog in WinUI."; break;
                    case "taskbar_bateria_pct": nome = "Taskbar Battery Percentage"; desc = "Shows battery percentage directly on the taskbar (laptops only)."; break;
                    case "start_unificado_24h2": nome = "Unified Start Menu (24H2/25H2)"; desc = "Single-scroll categorized Start Menu for older 24H2/25H2 builds."; break;
                    case "explorer_dark_legado": nome = "Legacy Dialogs Dark Mode"; desc = "Dark mode in Copy/Delete/Run/Folder Options dialogs (24H2/25H2)."; break;
                    case "explorer_drag_tray": nome = "Explorer Drag Share Tray"; desc = "Top share tray when dragging files (24H2/25H2)."; break;
                }
            }
            else if (_idioma == "es")
            {
                switch (item.Id)
                {
                    case "start_26h2_custom": nome = "Menú Inicio personalizable (26H2)"; desc = "Tamaños Pequeño/Grande/Auto, control de Fijados/Recientes y ocultar foto."; break;
                    case "explorer_dark_extra": nome = "Modo Oscuro extra"; desc = "Tema oscuro en 'Ejecutar nueva tarea' y menos destello blanco al Abrir/Guardar."; break;
                    case "taskbar_compacta": nome = "Barra de tareas compacta"; desc = "Botones más pequeños en la barra de tareas."; break;
                    case "taskbar_animacoes": nome = "Animaciones suaves en miniaturas"; desc = "Transiciones modernas al pasar el mouse sobre la barra."; break;
                    case "contexto_limpo_gerenciar": nome = "Menú contextual limpio ('Administrar')"; desc = "Agrupa opciones secundarias e iconos modernos en 'Abrir con'."; break;
                    case "explorer_propriedades_winui": nome = "Propiedades de archivo en WinUI"; desc = "Ventana moderna de Propiedades en WinUI."; break;
                    case "taskbar_bateria_pct": nome = "Porcentaje de batería en la barra"; desc = "Muestra el porcentaje de batería (solo portátiles)."; break;
                    case "start_unificado_24h2": nome = "Menú Inicio unificado (24H2/25H2)"; desc = "Inicio unificado con categorías para 24H2/25H2 anteriores."; break;
                    case "explorer_dark_legado": nome = "Modo Oscuro en diálogos heredados"; desc = "Modo oscuro al copiar/eliminar/Ejecutar (24H2/25H2)."; break;
                    case "explorer_drag_tray": nome = "Bandeja de compartir al arrastrar"; desc = "Bandeja superior al arrastrar archivos (24H2/25H2)."; break;
                }
            }
            else
            {
                switch (item.Id)
                {
                    case "start_26h2_custom": nome = "Menu Iniciar personalizável (26H2)"; desc = "Tamanhos Pequeno/Grande/Auto, controle de Fixados/Recentes e ocultar foto."; break;
                    case "explorer_dark_extra": nome = "Modo Escuro extra"; desc = "Tema escuro no 'Criar nova tarefa' do Gerenciador e fix de flash branco em Abrir/Salvar."; break;
                    case "taskbar_compacta": nome = "Barra de Tarefas compacta"; desc = "Botões menores na barra de tarefas do Windows 11."; break;
                    case "taskbar_animacoes": nome = "Animações suaves nas miniaturas"; desc = "Novas transições ao passar o mouse nos ícones da barra."; break;
                    case "contexto_limpo_gerenciar": nome = "Menu de contexto limpo ('Gerenciar')"; desc = "Agrupa itens secundários e moderniza ícones do 'Abrir com'."; break;
                    case "explorer_propriedades_winui": nome = "Propriedades de Arquivo em WinUI"; desc = "Nova janela moderna de Propriedades de Arquivo em WinUI."; break;
                    case "taskbar_bateria_pct": nome = "Porcentagem de bateria na barra"; desc = "Exibe porcentagem da bateria (somente notebook/UPS)."; break;
                    case "start_unificado_24h2": nome = "Menu Iniciar unificado (24H2/25H2)"; desc = "Iniciar com rolagem única e categorias para 24H2/25H2 antigas."; break;
                    case "explorer_dark_legado": nome = "Modo Escuro em diálogos legados"; desc = "Tema escuro em copiar/excluir/Executar (24H2/25H2)."; break;
                    case "explorer_drag_tray": nome = "Bandeja de arrastar arquivos"; desc = "Bandeja rápida no topo ao arrastar arquivos (24H2/25H2)."; break;
                }
            }

            item.Nome = nome;
            item.Descricao = desc;
            if (item.JaNativo)
            {
                item.BadgeTexto = _idioma == "en" ? "Already native" : (_idioma == "es" ? "Ya nativo" : "Já nativo");
                item.CorBadge = Pinceis.Texto2;
                item.FundoBadge = Pinceis.Ca(0x1E, 0xFF, 0xFF, 0xFF);
            }
            else if (!item.Aplicavel)
            {
                string mot = item.Motivo ?? "";
                if (mot.IndexOf("bateria", StringComparison.OrdinalIgnoreCase) >= 0)
                    mot = _idioma == "en" ? "Battery devices only" : (_idioma == "es" ? "Solo dispositivos con batería" : "Apenas dispositivos com bateria");
                item.BadgeTexto = string.IsNullOrEmpty(mot)
                    ? (_idioma == "en" ? "Unavailable" : (_idioma == "es" ? "No disponible" : "Indisponível"))
                    : mot;
                item.CorBadge = Pinceis.Ambar;
                item.FundoBadge = Pinceis.Ca(0x22, 0xFB, 0xBF, 0x24);
            }
            else
            {
                item.BadgeTexto = _idioma == "en" ? "Safe · Compatible" : (_idioma == "es" ? "Seguro · Compatible" : "Seguro · Compatível");
                item.CorBadge = Pinceis.Verde;
                item.FundoBadge = Pinceis.Ca(0x24, 0x34, 0xD3, 0x99);
            }
        }

        List<long> ColetarIdsSelecionados(out string erro)
        {
            erro = null;
            List<long> lista = new List<long>();
            foreach (ItemViVe item in _itensViVe)
            {
                if (!item.Marcado || !item.PodeMarcar) continue;
                if (item.PrereqIds != null)
                    foreach (long pid in item.PrereqIds) if (!lista.Contains(pid)) lista.Add(pid);
                if (item.Ids != null)
                    foreach (long fid in item.Ids) if (!lista.Contains(fid)) lista.Add(fid);
            }

            string manual = (_entradaIdsViVe.Text ?? "").Trim();
            if (manual.Length > 0)
            {
                string[] partes = Regex.Split(manual, @"[\s,;]+");
                foreach (string p in partes)
                {
                    if (string.IsNullOrEmpty(p)) continue;
                    long num;
                    if (!Regex.IsMatch(p, @"^\d+$") || !long.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out num))
                    {
                        erro = (_idioma == "en" ? "Invalid ID format: " : (_idioma == "es" ? "Formato inválido: " : "Formato inválido: ")) + p;
                        return lista;
                    }
                    if (num < 100000 || num > 4294967295)
                    {
                        erro = "ID " + num + (_idioma == "en" ? " out of valid range." : (_idioma == "es" ? " fuera de rango válido." : " fora da faixa válida."));
                        return lista;
                    }
                    if (_viveBlacklist.Contains(num))
                    {
                        erro = "ID " + num + (_idioma == "en" ? " blocked by safety Blacklist." : (_idioma == "es" ? " bloqueado por la Blacklist de seguridad." : " bloqueado pela Blacklist de segurança."));
                        return lista;
                    }
                    if (!lista.Contains(num)) lista.Add(num);
                }
            }

            int limite = _viveCanal == "Beta" ? 3 : 20;
            if (lista.Count > limite)
            {
                erro = (_idioma == "en" ? "Limit exceeded: max " : (_idioma == "es" ? "Límite excedido: máximo " : "Limite excedido: máximo ")) + limite + " IDs (" + _viveCanal + ").";
            }
            return lista;
        }

        void AtualizarValidacaoViVe()
        {
            if (_botaoAplicarViVe == null) return;
            string erro;
            List<long> ids = ColetarIdsSelecionados(out erro);
            bool bloqueadoCanal = _viveCanal == "Win10" || _viveCanal == "Experimental";

            if (!string.IsNullOrEmpty(erro))
            {
                _textoValidacaoIds.Text = erro;
                _textoValidacaoIds.Foreground = Pinceis.Vermelho;
                _botaoAplicarViVe.IsEnabled = false;
            }
            else if (ids.Count > 0)
            {
                string modoTxt = _modoViVeBoth.IsChecked == true ? "both" : "runtime";
                string opTxt = _acaoViVeResetar.IsChecked == true ? "reset" : "enable";
                _textoValidacaoIds.Text = ids.Count + " ID(s) · " + opTxt + " · " + modoTxt;
                _textoValidacaoIds.Foreground = Pinceis.Verde;
                _botaoAplicarViVe.IsEnabled = !_viveRodando && !bloqueadoCanal;
            }
            else
            {
                _textoValidacaoIds.Text = "";
                _botaoAplicarViVe.IsEnabled = false;
            }

            string rot = _acaoViVeResetar.IsChecked == true
                ? (_idioma == "en" ? "Reset (" : (_idioma == "es" ? "Restablecer (" : "Resetar ("))
                : (_idioma == "en" ? "Apply (" : (_idioma == "es" ? "Aplicar (" : "Aplicar ("));
            _textoAplicarViVe.Text = rot + ids.Count + ")";
        }

        static string CaminhoViVeConfig()
        {
            string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OtimizadorWin11App");
            Directory.CreateDirectory(dir);
            return System.IO.Path.Combine(dir, "vive-op.json");
        }

        void AoClicarSalvarCfr()
        {
            if (_viveRodando || _viveCanal == "Win10") return;
            bool ci = _chaveCfrCi.IsChecked == true;
            bool te = _chaveCfrTe.IsChecked == true;
            if (_simular)
            {
                MostrarAviso("\uE73E", Pinceis.Verde, _idioma == "en" ? "Simulation: official Microsoft CFR preferences saved." :
                    (_idioma == "es" ? "Simulación: preferencias oficiales de Microsoft guardadas." : "Simulação: preferências oficiais da Microsoft salvas."));
                return;
            }
            string cfgPath = CaminhoViVeConfig();
            string payload = "{\"CfrOficial\":{\"ContinuousInnovation\":" + (ci ? "true" : "false") + ",\"TempEnterpriseControl\":" + (te ? "true" : "false") + "}}";
            try { File.WriteAllText(cfgPath, payload, new UTF8Encoding(false)); } catch { return; }

            _viveRodando = true;
            SetViVeBotoesEnabled(false);
            MostrarAviso("\uE916", R("Acento"), _idioma == "en" ? "Saving official Microsoft preferences…" :
                (_idioma == "es" ? "Guardando preferencias oficiales…" : "Salvando preferências oficiais da Microsoft…"));

            ThreadPool.QueueUserWorkItem(delegate
            {
                int cod = SaidaCodigo("-Modo Aplicar -Acao AplicarCfrOficial -Config \"" + cfgPath + "\" -SemPausa", 30000);
                UI(delegate
                {
                    _viveRodando = false;
                    if (cod == 0)
                    {
                        DefinirLedger(true);
                        MostrarAviso("\uE73E", Pinceis.Verde, _idioma == "en" ? "Official preferences saved (reversible via Undo)." :
                            (_idioma == "es" ? "Preferencias oficiales guardadas (reversible en Deshacer)." : "Preferências oficiais salvas e registradas no Desfazer."));
                    }
                    else
                    {
                        MostrarAviso("\uE7BA", Pinceis.Ambar, _idioma == "en" ? "Failed to save official preferences." :
                            (_idioma == "es" ? "Error al guardar preferencias oficiales." : "Falha ao salvar preferências oficiais. Veja os logs."));
                    }
                    CarregarDiagnosticoViVe();
                });
            });
        }

        void AoClicarAplicarViVe()
        {
            if (_viveRodando) return;
            string erro;
            List<long> ids = ColetarIdsSelecionados(out erro);
            if (!string.IsNullOrEmpty(erro) || ids.Count == 0) return;

            string op = _acaoViVeResetar.IsChecked == true ? "reset" : "enable";
            string store = _modoViVeBoth.IsChecked == true ? "both" : "runtime";
            string idsStr = string.Join(", ", ids.ConvertAll<string>(delegate (long x) { return x.ToString(CultureInfo.InvariantCulture); }).ToArray());

            List<Chip> resumo = new List<Chip>();
            resumo.Add(new Chip(Pinceis.Verde, null, ids.Count + " ID(s)"));
            string chipModo = store == "runtime"
                ? (_idioma == "en" ? "Runtime (memory)" : (_idioma == "es" ? "En memoria (runtime)" : "Runtime (memória)"))
                : (_idioma == "en" ? "Persistent (boot)" : (_idioma == "es" ? "Persistente (arranque)" : "Persistente (boot)"));
            resumo.Add(new Chip(store == "runtime" ? Pinceis.Verde : Pinceis.Ambar, null, chipModo));
            resumo.Add(new Chip(Pinceis.Texto2, null, _idioma == "en" ? "Overrides\\8 only" : (_idioma == "es" ? "Solo Overrides\\8" : "Overrides\\8 apenas")));

            string dlNota = _viveToolInstalado ? "" :
                (_idioma == "en" ? "\n\nOfficial ViVeTool v0.3.4 will be downloaded from GitHub (SHA-256 verified)." :
                (_idioma == "es" ? "\n\nViVeTool v0.3.4 oficial se descargará de GitHub (verificado por SHA-256)." :
                 "\n\nO ViVeTool v0.3.4 oficial será baixado do GitHub (validado por SHA-256)."));
            string texto = _idioma == "en"
                ? ("IDs: " + idsStr + "\n\nBefore changing any flag, the app creates a Restore Point, an exclusive Overrides\\8 backup and the offline rescue script " + PastaNoTexto + "\\RESGATE-WINRE-VIVE.bat (Overrides\\4 and LastKnownGood are never touched)." + dlNota)
                : (_idioma == "es"
                ? ("IDs: " + idsStr + "\n\nAntes de cambiar cualquier flag, la app crea un Punto de Restauración, respaldo exclusivo de Overrides\\8 y el script offline " + PastaNoTexto + "\\RESGATE-WINRE-VIVE.bat (Overrides\\4 y LastKnownGood nunca se tocan)." + dlNota)
                : ("IDs: " + idsStr + "\n\nAntes de alterar qualquer flag, o app cria Ponto de Restauração, backup exclusivo de Overrides\\8 e o script offline " + PastaNoTexto + "\\RESGATE-WINRE-VIVE.bat (Overrides\\4 e LastKnownGood nunca são tocados)." + dlNota));

            string tit = op == "reset"
                ? (_idioma == "en" ? "Reset selected IDs?" : (_idioma == "es" ? "¿Restablecer IDs seleccionados?" : "Resetar IDs selecionados?"))
                : (_idioma == "en" ? "Apply IDs with protection?" : (_idioma == "es" ? "¿Aplicar IDs con protección?" : "Aplicar IDs com blindagem?"));
            string desl = op == "reset"
                ? (_idioma == "en" ? "Slide to reset IDs" : (_idioma == "es" ? "Desliza para restablecer IDs" : "Deslize para resetar IDs"))
                : (_idioma == "en" ? "Slide to apply with backup" : (_idioma == "es" ? "Desliza para aplicar con respaldo" : "Deslize para aplicar com backup"));

            AbrirModal(new Modal
            {
                Icone = "\uE771",
                Cor = store == "both" ? DegradeAmbar : R("Acento"),
                Titulo = tit,
                Texto = texto,
                Resumo = resumo,
                Deslizar = true,
                TextoDeslize = desl,
                Secundario = _idioma == "en" ? "Cancel" : (_idioma == "es" ? "Cancelar" : "Cancelar"),
                AoPrimario = delegate { ExecutarAplicarViVe(op, store, ids); },
                AoSecundario = delegate { }
            });
        }

        void ExecutarAplicarViVe(string op, string store, List<long> ids)
        {
            if (_simular)
            {
                MostrarAviso("\uE73E", Pinceis.Verde, "Simulação: " + ids.Count + " ID(s) (" + op + " / " + store + ") — nada alterado.");
                return;
            }
            string cfgPath = CaminhoViVeConfig();
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ViVe\":{\"Action\":\"").Append(op).Append("\",\"Store\":\"").Append(store).Append("\",\"Ids\":[");
            for (int i = 0; i < ids.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(ids[i].ToString(CultureInfo.InvariantCulture));
            }
            sb.Append("]}}");
            try { File.WriteAllText(cfgPath, sb.ToString(), new UTF8Encoding(false)); } catch { return; }

            _viveRodando = true;
            SetViVeBotoesEnabled(false);
            MostrarAviso("\uE916", R("Acento"), "Aplicando IDs com defesa em 4 camadas…");

            ThreadPool.QueueUserWorkItem(delegate
            {
                int cod = SaidaCodigo("-Modo Aplicar -Acao AplicarViVe -Config \"" + cfgPath + "\" -SemPausa -ConfirmarDownload", 240000);
                UI(delegate
                {
                    _viveRodando = false;
                    if (cod == 0)
                    {
                        DefinirLedger(true);
                        foreach (ItemViVe it in _itensViVe) it.Marcado = false;
                        _entradaIdsViVe.Text = "";
                        MostrarAviso("\uE73E", Pinceis.Verde, store == "runtime"
                            ? "Aplicado em memória (runtime). Ao reiniciar volta ao padrão."
                            : "Aplicado em Overrides\\8 com backup e RESGATE-WINRE-VIVE.bat. Reinicie o PC.");
                    }
                    else
                    {
                        MostrarAviso("\uE7BA", Pinceis.Ambar, "A operação falhou ou foi bloqueada por segurança. Veja a pasta de logs.");
                    }
                    CarregarDiagnosticoViVe();
                });
            });
        }

        void AoClicarResetViVe()
        {
            if (_viveRodando || _viveCanal == "Win10") return;
            AbrirModal(new Modal
            {
                Icone = "\uE777",
                Cor = DegradeVermelho,
                Titulo = _idioma == "en" ? "Safe ViVeTool Reset?" : (_idioma == "es" ? "¿Restablecimiento seguro ViVeTool?" : "Reset Seguro ViVeTool?"),
                Texto = "Limpa APENAS a camada 8 (Overrides\\8 — User), preservando 100% intactos Overrides\\4 (Microsoft), KIR e LastKnownGood. Um backup é gravado antes.",
                Deslizar = true,
                TextoDeslize = "Deslize para limpar Overrides\\8",
                Secundario = "Cancelar",
                AoPrimario = delegate
                {
                    if (_simular)
                    {
                        MostrarAviso("\uE73E", Pinceis.Verde, "Simulação: Reset Seguro de Overrides\\8 concluído.");
                        return;
                    }
                    string cfgPath = CaminhoViVeConfig();
                    try { File.WriteAllText(cfgPath, "{\"ViVe\":{\"ResetMode\":\"user_all\"}}", new UTF8Encoding(false)); } catch { return; }
                    _viveRodando = true;
                    SetViVeBotoesEnabled(false);
                    MostrarAviso("\uE916", R("Acento"), "Executando Reset Seguro de Overrides\\8…");
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        int cod = SaidaCodigo("-Modo Aplicar -Acao ResetarViVe -Config \"" + cfgPath + "\" -SemPausa", 120000);
                        UI(delegate
                        {
                            _viveRodando = false;
                            if (cod == 0) MostrarAviso("\uE73E", Pinceis.Verde, "Overrides\\8 limpo com segurança (Overrides\\4 preservado). Reinicie o PC.");
                            else MostrarAviso("\uE7BA", Pinceis.Ambar, "Reset Seguro falhou. Veja a pasta de logs.");
                            CarregarDiagnosticoViVe();
                        });
                    });
                },
                AoSecundario = delegate { }
            });
        }

        void AoClicarRepararShellViVe()
        {
            if (_viveRodando) return;
            AbrirModal(new Modal
            {
                Icone = "\uE90F",
                Cor = R("Acento"),
                Titulo = _idioma == "en" ? "Repair Windows Shell?" : (_idioma == "es" ? "¿Reparar Shell de Windows?" : "Reparar Shell do Windows?"),
                Texto = "Restaura Win+V (histórico da área de transferência), serviços de notificações/entrada e reinicia o Explorer de forma limpa.",
                Primario = _idioma == "en" ? "Repair now" : (_idioma == "es" ? "Reparar ahora" : "Reparar agora"),
                Secundario = "Cancelar",
                AoPrimario = delegate
                {
                    if (_simular)
                    {
                        MostrarAviso("\uE73E", Pinceis.Verde, "Simulação: Shell e Win+V reparados.");
                        return;
                    }
                    _viveRodando = true;
                    SetViVeBotoesEnabled(false);
                    MostrarAviso("\uE916", R("Acento"), "Reparando Shell e Explorer…");
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        int cod = SaidaCodigo("-Modo Aplicar -Acao RepararShellViVe -SemPausa", 60000);
                        UI(delegate
                        {
                            _viveRodando = false;
                            if (cod == 0) MostrarAviso("\uE73E", Pinceis.Verde, "Shell e Win+V reparados com segurança.");
                            else MostrarAviso("\uE7BA", Pinceis.Ambar, "Não foi possível completar o reparo do Shell.");
                            SetViVeBotoesEnabled(true);
                        });
                    });
                },
                AoSecundario = delegate { }
            });
        }

        void AplicarIdiomaViVe(string cod)
        {
            if (_itemViVe == null) return;
            if (cod == "es")
            {
                _itemViVe.Header = "Funciones Nuevas (Win 11)";
                _tituloModoViVe.Text = "Funciones Nuevas";
                _descModoViVe.Text = "Activa funciones extra, ajustes visuales y flags de Windows 11.";
                _tagModoViVe.Text = "Windows 11 · Flags";
                _textoVoltarViVe.Text = "Volver";
                _tituloViVe.Text = "Funciones Nuevas de Windows 11";
                _subViVe.Text = "Activa funciones extra y ajustes visuales de Windows 11 con respaldo automático.";
                _tituloPilar1.Text = "1. Desbloqueo Oficial Microsoft";
                _subPilar1.Text = "100% offline, sin ViVeTool y cero riesgo. Coloca el PC en la primera fila oficial de Microsoft.";
                _rotuloCfrCi.Text = "Anticipar novedades oficiales";
                _rotuloCfrTe.Text = "Liberar funciones integradas de la compilación";
                _botaoSalvarCfr.Content = "Guardar oficiales";
                _tituloPacoteVisual.Text = "Interfaz y diseño seguros";
                _subPacoteVisual.Text = "Los ajustes seguros y compatibles ya vienen marcados para aplicar directo. Lo ya nativo queda bloqueado.";
                _botaoMarcarTodosViVe.Content = "Marcar todos";
                _botaoLimparViVe.Content = "Limpiar";
                _tituloPilar2.Text = "2. Campo ID Manual Blindado";
                _subPilar2.Text = "Pega 1 o más Feature IDs (ej.: 62261462, 61372722). Blacklist activa, respaldo de Overrides\\8 y rescate WinRE automáticos.";
                _placeholderIdsViVe.Text = "Ej.: 62261462, 61372722";
                _rotuloPersistencia.Text = "Persistencia:";
                _modoViVeRuntime.Content = "Prueba en memoria (vuelve al reiniciar)";
                _modoViVeBoth.Content = "Persistente (arranque)";
                _rotuloOperacao.Text = "Operación:";
                _acaoViVeAtivar.Content = "Activar IDs";
                _acaoViVeResetar.Content = "Restablecer IDs";
                _botaoRepararShellViVe.Content = "Reparar Shell";
                _botaoResetViVe.Content = "Reset Seguro";
                _notaSegurancaViVe.Text = "Solo Overrides\\8 · Respaldo + Rescate WinRE automáticos.";
            }
            else if (cod == "en")
            {
                _itemViVe.Header = "New Features (Win 11)";
                _tituloModoViVe.Text = "New Features";
                _descModoViVe.Text = "Enable extra features, visual tweaks and Windows 11 flags.";
                _tagModoViVe.Text = "Windows 11 · Flags";
                _textoVoltarViVe.Text = "Back";
                _tituloViVe.Text = "Windows 11 New Features";
                _subViVe.Text = "Enable extra Windows 11 features and visual tweaks with automatic backup.";
                _tituloPilar1.Text = "1. Official Microsoft Unlock";
                _subPilar1.Text = "100% offline, no ViVeTool, zero risk. Places your PC in Microsoft's official early rollout queue.";
                _rotuloCfrCi.Text = "Get latest official updates early";
                _rotuloCfrTe.Text = "Unlock built-in build features";
                _botaoSalvarCfr.Content = "Save official";
                _tituloPacoteVisual.Text = "Safe Interface & Layout";
                _subPacoteVisual.Text = "Safe & compatible items are pre-selected so you can apply right away. Native features stay locked.";
                _botaoMarcarTodosViVe.Content = "Select all";
                _botaoLimparViVe.Content = "Clear";
                _tituloPilar2.Text = "2. Shielded Manual ID Input";
                _subPilar2.Text = "Paste 1 or more Feature IDs (e.g. 62261462, 61372722). Active safety Blacklist, Overrides\\8 backup and WinRE rescue.";
                _placeholderIdsViVe.Text = "e.g. 62261462, 61372722";
                _rotuloPersistencia.Text = "Persistence:";
                _modoViVeRuntime.Content = "Memory test (clears on reboot)";
                _modoViVeBoth.Content = "Persistent (boot)";
                _rotuloOperacao.Text = "Action:";
                _acaoViVeAtivar.Content = "Enable IDs";
                _acaoViVeResetar.Content = "Reset IDs to default";
                _botaoRepararShellViVe.Content = "Repair Shell";
                _botaoResetViVe.Content = "Safe Reset";
                _notaSegurancaViVe.Text = "Overrides\\8 only · Automatic backup + WinRE rescue.";
            }
            else
            {
                _itemViVe.Header = "Funções Novas (Win 11)";
                _tituloModoViVe.Text = "Funções Novas";
                _descModoViVe.Text = "Ativa recursos extras, ajustes visuais e flags do Windows 11.";
                _tagModoViVe.Text = "Windows 11 · Flags";
                _textoVoltarViVe.Text = "Voltar";
                _tituloViVe.Text = "Funções Novas do Windows 11";
                _subViVe.Text = "Ative recursos extras e ajustes visuais do Windows 11 com backup automático.";
                _tituloPilar1.Text = "1. Destrave Oficial da Microsoft";
                _subPilar1.Text = "100% offline, sem ViVeTool e risco zero. Coloca o PC na primeira fila oficial da Microsoft.";
                _rotuloCfrCi.Text = "Antecipar novidades oficiais";
                _rotuloCfrTe.Text = "Liberar recursos embarcados da build";
                _botaoSalvarCfr.Content = "Salvar oficiais";
                _tituloPacoteVisual.Text = "Interface & Layout Seguros";
                _subPacoteVisual.Text = "Os itens seguros e compatíveis já vêm pré-marcados para aplicar direto. Itens já nativos ficam bloqueados.";
                _botaoMarcarTodosViVe.Content = "Marcar todos";
                _botaoLimparViVe.Content = "Limpar";
                _tituloPilar2.Text = "2. Campo ID Manual Blindado";
                _subPilar2.Text = "Cole 1 ou mais Feature IDs (ex.: 62261462, 61372722). Blacklist ativa, backup de Overrides\\8 e resgate WinRE automáticos.";
                _placeholderIdsViVe.Text = "Ex.: 62261462, 61372722";
                _rotuloPersistencia.Text = "Persistência:";
                _modoViVeRuntime.Content = "Teste em memória (reinicia e volta)";
                _modoViVeBoth.Content = "Persistente (boot)";
                _rotuloOperacao.Text = "Operação:";
                _acaoViVeAtivar.Content = "Ativar IDs";
                _acaoViVeResetar.Content = "Resetar IDs ao padrão";
                _botaoRepararShellViVe.Content = "Reparar Shell";
                _botaoResetViVe.Content = "Reset Seguro";
                _notaSegurancaViVe.Text = "Overrides\\8 apenas · Backup + Resgate WinRE automáticos.";
            }

            AtualizarTextoChipsViVe();
            foreach (ItemViVe it in _itensViVe) AplicarTextoReceitaViVe(it);
            AtualizarValidacaoViVe();
        }

        static string FormatarIds(long[] ids, long[] prereqs)
        {
            List<string> p = new List<string>();
            if (ids != null) foreach (long x in ids) p.Add(x.ToString(CultureInfo.InvariantCulture));
            if (prereqs != null && prereqs.Length > 0)
            {
                List<string> pr = new List<string>();
                foreach (long x in prereqs) pr.Add(x.ToString(CultureInfo.InvariantCulture));
                return string.Join(", ", p.ToArray()) + " (+ " + string.Join(", ", pr.ToArray()) + ")";
            }
            return string.Join(", ", p.ToArray());
        }

        static int JsonInt(string json, string chave, int padrao)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(chave) + "\"\\s*:\\s*(-?\\d+)");
            int v;
            if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            return padrao;
        }

        static bool JsonBool(string json, string chave, bool padrao)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(chave) + "\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase);
            if (!m.Success) return padrao;
            return string.Equals(m.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase);
        }

        static string JsonStr(string json, string chave, string padrao)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(chave) + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : padrao;
        }

        static long[] JsonLongArray(string json, string chave)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(chave) + "\"\\s*:\\s*\\[([^\\]]*)\\]");
            List<long> res = new List<long>();
            if (m.Success)
            {
                foreach (Match nm in Regex.Matches(m.Groups[1].Value, "\\d+"))
                {
                    long v;
                    if (long.TryParse(nm.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) res.Add(v);
                }
            }
            return res.ToArray();
        }
    }
}
