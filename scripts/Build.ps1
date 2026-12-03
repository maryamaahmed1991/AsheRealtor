param([switch]$Offline)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$tempPath = Join-Path $artifacts 'temp'
$originalTemp = $env:TEMP
$originalTmp = $env:TMP
New-Item -ItemType Directory -Force -Path $tempPath | Out-Null

Push-Location -LiteralPath $root
try {
    # DalamudPackager moves the completed zip from TEMP into the build output.
    $env:TEMP = $tempPath
    $env:TMP = $tempPath

    $restoreArgs = @()
    if ($Offline) {
        $packageCache = $env:NUGET_PACKAGES
        if (-not $packageCache) {
            $packageCache = Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget/packages'
        }
        $restoreArgs = @('--source', $packageCache, '-p:NuGetAudit=false')
    }
    dotnet restore AsheRealtor.slnx @restoreArgs -m:1 --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Dependency restore failed.' }

    dotnet test tests/AsheRealtor.Core.Tests/AsheRealtor.Core.Tests.csproj -c Release --no-restore -p:UseSharedCompilation=false --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Core tests failed.' }

    dotnet build src/AsheRealtor/AsheRealtor.csproj -c Release --no-restore -p:UseSharedCompilation=false --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed.' }

    $releaseDir = Join-Path $root 'src/AsheRealtor/bin/Release'
    $manifest = Get-Content -LiteralPath (Join-Path $releaseDir 'AsheRealtor.json') -Raw | ConvertFrom-Json
    if ($manifest.InternalName -ne 'AsheRealtor' -or $manifest.DalamudApiLevel -ne 15) {
        throw 'The generated manifest has an unexpected plugin identity or API level.'
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zipPath = Join-Path $releaseDir 'AsheRealtor/latest.zip'
    $zip = [IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $entries = @($zip.Entries | ForEach-Object { $_.FullName })
        $required = @('AsheRealtor.dll', 'AsheRealtor.Core.dll', 'AsheRealtor.json')
        foreach ($file in $required) {
            if ($file -cnotin $entries) { throw "Package is missing $file." }
        }
        $allowed = $required + @('AsheRealtor.deps.json', 'AsheRealtor.pdb', 'AsheRealtor.Core.pdb')
        foreach ($file in $entries) {
            if ($file -cnotin $allowed) { throw "Unexpected package entry: $file" }
        }
    } finally {
        $zip.Dispose()
    }

    $destination = Join-Path $artifacts ("AsheRealtor-{0}.zip" -f $manifest.AssemblyVersion)
    Copy-Item -LiteralPath $zipPath -Destination $destination -Force
    Write-Output $destination
} finally {
    $env:TEMP = $originalTemp
    $env:TMP = $originalTmp
    Pop-Location
}
