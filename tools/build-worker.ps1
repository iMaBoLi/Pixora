# Builds Pixora. Run by tools\build-gui.ps1; also works on its own:
#   powershell -ExecutionPolicy Bypass -File tools\build-worker.ps1 -Installer -Zip
# Lines starting with "##" are read by the window to show progress.
param(
    [switch]$Installer,
    [switch]$Zip
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\Pixora\Pixora.csproj'
$publish = Join-Path $root 'publish'
$dist = Join-Path $root 'dist'
$cache = Join-Path $env:LOCALAPPDATA 'Pixora-build'

function Say([string]$text) { [Console]::Out.WriteLine($text) }

function Invoke-Tool([string]$file, [string[]]$arguments) {
    # Native tools may write warnings to stderr; only the exit code decides.
    $ErrorActionPreference = 'Continue'
    & $file @arguments | ForEach-Object { Say $_ }
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path -Leaf $file) failed with exit code $LASTEXITCODE. See the log above." }
}

function Test-Sdk([string]$dotnet) {
    $ErrorActionPreference = 'Continue'
    foreach ($line in (& $dotnet --list-sdks)) {
        if ($line -match '^(\d+)\.' -and [int]$Matches[1] -ge 8) { return $true }
    }
    return $false
}

function Get-Dotnet {
    $local = Join-Path $cache 'dotnet\dotnet.exe'
    $installed = Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if ($installed -and (Test-Sdk $installed.Source)) { return $installed.Source }
    if ((Test-Path $local) -and (Test-Sdk $local)) { return $local }

    Say 'No .NET SDK found. Downloading it from Microsoft (about 250 MB, no admin rights needed)...'
    New-Item $cache -ItemType Directory -Force | Out-Null
    $script = Join-Path $cache 'dotnet-install.ps1'
    Invoke-WebRequest 'https://dot.net/v1/dotnet-install.ps1' -OutFile $script -UseBasicParsing
    & $script -Channel '10.0' -InstallDir (Join-Path $cache 'dotnet') | ForEach-Object { Say $_ }
    if (-not (Test-Path $local)) { throw 'The .NET SDK could not be installed. Check your internet connection and try again.' }
    return $local
}

function Find-InnoSetup {
    $places = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
    return $places | Where-Object { Test-Path $_ } | Select-Object -First 1
}

function Get-InnoSetup {
    $found = Find-InnoSetup
    if ($found) { return $found }

    Say 'Downloading Inno Setup to create the installer...'
    New-Item $cache -ItemType Directory -Force | Out-Null
    $setup = Join-Path $cache 'innosetup.exe'
    Invoke-WebRequest 'https://github.com/jrsoftware/issrc/releases/download/is-6_4_3/innosetup-6.4.3.exe' -OutFile $setup -UseBasicParsing
    Start-Process $setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER' -Wait
    $found = Find-InnoSetup
    if (-not $found) { throw 'Inno Setup could not be installed. Turn off "Installer" or install Inno Setup 6 yourself.' }
    return $found
}

try {
    $version = ([xml](Get-Content $project)).Project.PropertyGroup.Version

    Say '##STEP sdk'
    $dotnet = Get-Dotnet

    Say '##STEP build'
    if (Test-Path $publish) {
        try { Remove-Item $publish -Recurse -Force }
        catch { throw 'The publish folder is in use. Close Pixora (tray icon, Exit) and try again.' }
    }
    Invoke-Tool $dotnet @('build', $project, '-c', 'Release', '-o', $publish)

    Say '##STEP runtime'
    foreach ($name in 'vcruntime140.dll', 'vcruntime140_1.dll', 'msvcp140.dll') {
        $source = Join-Path $env:SystemRoot "System32\$name"
        if (Test-Path $source) { Copy-Item $source $publish -Force }
        else { Say "##WARN $name is not on this PC. Install the Visual C++ Redistributable (aka.ms/vs/17/release/vc_redist.x64.exe) and build again, or Persian reading will not work on other PCs." }
    }
    Remove-Item (Join-Path $publish 'x86') -Recurse -Force -ErrorAction SilentlyContinue

    Say '##STEP package'
    New-Item $dist -ItemType Directory -Force | Out-Null
    if ($Zip) {
        Compress-Archive (Join-Path $publish '*') (Join-Path $dist "Pixora-$version-portable.zip") -Force
    }
    if ($Installer) {
        $compiler = Get-InnoSetup
        Invoke-Tool $compiler @("/DAppVersion=$version", (Join-Path $root 'installer\pixora.iss'))
    }

    Say '##DONE'
    exit 0
}
catch {
    Say "##ERROR $($_.Exception.Message)"
    exit 1
}
