param(
    [string]$PublishDirectory = (Join-Path $PSScriptRoot '..\Servers\Survivalcraft.DedicatedServer\bin\Release\net10.0\win-x64\publish'),
    [string]$ManifestPath = (Join-Path $PSScriptRoot 'DedicatedServerPublishManifest.json')
)

$ErrorActionPreference = 'Stop'

function Assert-PathExists {
    param([string]$Path, [string]$Description)

    if (-not (Test-Path -LiteralPath $Path)) {
        throw "$Description 不存在：$Path。请先发布专用服务器或传入 -PublishDirectory。"
    }
}

Assert-PathExists $PublishDirectory '专用服务器发布目录'
Assert-PathExists $ManifestPath '专用服务器发布清单'

$manifest = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
$assemblyNames = @(Get-ChildItem -LiteralPath $PublishDirectory -File -Filter '*.dll' | Select-Object -ExpandProperty Name)

foreach ($requiredAssembly in @($manifest.requiredAssemblies)) {
    if ($assemblyNames -notcontains [string]$requiredAssembly) {
        throw "专用服务器发布目录缺少必需程序集：$requiredAssembly。"
    }
}

foreach ($filePattern in @($manifest.forbiddenFilePatterns)) {
    $matches = @($assemblyNames | Where-Object { $_ -like [string]$filePattern })
    if ($matches.Count -gt 0) {
        throw "专用服务器发布目录包含禁止的客户端程序集：$($matches -join ', ')。"
    }
}

$depsFiles = @(Get-ChildItem -LiteralPath $PublishDirectory -File -Filter '*.deps.json')
if ($depsFiles.Count -eq 0) {
    throw "专用服务器发布目录缺少 .deps.json，无法验证传递依赖。"
}

foreach ($depsFile in $depsFiles) {
    $deps = Get-Content -LiteralPath $depsFile.FullName -Raw | ConvertFrom-Json
    $libraryNames = @($deps.libraries.PSObject.Properties.Name)
    foreach ($dependencyPattern in @($manifest.forbiddenDependencyPatterns)) {
        $matches = @($libraryNames | Where-Object { $_ -like [string]$dependencyPattern })
        if ($matches.Count -gt 0) {
            throw "$($depsFile.Name) 包含禁止的客户端传递依赖：$($matches -join ', ')。"
        }
    }
}

Write-Host "专用服务器发布清单检查通过：$PublishDirectory"
Write-Host "已检查程序集 $($assemblyNames.Count) 个，依赖清单 $($depsFiles.Count) 个。"
