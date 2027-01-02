param([string]$PastaDeVideos)

$ErrorActionPreference = 'Stop'
$projeto = Split-Path $PSScriptRoot -Parent
$jogo = Join-Path $projeto 'BuildDirector\Pocket Dungeon Director.exe'
if (!(Test-Path -LiteralPath $jogo -PathType Leaf)) {
    throw 'Compile o player do Modo Diretor com PocketDungeon.Editor.PocketDirectorBuild.Windows.'
}
$ffmpeg = (Get-Command ffmpeg -CommandType Application -ErrorAction Stop).Source
if (!$PastaDeVideos) {
    $PastaDeVideos = Join-Path (Split-Path $projeto -Parent) 'PocketDungeonClipes'
}
$PastaDeVideos = [IO.Path]::GetFullPath($PastaDeVideos)
[void][IO.Directory]::CreateDirectory($PastaDeVideos)
$take = [guid]::NewGuid().ToString('N').Substring(0, 8)
$trabalho = Join-Path ([IO.Path]::GetTempPath()) "pocket-director-$take"
$frames = Join-Path $trabalho 'frames'
[void][IO.Directory]::CreateDirectory($trabalho)
$log = Join-Path $trabalho 'player.log'
$destino = Join-Path $PastaDeVideos "rei-esqueleto-$(Get-Date -Format yyyyMMdd-HHmmss)-$take.mp4"

Write-Host "Gravando Rei Esqueleto em 9:16. Log: $log"
$argumentos = @('-batchmode', '-logFile', ('"{0}"' -f $log), '--pd-director', ('"{0}"' -f $frames))
$processo = Start-Process -FilePath $jogo -ArgumentList $argumentos -WindowStyle Hidden -PassThru
if (!$processo.WaitForExit(720000)) {
    $processo.Kill()
    throw "Tempo de captura excedido. Log: $log"
}
if ($processo.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -Pattern 'POCKET DIRECTOR OK' -Quiet)) {
    throw "A luta nao terminou como esperado. Log: $log"
}

$provisorio = Join-Path $trabalho 'captura.mp4'
& $ffmpeg -hide_banner -loglevel error -framerate 30 -start_number 0 -i (Join-Path $frames 'frame_%05d.jpg') -an -c:v libx264 -crf 20 -maxrate 11M -bufsize 20M -pix_fmt yuv420p -movflags +faststart $provisorio
if ($LASTEXITCODE -ne 0) { throw "Falha na exportacao. Quadros: $frames" }
Move-Item -LiteralPath $provisorio -Destination $destino
Get-ChildItem -LiteralPath $frames -File -Filter 'frame_*.jpg' | Remove-Item
Write-Output $destino
