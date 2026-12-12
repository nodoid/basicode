<#
.SYNOPSIS
Installs the self-contained, single-file BasiCode4 CLI for this machine.

.DESCRIPTION
That one executable is also the runtime `basicode bundle` appends a program to, so after running
this the editor commands (Run, F5, Create Runnable File) work without any extra download.

.EXAMPLE
./scripts/install-cli.ps1

.EXAMPLE
irm https://raw.githubusercontent.com/nodoid/basicode/main/scripts/install-cli.ps1 | iex
#>
[CmdletBinding()]
param(
    [string]$Destination = ''
)

$ErrorActionPreference = 'Stop'

function Find-Sources {
    if ($env:BASICODE_SOURCE) { return $env:BASICODE_SOURCE }

    $fromScript = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\BasiCode4.Cli\BasiCode4.Cli.csproj'
    if (Test-Path $fromScript) { return (Split-Path -Parent $PSScriptRoot) }

    if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
        throw 'No BasiCode4 checkout found and git is not installed.'
    }

    $temporary = Join-Path ([System.IO.Path]::GetTempPath()) ('basicode-' + [guid]::NewGuid().ToString('N'))
    $repository = if ($env:BASICODE_REPOSITORY) { $env:BASICODE_REPOSITORY } else { 'https://github.com/nodoid/basicode.git' }
    Write-Host "Cloning $repository"
    git clone --depth 1 --quiet $repository $temporary
    return $temporary
}

$rid = switch ($env:PROCESSOR_ARCHITECTURE) {
    'ARM64' { 'win-arm64' }
    'x86' { 'win-x86' }
    default { 'win-x64' }
}

$sources = Find-Sources
$project = Join-Path $sources 'src\BasiCode4.Cli\BasiCode4.Cli.csproj'
if (-not (Test-Path $project)) { throw "src\BasiCode4.Cli was not found in $sources" }

if (-not $Destination) {
    $Destination = if ($env:BASICODE_HOME) {
        $env:BASICODE_HOME
    } elseif ($env:LOCALAPPDATA) {
        Join-Path $env:LOCALAPPDATA 'BasiCode4'
    } else {
        Join-Path $env:USERPROFILE 'AppData\Local\BasiCode4'
    }
}

$staging = Join-Path ([System.IO.Path]::GetTempPath()) ('basicode-publish-' + [guid]::NewGuid().ToString('N'))
try {
    Write-Host "Publishing the $rid CLI"
    dotnet publish $project -c Release -r $rid --self-contained true `
        -p:PublishSingleFile=true -p:DebugType=None -p:EnableCompressionInSingleFile=true `
        --nologo -v quiet -o $staging
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

    New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    Copy-Item (Join-Path $staging 'basicode.exe') (Join-Path $Destination 'basicode.exe') -Force
}
finally {
    Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue
}

$installed = Join-Path $Destination 'basicode.exe'
Write-Host ''
& $installed version
Write-Host "Installed $installed"
Write-Host 'VS Code, Visual Studio and Rider find this folder without further configuration.'
