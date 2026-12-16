using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using GlassCloud.Models;
using GlassCloud.Services;
using Microsoft.Win32;

namespace GlassCloud;

public partial class TrackEditor : Window
{
    private readonly Track _track;
    private string _cover;
    private BitmapImage? _picked;

    public TrackEditor(Track track, bool adding)
    {
        InitializeComponent();
        _track = track;
        _cover = track.ArtUrl;
        Heading.Text = adding ? "Adicionar música" : "Editar música";
        Confirm.Content = adding ? "Adicionar à fila" : "Salvar alterações";
        FileLabel.Text = Path.GetFileName(track.LocalPath) + "   ·   " + track.DurationLabel;
        FileLabel.ToolTip = track.LocalPath;
        SongTitle.Text = track.Title;
        Artist.Text = track.Artist;
        RefreshCover();
        Loaded += (_, _) => { SongTitle.Focus(); SongTitle.SelectAll(); };
    }

    private void DragHeader(object sender, MouseButtonEventArgs e) => DragMove();

    private void RefreshCover()
    {
        ClearCover.Visibility = _picked != null || _cover.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        try
        {
            Preview.ImageSource = _picked ?? (_cover.Length == 0 ? null : new BitmapImage(new Uri(_cover)));
        }
        catch (Exception) { Preview.ImageSource = null; }
    }

    private void PickCover(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Escolher capa", Filter = "Imagens|*.jpg;*.jpeg;*.png;*.bmp;*.gif" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            using var stream = dialog.OpenFile();
            _picked = LocalMusic.ReadCover(stream);
            RefreshCover();
            Hint.Text = "A capa será salva no GlassCloud.";
        }
        catch (Exception) { Hint.Text = "Não foi possível ler a imagem. Tente outra capa."; }
    }

    private void RemoveCover(object sender, RoutedEventArgs e)
    {
        _picked = null;
        _cover = string.Empty;
        Hint.Text = "A música ficará sem capa.";
        RefreshCover();
    }

    private void Save(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SongTitle.Text))
        {
            Hint.Text = "Digite o título da música.";
            SongTitle.Focus();
            return;
        }

        try
        {
            if (_picked != null) _cover = LocalMusic.CacheCover(_picked);
        }
        catch (Exception)
        {
            Hint.Text = "Não foi possível salvar a capa. Confira o espaço disponível.";
            return;
        }
        _track.Title = SongTitle.Text.Trim();
        _track.Artist = string.IsNullOrWhiteSpace(Artist.Text) ? "Artista desconhecido" : Artist.Text.Trim();
        _track.ArtUrl = _cover;
        DialogResult = true;
    }
}
