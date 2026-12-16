using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GlassCloud;

public partial class MainWindow
{
    private sealed record PlayerCommand(string Label, Action Run);
    private PlayerCommand[] _commands = [];

    private void Commands_Click(object sender, RoutedEventArgs e)
    {
        if (_compact) ToggleCompact();
        SettingsPanel.Visibility = Visibility.Collapsed;
        SleepMenu.IsOpen = false;
        _commands =
        [
            new(_isPlaying ? "Pausar reprodução" : "Reproduzir música", () => PlayButton_Click(sender, e)),
            new("Próxima faixa", () => NextButton_Click(sender, e)),
            new("Faixa anterior", () => PreviousButton_Click(sender, e)),
            new("Miniplayer", ToggleCompact),
            new("Buscar na biblioteca", () => { FilterInput.Focus(); FilterInput.SelectAll(); }),
            new("Adicionar link do SoundCloud", () => LinkInput.Focus()),
            new("Adicionar músicas do computador", () => OpenLocal_Click(sender, e)),
            new("Abrir favoritas", () => FavoritesTab.IsChecked = true),
            new("Abrir fila", () => QueueTab.IsChecked = true),
            new("Temporizador de pausa", () => SleepButton_Click(SleepButton, e)),
            new("Ordem aleatória", () => ShuffleButton_Click(sender, e)),
            new("Alternar repetição", () => RepeatButton_Click(sender, e)),
            new("Configurações", () => SettingsButton_Click(sender, e))
        ];
        CommandInput.Clear();
        UpdateCommands();
        Commands.Visibility = Visibility.Visible;
        CommandInput.Focus();
    }

    private void FilterCommands(object sender, TextChangedEventArgs e) => UpdateCommands();

    private void UpdateCommands()
    {
        var term = CommandInput.Text.Trim();
        var results = _commands.Where(c => CultureInfo.CurrentCulture.CompareInfo.IndexOf(
            c.Label, term, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0).ToArray();
        CommandHint.Visibility = term.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoCommand.Visibility = results.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        CommandList.ItemsSource = results;
        CommandList.SelectedIndex = results.Length == 0 ? -1 : 0;
        if (results.Length > 0) CommandList.ScrollIntoView(results[0]);
    }

    private void DismissCommands(object sender, RoutedEventArgs e)
    {
        Commands.Visibility = Visibility.Collapsed;
        PlayButton.Focus();
        e.Handled = true;
    }

    private void CommandList_Click(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(CommandList, source) is ListBoxItem { Content: PlayerCommand command })
        {
            DismissCommands(sender, e);
            command.Run();
        }
    }

    private bool HandleCommandKey(KeyEventArgs e)
    {
        if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (!e.IsRepeat)
            {
                if (Commands.IsVisible) DismissCommands(this, e);
                else Commands_Click(this, e);
            }
        }
        else if (!Commands.IsVisible) return false;
        else if (e.Key == Key.Escape) DismissCommands(this, e);
        else if (e.Key == Key.Enter && CommandList.SelectedItem is PlayerCommand command)
        {
            DismissCommands(this, e);
            command.Run();
        }
        else if (e.Key is Key.Down or Key.Up && CommandList.Items.Count > 0)
        {
            CommandList.SelectedIndex = Math.Clamp(CommandList.SelectedIndex +
                (e.Key == Key.Up ? -1 : 1), 0, CommandList.Items.Count - 1);
            CommandList.ScrollIntoView(CommandList.SelectedItem);
        }
        else return true;
        e.Handled = true;
        return true;
    }
}
