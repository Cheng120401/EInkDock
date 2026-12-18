param(
    [string]$OutputDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'dist')
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$srcDir = Join-Path $repoRoot 'src'
$assetsDir = Join-Path $repoRoot 'assets'
$buildOutput = [IO.Path]::GetFullPath($OutputDirectory)

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Could not locate .NET Framework 4.x csc.exe.'
}

$icon = Join-Path $assetsDir 'einkdock.ico'
if (-not (Test-Path -LiteralPath $icon)) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Generate-Icon.ps1') -AssetsDir $assetsDir
}

New-Item -ItemType Directory -Path $buildOutput -Force | Out-Null
$target = Join-Path $buildOutput 'EInkDock.exe'
if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Force }

$sourceFiles = Get-ChildItem -LiteralPath $srcDir -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }
$manifest = Join-Path $srcDir 'app.manifest'

& $compiler /nologo /target:winexe /optimize+ /platform:x64 `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    /reference:System.Management.dll `
    "/win32manifest:$manifest" `
    "/win32icon:$icon" `
    "/out:$target" `
    @sourceFiles

if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }

$hash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
Set-Content -LiteralPath (Join-Path $buildOutput 'EInkDock.exe.sha256') -Value "$hash  EInkDock.exe" -Encoding ASCII

Get-Item -LiteralPath $target | Select-Object FullName, Length, @{N='Version';E={$_.VersionInfo.FileVersion}} | Format-Table -AutoSize
Write-Output "SHA256: $hash"
