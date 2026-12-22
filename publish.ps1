$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$localSdk = Join-Path $env:LOCALAPPDATA 'game2026-sdk\dotnet.exe'
$dotnet = if (Test-Path -LiteralPath $localSdk) { $localSdk } else { 'dotnet' }

& $dotnet build Four.slnx -c Release
if ($LASTEXITCODE) { throw 'Build failed' }
& $dotnet run --project Tests -c Release --no-build
if ($LASTEXITCODE) { throw 'Test failed' }

$flags = @('-c','Release','-r','win-x64','--self-contained','true',
    '-p:PublishSingleFile=true','-p:EnableCompressionInSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true','-p:DebugType=None')
& $dotnet publish Client @flags -o dist/Four
if ($LASTEXITCODE) { throw 'Client publish failed' }
& $dotnet publish Server @flags -o dist/Four/Server
if ($LASTEXITCODE) { throw 'Server publish failed' }

# Never include server data or private keys in the distribution.
$files = @('Four.Client.exe','Server/Four.Server.exe','Fonts/OFL.txt','README.md','PROTOCOL.md')
Copy-Item -LiteralPath README.md,PROTOCOL.md -Destination dist/Four
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$dest = Join-Path $PSScriptRoot 'dist/Four-win-x64.zip'
$stream = [System.IO.File]::Create($dest)
try {
    $zip = [System.IO.Compression.ZipArchive]::new($stream,[System.IO.Compression.ZipArchiveMode]::Create)
    foreach ($file in $files) {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path "$PSScriptRoot/dist/Four" $file), "Four/$file") | Out-Null
    }
} finally {
    if ($zip) { $zip.Dispose() }
    $stream.Dispose()
}
Write-Output $dest
