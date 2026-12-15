using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using GlassCloud.Services;

namespace GlassCloud;

/// <summary>
/// Movimento dos controles, na mesma gramática do protótipo: um elemento por botão que
/// muda de estado (aviso de carga, ícone, cor) enquanto as molas cuidam de escala e cor.
/// O ícone antigo sai com blur antes de o novo entrar, nunca os dois ao mesmo tempo.
/// </summary>
public partial class MainWindow
{
    private SpringClock? _motionClock;
    private ScaleTransform? _playScale;
    private FrameworkElement? _playContent;
    private string _playGlyph = "\uE768";
    private bool _playLoading;
    private bool _playRequested;
    private DispatcherTimer? _playLoaderDelay;

    private void InitializeButtonMotion()
    {
        _motionClock = new SpringClock();
        _playLoaderDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _playLoaderDelay.Tick += (_, _) =>
        {
            _playLoaderDelay!.Stop();
            if (_playRequested)
            {
                SetPlayLoader(true);
            }
        };
        _playScale = new ScaleTransform(1, 1);
        PlayButton.RenderTransformOrigin = new Point(0.5, 0.5);
        PlayButton.RenderTransform = _playScale;
        _playContent = PlayButton.Content as FrameworkElement;

        var playPress = _motionClock.Track(0.2);
        var playHover = _motionClock.Track(0.34);
        _motionClock.Bind(now =>
        {
            var pressed = 1 - 0.09 * playPress.Evaluate(now);
            var hovered = 1 + 0.04 * playHover.Evaluate(now);
            _playScale.ScaleX = pressed * hovered;
            _playScale.ScaleY = pressed * hovered;
        });

        PlayButton.MouseEnter += (_, _) => playHover.SetTarget(1);
        PlayButton.MouseLeave += (_, _) => playHover.SetTarget(0);
        PlayButton.PreviewMouseLeftButtonDown += (_, _) => playPress.SetTarget(1);
        PlayButton.PreviewMouseLeftButtonUp += (_, _) => playPress.SetTarget(0);
        PlayButton.LostMouseCapture += (_, _) => playPress.SetTarget(0);

        AttachToggleMotion(RepeatButton, true);
        AttachToggleMotion(ShuffleButton, true);
        AttachToggleMotion(ClearQueueButton, false);
        AttachToggleMotion(PreviousButton, false);
        AttachToggleMotion(NextButton, false);
    }

    /// <summary>Aviso de carga: o botão pulsa enquanto o widget resolve o link.</summary>
    private void SetPlayLoader(bool loading)
    {
        _playRequested = loading;
        if (!loading)
        {
            _playLoaderDelay?.Stop();
        }

        if (_playLoading == loading)
        {
            return;
        }

        _playLoading = loading;
        if (loading)
        {
            SwapPlayContent(IconText(LoadGlyph(), new Thickness(0)), pulse: true);
            return;
        }

        // Volta para o ícone do estado real (que pode ter mudado durante a carga).
        _playGlyph = _isPlaying ? "\uE769" : "\uE768";
        ApplyPlayGlyph();
    }

    /// <summary>Troca o ícone do botão principal só se ele ainda não for o do estado atual.</summary>
    private void ApplyPlayGlyph()
    {
        if (_playContent?.Tag as string == _playGlyph)
        {
            return;
        }

        SwapPlayContent(IconText(_playGlyph, _isPlaying ? new Thickness(0) : new Thickness(3, 0, 0, 0)), pulse: false);
    }

    private DateTime _playLoaderSince;

    /// <summary>Marca o instante do clique para o aviso de carga só aparecer se a resposta demorar.</summary>
    private void ArmPlayLoader()
    {
        _playRequested = true;
        _playLoaderSince = DateTime.UtcNow;
        _playLoaderDelay!.Stop();
        _playLoaderDelay!.Start();
    }

    private static string LoadGlyph() => "\uE895";

