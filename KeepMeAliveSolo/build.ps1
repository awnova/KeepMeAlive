param(
    [Parameter(Mandatory)]
    [string]$Spt5GameDir
)

$ErrorActionPreference = 'Stop'
$gameDir = (Resolve-Path -LiteralPath $Spt5GameDir).Path
$clientProject = Join-Path $PSScriptRoot 'KeepMeAlive-Core/KeepMeAlive.csproj'
$serverProject = Join-Path $PSScriptRoot 'KeepMeAlive-Server/KeepMeAlive.Server.csproj'
$packageRoot = Join-Path $PSScriptRoot '../Build/KeepMeAliveSolo'

dotnet build $clientProject --configuration Release "-p:Spt5GameDir=$gameDir"
if ($LASTEXITCODE -ne 0) { throw 'Client build failed.' }

dotnet build $serverProject --configuration Release --source https://nuget.sp-tushonka.com/v3/index.json --source https://api.nuget.org/v3/index.json
if ($LASTEXITCODE -ne 0) { throw 'Server build failed.' }

Write-Host "Build complete at $packageRoot"
