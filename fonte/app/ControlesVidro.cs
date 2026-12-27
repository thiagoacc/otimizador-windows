// Controles interativos Liquid Glass (WPF .NET 4.8 / C# 5 estrito).
// Recriacoes fieis das referencias em referencias/:
//   - MenuStatusFlutuante (pin_1030620696035992710): barra dupla que morpha + popover vertical de status.
//   - MenuFabExpansivel   (pin_638948265928629793):   sera adicionado apos analise quadro a quadro.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Otimizador
{
    public class OpcaoStatusFlutuante
    {
        public string Id { get; set; }
        public string Titulo { get; set; }
        public string Icone { get; set; }
        public Color Cor { get; set; }
        public OpcaoStatusFlutuante(string id, string titulo, string icone, Color cor)
        {
            Id = id; Titulo = titulo; Icone = icone; Cor = cor;
        }
    }

    // Recria o menu flutuante + popover de status de pin_1030620696035992710 (versao dark obsidian/glass).
    public class MenuStatusFlutuante : Grid
    {
        readonly Border _popover;
        readonly ScaleTransform _popEscala;
        readonly TranslateTransform _popTrans;
        readonly StackPanel _popLista;

        readonly Border _pilulaEsquerda;
        readonly Border _pilulaDireita;
        readonly TranslateTransform _pilDirTrans;
        readonly TextBlock _txtTitulo;
        readonly TextBlock _txtSub;
        readonly Border _badgeCor;
        readonly TextBlock _badgeIcone;
        readonly List<OpcaoStatusFlutuante> _opcoes = new List<OpcaoStatusFlutuante>();

        bool _aberto;
        public event Action<OpcaoStatusFlutuante> AoSelecionar;

        public MenuStatusFlutuante()
        {
            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.Bottom;
            ClipToBounds = false;

            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Popover flutuante que sobe acima da pilula com mola suave
            _popover = new Border();
            _popover.CornerRadius = new CornerRadius(24);
            _popover.Background = Pinceis.Ca(0xE8, 0x16, 0x17, 0x1D);
            _popover.BorderBrush = Pinceis.Ca(0x32, 0xFF, 0xFF, 0xFF);
            _popover.BorderThickness = new Thickness(1);
            _popover.Padding = new Thickness(8);
            _popover.MinWidth = 228;
            _popover.HorizontalAlignment = HorizontalAlignment.Right;
            _popover.Visibility = Visibility.Collapsed;
            _popover.Opacity = 0;

            _popEscala = new ScaleTransform(0.88, 0.88);
            _popTrans = new TranslateTransform(0, 18);
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(_popEscala);
            tg.Children.Add(_popTrans);
            _popover.RenderTransformOrigin = new Point(0.82, 1.0);
            _popover.RenderTransform = tg;

            _popLista = new StackPanel();
            _popover.Child = _popLista;
            Grid.SetRow(_popover, 0);
            Children.Add(_popover);

            // Barra inferior: botao circular separado + pilula larga de status
            StackPanel barra = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

            _pilulaEsquerda = new Border();
            _pilulaEsquerda.Width = 52;
            _pilulaEsquerda.Height = 52;
            _pilulaEsquerda.CornerRadius = new CornerRadius(26);
            _pilulaEsquerda.Background = Pinceis.Ca(0xE0, 0x18, 0x19, 0x20);
            _pilulaEsquerda.BorderBrush = Pinceis.Ca(0x2E, 0xFF, 0xFF, 0xFF);
            _pilulaEsquerda.BorderThickness = new Thickness(1);
            _pilulaEsquerda.Margin = new Thickness(0, 0, 10, 0);
            _pilulaEsquerda.Cursor = Cursors.Hand;
            _pilulaEsquerda.Child = new TextBlock
            {
                Text = "\uE8FD",
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 16,
                Foreground = Pinceis.Texto,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            barra.Children.Add(_pilulaEsquerda);

            _pilulaDireita = new Border();
            _pilulaDireita.Height = 52;
            _pilulaDireita.MinWidth = 216;
            _pilulaDireita.CornerRadius = new CornerRadius(26);
            _pilulaDireita.Background = Pinceis.Ca(0xE8, 0x16, 0x17, 0x1D);
            _pilulaDireita.BorderBrush = Pinceis.Ca(0x32, 0xFF, 0xFF, 0xFF);
            _pilulaDireita.BorderThickness = new Thickness(1);
            _pilulaDireita.Padding = new Thickness(18, 0, 10, 0);
            _pilulaDireita.Cursor = Cursors.Hand;
            _pilDirTrans = new TranslateTransform(0, 0);
            _pilulaDireita.RenderTransform = _pilDirTrans;

            Grid interno = new Grid();
            interno.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            interno.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            _txtTitulo = new TextBlock
            {
                Text = "Status",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Pinceis.Texto
            };
            _txtSub = new TextBlock
            {
                Text = "Pronto",
                FontSize = 11.5,
                Foreground = Pinceis.Texto3
            };
            textos.Children.Add(_txtTitulo);
            textos.Children.Add(_txtSub);
            Grid.SetColumn(textos, 0);
            interno.Children.Add(textos);

            _badgeCor = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(17),
                Background = Pinceis.Verde,
                VerticalAlignment = VerticalAlignment.Center
            };
            _badgeIcone = new TextBlock
            {
                Text = "\uE73E",
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 13,
                Foreground = Pinceis.C(0x0B, 0x0C, 0x10),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _badgeCor.Child = _badgeIcone;
            Grid.SetColumn(_badgeCor, 1);
            interno.Children.Add(_badgeCor);

            _pilulaDireita.Child = interno;
            _pilulaDireita.MouseLeftButtonUp += delegate { Alternar(); };
            barra.Children.Add(_pilulaDireita);

            Grid.SetRow(barra, 2);
            Children.Add(barra);
        }

        public void Configurar(string titulo, IList<OpcaoStatusFlutuante> opcoes, int indiceInicial)
        {
            _txtTitulo.Text = titulo;
            _opcoes.Clear();
            _popLista.Children.Clear();
            for (int idx = 0; idx < opcoes.Count; idx++)
            {
                OpcaoStatusFlutuante op = opcoes[idx];
                _opcoes.Add(op);
                Border item = CriarLinhaOpcao(op);
                _popLista.Children.Add(item);
            }
            if (opcoes.Count > 0)
            {
                int safe = Math.Max(0, Math.Min(opcoes.Count - 1, indiceInicial));
                AplicarAtivo(opcoes[safe], false);
            }
        }

        Border CriarLinhaOpcao(OpcaoStatusFlutuante op)
        {
            Border linha = new Border();
            linha.CornerRadius = new CornerRadius(16);
            linha.Padding = new Thickness(10, 8, 12, 8);
            linha.Background = Brushes.Transparent;
            linha.Cursor = Cursors.Hand;

            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border bola = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(op.Cor),
                Margin = new Thickness(0, 0, 12, 0)
            };
            bola.Child = new TextBlock
            {
                Text = op.Icone,
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 12,
                Foreground = Pinceis.C(0x0B, 0x0C, 0x10),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            sp.Children.Add(bola);
            sp.Children.Add(new TextBlock
            {
                Text = op.Titulo,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Pinceis.Texto,
                VerticalAlignment = VerticalAlignment.Center
            });
            linha.Child = sp;

            linha.MouseEnter += delegate { linha.Background = Pinceis.Ca(0x18, 0xFF, 0xFF, 0xFF); };
            linha.MouseLeave += delegate { linha.Background = Brushes.Transparent; };
            linha.MouseLeftButtonUp += delegate
            {
                AplicarAtivo(op, true);
                Fechar();
                if (AoSelecionar != null) AoSelecionar(op);
            };
            return linha;
        }

        void AplicarAtivo(OpcaoStatusFlutuante op, bool animar)
        {
            _txtSub.Text = op.Titulo;
            _badgeCor.Background = new SolidColorBrush(op.Cor);
            _badgeIcone.Text = op.Icone;
            if (animar && !Animar.Reduzir)
            {
                ScaleTransform st = new ScaleTransform(0.75, 0.75);
                _badgeCor.RenderTransformOrigin = new Point(0.5, 0.5);
                _badgeCor.RenderTransform = st;
                DoubleAnimation a = new DoubleAnimation(0.75, 1.0, TimeSpan.FromSeconds(0.32));
                a.EasingFunction = new ElasticEase { EasingMode = EasingMode.EaseOut, Oscillations = 1, Springiness = 6 };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, a);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
        }

        public void Alternar()
        {
            if (_aberto) Fechar(); else Abrir();
        }

        public void Abrir()
        {
            if (_aberto) return;
            _aberto = true;
            _popover.Visibility = Visibility.Visible;
            if (Animar.Reduzir)
            {
                _popover.Opacity = 1;
                _popEscala.ScaleX = 1; _popEscala.ScaleY = 1;
                _popTrans.Y = 0;
                return;
            }
            _popover.BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 1, 0.18, Animar.Chegada, 0));
            DoubleAnimation s = new DoubleAnimation(0.88, 1.0, TimeSpan.FromSeconds(0.34));
            s.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 };
            _popEscala.BeginAnimation(ScaleTransform.ScaleXProperty, s);
            _popEscala.BeginAnimation(ScaleTransform.ScaleYProperty, s);
            _popTrans.BeginAnimation(TranslateTransform.YProperty, Animar.De(18, 0, 0.28, Animar.Chegada, 0));
        }

        public void Fechar()
        {
            if (!_aberto) return;
            _aberto = false;
            if (Animar.Reduzir)
            {
                _popover.Visibility = Visibility.Collapsed;
                _popover.Opacity = 0;
                return;
            }
            DoubleAnimation o = Animar.Para(0, 0.16, Animar.Partida, 0);
            o.Completed += delegate { if (!_aberto) _popover.Visibility = Visibility.Collapsed; };
            _popover.BeginAnimation(UIElement.OpacityProperty, o);
            _popEscala.BeginAnimation(ScaleTransform.ScaleXProperty, Animar.Para(0.90, 0.16, Animar.Partida, 0));
            _popEscala.BeginAnimation(ScaleTransform.ScaleYProperty, Animar.Para(0.90, 0.16, Animar.Partida, 0));
            _popTrans.BeginAnimation(TranslateTransform.YProperty, Animar.Para(12, 0.16, Animar.Partida, 0));
        }
    }

    // Recria a esfera de vidro refratada subindo de baixo p/ cima e virando o botao circular '+' (pin_638948265928629793).
    public class OrbeBotaoMais : Grid
    {
        readonly Border _esfera;
        readonly ScaleTransform _escala;
        readonly TranslateTransform _trans;
        readonly Border _haloAzul;
        readonly TextBlock _sinal;
        public string Icone { get { return _sinal.Text; } set { _sinal.Text = value; } }
        public event Action AoClicar;

        public OrbeBotaoMais()
        {
            Width = 64;
            Height = 64;
            Cursor = Cursors.Hand;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Bottom;
            ClipToBounds = false;

            _escala = new ScaleTransform(1, 1);
            _trans = new TranslateTransform(0, 0);
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(_escala);
            tg.Children.Add(_trans);
            RenderTransformOrigin = new Point(0.5, 0.5);
            RenderTransform = tg;

            // Halo neutro/prismatico sutil na base da esfera Liquid Glass
            _haloAzul = new Border
            {
                CornerRadius = new CornerRadius(36),
                Margin = new Thickness(-4),
                Opacity = 0.62,
                IsHitTestVisible = false
            };
            RadialGradientBrush rHalo = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.85),
                GradientOrigin = new Point(0.5, 0.85),
                RadiusX = 0.65,
                RadiusY = 0.65
            };
            rHalo.GradientStops.Add(new GradientStop(Color.FromArgb(0x88, 0xD8, 0xE6, 0xFF), 0.0));
            rHalo.GradientStops.Add(new GradientStop(Color.FromArgb(0x44, 0x8F, 0xB8, 0xFF), 0.45));
            rHalo.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x00, 0x00, 0x00), 1.0));
            _haloAzul.Background = rHalo;
            Children.Add(_haloAzul);

            // Esfera de vidro escuro/cromado com borda luminosa superior
            _esfera = new Border
            {
                CornerRadius = new CornerRadius(32),
                BorderThickness = new Thickness(1.1),
                BorderBrush = Pinceis.Ca(0x52, 0xFF, 0xFF, 0xFF)
            };
            LinearGradientBrush corpo = new LinearGradientBrush(
                Color.FromArgb(0xF5, 0x26, 0x2A, 0x36),
                Color.FromArgb(0xF5, 0x0B, 0x0D, 0x13),
                new Point(0, 0), new Point(0, 1));
            corpo.Freeze();
            _esfera.Background = corpo;

            _sinal = new TextBlock
            {
                Text = "\uE710", // '+'
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 20,
                Foreground = Pinceis.Texto,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _esfera.Child = _sinal;
            Children.Add(_esfera);

            MouseEnter += delegate
            {
                if (Animar.Reduzir) return;
                _escala.BeginAnimation(ScaleTransform.ScaleXProperty, Animar.Para(1.08, 0.24, Animar.Chegada, 0));
                _escala.BeginAnimation(ScaleTransform.ScaleYProperty, Animar.Para(1.08, 0.24, Animar.Chegada, 0));
                _haloAzul.BeginAnimation(UIElement.OpacityProperty, Animar.Para(1.0, 0.22, Animar.Chegada, 0));
            };
            MouseLeave += delegate
            {
                if (Animar.Reduzir) return;
                _escala.BeginAnimation(ScaleTransform.ScaleXProperty, Animar.Para(1.0, 0.28, Animar.Chegada, 0));
                _escala.BeginAnimation(ScaleTransform.ScaleYProperty, Animar.Para(1.0, 0.28, Animar.Chegada, 0));
                _haloAzul.BeginAnimation(UIElement.OpacityProperty, Animar.Para(0.72, 0.28, Animar.Chegada, 0));
            };
            MouseLeftButtonUp += delegate
            {
                if (AoClicar != null) AoClicar();
            };
        }

        // Anima a entrada de baixo para cima: esfera grande subindo -> contrai no botao '+' com mola suave.
        public void AnimarEntradaDeBaixo(double distanciaSubida)
        {
            if (Animar.Reduzir)
            {
                Opacity = 1;
                _trans.Y = 0;
                _escala.ScaleX = 1;
                _escala.ScaleY = 1;
                return;
            }
            BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 1, 0.32, Animar.Chegada, 0));
            _trans.BeginAnimation(TranslateTransform.YProperty, Animar.De(distanciaSubida, 0, 0.72, Animar.Enfase, 0));
            DoubleAnimation s = new DoubleAnimation(1.85, 1.0, TimeSpan.FromSeconds(0.76));
            s.EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 5 };
            _escala.BeginAnimation(ScaleTransform.ScaleXProperty, s);
            _escala.BeginAnimation(ScaleTransform.ScaleYProperty, s);
            _haloAzul.BeginAnimation(UIElement.OpacityProperty, Animar.De(1.0, 0.72, 0.9, Animar.Chegada, 0.15));
        }
    }

    // Recria o efeito de clique que se expande pela tela toda (pin_145452262961470521 / Liquid Glass Sweep).
    // Nao bloqueia cliques nem atrasa a troca da pagina atras (IsHitTestVisible = false).
    public static class OndaCliqueTela
    {
        public static void Disparar(Grid camada, FrameworkElement origem, Color corDestaque)
        {
            if (camada == null || Animar.Reduzir) return;
            double w = camada.ActualWidth > 0 ? camada.ActualWidth : 1060;
            double h = camada.ActualHeight > 0 ? camada.ActualHeight : 690;

            Point centro = new Point(w * 0.5, h * 0.5);
            if (origem != null && origem.IsVisible && origem.ActualWidth > 0)
            {
                try
                {
                    centro = origem.TranslatePoint(new Point(origem.ActualWidth * 0.5, origem.ActualHeight * 0.5), camada);
                }
                catch { }
            }

            // Calcula o raio maximo para cobrir a janela inteira a partir do botao clicado
            double dx = Math.Max(centro.X, w - centro.X);
            double dy = Math.Max(centro.Y, h - centro.Y);
            double raioMax = Math.Sqrt(dx * dx + dy * dy) * 1.15;
            double diam = Math.Max(200, raioMax * 2.0);

            System.Windows.Shapes.Ellipse onda = new System.Windows.Shapes.Ellipse();
            onda.Width = diam;
            onda.Height = diam;
            onda.IsHitTestVisible = false;
            onda.HorizontalAlignment = HorizontalAlignment.Left;
            onda.VerticalAlignment = VerticalAlignment.Top;
            onda.Margin = new Thickness(centro.X - raioMax, centro.Y - raioMax, 0, 0);
            onda.RenderTransformOrigin = new Point(0.5, 0.5);
            ScaleTransform st = new ScaleTransform(0.03, 0.03);
            onda.RenderTransform = st;

            // Aro refratado neutro/prismatico + preenchimento translucido suave (nao esconde a tela nova)
            RadialGradientBrush rg = new RadialGradientBrush();
            rg.Center = new Point(0.5, 0.5);
            rg.GradientOrigin = new Point(0.5, 0.5);
            rg.RadiusX = 0.5;
            rg.RadiusY = 0.5;
            rg.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, corDestaque.R, corDestaque.G, corDestaque.B), 0.00));
            rg.GradientStops.Add(new GradientStop(Color.FromArgb(0x06, 0xFF, 0xFF, 0xFF), 0.68));
            rg.GradientStops.Add(new GradientStop(Color.FromArgb(0x28, 0x7C, 0xC4, 0xFF), 0.84));
            rg.GradientStops.Add(new GradientStop(Color.FromArgb(0x3E, corDestaque.R, corDestaque.G, corDestaque.B), 0.92));
            rg.GradientStops.Add(new GradientStop(Color.FromArgb(0x5A, 0xFF, 0xFF, 0xFF), 0.96));
            rg.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xC4, 0xB5, 0xFD), 1.00));
            rg.Freeze();
            onda.Fill = rg;
            onda.Stroke = new SolidColorBrush(Color.FromArgb(0x44, 0xFF, 0xFF, 0xFF));
            onda.StrokeThickness = 1.5;

            camada.Children.Add(onda);

            DoubleAnimation aEscala = new DoubleAnimation(0.03, 1.05, TimeSpan.FromSeconds(0.52));
            aEscala.EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 4.2 };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, aEscala);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, aEscala);

            DoubleAnimation aOp = new DoubleAnimation(0.92, 0.0, TimeSpan.FromSeconds(0.56));
            aOp.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn };
            aOp.Completed += delegate { camada.Children.Remove(onda); };
            onda.BeginAnimation(UIElement.OpacityProperty, aOp);
        }
    }

    // Varredura prismatica iridescente em card/botao/toast (pin_145452262961470521).
    // Disparar ao clicar em Otimizar, Aplicar, Desfazer ou ativar uma opcao.
    public static class VarreduraPrismaCartao
    {
        public static void Disparar(Grid alvo, double raioCanto)
        {
            if (alvo == null || Animar.Reduzir) return;
            double w = alvo.ActualWidth > 0 ? alvo.ActualWidth : 320;
            double h = alvo.ActualHeight > 0 ? alvo.ActualHeight : 140;

            Border moldura = new Border();
            moldura.CornerRadius = new CornerRadius(raioCanto);
            moldura.IsHitTestVisible = false;
            moldura.BorderThickness = new Thickness(1.6);
            moldura.ClipToBounds = true;
            Panel.SetZIndex(moldura, 90);

            // Borda iridescente prismatica (ciano -> violeta -> perola -> verde suave)
            LinearGradientBrush borda = new LinearGradientBrush();
            borda.StartPoint = new Point(0, 0);
            borda.EndPoint = new Point(1, 1);
            borda.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.0));
            borda.GradientStops.Add(new GradientStop(Color.FromArgb(0xCC, 0x6E, 0xC8, 0xFF), 0.25));
            borda.GradientStops.Add(new GradientStop(Color.FromArgb(0xCC, 0xB8, 0x8F, 0xFF), 0.50));
            borda.GradientStops.Add(new GradientStop(Color.FromArgb(0xC0, 0x6E, 0xE7, 0xB7), 0.78));
            borda.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.0));
            moldura.BorderBrush = borda;

            // Faixa de luz prismatica que atravessa o card da esquerda para a direita
            Border faixa = new Border();
            faixa.Width = Math.Max(140, w * 0.65);
            faixa.HorizontalAlignment = HorizontalAlignment.Left;
            faixa.IsHitTestVisible = false;
            LinearGradientBrush brilho = new LinearGradientBrush();
            brilho.StartPoint = new Point(0, 0.2);
            brilho.EndPoint = new Point(1, 0.8);
            brilho.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x6E, 0xC8, 0xFF), 0.0));
            brilho.GradientStops.Add(new GradientStop(Color.FromArgb(0x46, 0x6E, 0xC8, 0xFF), 0.28));
            brilho.GradientStops.Add(new GradientStop(Color.FromArgb(0x52, 0xD8, 0xC8, 0xFF), 0.50));
            brilho.GradientStops.Add(new GradientStop(Color.FromArgb(0x38, 0x6E, 0xE7, 0xB7), 0.74));
            brilho.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.0));
            brilho.Freeze();
            faixa.Background = brilho;

            TranslateTransform tt = new TranslateTransform(-faixa.Width, 0);
            faixa.RenderTransform = tt;
            moldura.Child = faixa;
            alvo.Children.Add(moldura);

            DoubleAnimation aX = new DoubleAnimation(-faixa.Width, w + faixa.Width * 0.35, TimeSpan.FromSeconds(0.68));
            aX.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut };
            tt.BeginAnimation(TranslateTransform.XProperty, aX);

            DoubleAnimation aOp = new DoubleAnimation(1.0, 0.0, TimeSpan.FromSeconds(0.76));
            aOp.BeginTime = TimeSpan.FromSeconds(0.18);
            aOp.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            aOp.Completed += delegate { alvo.Children.Remove(moldura); };
            moldura.BeginAnimation(UIElement.OpacityProperty, aOp);
        }
    }

    // Transicao de subjanela / bottom-sheet em vidro escuro (pin_145452262961470540).
    // Escurece suavemente o fundo e sobe o card com mola fluida.
    public static class SubjanelaVidro
    {
        public static void Abrir(UIElement fundoEscuro, FrameworkElement sheet)
        {
            if (sheet == null) return;
            if (fundoEscuro != null) fundoEscuro.Visibility = Visibility.Visible;
            sheet.Visibility = Visibility.Visible;

            TranslateTransform tt = sheet.RenderTransform as TranslateTransform;
            if (tt == null)
            {
                tt = new TranslateTransform(0, 0);
                sheet.RenderTransform = tt;
            }

            if (Animar.Reduzir)
            {
                if (fundoEscuro != null) fundoEscuro.Opacity = 1;
                sheet.Opacity = 1;
                tt.Y = 0;
                return;
            }

            if (fundoEscuro != null)
                fundoEscuro.BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 1, 0.22, Animar.Chegada, 0));

            sheet.BeginAnimation(UIElement.OpacityProperty, Animar.De(0, 1, 0.20, Animar.Chegada, 0));
            DoubleAnimation slide = new DoubleAnimation(56, 0, TimeSpan.FromSeconds(0.38));
            slide.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.16 };
            tt.BeginAnimation(TranslateTransform.YProperty, slide);
        }

        public static void Fechar(UIElement fundoEscuro, FrameworkElement sheet, Action aoTerminar)
        {
            if (sheet == null) return;
            if (Animar.Reduzir)
            {
                sheet.Visibility = Visibility.Collapsed;
                if (fundoEscuro != null) fundoEscuro.Visibility = Visibility.Collapsed;
                if (aoTerminar != null) aoTerminar();
                return;
            }

            TranslateTransform tt = sheet.RenderTransform as TranslateTransform;
            if (tt == null)
            {
                tt = new TranslateTransform(0, 0);
                sheet.RenderTransform = tt;
            }

            if (fundoEscuro != null)
                fundoEscuro.BeginAnimation(UIElement.OpacityProperty, Animar.Para(0, 0.18, Animar.Partida, 0));

            DoubleAnimation slide = Animar.Para(44, 0.20, Animar.Partida, 0);
            tt.BeginAnimation(TranslateTransform.YProperty, slide);

            DoubleAnimation fade = Animar.Para(0, 0.20, Animar.Partida, 0);
            fade.Completed += delegate
            {
                sheet.Visibility = Visibility.Collapsed;
                if (fundoEscuro != null) fundoEscuro.Visibility = Visibility.Collapsed;
                if (aoTerminar != null) aoTerminar();
            };
            sheet.BeginAnimation(UIElement.OpacityProperty, fade);
        }
    }

    // Spinner prismatico com fundo 100% transparente (pin_527836018845024790) para flutuar sobre qualquer aba.
    public class SpinnerPrisma : Grid
    {
        public SpinnerPrisma()
        {
            Width = 36;
            Height = 36;
            Background = Brushes.Transparent;
            IsHitTestVisible = false;

            System.Windows.Shapes.Ellipse anelExt = new System.Windows.Shapes.Ellipse
            {
                StrokeThickness = 2.6,
                RenderTransformOrigin = new Point(0.5, 0.5),
                StrokeDashArray = new DoubleCollection { 14, 7 }
            };
            LinearGradientBrush g1 = new LinearGradientBrush();
            g1.StartPoint = new Point(0, 0); g1.EndPoint = new Point(1, 1);
            g1.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0xFF, 0xFF), 0.0));
            g1.GradientStops.Add(new GradientStop(Color.FromRgb(0x7C, 0xC4, 0xFF), 0.35));
            g1.GradientStops.Add(new GradientStop(Color.FromRgb(0xB8, 0x8F, 0xFF), 0.7));
            g1.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0xFF, 0xFF), 1.0));
            g1.Freeze();
            anelExt.Stroke = g1;
            RotateTransform rt1 = new RotateTransform(0);
            anelExt.RenderTransform = rt1;
            Children.Add(anelExt);

            System.Windows.Shapes.Ellipse anelInt = new System.Windows.Shapes.Ellipse
            {
                Margin = new Thickness(6),
                StrokeThickness = 1.6,
                RenderTransformOrigin = new Point(0.5, 0.5),
                StrokeDashArray = new DoubleCollection { 8, 9 },
                Opacity = 0.85
            };
            LinearGradientBrush g2 = new LinearGradientBrush();
            g2.StartPoint = new Point(1, 0); g2.EndPoint = new Point(0, 1);
            g2.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0xFF, 0xFF), 0.0));
            g2.GradientStops.Add(new GradientStop(Color.FromRgb(0x6E, 0xE7, 0xB7), 0.5));
            g2.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0xFF, 0xFF), 1.0));
            g2.Freeze();
            anelInt.Stroke = g2;
            RotateTransform rt2 = new RotateTransform(180);
            anelInt.RenderTransform = rt2;
            Children.Add(anelInt);

            Loaded += delegate
            {
                if (Animar.Reduzir) return;
                rt1.BeginAnimation(RotateTransform.AngleProperty,
                    new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.8)) { RepeatBehavior = RepeatBehavior.Forever });
                rt2.BeginAnimation(RotateTransform.AngleProperty,
                    new DoubleAnimation(180, -180, TimeSpan.FromSeconds(2.6)) { RepeatBehavior = RepeatBehavior.Forever });
            };
        }
    }

    // Fundo vivo com dispersao prismatica e ondas liquidas (ref efeitos-prismaticos Img 1 + Img 2 + 145452262961470538).
    // GPU-composited (DesiredFrameRate=30, BitmapCache, sem BlurEffect em tempo real).
    public class FundoPrismaVivo : Grid
    {
        readonly List<RotateTransform> _giros = new List<RotateTransform>();
        readonly List<TranslateTransform> _desloc = new List<TranslateTransform>();
        readonly List<DoubleAnimation> _anims = new List<DoubleAnimation>();
        bool _iniciado;

        public FundoPrismaVivo()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            Background = Pinceis.C(0x06, 0x07, 0x0B);

            // Camada 1: onda prismatica superior-esquerda (ciano / branco / violeta suave)
            CriarLobo(760, 520, HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(-220, -180, 0, 0),
                Color.FromArgb(0x46, 0x6E, 0xC8, 0xFF),
                Color.FromArgb(0x2E, 0xB8, 0x8F, 0xFF),
                Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF),
                0.78, 38.0, 26, -18);

            // Camada 2: singularidade/anel central-direito girando lentamente (branco -> ciano -> ambar/ouro sutil)
            CriarLobo(700, 700, HorizontalAlignment.Right, VerticalAlignment.Center, new Thickness(0, -40, -160, 0),
                Color.FromArgb(0x3C, 0xDC, 0xEC, 0xFF),
                Color.FromArgb(0x2C, 0x7C, 0xC4, 0xFF),
                Color.FromArgb(0x1A, 0xFF, 0xB8, 0x6E),
                0.72, -46.0, -24, 22);

            // Camada 3: arco prismatico inferior (violeta / verde menta suave)
            CriarLobo(640, 420, HorizontalAlignment.Center, VerticalAlignment.Bottom, new Thickness(-120, 0, 0, -200),
                Color.FromArgb(0x30, 0x9B, 0x7A, 0xFF),
                Color.FromArgb(0x22, 0x6E, 0xE7, 0xB7),
                Color.FromArgb(0x10, 0x7C, 0xC4, 0xFF),
                0.68, 52.0, 32, -14);

            // Anel orbital fino estilo singularidade / horizonte prismatico (rotacao continua)
            Grid anelHost = new Grid
            {
                Width = 560,
                Height = 560,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = new Point(0.5, 0.5),
                Opacity = 0.28,
                IsHitTestVisible = false,
                CacheMode = new BitmapCache()
            };
            System.Windows.Shapes.Ellipse anel = new System.Windows.Shapes.Ellipse
            {
                StrokeThickness = 1.6,
                Opacity = 0.9
            };
            LinearGradientBrush gAnel = new LinearGradientBrush();
            gAnel.StartPoint = new Point(0, 0);
            gAnel.EndPoint = new Point(1, 1);
            gAnel.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x00, 0x00, 0x00), 0.00));
            gAnel.GradientStops.Add(new GradientStop(Color.FromArgb(0xCC, 0x7C, 0xC4, 0xFF), 0.20));
            gAnel.GradientStops.Add(new GradientStop(Color.FromArgb(0xEE, 0xFF, 0xFF, 0xFF), 0.26));
            gAnel.GradientStops.Add(new GradientStop(Color.FromArgb(0x99, 0xB8, 0x8F, 0xFF), 0.34));
            gAnel.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x00, 0x00, 0x00), 0.48));
            gAnel.GradientStops.Add(new GradientStop(Color.FromArgb(0x88, 0xFF, 0xC4, 0x78), 0.68));
            gAnel.GradientStops.Add(new GradientStop(Color.FromArgb(0xEE, 0xFF, 0xFF, 0xFF), 0.74));
            gAnel.GradientStops.Add(new GradientStop(Color.FromArgb(0xAA, 0x6E, 0xE7, 0xB7), 0.82));
            gAnel.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x00, 0x00, 0x00), 1.00));
            gAnel.Freeze();
            anel.Stroke = gAnel;
            anelHost.Children.Add(anel);

            RotateTransform rtAnel = new RotateTransform(0);
            anelHost.RenderTransform = rtAnel;
            _giros.Add(rtAnel);
            Children.Add(anelHost);

            // Vinheta escura sutil para manter contraste absoluto nos cards
            Border vinheta = new Border { IsHitTestVisible = false };
            RadialGradientBrush rVin = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.48),
                GradientOrigin = new Point(0.5, 0.48),
                RadiusX = 0.78,
                RadiusY = 0.78
            };
            rVin.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x05, 0x06, 0x0A), 0.0));
            rVin.GradientStops.Add(new GradientStop(Color.FromArgb(0x38, 0x05, 0x06, 0x0A), 0.65));
            rVin.GradientStops.Add(new GradientStop(Color.FromArgb(0xB8, 0x05, 0x06, 0x0A), 1.0));
            rVin.Freeze();
            vinheta.Background = rVin;
            Children.Add(vinheta);

            Loaded += delegate { Iniciar(); };
        }

        void CriarLobo(double w, double h, HorizontalAlignment ha, VerticalAlignment va, Thickness margin,
            Color c0, Color c1, Color c2, double op, double durGiro, double dx, double dy)
        {
            System.Windows.Shapes.Ellipse el = new System.Windows.Shapes.Ellipse
            {
                Width = w,
                Height = h,
                HorizontalAlignment = ha,
                VerticalAlignment = va,
                Margin = margin,
                Opacity = op,
                IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.5),
                CacheMode = new BitmapCache()
            };
            RadialGradientBrush rg = new RadialGradientBrush
            {
                Center = new Point(0.45, 0.42),
                GradientOrigin = new Point(0.42, 0.38),
                RadiusX = 0.55,
                RadiusY = 0.55
            };
            rg.GradientStops.Add(new GradientStop(c0, 0.00));
            rg.GradientStops.Add(new GradientStop(c1, 0.42));
            rg.GradientStops.Add(new GradientStop(c2, 0.70));
            rg.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x00, 0x00, 0x00), 1.00));
            rg.Freeze();
            el.Fill = rg;

            RotateTransform rt = new RotateTransform(0);
            TranslateTransform tt = new TranslateTransform(0, 0);
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(rt);
            tg.Children.Add(tt);
            el.RenderTransform = tg;

            _giros.Add(rt);
            _desloc.Add(tt);

            DoubleAnimation aG = new DoubleAnimation(0, durGiro > 0 ? 360 : -360, TimeSpan.FromSeconds(Math.Abs(durGiro)));
            aG.RepeatBehavior = RepeatBehavior.Forever;
            Timeline.SetDesiredFrameRate(aG, 30);
            _anims.Add(aG);

            Children.Add(el);
            el.Tag = new double[] { dx, dy, Math.Abs(durGiro) * 0.6 };
        }

        void Iniciar()
        {
            if (_iniciado || Animar.Reduzir) return;
            _iniciado = true;

            for (int i = 0; i < _anims.Count && i < _giros.Count; i++)
            {
                _giros[i].BeginAnimation(RotateTransform.AngleProperty, _anims[i]);
            }
            if (_giros.Count > _anims.Count)
            {
                DoubleAnimation aAnel = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(28));
                aAnel.RepeatBehavior = RepeatBehavior.Forever;
                Timeline.SetDesiredFrameRate(aAnel, 30);
                _giros[_giros.Count - 1].BeginAnimation(RotateTransform.AngleProperty, aAnel);
            }
            for (int i = 0; i < _desloc.Count; i++)
            {
                FrameworkElement fe = Children[i] as FrameworkElement;
                double[] d = fe != null ? fe.Tag as double[] : null;
                if (d == null) continue;
                DoubleAnimation ax = new DoubleAnimation(-d[0], d[0], TimeSpan.FromSeconds(d[2]))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                DoubleAnimation ay = new DoubleAnimation(d[1], -d[1], TimeSpan.FromSeconds(d[2] * 1.18))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                Timeline.SetDesiredFrameRate(ax, 30);
                Timeline.SetDesiredFrameRate(ay, 30);
                _desloc[i].BeginAnimation(TranslateTransform.XProperty, ax);
                _desloc[i].BeginAnimation(TranslateTransform.YProperty, ay);
            }
        }
    }

    // Orbe organico cromatico vivo (ref 145452262961470658.mp4): gota de vidro com borda branca-ouro-ciano-magenta.
    // Usado no boot (CamadaAbertura) e no carregamento da otimizacao (SpinnerExecHost).
    public class OrbeCromaticoVivo : Grid
    {
        readonly RotateTransform _rtExt, _rtMid, _rtInt;
        readonly ScaleTransform _scExt, _scMid;
        bool _iniciado;

        public OrbeCromaticoVivo()
        {
            Width = 92;
            Height = 92;
            Background = Brushes.Transparent;
            IsHitTestVisible = false;
            ClipToBounds = false;

            // Halo externo organico (ciano -> magenta -> ouro/branco)
            System.Windows.Shapes.Ellipse halo = new System.Windows.Shapes.Ellipse
            {
                Margin = new Thickness(-8),
                Opacity = 0.62,
                RenderTransformOrigin = new Point(0.5, 0.5),
                CacheMode = new BitmapCache()
            };
            LinearGradientBrush gHalo = new LinearGradientBrush();
            gHalo.StartPoint = new Point(0, 0); gHalo.EndPoint = new Point(1, 1);
            gHalo.GradientStops.Add(new GradientStop(Color.FromArgb(0xCC, 0xFF, 0xE6, 0x9E), 0.00));
            gHalo.GradientStops.Add(new GradientStop(Color.FromArgb(0xBB, 0xFF, 0x7A, 0xD9), 0.34));
            gHalo.GradientStops.Add(new GradientStop(Color.FromArgb(0xCC, 0x6E, 0xC8, 0xFF), 0.68));
            gHalo.GradientStops.Add(new GradientStop(Color.FromArgb(0xBB, 0xFF, 0xFF, 0xFF), 1.00));
            gHalo.Freeze();
            halo.Stroke = gHalo;
            halo.StrokeThickness = 5.5;
            _rtExt = new RotateTransform(0);
            _scExt = new ScaleTransform(1.0, 0.94);
            TransformGroup tgExt = new TransformGroup();
            tgExt.Children.Add(_scExt);
            tgExt.Children.Add(_rtExt);
            halo.RenderTransform = tgExt;
            Children.Add(halo);

            // Camada intermediaria de dispersao viva (forma levemente oval contra-rotativa)
            System.Windows.Shapes.Ellipse anelMid = new System.Windows.Shapes.Ellipse
            {
                Margin = new Thickness(2),
                Opacity = 0.92,
                RenderTransformOrigin = new Point(0.5, 0.5)
            };
            LinearGradientBrush gMid = new LinearGradientBrush();
            gMid.StartPoint = new Point(1, 0); gMid.EndPoint = new Point(0, 1);
            gMid.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0xFF, 0xFF), 0.00));
            gMid.GradientStops.Add(new GradientStop(Color.FromRgb(0x7C, 0xC4, 0xFF), 0.28));
            gMid.GradientStops.Add(new GradientStop(Color.FromRgb(0xB8, 0x8F, 0xFF), 0.56));
            gMid.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0xC6, 0x70), 0.82));
            gMid.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0xFF, 0xFF), 1.00));
            gMid.Freeze();
            anelMid.Stroke = gMid;
            anelMid.StrokeThickness = 3.2;
            _rtMid = new RotateTransform(45);
            _scMid = new ScaleTransform(0.95, 1.03);
            TransformGroup tgMid = new TransformGroup();
            tgMid.Children.Add(_scMid);
            tgMid.Children.Add(_rtMid);
            anelMid.RenderTransform = tgMid;
            Children.Add(anelMid);

            // Lente escura central com reflexo superior de vidro macico
            Border lente = new Border
            {
                Margin = new Thickness(7),
                CornerRadius = new CornerRadius(99),
                BorderThickness = new Thickness(0, 1.2, 0, 0),
                BorderBrush = Pinceis.Ca(0x66, 0xFF, 0xFF, 0xFF)
            };
            RadialGradientBrush rLente = new RadialGradientBrush
            {
                Center = new Point(0.38, 0.30),
                GradientOrigin = new Point(0.34, 0.24),
                RadiusX = 0.72,
                RadiusY = 0.72
            };
            rLente.GradientStops.Add(new GradientStop(Color.FromArgb(0xF0, 0x2A, 0x30, 0x40), 0.00));
            rLente.GradientStops.Add(new GradientStop(Color.FromArgb(0xF2, 0x0E, 0x10, 0x16), 0.58));
            rLente.GradientStops.Add(new GradientStop(Color.FromArgb(0xF6, 0x05, 0x06, 0x0A), 1.00));
            rLente.Freeze();
            lente.Background = rLente;
            Children.Add(lente);

            // Reflexo interno cromado girando lentamente
            System.Windows.Shapes.Ellipse arcoInt = new System.Windows.Shapes.Ellipse
            {
                Margin = new Thickness(12),
                StrokeThickness = 1.6,
                StrokeDashArray = new DoubleCollection { 10, 14 },
                Opacity = 0.80,
                RenderTransformOrigin = new Point(0.5, 0.5)
            };
            LinearGradientBrush gInt = new LinearGradientBrush();
            gInt.StartPoint = new Point(0, 0); gInt.EndPoint = new Point(1, 1);
            gInt.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0xFF, 0xFF), 0.0));
            gInt.GradientStops.Add(new GradientStop(Color.FromRgb(0x6E, 0xE7, 0xB7), 0.5));
            gInt.GradientStops.Add(new GradientStop(Color.FromRgb(0x7C, 0xC4, 0xFF), 1.0));
            gInt.Freeze();
            arcoInt.Stroke = gInt;
            _rtInt = new RotateTransform(180);
            arcoInt.RenderTransform = _rtInt;
            Children.Add(arcoInt);

            Loaded += delegate { Iniciar(); };
        }

        void Iniciar()
        {
            if (_iniciado || Animar.Reduzir) return;
            _iniciado = true;

            DoubleAnimation g1 = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(4.2)) { RepeatBehavior = RepeatBehavior.Forever };
            DoubleAnimation g2 = new DoubleAnimation(45, -315, TimeSpan.FromSeconds(3.1)) { RepeatBehavior = RepeatBehavior.Forever };
            DoubleAnimation g3 = new DoubleAnimation(180, 540, TimeSpan.FromSeconds(2.4)) { RepeatBehavior = RepeatBehavior.Forever };
            DoubleAnimation s1 = new DoubleAnimation(0.94, 1.06, TimeSpan.FromSeconds(2.1))
            { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
            DoubleAnimation s2 = new DoubleAnimation(1.04, 0.94, TimeSpan.FromSeconds(2.6))
            { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };

            Timeline.SetDesiredFrameRate(g1, 30);
            Timeline.SetDesiredFrameRate(g2, 30);
            Timeline.SetDesiredFrameRate(g3, 30);
            Timeline.SetDesiredFrameRate(s1, 30);
            Timeline.SetDesiredFrameRate(s2, 30);

            _rtExt.BeginAnimation(RotateTransform.AngleProperty, g1);
            _rtMid.BeginAnimation(RotateTransform.AngleProperty, g2);
            _rtInt.BeginAnimation(RotateTransform.AngleProperty, g3);
            _scExt.BeginAnimation(ScaleTransform.ScaleXProperty, s1);
            _scMid.BeginAnimation(ScaleTransform.ScaleYProperty, s2);
        }
    }
}
