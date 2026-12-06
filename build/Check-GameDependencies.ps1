param([switch]$ReportOnly)

$ErrorActionPreference = 'Stop'
$sourceRoot = Join-Path $PSScriptRoot '../Game/Survivalcraft'
$references = [ordered]@{
    Project = '\bGameManager\s*\.\s*Project\b'
    Blocks = '\b(?:BlockRegistry\s*\.\s*Current\b|BuiltInBlocks\s*\.(?!\s*(?:Air\b|AirId\b|Indices\b)))'
    Content = '\bContentManager\s*\.'
    Settings = '\bSettingsManager\s*\.'
    Database = '\bDatabaseManager\s*\.'
    Interface = '\b(?:ScreensManager|DialogsManager)\s*\.'
}

# The limits record the current direct references, in the same order as $references.
$limits = [ordered]@{
    'Game/Blocks' = @(0, 214, 4, 0, 1, 0)
    'Game/Players' = @(0, 0, 1, 2, 2, 6)
    'Game/Terrain' = @(0, 7, 0, 6, 0, 2)
    'Component/Movement' = @(0, 0, 0, 1, 0, 0)
    'Component/Inventory' = @(0, 0, 3, 1, 0, 0)
    'Component/Player' = @(0, 0, 9, 47, 0, 18)
    'Subsystem' = @(0, 0, 16, 32, 4, 19)
}

$rows = @()
$violations = @()
foreach ($directory in $limits.Keys) {
    $counts = [ordered]@{ Directory = $directory }
    $sources = @(Get-ChildItem -LiteralPath (Join-Path $sourceRoot $directory) -Recurse -File -Filter '*.cs')
    foreach ($name in $references.Keys) { $counts[$name] = 0 }
    foreach ($source in $sources) {
        $code = [IO.File]::ReadAllText($source.FullName)
        foreach ($name in $references.Keys) { $counts[$name] += [regex]::Matches($code, $references[$name]).Count }
    }
    $index = 0
    foreach ($name in $references.Keys) {
        $limit = $limits[$directory][$index++]
        if ($counts[$name] -gt $limit) {
            $violations += "${directory} ($name): $($counts[$name]) > $limit"
        }
    }
    $rows += [pscustomobject]$counts
}

$rows | Format-Table -AutoSize
if (!$ReportOnly -and $violations.Count -gt 0) {
    throw ('Direct game dependencies exceed their baseline: ' + ($violations -join ', '))
}
