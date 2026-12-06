# CamGuard 构建脚本：.NET Framework 4.x 自带 csc，不需要装 SDK
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out  = Join-Path $root 'dist'
$null = New-Item -ItemType Directory -Force -Path $out

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'csc.exe not found (.NET Framework 4.x required)' }

$src = @(Get-ChildItem -Path (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName })
$refs = @(
  '/r:System.dll',
  '/r:System.Core.dll',
  '/r:System.Drawing.dll',
  '/r:System.Windows.Forms.dll'
)

$cscArgs = @(
  '/nologo',
  '/target:winexe',
  '/platform:anycpu',
  '/optimize+',
  '/debug-',
  '/warn:4',
  '/utf8output',
  ('/win32manifest:' + (Join-Path $root 'src\app.manifest')),
  ('/out:' + (Join-Path $out 'CamGuard.exe'))
)
$icon = Join-Path $root 'assets\app.ico'
if (Test-Path $icon) { $cscArgs += ('/win32icon:' + $icon) }

& $csc @cscArgs @refs $src
if ($LASTEXITCODE -ne 0) { throw "build failed: $LASTEXITCODE" }

$exe = Join-Path $out 'CamGuard.exe'
$fi = Get-Item $exe
'{0}  {1:N1} KB' -f $fi.FullName, ($fi.Length / 1KB)
