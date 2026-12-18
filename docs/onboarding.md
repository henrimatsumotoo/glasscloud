# Desenvolvimento no Windows

Use Windows x64, PowerShell, SDK .NET 8 e Node.js com suporte a `node --test`. A primeira restauração usa NuGet. O teste do widget usa os módulos internos do Node.

1. Na raiz, execute `.\check.ps1`. O script tenta o SDK do PATH e, se o executável estiver ausente ou sem SDKs, procura em `%LOCALAPPDATA%\Microsoft\dotnet`.
2. Para abrir o player, use `dotnet run --project GlassCloud -c Release`. Se o PATH encontrar só o runtime, use `& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" run --project GlassCloud -c Release`. Outra instância já aberta recebe o foco.
3. Para testar o serviço real, use o WebView2 Runtime e conexão com a internet. Para testar a biblioteca, prefira um perfil de teste com arquivos descartáveis.

Se o build falhar, confira `dotnet --list-sdks` e a primeira mensagem de erro. Ao investigar preferências, copie o arquivo antes de tentar recuperá-lo. Os caminhos e a publicação do executável estão no [README](../README.md).
