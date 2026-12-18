# GlassCloud

Player de música para Windows x64. Use português do Brasil na interface e na documentação.
Consulte [produto](PRODUCT.md) e [arquitetura](docs/architecture.md) para localizar o fluxo afetado.

## Ao trabalhar

1. Confira `git status -sb`, os chamadores e os testes do trecho em questão. Preserve alterações locais.
2. Defina como reproduzir o problema e qual resultado confirma a correção. Prefira os componentes existentes e a menor mudança completa.
3. Para bugs, acrescente um caso de regressão quando a cobertura atual perderia a falha. Para interface, confira os [estados visuais](docs/design.md).
4. Execute `.\check.ps1` na raiz em PowerShell e `git diff --check`. Revise o diff, inclusive arquivos novos. Relate os testes realizados e os limites da verificação.

## Limites do projeto

- Mantenha WPF e .NET 8. O estudo em `Motion/` tem ferramentas próprias. O aplicativo usa o widget oficial do SoundCloud e NAudio para áudio local.
- Use dados fictícios nos testes. Preserve a biblioteca, as capas e as preferências do usuário. Mantenha caminhos pessoais, perfis WebView2 e logs fora do Git.
- Separe verificação, geração de `Release/GlassCloud.exe` e envio ao GitHub. Atualize o documento correspondente quando um contrato ou comando mudar.

Consulte [preparo](docs/onboarding.md), [qualidade](docs/quality.md) e [configuração do toolkit](docs/setup.md) conforme a tarefa.
