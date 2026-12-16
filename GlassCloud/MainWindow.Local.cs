using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GlassCloud.Models;
using GlassCloud.Services;
using Microsoft.Win32;

namespace GlassCloud;

public partial class MainWindow
{
    private LocalPlayer? _local;
    private bool _importingLocal;

    private async void OpenLocal_Click(object sender, RoutedEventArgs e)
    {
        if (_importingLocal) return;
        var dialog = new OpenFileDialog
        {
            Title = "Adicionar músicas do computador",
            Filter = $"Arquivos de áudio|{LocalMusic.AudioFilter}",
            Multiselect = true
        };
        if (dialog.ShowDialog(this) == true) await ImportLocalAsync(dialog.FileNames);
    }

    private void Local_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Effects = !_importingLocal && e.Data.GetData(DataFormats.FileDrop) is string[] paths &&
            paths.Any(LocalMusic.Supports) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void Local_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths) return;
        e.Handled = true;
        await ImportLocalAsync(paths);
    }

    private async Task ImportLocalAsync(string[] paths)
    {
        if (_importingLocal || paths.Length == 0) return;
        _importingLocal = true;
        LocalButton.IsEnabled = false;
        if (_compact) ToggleCompact();
        SettingsPanel.Visibility = Visibility.Collapsed;
        var added = 0;
        var failed = 0;
        Track? first = null;
        try
        {
            foreach (var path in paths)
            {
                StatusText.Text = $"Lendo {Path.GetFileName(path)}…";
                Track track;
                try
                {
                    track = await Task.Run(() => LocalMusic.ReadAsync(path));
                }
                catch (Exception)
                {
                    failed++;
                    continue;
                }
                if (_closingAnimation) return;
                var previous = _queue.Items.Concat(_favorites).FirstOrDefault(t => t.LibraryKey == track.LibraryKey);
                if (previous is not null) track = previous;
                if (paths.Length == 1 && !EditDetails(track, adding: true))
                {
                    StatusText.Text = "Importação cancelada.";
                    return;
                }

                first ??= track;
                if (!_queue.Items.Contains(track))
                {
                    _queue.Add(track);
                    added++;
                }
            }

            if (first is null)
            {
                StatusText.Text = "Não foi possível ler o áudio. Confira o arquivo e o formato.";
                return;
            }
            QueueTab.IsChecked = true;
            FilterInput.Clear();
            if (_queue.Current is null)
            {
                _queue.Select(_queue.Items.IndexOf(first));
                await PlayTrackAsync(first, autoPlay: false);
            }
            QueueList.ScrollIntoView(first);
            UpdateQueueSummary();
            ScheduleSettingsSave();
            StatusText.Text = added switch
            {
                0 => "A música já está na fila.",
                1 => "Música adicionada à fila.",
                _ => $"{added} músicas adicionadas à fila."
            };
            if (failed > 0) StatusText.Text += $" Arquivos não lidos: {failed}.";
        }
        finally
        {
            _importingLocal = false;
            LocalButton.IsEnabled = true;
        }
    }

    private void EditLocal_Click(object sender, RoutedEventArgs e)
    {
        var track = sender == EditCurrent ? _queue.Current : (sender as Button)?.DataContext as Track;
        if (track is { IsLocal: true } && EditDetails(track, adding: false))
            StatusText.Text = "Alterações salvas no GlassCloud.";
    }

    private bool EditDetails(Track track, bool adding)
    {
        var editor = new TrackEditor(track, adding) { Owner = this };
        if (editor.ShowDialog() != true) return false;

        // Depois de restaurar a biblioteca, fila e favoritas podem ter instâncias distintas.
        foreach (var item in _queue.Items.Concat(_favorites).Where(t => t.LibraryKey == track.LibraryKey))
        {
            item.Title = track.Title;
            item.Artist = track.Artist;
            item.ArtUrl = track.ArtUrl;
        }
        if (_queue.Current?.LibraryKey == track.LibraryKey) ShowTrack(_queue.Current);
        QueueList.Items.Refresh();
        UpdateQueueSummary();
        ScheduleSettingsSave();
        return true;
    }

    private void CloseLocal()
    {
        var previous = _local;
        _local = null;
        previous?.Dispose();
    }

    private void OpenLocal(Track track)
    {
        if (!File.Exists(track.LocalPath)) throw new FileNotFoundException("Arquivo de áudio não encontrado.");
        var player = new LocalPlayer(track.LocalPath!) { Volume = VolumeSlider.Value / 100 };
        _local = player;
        track.DurationMs = (long)player.DurationMs;
        player.Ended += error =>
        {
            Dispatcher.InvokeAsync(async () =>
            {
                if (_local != player || _closingAnimation) return;
                if (error is not null) ShowPlaybackError(error);
                else await AdvanceAfterFinishAsync();
            });
        };
    }

    private Task PauseCurrentAsync()
    {
        if (_local is null)
            return _playerReady && _activeRequestId >= 0 ? _player.PauseAsync() : Task.CompletedTask;
        _local.Pause();
        _latestPositionMs = _local.PositionMs;
        UpdateProgress(_latestPositionMs);
        SetPlaying(false);
        return Task.CompletedTask;
    }

    private Task SeekCurrentAsync(double ms)
    {
        if (_local is null) return _activeRequestId >= 0 ? _player.SeekAsync(ms) : Task.CompletedTask;
        _local.Seek(ms);
        _latestPositionMs = _local.PositionMs;
        UpdateProgress(_latestPositionMs);
        return Task.CompletedTask;
    }
}
