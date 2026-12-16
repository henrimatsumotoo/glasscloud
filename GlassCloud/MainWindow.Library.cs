using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GlassCloud.Models;

namespace GlassCloud;

public partial class MainWindow
{
    private readonly ObservableCollection<Track> _favorites = new();
    private bool ShowingFavorites => FavoritesTab.IsChecked == true;

    private void LibraryTab_Checked(object sender, RoutedEventArgs e)
    {
        _tabFast.SetTarget(ShowingFavorites ? 1 : 0);
        _tabSlow.SetTarget(ShowingFavorites ? 1 : 0);
        QueueList.Items.Filter = null;
        QueueList.ItemsSource = ShowingFavorites ? _favorites : _queue.Items;
        FilterHint.Text = ShowingFavorites ? "Buscar nas favoritas" : "Buscar na fila";
        ClearQueueButton.Visibility = ShowingFavorites ? Visibility.Collapsed : Visibility.Visible;
        ApplyLibraryFilter();
    }

    private void SelectCurrentInLibrary(bool scroll)
    {
        var current = _queue.Current;
        if (ShowingFavorites)
            current = _favorites.FirstOrDefault(item => item.LibraryKey == current?.LibraryKey);

        QueueList.SelectedItem = current is not null && QueueList.Items.Contains(current) ? current : null;
        if (scroll && QueueList.SelectedItem is Track selected) QueueList.ScrollIntoView(selected);
    }

    private void UpdateQueueSummary()
    {
        var count = QueueList.Items.Count;
        var duration = QueueList.Items.Cast<Track>().Sum(t => Math.Max(0d, t.DurationMs));
        var label = count == 1 ? "1 faixa" : $"{count} faixas";
        QueueCountText.Text = duration > 0 ? $"{label}  ·  {FormatTime(duration)}" : label;
        QueueEmptyText.Text = ShowingFavorites && _favorites.Count == 0
            ? "Toque no coração para salvar uma faixa aqui."
            : !ShowingFavorites && _queue.IsEmpty
                ? "Arraste músicas aqui ou cole um link do SoundCloud."
                : "Nenhuma faixa encontrada.";
        QueueEmptyText.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearQueueButton.IsEnabled = !ShowingFavorites && !_queue.IsEmpty && QueueList.Items.Filter is null;
    }

    private void RefreshFavorite()
    {
        var current = _queue.Current;
        var saved = current is not null && _favorites.Any(t => t.LibraryKey == current.LibraryKey);
        FavoriteButton.IsEnabled = current is not null;
        FavoriteButton.Content = saved ? "\uEB52" : "\uEB51";
        FavoriteButton.Foreground = saved ? new SolidColorBrush(Color.FromRgb(255, 153, 192))
            : (Brush)FindResource("TextBrush");
        FavoriteButton.ToolTip = saved ? "Remover das favoritas (Ctrl+D)" : "Adicionar às favoritas (Ctrl+D)";
    }

    private void FavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_queue.Current is { } track) ToggleFavorite(track);
    }

    private void RemoveFavorite_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Track track }) ToggleFavorite(track);
    }

    private void ToggleFavorite(Track track)
    {
        var saved = _favorites.FirstOrDefault(item => item.LibraryKey == track.LibraryKey);
        if (saved is null) _favorites.Insert(0, track);
        else _favorites.Remove(saved);

        RefreshFavorite();
        UpdateQueueSummary();
        if (ShowingFavorites) SelectCurrentInLibrary(scroll: false);
        StatusText.Text = saved is null ? "Faixa salva nas favoritas." : "Faixa removida das favoritas.";
        ScheduleSettingsSave();
    }

    private int QueueFavorite(Track track)
    {
        var existing = _queue.Items.FirstOrDefault(item => item.LibraryKey == track.LibraryKey);
        if (existing is not null) return _queue.Items.IndexOf(existing);
        return _queue.Add(track);
    }

    private async void AddFavoriteToQueue_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Track track }) return;
        var previousCount = _queue.Items.Count;
        var index = QueueFavorite(track);
        if (_queue.Current is null && _queue.Select(index) is { } selected)
            await PlayTrackAsync(selected, autoPlay: false);
        else
            StatusText.Text = previousCount == _queue.Items.Count ? "Esta faixa já está na fila." : "Faixa adicionada à fila.";
    }
}
