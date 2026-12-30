$ErrorActionPreference = "Stop"

$fw   = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc  = Join-Path $fw "csc.exe"
$wpf  = Join-Path $fw "WPF"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root "src"
$out  = Join-Path $root "ZhillyNative.exe"

if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }

# STRICTLY ZERO System.Net.Http / System.Net / WebView / Browser references!
$refs = @(
    "$wpf\PresentationFramework.dll",
    "$wpf\PresentationCore.dll",
    "$wpf\WindowsBase.dll",
    "$wpf\UIAutomationClient.dll",
    "$wpf\UIAutomationTypes.dll",
    "$fw\System.Xaml.dll",
    "$fw\System.Web.Extensions.dll",
    "$fw\System.Core.dll",
    "$fw\System.dll"
)

$refArgs = $refs | ForEach-Object { "/r:$_" }
$srcFiles = @(
    (Join-Path $src "StateMachine.cs"),
    (Join-Path $src "CoordinateEngine.cs"),
    (Join-Path $src "ErrorWatcher.cs"),
    (Join-Path $src "NativeOverlay.cs"),
    (Join-Path $src "SerialBridge.cs"),
    (Join-Path $src "VerificationSuite.cs"),
    (Join-Path $src "Program.cs")
)

Write-Host ">>> Compiling ZERO-WEB native ZhillyNative.exe (v1.1.9)..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /platform:anycpu /optimize+ "/out:$out" @refArgs @srcFiles
if ($LASTEXITCODE -ne 0) { throw "csc.exe failed with exit code $LASTEXITCODE" }

$sz = (Get-Item $out).Length
Write-Host "[OK] Built $out ($sz bytes)" -ForegroundColor Green
