# ==============================================================================
# BUILD ALL 3 ZHILLY AI v1.1.6 LANGUAGE BINARIES (EN / AR / TR)
# Embeds gzipped ZhillyAgent.ps1 directly inside T-Embed flash!
# ==============================================================================
$ErrorActionPreference = "Stop"

$zhillyPython  = "C:\Espressif\python_env\idf5.5_py3.11_env\Scripts\python.exe"
$zhillyIdfPath = "C:\Espressif\frameworks\esp-idf-v5.5.5"
$buildDir      = "C:\zhilly_build"
$sdkconfigPath = Join-Path $buildDir "sdkconfig"
$agentSrc      = "c:\Users\Abdullah\Desktop\qias\3 FRIMWARES\zhilly-agent\ZhillyAgent.ps1"
$agentGzDst    = Join-Path $buildDir "main\assets\zhilly_agent.ps1.gz"
$outBinDir     = "c:\Users\Abdullah\Desktop\qias\3 FRIMWARES\bin"
$sdFwDir       = "c:\Users\Abdullah\Desktop\qias\3 FRIMWARES\SD_CARD\firmware"
$maxOta2Bytes  = 3145728 # 0x300000

Write-Host ">>> [0/3] Gzip-compressing built-in ZhillyAgent.ps1 into firmware assets..." -ForegroundColor Yellow
& $zhillyPython -c "import gzip, os; src = r'$agentSrc'; dst = r'$agentGzDst'; os.makedirs(os.path.dirname(dst), exist_ok=True); raw = open(src,'rb').read(); gz = gzip.compress(raw, 9); open(dst,'wb').write(gz); print(f'  [OK] {len(raw)} -> {len(gz)} bytes')"
if ($LASTEXITCODE -ne 0) { throw "Failed to gzip ZhillyAgent.ps1" }

$env:PYTHONIOENCODING = "utf-8"
$env:IDF_PATH = $zhillyIdfPath
$env:IDF_PYTHON_ENV_PATH = Split-Path (Split-Path $zhillyPython -Parent) -Parent

$toolDirs = @(
    "C:\Espressif\tools\ninja\1.12.1",
    "C:\Espressif\tools\cmake\3.30.2\bin",
    "C:\Espressif\tools\xtensa-esp-elf\esp-14.2.0_20241119\xtensa-esp-elf\bin",
    "C:\Espressif\tools\ccache\4.10.2"
)
foreach ($d in @("C:\Espressif\tools\esp-rom-elfs\20241011")) {
    if (Test-Path $d) {
        $toolDirs += $d
        $env:ESP_ROM_ELF_DIR = $d
    }
}
$env:PATH = (Split-Path $zhillyPython -Parent) + ";" + ($toolDirs -join ";") + ";" + $env:PATH

function Set-SdkconfigFlag([string]$text, [string]$flag, [bool]$enabled) {
    $onPattern  = "(?m)^" + [regex]::Escape($flag) + "=y\r?$"
    $offPattern = "(?m)^# " + [regex]::Escape($flag) + " is not set\r?$"
    $line = if ($enabled) { "$flag=y" } else { "# $flag is not set" }
    if ($text -match $onPattern) {
        return [regex]::Replace($text, $onPattern, $line)
    } elseif ($text -match $offPattern) {
        return [regex]::Replace($text, $offPattern, $line)
    } else {
        return ($text.TrimEnd() + "`r`n" + $line + "`r`n")
    }
}

$targets = @(
    @{ cfg = "CONFIG_LANGUAGE_EN_US"; out = "zhilly_en.bin"; label = "English (en-US)"; bidi = $false },
    @{ cfg = "CONFIG_LANGUAGE_AR_SA"; out = "zhilly_ar.bin"; label = "Arabic (ar-SA)";  bidi = $true  },
    @{ cfg = "CONFIG_LANGUAGE_TR_TR"; out = "zhilly_tr.bin"; label = "Turkish (tr-TR)"; bidi = $false }
)

$allLangFlags = @("CONFIG_LANGUAGE_EN_US", "CONFIG_LANGUAGE_AR_SA", "CONFIG_LANGUAGE_TR_TR", "CONFIG_LANGUAGE_ZH_CN", "CONFIG_LANGUAGE_ZH_TW")

[System.IO.Directory]::CreateDirectory($outBinDir) | Out-Null
[System.IO.Directory]::CreateDirectory($sdFwDir) | Out-Null

$summary = @()

foreach ($t in $targets) {
    Write-Host "`n==================================================================" -ForegroundColor Cyan
    Write-Host " Building Zhilly AI v1.1.6 - $($t.label) -> $($t.out)" -ForegroundColor Cyan
    Write-Host "==================================================================" -ForegroundColor Cyan

    $txt = [System.IO.File]::ReadAllText($sdkconfigPath)
    foreach ($lf in $allLangFlags) {
        $txt = Set-SdkconfigFlag $txt $lf ($lf -eq $t.cfg)
    }
    if ($t.bidi) {
        $txt = Set-SdkconfigFlag $txt "CONFIG_LV_USE_BIDI" $true
        $txt = Set-SdkconfigFlag $txt "CONFIG_LV_USE_ARABIC_PERSIAN_CHARS" $true
    }
    [System.IO.File]::WriteAllText($sdkconfigPath, $txt)

    Push-Location $buildDir
    & $zhillyPython "$zhillyIdfPath\tools\idf.py" build
    $code = $LASTEXITCODE
    Pop-Location
    if ($code -ne 0) {
        throw "Build failed for $($t.label) with exit code $code"
    }

    $builtBin = Join-Path $buildDir "build\xiaozhi.bin"
    if (-not (Test-Path $builtBin)) {
        throw "Missing output binary: $builtBin"
    }
    $len = (Get-Item $builtBin).Length
    if ($len -ge $maxOta2Bytes) {
        throw "Binary $($t.out) is $len bytes, exceeding ota_2 limit ($maxOta2Bytes bytes)!"
    }
    $free = $maxOta2Bytes - $len
    $dest = Join-Path $outBinDir $t.out
    Copy-Item $builtBin $dest -Force
    Write-Host "[OK] $($t.out): $len bytes ($free bytes free in 3MB ota_2)" -ForegroundColor Green
    $summary += "$($t.out) = $len bytes ($free free)"
}

Copy-Item (Join-Path $outBinDir "zhilly_en.bin") (Join-Path $outBinDir "zhilly.bin") -Force
Copy-Item (Join-Path $outBinDir "zhilly_en.bin") (Join-Path $sdFwDir "zhilly.bin") -Force

Write-Host "`n==================================================================" -ForegroundColor Green
Write-Host " ALL 3 ZHILLY AI v1.1.6 BINARIES BUILT SUCCESSFULLY!" -ForegroundColor Green
$summary | ForEach-Object { Write-Host "  - $_" -ForegroundColor Green }
Write-Host "==================================================================" -ForegroundColor Green
