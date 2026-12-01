$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
dotnet publish src/MicMute/MicMute.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o artifacts/publish
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
Copy-Item artifacts/publish/MicMute.exe artifacts/MicMute.exe
Copy-Item README.md artifacts/publish/README.md
Compress-Archive artifacts/publish/* artifacts/MicMute-Portable.zip -Force
$iscc = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe'
if (Test-Path $iscc) {
  & $iscc installer/MicMute.iss
  if ($LASTEXITCODE -ne 0) { throw 'Installer failed' }
} else { if (Test-Path artifacts/MicMute-Setup.exe) { Move-Item artifacts/MicMute-Setup.exe artifacts/MicMute-Setup.previous.exe -Force }; Write-Warning 'Inno Setup 6 not installed; installer source is ready, Setup.exe was not built.' }
