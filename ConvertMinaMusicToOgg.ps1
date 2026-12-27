# Опциональный скрипт: сжимает Content\Assets\Music\Mina_*.wav -> .ogg (Vorbis q6 ~192 kbps),
# уменьшая размер музыки со ~100 МБ до ~11 МБ. tModLoader играет .wav и без него!
# Запуск из корня helluvia01:
# powershell.exe -ExecutionPolicy Bypass -File ./ConvertMinaMusicToOgg.ps1

$ErrorActionPreference = "Stop"
if (-not (Get-Command ffmpeg -ErrorAction SilentlyContinue)) {
    Write-Warning "ffmpeg не найден в PATH. Ничего страшного — tModLoader отлично играет .wav файлы напрямую!"
    exit 0
}

$musicDir = Join-Path (Get-Location).Path "Content\Assets\Music"
$wavs = Get-ChildItem -Path $musicDir -Filter "Mina_*.wav"
foreach ($w in $wavs) {
    $ogg = [System.IO.Path]::ChangeExtension($w.FullName, ".ogg")
    & ffmpeg -y -v error -i $w.FullName -c:a libvorbis -q:a 6 $ogg
    if ($LASTEXITCODE -eq 0 -and (Test-Path $ogg)) {
        Remove-Item $w.FullName -Force
        Write-Host "[OK] $($w.Name) -> $([System.IO.Path]::GetFileName($ogg)) ($((Get-Item $ogg).Length) bytes)" -ForegroundColor Green
    }
}
Write-Host "`nГотово! MinaMusicSystem автоматически подхватит .ogg." -ForegroundColor Cyan
