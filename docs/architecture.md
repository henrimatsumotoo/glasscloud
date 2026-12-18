# Arquitetura

- [App.xaml.cs](../GlassCloud/App.xaml.cs) coordena a instância única e a abertura da janela. [MainWindow.xaml.cs](../GlassCloud/MainWindow.xaml.cs) sincroniza a seleção, o transporte e os eventos. Procure primeiro nos arquivos parciais `MainWindow.Local`, `Library`, `Commands`, `PlayerTools`, `Motion` e `Popout` para alterar uma dessas responsabilidades.
- [PlayQueue](../GlassCloud/Models/PlayQueue.cs) decide a próxima faixa. [Track](../GlassCloud/Models/Track.cs) distingue arquivos locais por `LocalPath`. [LocalPlayer](../GlassCloud/Services/LocalPlayer.cs) reproduz via NAudio.
- [LinkValidator](../GlassCloud/Services/LinkValidator.cs) valida os links. [WidgetPlayer](../GlassCloud/Services/WidgetPlayer.cs) cria a página local do WebView2 sob demanda. As mensagens da página carregam um identificador de requisição para descartar eventos atrasados. O segundo widget consulta metadados durante a importação.
- [SettingsStore](../GlassCloud/Services/SettingsStore.cs) normaliza dados antigos e grava um temporário antes de substituir o JSON. Ao mudar [AppSettings](../GlassCloud/Models/AppSettings.cs), cubra a leitura de arquivos anteriores.
- [SpectrumView](../GlassCloud/Controls/SpectrumView.cs) desenha as barras usando uma fonte simulada ou a saída de áudio do Windows. Confira o custo de captura e desenho com o player minimizado e em pausa.

Os [arquivos por usuário e o protocolo do widget](../README.md#como-funciona) ajudam a diagnosticar problemas de reprodução.
