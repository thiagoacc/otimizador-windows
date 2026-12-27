// Cores, curvas de animacao, animacoes, efeito de vidro e modelos de dados da interface.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Otimizador
{
    // ------------------------------------------------------------------ cores
    public static class Pinceis
    {
        public static readonly SolidColorBrush Texto = C(0xF5, 0xF7, 0xFF);
        public static readonly SolidColorBrush Texto2 = C(0xB6, 0xBC, 0xD3);
        public static readonly SolidColorBrush Texto3 = C(0x9B, 0xA3, 0xBD);
        public static readonly SolidColorBrush Verde = C(0x34, 0xD3, 0x99);
        public static readonly SolidColorBrush Ambar = C(0xFB, 0xBF, 0x24);
        public static readonly SolidColorBrush Vermelho = C(0xF8, 0x71, 0x71);
        public static readonly SolidColorBrush Ciano = C(0xFF, 0xB2, 0x4A);  // "previa" -> laranja claro
        public static readonly SolidColorBrush Rosa = C(0xFF, 0x7A, 0x2F);   // "desfazer" -> laranja intenso
        public static readonly SolidColorBrush Quente = C(0xE5, 0xE7, 0xEB); // icones -> prata clean

        public static SolidColorBrush C(byte r, byte g, byte b)
        {
            SolidColorBrush s = new SolidColorBrush(Color.FromRgb(r, g, b)); s.Freeze(); return s;
        }
        public static SolidColorBrush Ca(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s;
        }
    }

    // ------------------------------------------------------------------ curva cubic-bezier (como no CSS)
    // Fica em EaseIn para a curva ser usada exatamente como foi escrita.
    public class Curva : EasingFunctionBase
    {
        readonly double _x1, _y1, _x2, _y2;
        public Curva() : this(0.16, 1, 0.3, 1) { }
        public Curva(double x1, double y1, double x2, double y2)
        {
            _x1 = x1; _y1 = y1; _x2 = x2; _y2 = y2;
            EasingMode = EasingMode.EaseIn;
        }

        protected override double EaseInCore(double t)
        {
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            double u = t;
            for (int i = 0; i < 8; i++)                // Newton
            {
                double dx = Bz(u, _x1, _x2) - t;
                if (Math.Abs(dx) < 1e-6) return Bz(u, _y1, _y2);
                double d = Dbz(u, _x1, _x2);
                if (Math.Abs(d) < 1e-6) break;
                u = Math.Max(0, Math.Min(1, u - dx / d));
            }
            double lo = 0, hi = 1; u = t;                // bissecao, se o Newton nao fechou
            for (int i = 0; i < 40; i++)
            {
                double x = Bz(u, _x1, _x2);
                if (Math.Abs(x - t) < 1e-6) break;
                if (x < t) lo = u; else hi = u;
                u = (lo + hi) / 2;
            }
            return Bz(u, _y1, _y2);
        }

        static double Bz(double u, double a, double b) { double v = 1 - u; return 3 * v * v * u * a + 3 * v * u * u * b + u * u * u; }
        static double Dbz(double u, double a, double b) { double v = 1 - u; return 3 * v * v * a + 6 * v * u * (b - a) + 3 * u * u * (1 - b); }
        protected override Freezable CreateInstanceCore() { return new Curva(_x1, _y1, _x2, _y2); }
    }

    // ------------------------------------------------------------------ animacoes
    public static class Animar
    {
        // Animacoes Liquid Glass sempre ativas mesmo em Windows otimizado com efeitos desligados
        public static bool Reduzir = false;

        public static readonly IEasingFunction Chegada = Pronta(new Curva(0.16, 1, 0.3, 1));  // chega decidido e assenta
        public static readonly IEasingFunction Enfase = Pronta(new Curva(0.2, 0, 0, 1));     // viagens maiores
        public static readonly IEasingFunction Partida = Pronta(new Curva(0.4, 0, 1, 1));    // saidas, mais rapidas

        static IEasingFunction Pronta(Curva c) { c.Freeze(); return c; }

        public static DoubleAnimation De(double de, double para, double seg, IEasingFunction ease, double atraso)
        {
            DoubleAnimation a = new DoubleAnimation(de, para, TimeSpan.FromSeconds(seg));
            a.EasingFunction = ease;
            if (atraso > 0) a.BeginTime = TimeSpan.FromSeconds(atraso);
            return a;
        }

        public static DoubleAnimation Para(double para, double seg, IEasingFunction ease, double atraso)
        {
            DoubleAnimation a = new DoubleAnimation();
            a.To = para;
            a.Duration = TimeSpan.FromSeconds(seg);
            a.EasingFunction = ease;
            if (atraso > 0) a.BeginTime = TimeSpan.FromSeconds(atraso);
            return a;
        }

        static TransformGroup GrupoTransform(FrameworkElement e, out ScaleTransform st, out TranslateTransform tt)
        {
            TransformGroup tg = e.RenderTransform as TransformGroup;
            if (tg != null && !tg.IsFrozen && tg.Children.Count == 2 && tg.Children[0] is ScaleTransform && tg.Children[1] is TranslateTransform)
            {
                st = (ScaleTransform)tg.Children[0];
                tt = (TranslateTransform)tg.Children[1];
                return tg;
            }
            st = new ScaleTransform(1, 1);
            tt = new TranslateTransform(0, 0);
            tg = new TransformGroup();
            tg.Children.Add(st);
            tg.Children.Add(tt);
            e.RenderTransformOrigin = new Point(0.5, 0.5);
            e.RenderTransform = tg;
            return tg;
        }

        // aparece subindo com zoom suave Liquid Glass
        public static void Entrar(FrameworkElement e) { Entrar(e, 0, 24); }
        public static void Entrar(FrameworkElement e, double atraso, double distancia)
        {
            if (e == null) return;
            e.Visibility = Visibility.Visible;
            e.Opacity = 0;
            ScaleTransform st;
            TranslateTransform tt;
            GrupoTransform(e, out st, out tt);
            if (Reduzir)
            {
                st.BeginAnimation(ScaleTransform.ScaleXProperty, null); st.ScaleX = 1;
                st.BeginAnimation(ScaleTransform.ScaleYProperty, null); st.ScaleY = 1;
                tt.BeginAnimation(TranslateTransform.YProperty, null); tt.Y = 0;
                e.BeginAnimation(UIElement.OpacityProperty, De(0, 1, 0.2, null, atraso * 0.3));
                return;
            }
            double dist = distancia < 18 ? 22 : distancia;
            e.BeginAnimation(UIElement.OpacityProperty, De(0, 1, 0.30, Chegada, atraso));
            tt.BeginAnimation(TranslateTransform.YProperty, De(dist, 0, 0.40, Chegada, atraso));
            st.BeginAnimation(ScaleTransform.ScaleXProperty, De(0.96, 1.0, 0.40, Chegada, atraso));
            st.BeginAnimation(ScaleTransform.ScaleYProperty, De(0.96, 1.0, 0.40, Chegada, atraso));
        }

        // some subindo com recuo suave
        public static void Sair(FrameworkElement e, Action aoFim) { Sair(e, 0.18, -12, aoFim); }
        public static void Sair(FrameworkElement e, double seg, double distancia, Action aoFim)
        {
            ScaleTransform st;
            TranslateTransform tt;
            GrupoTransform(e, out st, out tt);
            double dur = Reduzir ? 0.12 : seg;
            DoubleAnimation op = Para(0, dur, Partida, 0);
            op.Completed += delegate { e.Visibility = Visibility.Collapsed; if (aoFim != null) aoFim(); };
            e.BeginAnimation(UIElement.OpacityProperty, op);
            if (!Reduzir)
            {
                tt.BeginAnimation(TranslateTransform.YProperty, Para(distancia, dur, Partida, 0));
                st.BeginAnimation(ScaleTransform.ScaleXProperty, Para(0.975, dur, Partida, 0));
                st.BeginAnimation(ScaleTransform.ScaleYProperty, Para(0.975, dur, Partida, 0));
            }
        }

        public static void Opacidade(UIElement e, double para, double seg, double atraso)
        {
            e.BeginAnimation(UIElement.OpacityProperty, Para(para, Reduzir ? Math.Min(seg, 0.14) : seg, Chegada, Reduzir ? 0 : atraso));
        }

        public static void Trocar(FrameworkElement sai, FrameworkElement entra)
        {
            if (sai != null)
            {
                DoubleAnimation a = Para(0, Reduzir ? 0.1 : 0.14, Partida, 0);
                a.Completed += delegate { sai.Visibility = Visibility.Collapsed; };
                sai.BeginAnimation(UIElement.OpacityProperty, a);
            }
            if (entra != null)
            {
                entra.Visibility = Visibility.Visible;
                entra.BeginAnimation(UIElement.OpacityProperty, De(0, 1, Reduzir ? 0.14 : 0.22, Chegada, Reduzir ? 0 : 0.04));
            }
        }

        public static void AbrirModal(FrameworkElement camada, FrameworkElement cartao, Shape traco)
        {
            camada.Visibility = Visibility.Visible;
            camada.BeginAnimation(UIElement.OpacityProperty, De(0, 1, Reduzir ? 0.12 : 0.18, null, 0));
            ScaleTransform st = new ScaleTransform(1, 1);
            cartao.RenderTransformOrigin = new Point(0.5, 0.5);
            cartao.RenderTransform = st;
            if (!Reduzir)
            {
                DoubleAnimation a = De(0.95, 1, 0.26, Chegada, 0);
                st.BeginAnimation(ScaleTransform.ScaleXProperty, a);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
            cartao.BeginAnimation(UIElement.OpacityProperty, De(0, 1, Reduzir ? 0.12 : 0.18, null, 0));
            if (traco != null)
                traco.BeginAnimation(Shape.StrokeDashOffsetProperty, De(Reduzir ? 0 : 9, 0, Reduzir ? 0.01 : 0.36, Enfase, Reduzir ? 0 : 0.1));
        }

        public static void FecharModal(FrameworkElement camada, FrameworkElement cartao, Action aoFim)
        {
            ScaleTransform st = cartao.RenderTransform as ScaleTransform;
            if (st == null || st.IsFrozen) { st = new ScaleTransform(1, 1); cartao.RenderTransform = st; }
            if (!Reduzir)
            {
                DoubleAnimation a = Para(0.97, 0.14, Partida, 0);
                st.BeginAnimation(ScaleTransform.ScaleXProperty, a);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
            DoubleAnimation o = Para(0, Reduzir ? 0.1 : 0.16, Partida, 0);
            o.Completed += delegate { camada.Visibility = Visibility.Collapsed; if (aoFim != null) aoFim(); };
            camada.BeginAnimation(UIElement.OpacityProperty, o);
        }
    }

    // ------------------------------------------------------------------ numero animado quadro a quadro
    // Usado no arco de progresso, nos contadores e na rolagem suave da lista de etapas.
    public class Animado
    {
        readonly Action<double> _passo;
        double _de, _para, _seg;
        Stopwatch _sw;
        bool _ligado;

        public double Atual { get; private set; }

        public Animado(Action<double> passo, double inicial)
        {
            _passo = passo;
            Atual = inicial;
            passo(inicial);
        }

        public void Ir(double para, double seg)
        {
            if (Animar.Reduzir || seg <= 0) { Definir(para); return; }
            _de = Atual; _para = para; _seg = seg;
            _sw = Stopwatch.StartNew();
            if (!_ligado) { CompositionTarget.Rendering += Quadro; _ligado = true; }
        }

        public void Definir(double v)
        {
            Parar();
            Atual = v;
            _passo(v);
        }

        void Parar()
        {
            if (_ligado) { CompositionTarget.Rendering -= Quadro; _ligado = false; }
        }

        void Quadro(object s, EventArgs e)
        {
            double t = Math.Min(1.0, _sw.Elapsed.TotalSeconds / _seg);
            double k = t >= 1 ? 1 : 1 - Math.Pow(2, -10 * t);   // ease-out exponencial
            Atual = _de + (_para - _de) * k;
            _passo(Atual);
            if (t >= 1) Parar();
        }
    }

    // ------------------------------------------------------------------ vidro (Mica/Acrylic do Win11)
    public static class Vidro
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int indice);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int indice, int valor);

        public static void Aplicar(Window w, Border tinta)
        {
            try
            {
                IntPtr h = new WindowInteropHelper(w).Handle;
                int dark = 1; DwmSetWindowAttribute(h, 20, ref dark, 4);      // modo escuro na barra
                int round = 2; DwmSetWindowAttribute(h, 33, ref round, 4);    // cantos arredondados
                int backdrop = 3; DwmSetWindowAttribute(h, 38, ref backdrop, 4); // 3 = Acrylic; cai calado se nao houver
                // O vidro cobre a janela toda, e o Windows desenhava por baixo dele os botoes nativos
                // (minimizar/maximizar/fechar), que apareciam fantasmas atras dos nossos. Sem o menu do
                // sistema (WS_SYSMENU) ele nao desenha esses botoes; os do app continuam iguais.
                SetWindowLong(h, -16, GetWindowLong(h, -16) & ~0x00080000);   // GWL_STYLE, WS_SYSMENU
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ Liquid Glass nativo (WPF, idle zero-cost)
    public static class VidroVivo
    {
        // Spotlight especular SO na borda do card (nao re-rasteriza o fundo/texto interno = zero flicker).
        public static void ConectarSpotlight(Border alvo)
        {
            if (alvo == null) return;
            Brush bordaOrig = alvo.BorderBrush;

            RadialGradientBrush luzBorda = new RadialGradientBrush();
            luzBorda.MappingMode = BrushMappingMode.Absolute;
            luzBorda.RadiusX = 220;
            luzBorda.RadiusY = 220;
            luzBorda.GradientStops.Add(new GradientStop(Color.FromArgb(0xE0, 0x7C, 0xC4, 0xFF), 0.0));
            luzBorda.GradientStops.Add(new GradientStop(Color.FromArgb(0xB8, 0xB8, 0x8F, 0xFF), 0.32));
            luzBorda.GradientStops.Add(new GradientStop(Color.FromArgb(0x6E, 0x6E, 0xE7, 0xB7), 0.58));
            luzBorda.GradientStops.Add(new GradientStop(Color.FromArgb(0x20, 0xFF, 0xFF, 0xFF), 1.0));

            double ultX = -999, ultY = -999;
            alvo.MouseMove += delegate (object s, System.Windows.Input.MouseEventArgs e)
            {
                if (Animar.Reduzir || alvo.Opacity <= 0.01) return;
                Point p = e.GetPosition(alvo);
                if (Math.Abs(p.X - ultX) < 3 && Math.Abs(p.Y - ultY) < 3) return;
                ultX = p.X; ultY = p.Y;
                luzBorda.Center = p;
                luzBorda.GradientOrigin = p;
                if (alvo.BorderBrush != luzBorda) alvo.BorderBrush = luzBorda;
            };
            alvo.MouseLeave += delegate
            {
                alvo.BorderBrush = bordaOrig;
                ultX = ultY = -999;
            };
            alvo.IsVisibleChanged += delegate
            {
                if (!alvo.IsVisible) { alvo.BorderBrush = bordaOrig; ultX = ultY = -999; }
            };
        }
    }

    // Pilula "Deslize para confirmar" com arrasto real e mola de retorno (GlassSlideToConfirm).
    public class DeslizeConfirmar : Grid
    {
        readonly Border _trilho, _preenchimento, _pino;
        readonly TranslateTransform _tx;
        readonly TextBlock _rotulo;
        bool _arrastando, _disparou;
        double _inicioX, _maxX;
        Action _aoConfirmar;

        public DeslizeConfirmar()
        {
            Height = 48;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            Cursor = System.Windows.Input.Cursors.Hand;

            _trilho = new Border();
            _trilho.CornerRadius = new CornerRadius(24);
            _trilho.Background = Pinceis.Ca(0x16, 0xFF, 0xFF, 0xFF);
            _trilho.BorderBrush = Pinceis.Ca(0x30, 0xFF, 0xFF, 0xFF);
            _trilho.BorderThickness = new Thickness(1);
            _trilho.ClipToBounds = true;

            Grid interno = new Grid();
            _preenchimento = new Border();
            _preenchimento.HorizontalAlignment = HorizontalAlignment.Left;
            _preenchimento.Width = 0;
            _preenchimento.CornerRadius = new CornerRadius(24);
            LinearGradientBrush grad = new LinearGradientBrush(Color.FromRgb(0xFF, 0xB2, 0x4A), Color.FromRgb(0xFF, 0x6A, 0x1F), new Point(0, 0), new Point(1, 0));
            grad.Freeze();
            _preenchimento.Background = grad;
            _preenchimento.Opacity = 0.85;
            interno.Children.Add(_preenchimento);

            _rotulo = new TextBlock();
            _rotulo.Text = "Deslize para confirmar";
            _rotulo.FontSize = 13;
            _rotulo.FontWeight = FontWeights.SemiBold;
            _rotulo.Foreground = Pinceis.Texto2;
            _rotulo.HorizontalAlignment = HorizontalAlignment.Center;
            _rotulo.VerticalAlignment = VerticalAlignment.Center;
            _rotulo.IsHitTestVisible = false;
            interno.Children.Add(_rotulo);

            _pino = new Border();
            _pino.Width = 40;
            _pino.Height = 40;
            _pino.CornerRadius = new CornerRadius(20);
            _pino.HorizontalAlignment = HorizontalAlignment.Left;
            _pino.VerticalAlignment = VerticalAlignment.Center;
            _pino.Margin = new Thickness(4, 0, 0, 0);
            _pino.Background = new SolidColorBrush(Color.FromArgb(0xF5, 0xFF, 0xFF, 0xFF));
            _pino.BorderBrush = Pinceis.Ca(0x66, 0xFF, 0xFF, 0xFF);
            _pino.BorderThickness = new Thickness(1);
            _tx = new TranslateTransform(0, 0);
            _pino.RenderTransform = _tx;

            TextBlock seta = new TextBlock();
            seta.Text = "\uE72A";
            seta.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
            seta.FontSize = 14;
            seta.Foreground = Pinceis.C(0x16, 0x18, 0x24);
            seta.HorizontalAlignment = HorizontalAlignment.Center;
            seta.VerticalAlignment = VerticalAlignment.Center;
            _pino.Child = seta;
            interno.Children.Add(_pino);

            _trilho.Child = interno;
            Children.Add(_trilho);

            _pino.MouseLeftButtonDown += delegate (object s, System.Windows.Input.MouseButtonEventArgs e)
            {
                if (_disparou || ActualWidth <= 48) return;
                LimparAnimacoes();
                _arrastando = true;
                _inicioX = e.GetPosition(this).X - _tx.X;
                _maxX = ActualWidth - 48;
                _pino.CaptureMouse();
                e.Handled = true;
            };
            _pino.MouseMove += delegate (object s, System.Windows.Input.MouseEventArgs e)
            {
                if (!_arrastando || _disparou) return;
                double x = Math.Max(0, Math.Min(_maxX, e.GetPosition(this).X - _inicioX));
                _tx.X = x;
                _preenchimento.Width = x + 44;
                _rotulo.Opacity = Math.Max(0, 1.0 - (x / (_maxX * 0.7)));
                e.Handled = true;
            };
            _pino.MouseLeftButtonUp += delegate (object s, System.Windows.Input.MouseButtonEventArgs e)
            {
                if (!_arrastando) return;
                _arrastando = false;
                _pino.ReleaseMouseCapture();
                e.Handled = true;
                if (ActualWidth > 48 && _tx.X >= _maxX * 0.86)
                {
                    _disparou = true;
                    _tx.X = _maxX;
                    _preenchimento.Width = ActualWidth;
                    _rotulo.Opacity = 0;
                    if (_aoConfirmar != null) _aoConfirmar();
                }
                else
                {
                    Voltar();
                }
            };
            _pino.LostMouseCapture += delegate
            {
                if (_arrastando && !_disparou) { _arrastando = false; Voltar(); }
            };
        }

        void LimparAnimacoes()
        {
            _tx.BeginAnimation(TranslateTransform.XProperty, null);
            _preenchimento.BeginAnimation(FrameworkElement.WidthProperty, null);
            _rotulo.BeginAnimation(UIElement.OpacityProperty, null);
        }

        public void Configurar(string texto, Action aoConfirmar)
        {
            _aoConfirmar = aoConfirmar;
            _rotulo.Text = string.IsNullOrEmpty(texto) ? "Deslize para confirmar" : texto;
            _disparou = false;
            _arrastando = false;
            if (_pino.IsMouseCaptured) _pino.ReleaseMouseCapture();
            LimparAnimacoes();
            _tx.X = 0;
            _preenchimento.Width = 0;
            _rotulo.Opacity = 1;
        }

        void Voltar()
        {
            if (Animar.Reduzir)
            {
                _tx.X = 0;
                _preenchimento.Width = 0;
                _rotulo.Opacity = 1;
                return;
            }
            DoubleAnimation a = new DoubleAnimation(0, TimeSpan.FromSeconds(0.28));
            a.EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 5 };
            _tx.BeginAnimation(TranslateTransform.XProperty, a);
            DoubleAnimation w = new DoubleAnimation(0, TimeSpan.FromSeconds(0.28));
            w.EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 5 };
            _preenchimento.BeginAnimation(FrameworkElement.WidthProperty, w);
            _rotulo.BeginAnimation(UIElement.OpacityProperty, Animar.Para(1, 0.22, Animar.Chegada, 0));
        }
    }

    // ------------------------------------------------------------------ modelos
    public abstract class Notificador : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        protected void Av(string p)
        {
            PropertyChangedEventHandler h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(p));
        }
    }

    // etapa da execucao (coluna da esquerda)
    public class ItemEtapa : Notificador
    {
        string _nome, _estado = "espera"; // espera | atual | feito
        public string Numero { get; set; }
        public string Nome { get { return _nome; } set { _nome = value; Av("Nome"); } }
        public string Estado { get { return _estado; } set { if (_estado != value) { _estado = value; Av("Estado"); } } }
    }

    // passo da tela de abertura (leitura do PC)
    public class ItemPasso : Notificador
    {
        string _valor = "", _estado = "espera";
        public string Nome { get; set; }
        public string Valor { get { return _valor; } set { _valor = value; Av("Valor"); } }
        public string Estado { get { return _estado; } set { if (_estado != value) { _estado = value; Av("Estado"); } } }
    }

    // item do painel "O que muda no seu PC"
    public class ItemMudanca
    {
        public string Numero { get; set; }
        public string Icone { get; set; }
        public string Titulo { get; set; }
        public string Texto { get; set; }
        public ItemMudanca(int n, string icone, string titulo, string texto)
        {
            Numero = n.ToString(); Icone = icone; Titulo = titulo; Texto = texto;
        }
    }

    // app da tela "Escolher apps": nome amigavel, token do pacote (como o script casa) e se sai
    public class ItemApp : Notificador
    {
        bool _remover;
        public string Nome { get; set; }
        public string Descricao { get; set; }
        public string Token { get; set; }          // trecho do nome do pacote (ex.: "BingNews")
        public string Grupo { get; set; }           // cabecalho do grupo na lista
        public bool PadraoRemover { get; set; }     // valor do botao "Padrao"
        public bool Remover { get { return _remover; } set { if (_remover != value) { _remover = value; Av("Remover"); } } }
    }

    // item visual seguro da gaveta Recursos Win 11 & ViVeTool
    public class ItemViVe : Notificador
    {
        bool _marcado, _podeMarcar;
        string _nome, _descricao, _badgeTexto, _motivo;
        Brush _corBadge, _fundoBadge;
        double _opacidadeItem = 1.0;

        public string Id { get; set; }
        public string Grupo { get; set; }
        public string Risco { get; set; }
        public long[] Ids { get; set; }
        public long[] PrereqIds { get; set; }
        public string IdsTexto { get; set; }
        public bool Aplicavel { get; set; }
        public bool JaNativo { get; set; }
        public string Nome { get { return _nome; } set { if (_nome != value) { _nome = value; Av("Nome"); } } }
        public string Descricao { get { return _descricao; } set { if (_descricao != value) { _descricao = value; Av("Descricao"); } } }
        public string Motivo { get { return _motivo; } set { if (_motivo != value) { _motivo = value; Av("Motivo"); } } }
        public string BadgeTexto { get { return _badgeTexto; } set { if (_badgeTexto != value) { _badgeTexto = value; Av("BadgeTexto"); } } }
        public Brush CorBadge { get { return _corBadge; } set { if (_corBadge != value) { _corBadge = value; Av("CorBadge"); } } }
        public Brush FundoBadge { get { return _fundoBadge; } set { if (_fundoBadge != value) { _fundoBadge = value; Av("FundoBadge"); } } }
        public bool PodeMarcar { get { return _podeMarcar; } set { if (_podeMarcar != value) { _podeMarcar = value; Av("PodeMarcar"); } } }
        public double OpacidadeItem { get { return _opacidadeItem; } set { if (Math.Abs(_opacidadeItem - value) > 0.001) { _opacidadeItem = value; Av("OpacidadeItem"); } } }
        public bool Marcado { get { return _marcado; } set { if (_marcado != value) { _marcado = value; Av("Marcado"); } } }
    }

    public class ItemLog
    {
        // propriedades (e nao campos): o XAML so enxerga propriedades nas ligacoes {Binding}
        string _tipo = "linha", _nivel = "";
        public string Tipo { get { return _tipo; } set { _tipo = value; } }     // linha | secao | marco
        public string Nivel { get { return _nivel; } set { _nivel = value; } }
        public string Hora { get; set; }
        public string Rotulo { get; set; }
        public string Texto { get; set; }
        public string Detalhe { get; set; }
        public string Bruta { get; set; }
        public Visibility TemDetalhe { get { return string.IsNullOrEmpty(Detalhe) ? Visibility.Collapsed : Visibility.Visible; } }
        public Brush CorRotulo { get; set; }
        public Brush FundoRotulo { get; set; }
        public Brush CorTexto { get; set; }

        public static ItemLog Secao(string numero, string titulo)
        {
            return new ItemLog { Tipo = "secao", Rotulo = numero, Texto = titulo, CorTexto = Pinceis.Texto };
        }

        // titulo sem numero ("Revertendo 24 ajustes", "Concluido")
        public static ItemLog Marco(string titulo)
        {
            return new ItemLog { Tipo = "marco", Texto = titulo, CorTexto = Pinceis.Texto };
        }

        // texto para copiar a linha
        public override string ToString()
        {
            if (Tipo == "linha") return "[" + Hora + "] [" + Nivel + "] " + (string.IsNullOrEmpty(Bruta) ? Texto : Bruta);
            if (Tipo == "secao") return "[" + Rotulo + "] " + Texto;
            return Texto;
        }

        public static ItemLog De(string nivel, string hora, string texto)
        {
            return De(nivel, hora, texto, null, null);
        }

        public static ItemLog De(string nivel, string hora, string texto, string detalhe, string bruta)
        {
            Brush cor, fundo = Pinceis.Ca(0x1A, 0xFF, 0xFF, 0xFF);
            string rot = nivel;
            switch (nivel)
            {
                case "OK": cor = Pinceis.Verde; fundo = Pinceis.Ca(0x24, 0x34, 0xD3, 0x99); rot = "OK"; break;
                case "AVISO": cor = Pinceis.Ambar; fundo = Pinceis.Ca(0x24, 0xFB, 0xBF, 0x24); rot = "AVISO"; break;
                case "ERRO": cor = Pinceis.Vermelho; fundo = Pinceis.Ca(0x2A, 0xF8, 0x71, 0x71); rot = "ERRO"; break;
                case "MOSTRAR": cor = Pinceis.Ciano; fundo = Pinceis.Ca(0x26, 0xFF, 0x8A, 0x3D); rot = "PRÉVIA"; break;
                default: cor = Pinceis.Texto3; rot = "INFO"; break;
            }
            return new ItemLog
            {
                Tipo = "linha",
                Nivel = nivel,
                Hora = hora,
                Rotulo = rot,
                Texto = texto,
                Detalhe = detalhe,
                Bruta = bruta,
                CorRotulo = cor,
                FundoRotulo = fundo,
                CorTexto = nivel == "ERRO" ? Pinceis.Texto : Pinceis.Texto2
            };
        }
    }
}
