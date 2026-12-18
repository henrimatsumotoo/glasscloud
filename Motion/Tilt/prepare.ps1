# Por padrão o áudio vem do filme publicado. -Musica aceita o recorte original.
param(
    [string]$Musica,
    [string]$Python = 'python'
)
$ErrorActionPreference = 'Stop'
if ($Musica) {
    $track = (Resolve-Path -LiteralPath $Musica).Path
    $filter = 'volume=-3.5dB,afade=t=out:st=25.66:d=0.2,aresample=48000'
} else {
    $track = Join-Path $PSScriptRoot 'GlassCloud-Cristal-Fila.mp4'
    $filter = 'aresample=48000,atrim=end_sample=1241339'
}

Push-Location "$PSScriptRoot/../.."
try {
    New-Item -ItemType Directory -Force 'artifacts/Cristal' | Out-Null
    $ffmpeg = 'Motion/node_modules/@ffmpeg-installer/win32-x64/ffmpeg.exe'
    & $ffmpeg -v error -y -i $track -vn -af $filter -ac 2 -c:a pcm_s16le artifacts/Cristal/song.wav
    if ($LASTEXITCODE) { throw 'Falha ao preparar a trilha.' }
    & $Python Motion/Tilt/bands.py
    if ($LASTEXITCODE) { throw 'Falha ao analisar o espectro.' }
} finally { Pop-Location }
