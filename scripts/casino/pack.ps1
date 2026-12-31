<#
.SYNOPSIS
Build SPT Casino for SPT 5.0 and optionally write its complete release ZIP.
#>
[CmdletBinding()]
param([string]$SPTPath = $env:SPT5_DIR, [string]$InstallPath, [switch]$Zip)
$ErrorActionPreference = 'Stop'
if (!$SPTPath -or !(Test-Path -LiteralPath (Join-Path $SPTPath 'SPT_Runtime/SPTarkov.Server.Core.dll'))) {
    throw 'Pass -SPTPath with an SPT 5.0 installation, or set SPT5_DIR.'
}
$env:SPT5_DIR = [IO.Path]::GetFullPath($SPTPath)
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$version = '1.6.5'
$tables = @('Blackjack', 'Poker', 'Roulette', 'SlotMachine', 'HorseRacing', 'War')
$projects = @('Casino.Client', 'Casino.Server') + ($tables | ForEach-Object { "$_`.Server" }) + @('Arcade.Server')
foreach ($project in $projects) {
    dotnet build (Join-Path $root "src/$project/$project.csproj") -c Release --nologo --ignore-failed-sources
    if ($LASTEXITCODE -ne 0) { throw "$project failed to build" }
}
$stage = Join-Path $root ('dist/casino-' + [guid]::NewGuid().ToString('N'))
$client = Join-Path $stage 'BepInEx/plugins/Casino'
$server = Join-Path $stage 'SPT_Runtime/user/mods/Casino'
New-Item -ItemType Directory -Path $client, $server -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'src/Casino.Client/bin/Release/net10.0/Casino.Client.dll') -Destination $client
$assets = Join-Path $root 'src/Casino.Client/assets'
foreach ($file in Get-ChildItem -LiteralPath $assets -Recurse -File | Where-Object Extension -In '.png', '.wav') {
    $relative = [IO.Path]::GetRelativePath($assets, $file.FullName)
    $target = Join-Path $client $relative
    New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
    Copy-Item -LiteralPath $file.FullName -Destination $target
}
foreach ($project in @('Casino.Server') + ($tables | ForEach-Object { "$_`.Server"; "$_`.Game" }) + @('Arcade.Server')) {
    $assembly = if ($project -eq 'Arcade.Server') { 'Casino.ExtraGames.Server.dll' } else { "$project.dll" }
    $built = Get-ChildItem -LiteralPath (Join-Path $root "src/$project/bin/Release") -Recurse -Filter $assembly -File |
        Where-Object FullName -NotMatch '[\\/]ref(int)?[\\/]' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (!$built) { throw "Missing $assembly" }
    Copy-Item -LiteralPath $built.FullName -Destination $server
}
foreach ($table in $tables) {
    $config = if ($table -eq 'SlotMachine') { 'slots' } else { $table.ToLowerInvariant() }
    Copy-Item -LiteralPath (Join-Path $root "src/$table.Server/$config.config.json") -Destination $server
}
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $client 'LICENSE.txt')
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $server 'LICENSE.txt')
Copy-Item -LiteralPath (Join-Path $root "releases/casino/CHANGELOG-$version.md") -Destination (Join-Path $stage 'CHANGELOG.md')
if ((Get-ChildItem -LiteralPath $server -Filter '*.dll').Count -ne 14) { throw 'Incomplete server assemblies' }
if ((Get-ChildItem -LiteralPath $server -Filter '*.json').Count -ne 6) { throw 'Incomplete server settings' }
if ((Get-ChildItem -LiteralPath (Join-Path $client 'cards') -Filter '*.png').Count -ne 52) { throw 'Incomplete card set' }
if ((Get-ChildItem -LiteralPath (Join-Path $client 'chips') -Filter '*.png').Count -ne 6) { throw 'Incomplete chip set' }
foreach ($required in 'table.png', 'tile-craps.png', 'tile-fortune.png', 'art/craps-tray.png', 'sounds/dice-roll.wav') {
    if (!(Test-Path -LiteralPath (Join-Path $client $required))) { throw "Missing $required" }
}
if ($InstallPath) {
    if (Get-Process -Name 'SPT.Server', 'SPT.Server.Launcher' -ErrorAction SilentlyContinue) { throw 'Stop the server before installing this update.' }
    foreach ($file in Get-ChildItem -LiteralPath $stage -Recurse -File) {
        $relative = [IO.Path]::GetRelativePath($stage, $file.FullName)
        $target = Join-Path $InstallPath $relative
        if ($file.Extension -eq '.json' -and (Test-Path -LiteralPath $target)) { continue }
        New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target -Force
    }
}
if ($Zip) {
    $output = Join-Path $root "releases/casino/SPT_CasinoV$version.zip"
    if (Test-Path -LiteralPath $output) { throw "Release ZIP already exists: $output" }
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $output)
    $archive = [IO.Compression.ZipFile]::OpenRead($output)
    try {
        foreach ($entry in $archive.Entries) {
            $stream = $entry.Open()
            try { $actual = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) }
            finally { $stream.Dispose() }
            $expected = (Get-FileHash -LiteralPath (Join-Path $stage $entry.FullName) -Algorithm SHA256).Hash
            if ($actual -ne $expected) { throw "ZIP verification failed: $($entry.FullName)" }
        }
        Write-Host "Verified $($archive.Entries.Count) release files."
    } finally { $archive.Dispose() }
    Write-Output $output
}
