<p align="center"><img src="GlassCloud/Assets/GlassCloud.png" width="140" alt="Nuvem de vidro azul com botão de play"></p>

# GlassCloud

**[Baixar GlassCloud.exe para Windows x64](https://github.com/henrimatsumotoo/glasscloud/raw/refs/heads/main/Release/GlassCloud.exe)** · 79,2 MB · [Assistir à demonstração](https://github.com/henrimatsumotoo/glasscloud/raw/refs/heads/main/Motion/Tilt/GlassCloud-Cristal-Fila.mp4)

O .NET está incluído. Para o SoundCloud, use o Microsoft Edge WebView2 Runtime e uma conexão à internet.

Player para Windows com uma fila compartilhada entre arquivos locais e faixas do SoundCloud.

[![GlassCloud com a biblioteca e os controles de reprodução em camadas](Motion/Tilt/Capa-Cristal-Fila.jpg)](https://github.com/henrimatsumotoo/glasscloud/raw/refs/heads/main/Motion/Tilt/GlassCloud-Cristal-Fila.mp4)

O vídeo mostra uma fila de demonstração. Na primeira abertura, a biblioteca começa vazia. As músicas, capas e preferências de cada pessoa ficam no próprio computador.

O NAudio reproduz arquivos do computador. As faixas do SoundCloud tocam pelo widget oficial, sem baixar ou armazenar o áudio.

## Músicas do computador

1. Use **Ctrl+O**, clique no botão de arquivo ao lado do **+** ou arraste músicas para a janela. Formatos disponíveis incluem MP3, WAV, FLAC, M4A, AAC e WMA, conforme os codecs do Windows.
2. Ao importar uma faixa, confira título, artista e capa. Clique em **Escolher capa** para usar uma imagem do computador e depois em **Adicionar à fila**.
3. Selecione várias músicas para adicioná-las de uma vez. Passe o mouse sobre a faixa e clique no lápis para editar seus dados ou use **Editar música** no player.

Os dados ficam em `%AppData%\GlassCloud\settings.json` e as capas em `%AppData%\GlassCloud\Covers`. Mantenha o áudio na pasta original. Se mover um arquivo, remova a entrada antiga e importe-o novamente.

> Este projeto não é afiliado, patrocinado nem endossado pelo SoundCloud. "SoundCloud" é marca dos seus respectivos donos. O nome, o ícone e a interface do app não usam o logotipo do SoundCloud nem sugerem endosso.

## Recursos

- Janela sem borda com Acrylic do Windows 11, fundo sólido alternativo, acabamento de vidro nas barras e botões, controles de janela estilo semáforo e ícones Segoe Fluent.
- Colar link de faixa ou de playlist (`/sets/`): a playlist é expandida em faixas via `getSounds` do widget; links inválidos, de perfil ou de outro site recebem mensagem amigável.
- Fila própria: adicionar, remover, mover para cima/baixo, limpar, embaralhar e repetir (desligado / tudo / uma).
- Reprodução pelo widget oficial: play/pause, avanço/retrocesso (faixa anterior reinicia após 3 s), busca por clique ou teclado na barra de progresso, volume, avanço automático no evento `finish`.
- Artista, título, capa, duração e o link "Tocando no SoundCloud" apontando para o `permalink_url` da faixa atual.
- Configurações: mostrar/ocultar o widget do SoundCloud (oculto por padrão) e brilho ambiente com a capa (padrão: ligado). Ocultar o widget não interrompe a reprodução.
- Persistência em `%AppData%\GlassCloud\settings.json`: fila, faixa atual, volume, repeat, shuffle e as duas opções acima. A fila é restaurada ao abrir com a faixa atual carregada (pausada).
- A biblioteca tem busca por título ou artista, duração de cada faixa e tempo total dos resultados.
- O coração salva a faixa atual nas **Favoritas** deste computador. Limpar a fila preserva as favoritas. Na aba Favoritas, use o botão de soma para enfileirar ou dê dois cliques para tocar. Se a música já estiver na fila, o app usa a entrada existente.
- O pop-out preto e branco mantém capa, artista, controles e tempo restante. Passe o mouse para ver as ações extras. Arraste pelo fundo para mover a janela. Na ilha, clique no título ou passe sobre a capa para expandir. Use o alfinete para manter a janela acima das outras.
- O relógio pausa a reprodução após 15, 30, 45 ou 60 minutos. Clique novamente no relógio para alterar ou cancelar a contagem. O temporizador e a fixação valem até fechar o aplicativo.

## Atalhos

| Atalho | Ação |
| --- | --- |
| Ctrl+M | Alternar entre biblioteca e pop-out |
| Ctrl+I no pop-out | Alternar entre pop-out e ilha |
| V no pop-out | Alternar a barra entre volume e progresso |
| Ctrl+K | Abrir a busca de comandos na biblioteca. Use as setas, Enter ou Esc |
| Ctrl+D | Adicionar ou remover a faixa atual das favoritas |
| Ctrl+F | Buscar na aba selecionada |
| Ctrl+L | Focar o campo de link |
| Esc | Fechar configurações ou limpar a busca em foco |
| Enter na lista | Reproduzir a faixa selecionada |
| Espaço | Reproduzir ou pausar fora dos campos de texto e seletores de aba |
| Ctrl+← ou Ctrl+→ | Voltar ou avançar na fila fora dos campos de texto |
| ← ou → na barra de progresso | Voltar ou avançar 5 segundos |
| M | Alternar o mudo fora dos campos de texto |
| Roda do mouse sobre o volume | Ajustar em passos de 5 pontos |

## Demonstração e estudo de movimento

[Cristal](Motion/Tilt/GlassCloud-Cristal-Fila.mp4) mostra a biblioteca, o espectro, o pop-out e a ilha em Full HD a 60 fps. A trilha usa um trecho de “apólices + gukesh [read desc]”, de elkay alternative. As três capturas em [assets](Motion/Tilt/assets) alimentam a animação e ficam fora do executável.

Para gerar uma prévia no Windows x64, use Node.js 20 ou posterior, Edge, Python e NumPy. Execute na raiz do projeto.

~~~powershell
npm ci --prefix Motion
.\Motion\Tilt\prepare.ps1
node Motion/Tilt/render.cjs
~~~

Confira `artifacts/Cristal/sheet.jpg` e execute `node Motion/Tilt/render.cjs video` para renderizar uma nova cópia em `artifacts/Cristal/`. O preparo usa o áudio do MP4 publicado. Para usar o recorte original de 25,86 segundos, passe `-Musica caminho\apolicces.mp3` ao script de preparo.

### Estudo interativo

Abra [GlassCloud.html](Motion/GlassCloud.html) no navegador e clique para ouvir a trilha. A animação tem um cursor programado, dados ilustrativos e 28 batidas em 14 segundos. O aplicativo Windows usa seus próprios controles e os metadados da faixa atual. O gráfico do estudo é ilustrativo e o aplicativo não coleta um histórico de escuta.

O [vídeo](Motion/GlassCloud.mp4) tem 840 quadros de 1440 × 1440 a 60 fps. Para reproduzir a renderização no Windows x64, use Node, Edge, Python com NumPy e execute na pasta Motion os comandos abaixo. O último comando gera quatro amostras por quadro com Playwright e as combina no FFmpeg. O arquivo HTML já contém a fonte, o script e a música.

~~~powershell
npm ci
python score.py
node render.cjs
node render.cjs video
~~~

A fonte Geist é distribuída sob a licença [SIL OFL](GlassCloud/Fonts/LICENSE.txt).

## Requisitos

- Windows 10 versão 2004 (build 19041) ou superior, x64.
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) para compilar (o projeto usa `net8.0-windows10.0.19041.0`, WPF).
- [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) (já vem no Windows 11; no Windows 10 pode ser necessário instalá-lo).
- Conexão com a internet para ouvir o SoundCloud. Arquivos locais podem ser tocados offline.

O Acrylic depende do compositor do Windows 11; onde ele não estiver disponível, a janela usa um fundo sólido escuro em vez de falhar.

## Compilar e rodar

Para preparar o ambiente e verificar o projeto, siga o [guia de desenvolvimento](docs/onboarding.md). O [guia do toolkit](docs/setup.md) descreve como o Codex usa as instruções deste repositório.

```powershell
dotnet build GlassCloud.sln -c Release
dotnet run --project GlassCloud -c Release
```

O build local fica em `GlassCloud\bin\Release\net8.0-windows10.0.19041.0\` e usa os arquivos dessa pasta.

### Executável único para Windows x64

Na raiz do projeto, execute o comando abaixo para publicar `Release\GlassCloud.exe` com o .NET e as bibliotecas do aplicativo incluídos.

```powershell
dotnet publish GlassCloud/GlassCloud.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o Release
```

Você pode copiar só o arquivo `Release\GlassCloud.exe`. A reprodução pelo SoundCloud usa o Microsoft Edge WebView2 Runtime instalado no Windows e requer internet. Na primeira execução, o .NET extrai os componentes em uma pasta temporária do usuário. A [arte da nuvem e o ícone](GlassCloud/Assets/Logo.md) ficam no projeto.

Para compilar e executar os testes .NET e os testes do widget com Node.js, use o PowerShell na raiz do repositório.

```powershell
.\check.ps1
```

## Como usar

1. Abra o app e cole um link do SoundCloud na caixa à esquerda (faixa ou playlist `/sets/`). Pressione `Enter` ou clique em `+`.
2. A faixa (ou cada faixa da playlist) entra na fila. O primeiro item adicionado é selecionado e carregado pausado; adicionar nunca começa a tocar sozinho.
3. Dê dois cliques numa faixa da fila ou use os controles para tocar. O botão de play/pause, a barra de progresso, o volume, o repeat e o shuffle controlam o widget.
4. O botão de engrenagem abre as configurações (widget visível e brilho ambiente). O `×` da faixa remove, e as setas sobem/descem a faixa na fila.
5. Ao reabrir, a biblioteca e as preferências são restauradas com a faixa atual pausada.

Arquivos do app:

- `%AppData%\GlassCloud\settings.json` — preferências, fila e favoritas.
- `%LocalAppData%\GlassCloud\site\player.html` — página local gerada quando o app inicializa o widget sob demanda.
- `%LocalAppData%\GlassCloud\webview2\` — dados do WebView2.
- `%LocalAppData%\GlassCloud\crash.log` — registro de erro não tratado, se ocorrer.

## Como funciona

- `GlassCloud\Services\WidgetPlayer.cs` inicializa o WebView2 com `--autoplay-policy=no-user-gesture-required`, mapeia o host virtual `glass.local` para uma página local que carrega o script oficial do widget (`https://w.soundcloud.com/player/api.js`) e conversa por mensagens JSON (`chrome.webview.postMessage`).
- Comandos app → página: `load`, `probe`, `play`, `pause`, `seek`, `volume`.
- Eventos página → app: `ready`, `state`, `finish`, `sound`, `sounds`, `error`.
- A página principal hospeda o widget de reprodução, oculto por padrão (`single_active: 'false'`). Um segundo widget oculto e preguiçoso é usado só para `probe` (ler metadados e faixas de playlists sem interromper a reprodução atual).
- Cada carga tem um `requestId`; enquanto uma nova carga está em andamento, eventos da carga anterior são ignorados pelo app, evitando que a interface mostre uma faixa diferente da que o widget está tocando.
- `GlassCloud\Models\PlayQueue.cs` implementa a fila, o histórico do shuffle e os modos de repetição; `GlassCloud\Services\LinkValidator.cs` valida e normaliza links; `GlassCloud\Services\SettingsStore.cs` lê/grava o JSON com tolerância a arquivo ausente ou corrompido.
- `GlassCloud\Services\ArtworkUrl.cs` troca as URLs de capa/avatar do CDN do SoundCloud (`-large`, 100x100) pela versão `-t500x500`, e as imagens são decodificadas em 512 px e renderizadas com `BitmapScalingMode=HighQuality`.
- `GlassCloud\MainWindow.xaml(.cs)` contém a janela, a animação de entrada/saída, o Acrylic via `DwmSetWindowAttribute`, a ponte com o `WidgetPlayer` e a restauração/salvamento das preferências.

## O que foi verificado de fato

Verificado ao vivo no Windows (capturas de tela e inspeção do `settings.json`):

- Iniciar o app, carregar o widget oficial e importar uma faixa e uma playlist `/sets/` (expandida em várias faixas) sem interromper a reprodução em andamento.
- Play/pause (ícone, estado e texto de status), busca na barra de progresso por clique, avanço automático no fim da faixa, repetir uma faixa, alternar shuffle/repeat com destaque visual.
- Duplo clique na fila, remover a faixa atual (pausa e carrega a próxima pausada com título e widget sincronizados).
- Mensagem amigável para link de outro site e para faixa indisponível/privada/bloqueada (usei um link de faixa inexistente; o widget respondeu com erro e o app mostrou "Faixa privada, bloqueada ou indisponível no SoundCloud.").
- Persistência: `settings.json` gravado durante o uso e ao fechar; ao reabrir, fila de 5 faixas, faixa atual, volume, widget visível/oculto e brilho ambiente foram restaurados corretamente.
- Ocultar o widget preserva o layout e a reprodução; mostrar de novo exibe o widget e o play funciona.

O [guia de qualidade](docs/quality.md) descreve a cobertura automatizada e os testes manuais de reprodução.

Não verificado / fora do escopo atual:

- O teste automatizado do widget verifica eventos de reprodução simulados. A saída de som exige uma conferência manual.
- Links reais de faixas privadas/bloqueadas por região ou DRM (o caminho de erro foi verificado com uma faixa indisponível).
- Reordenar faixas arrastando (a reordenação é pelos botões subir/descer; a lógica da fila é testada, mas o clique nos botões de mover não foi exercitado ao vivo nesta fase).
- Teclas de mídia / SMTC e download de faixas do SoundCloud.
- Instalador e assinatura de código.

## Limitações e avisos

- Faixas online dependem do widget oficial do SoundCloud e da disponibilidade do conteúdo.
- O app não extrai áudio nem acessa API interna; portanto não consegue tocar nada que o widget não carregue.
- A fila e os metadados (título, artista, capa, duração, permalink) vêm do widget (`getSounds`/`getCurrentSound`), não de API privada.
- Antes de publicar ou distribuir, revise os Termos de Uso, as diretrizes de marca/atribuição e as regras de desenvolvedor do SoundCloud, além da licença do WebView2 e do .NET. O nome GlassCloud é um nome de trabalho e não deve ser acompanhado do logotipo do SoundCloud.

## Estrutura

- `GlassCloud/` — app WPF (`App.xaml`, `MainWindow.xaml`, modelos e serviços).
- `GlassCloud.Tests/` — testes xUnit e testes do widget com Node.js.
- `GlassCloud.sln` — solução com os dois projetos.
- `Release/GlassCloud.exe` — aplicativo para Windows x64.
- `Motion/` — demonstração, estudo interativo e ferramentas de renderização.
- `docs/` — guias de desenvolvimento e testes.
