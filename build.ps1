# Build the single-file PrinterMonitor.exe using the .NET Framework C# compiler.
param([switch]$Release)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$candidates = @(
    "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
$csc = $null
foreach ($candidate in $candidates) {
    if (Test-Path $candidate) { $csc = $candidate; break }
}
if (-not $csc) { throw "找不到 .NET Framework 4.x C# 编译器（csc.exe）" }

$sources = Get-ChildItem -Path (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$out = Join-Path $root 'PrinterMonitor.exe'
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 `
    /out:"$out" `
    /win32manifest:"$(Join-Path $root 'src\app.manifest')" `
    /win32icon:"$(Join-Path $root 'PrinterMonitor.ico')" `
    /reference:System.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll `
    $sources
if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }
$info = Get-Item $out
Write-Host ("编译成功: {0} ({1:N0} 字节)" -f $info.FullName, $info.Length)