    private void SwapPlayContent(FrameworkElement incoming, bool pulse)
    {
        // Sempre troca o ícone inteiro: manter o antigo quando o visual tree ainda não está montado
        // deixaria a interface mostrando o estado errado (ex.: ⏸ durante a pausa).
        var outgoing = _playContent;
        var parent = outgoing is null ? null : VisualTreeHelper.GetParent(outgoing) as Panel;
        _playContent = incoming;
        incoming.Opacity = 0.4;

        if (outgoing is null || parent is null)
        {
            incoming.Opacity = 1;
            PlayButton.Content = incoming;
            return;
        }

        var blur = new BlurEffect { Radius = 0 };
        outgoing.Effect = blur;
        var exit = new DoubleAnimation(0, 7, TimeSpan.FromSeconds(ButtonMotion.SwapSeconds))
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseIn }
        };
        exit.Completed += (_, _) =>
        {
            outgoing.Effect = null;
            parent.Children.Remove(outgoing);

            var enterBlur = new BlurEffect { Radius = 7 };
            incoming.Effect = enterBlur;
            parent.Children.Add(incoming);

            var enter = new DoubleAnimation(7, 0, TimeSpan.FromSeconds(ButtonMotion.SwapSeconds))
            {
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut }
            };
            enter.Completed += (_, _) =>
            {
                incoming.Effect = null;
                if (pulse && _playLoading)
                {
                    StartPlayPulse(incoming);
                }
            };
            var fade = new DoubleAnimation(0.4, 1, TimeSpan.FromSeconds(ButtonMotion.SwapSeconds));
            fade.Completed += (_, _) => incoming.Opacity = 1;
            incoming.BeginAnimation(OpacityProperty, fade);
            enterBlur.BeginAnimation(BlurEffect.RadiusProperty, enter);
        };
        blur.BeginAnimation(BlurEffect.RadiusProperty, exit);
    }

    /// <summary>Uma respiração curta (mola), só enquanto a carga está pendente.</summary>
    private void StartPlayPulse(FrameworkElement icon)
    {
        if (icon.RenderTransform is not ScaleTransform scale)
        {
            scale = new ScaleTransform(1, 1);
            icon.RenderTransformOrigin = new Point(0.5, 0.5);
            icon.RenderTransform = scale;
        }

        var timeline = new DoubleAnimation(1, 0.86, TimeSpan.FromSeconds(0.55))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, timeline);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, timeline);
    }

    private FrameworkElement IconText(string glyph, Thickness margin) => new TextBlock
    {
        Text = glyph,
        Tag = glyph,
        FontFamily = (FontFamily)FindResource("IconFont"),
        FontSize = 23,
        Margin = margin,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    /// <summary>Hover e pressão em molas para os botões de ícone (repeat, shuffle, limpar, anterior, próximo).</summary>
    private void AttachToggleMotion(Button button, bool lift)
    {
        var scale = new ScaleTransform(1, 1);
        button.RenderTransformOrigin = new Point(0.5, 0.5);
        button.RenderTransform = scale;

        var press = _motionClock!.Track(0.2);
        var hover = _motionClock!.Track(0.34);
        _motionClock!.Bind(now =>
        {
            var pressed = 1 - 0.08 * press.Evaluate(now);
            var hovered = 1 + (lift ? 0.06 : 0.035) * hover.Evaluate(now);
            scale.ScaleX = pressed * hovered;
            scale.ScaleY = pressed * hovered;
        });

        button.MouseEnter += (_, _) => hover.SetTarget(1);
        button.MouseLeave += (_, _) => hover.SetTarget(0);
        button.PreviewMouseLeftButtonDown += (_, _) => press.SetTarget(1);
        button.PreviewMouseLeftButtonUp += (_, _) => press.SetTarget(0);
        button.LostMouseCapture += (_, _) => press.SetTarget(0);
    }
}
