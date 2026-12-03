param(
    [Parameter(Mandatory)] [version] $Version
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$repository = 'https://github.com/maryamaahmed1991/AsheRealtor'
$assetName = "AsheRealtor-$Version.zip"
$assetPath = Join-Path $root "artifacts/$assetName"
$assetUrl = "$repository/releases/download/v$Version/$assetName"

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($assetPath)
try {
    foreach ($file in @('AsheRealtor.json', 'AsheRealtor.dll', 'AsheRealtor.Core.dll')) {
        if (-not $zip.GetEntry($file)) { throw "Release package is missing $file." }
    }
    $reader = [IO.StreamReader]::new($zip.GetEntry('AsheRealtor.json').Open())
    try {
        $entry = $reader.ReadToEnd() | ConvertFrom-Json
    } finally {
        $reader.Dispose()
    }
} finally {
    $zip.Dispose()
}

if ($entry.InternalName -cne 'AsheRealtor' -or $entry.AssemblyVersion -cne $Version.ToString()) {
    throw 'The packaged manifest does not match the requested Realtor release.'
}

$entry | Add-Member -NotePropertyName RepoUrl -NotePropertyValue $repository -Force
$entry | Add-Member -NotePropertyName DownloadLinkInstall -NotePropertyValue $assetUrl -Force
$entry | Add-Member -NotePropertyName DownloadLinkUpdate -NotePropertyValue $assetUrl -Force
$feed = ConvertTo-Json -InputObject @($entry) -Depth 10
$feedPath = Join-Path $root 'repo.json'
[IO.File]::WriteAllText($feedPath, $feed.Replace("`r`n", "`n") + "`n", [Text.UTF8Encoding]::new($false))

Write-Output $feedPath
Get-FileHash -LiteralPath $assetPath -Algorithm SHA256
