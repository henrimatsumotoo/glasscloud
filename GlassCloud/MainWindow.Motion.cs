using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GlassCloud.Services;

namespace GlassCloud;

public partial class MainWindow
{
    private readonly SpringClock _motionClock = new();
    private readonly DispatcherTimer _playLoaderDelay = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private bool _playRequested;

    private void InitializeButtonMotion()
    {
        _playLoaderDelay.Tick += (_, _) =>
        {
            _playLoaderDelay.Stop();
            if (_playRequested) SetPlayLoader(true);
        };
        AttachToggleMotion(PlayButton, true);
        AttachToggleMotion(PopPlay, true);
        AttachToggleMotion(FavoriteButton, true);
        AttachToggleMotion(RepeatButton, true);
        AttachToggleMotion(ShuffleButton, true);
        AttachToggleMotion(ClearQueueButton, false);
        AttachToggleMotion(PreviousButton, false);
        AttachToggleMotion(NextButton, false);
    }

    private void ArmPlayLoader()
    {
        _playRequested = true;
        _playLoaderDelay.Start();
    }

    private void SetPlayLoader(bool loading)
    {
        if (!loading) _playLoaderDelay.Stop();
        _playRequested = loading;
        BusyGlyph.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;
        MainGlyph.Visibility = loading ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Hover e pressão em molas para os botões de ícone (repeat, shuffle, limpar, anterior, próximo).</summary>
    private void AttachToggleMotion(Button button, bool lift)
    {
        var scale = new ScaleTransform(1, 1);
        button.RenderTransformOrigin = new Point(0.5, 0.5);
        button.RenderTransform = scale;

        var press = _motionClock.Track(0.2);
        var hover = _motionClock.Track(0.34);
        _motionClock.Bind(now =>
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
