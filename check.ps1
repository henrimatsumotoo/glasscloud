$ErrorActionPreference = 'Stop'
$dotnet = (Get-Command dotnet.exe -ErrorAction SilentlyContinue).Source
if (!$dotnet -or !(& $dotnet --list-sdks)) {
    $dotnet = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
    if (!(Test-Path -LiteralPath $dotnet) -or !(& $dotnet --list-sdks)) {
        throw 'Instale o SDK .NET 8 x64 para compilar o GlassCloud.'
    }
}

Push-Location $PSScriptRoot
try {
    & $dotnet test GlassCloud.sln -c Release -warnaserror
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    node --test GlassCloud.Tests/playback.test.cjs
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally {
    Pop-Location
}
