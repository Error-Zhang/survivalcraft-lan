param([string[]]$Area)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$textExtensions = @(
    '.cs', '.csx', '.c', '.cc', '.cpp', '.h', '.hpp', '.m', '.mm', '.java', '.kt',
    '.csproj', '.props', '.targets', '.sln', '.slnx', '.ps1', '.sh', '.cmd', '.bat',
    '.xml', '.yml', '.yaml', '.json', '.plist', '.entitlements', '.config', '.ini',
    '.js', '.ts', '.html', '.css', '.glsl', '.vsh', '.psh', '.md', '.txt', '.lst',
    '.natvis', '.dotsettings', '.editorconfig', '.gitattributes', '.gitignore', '.svg'
)

function Get-FileArea([string]$Path) {
    switch -Regex ($Path) {
        '^Platforms/' { return 'Platforms' }
        '^Engine/Foundations/' { return 'Foundations' }
        '^Engine/Voxels/' { return 'Voxels' }
        '^Engine/Runtime/' { return 'Runtime' }
        '^EntitySystem/' { return 'EntitySystem' }
        '^(Networking|Servers|Mods/Survivalcraft\.(Multiplayer|CompatNet))/' { return 'Networking' }
        '^Game/Survivalcraft/Content/' { return 'GameContent' }
        '^Game/' { return 'Game' }
        '^Mods/' { return 'Mods' }
        '^tests/' { return 'Tests' }
        '^docs/' { return 'Documentation' }
        '^(build|\.github)/' { return 'Build' }
        default { return 'Repository' }
    }
}

Push-Location -LiteralPath $repository
try {
    $files = & git -c core.quotepath=false ls-files --cached --others --exclude-standard -z
    if ($LASTEXITCODE -ne 0) {
        throw '无法枚举工作区文件。'
    }
}
finally {
    Pop-Location
}

$paths = ($files -join "`n").Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)
foreach ($path in ($paths | Sort-Object -Unique)) {
    $fileArea = Get-FileArea $path
    if ($Area.Count -gt 0 -and $fileArea -notin $Area) {
        continue
    }

    $absolutePath = Join-Path $repository $path
    if (-not (Test-Path -LiteralPath $absolutePath -PathType Leaf)) {
        [PSCustomObject]@{ Area = $fileArea; Path = $path; Kind = 'Missing'; Lines = $null; SHA256 = $null }
        continue
    }

    $name = [IO.Path]::GetFileName($path)
    $extension = [IO.Path]::GetExtension($path)
    $isText = $extension -in $textExtensions -or $name -in @('_headers', 'Dockerfile', 'LICENSE')
    $lines = if ($isText) { ([IO.File]::ReadLines($absolutePath) | Measure-Object).Count }
    [PSCustomObject]@{
        Area = $fileArea
        Path = $path
        Kind = if ($isText) { 'Text' } else { 'Asset' }
        Lines = $lines
        SHA256 = (Get-FileHash -LiteralPath $absolutePath -Algorithm SHA256).Hash
    }
}
