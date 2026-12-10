param(
    [string]$RepositoryRoot = (Join-Path $PSScriptRoot '..'),
    [switch]$VerboseOutput
)

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($RepositoryRoot)

function Resolve-ProjectPath {
    param(
        [string]$ProjectPath,
        [string]$BaseDirectory
    )

    $candidate = [IO.Path]::GetFullPath((Join-Path $BaseDirectory $ProjectPath))
    if (-not (Test-Path -LiteralPath $candidate -PathType Leaf)) {
        throw "找不到项目引用 '$ProjectPath'（解析为 '$candidate'）。"
    }

    return $candidate
}

function Get-DirectProjectReferences {
    param([string]$ProjectPath)

    [xml]$project = Get-Content -LiteralPath $ProjectPath -Raw
    $projectDirectory = Split-Path -Parent $ProjectPath
    $references = @()

    foreach ($reference in $project.Project.ItemGroup.ProjectReference) {
        $include = [string]$reference.Include
        if ([string]::IsNullOrWhiteSpace($include)) {
            continue
        }

        foreach ($item in $include -split ';') {
            if (-not [string]::IsNullOrWhiteSpace($item)) {
                $references += Resolve-ProjectPath $item.Trim() $projectDirectory
            }
        }
    }

    return $references
}

function Get-RelativePath {
    param([string]$Path)

    return [IO.Path]::GetRelativePath($root, $Path).Replace('\', '/')
}

function Assert-References {
    param(
        [string]$ProjectRelativePath,
        [string[]]$AllowedReferences,
        [string[]]$RequiredReferences,
        [string[]]$ForbiddenPathFragments
    )

    $projectPath = Join-Path $root $ProjectRelativePath
    $references = @(Get-DirectProjectReferences $projectPath | ForEach-Object { Get-RelativePath $_ })

    foreach ($required in $RequiredReferences) {
        if ($references -notcontains $required) {
            throw "$ProjectRelativePath 必须直接引用 $required，当前引用为 $($references -join ', ')。"
        }
    }

    foreach ($reference in $references) {
        if ($AllowedReferences -notcontains $reference) {
            throw "$ProjectRelativePath 出现未声明的直接项目引用 $reference。请先更新服务端边界契约。"
        }

        foreach ($fragment in $ForbiddenPathFragments) {
            if ($reference -like "*$fragment*") {
                throw "$ProjectRelativePath 不能直接引用客户端或表现层项目 $reference。"
            }
        }
    }

    if ($VerboseOutput) {
        $display = if ($references.Count -eq 0) { '无' } else { $references -join ', ' }
        Write-Host "通过 $ProjectRelativePath -> $display"
    }
}

# 这些规则检查项目边界。GameAdapter 是唯一允许接触完整 Game 程序集的服务端适配层。
$clientOnlyFragments = @(
    '/Platforms/',
    '/Game/Survivalcraft.Windows/',
    '/Game/Survivalcraft.Android/',
    '/Game/Survivalcraft.Browser/',
    '/Game/Survivalcraft.IOS/',
    '/Engine/Runtime/'
)

Assert-References `
    'Servers/Survivalcraft.Authoritative.Contracts/Survivalcraft.Authoritative.Contracts.csproj' `
    @() `
    @() `
    $clientOnlyFragments

Assert-References `
    'Servers/Survivalcraft.DedicatedServer.Hosting/Survivalcraft.DedicatedServer.Hosting.csproj' `
    @(
        'Engine/Foundations/Core/Engine.Core.csproj',
        'Servers/Survivalcraft.Authoritative.Contracts/Survivalcraft.Authoritative.Contracts.csproj'
    ) `
    @(
        'Engine/Foundations/Core/Engine.Core.csproj',
        'Servers/Survivalcraft.Authoritative.Contracts/Survivalcraft.Authoritative.Contracts.csproj'
    ) `
    $clientOnlyFragments

Assert-References `
    'Servers/Survivalcraft.DedicatedServer.GameAdapter/Survivalcraft.DedicatedServer.GameAdapter.csproj' `
    @(
        'Game/Survivalcraft/Survivalcraft.csproj',
        'Servers/Survivalcraft.Authoritative.Contracts/Survivalcraft.Authoritative.Contracts.csproj'
    ) `
    @(
        'Game/Survivalcraft/Survivalcraft.csproj',
        'Servers/Survivalcraft.Authoritative.Contracts/Survivalcraft.Authoritative.Contracts.csproj'
    ) `
    $clientOnlyFragments

Assert-References `
    'Servers/Survivalcraft.DedicatedServer/Survivalcraft.DedicatedServer.csproj' `
    @(
        'Servers/Survivalcraft.DedicatedServer.Hosting/Survivalcraft.DedicatedServer.Hosting.csproj',
        'Servers/Survivalcraft.Authoritative.Contracts/Survivalcraft.Authoritative.Contracts.csproj',
        'Servers/Survivalcraft.DedicatedServer.GameAdapter/Survivalcraft.DedicatedServer.GameAdapter.csproj',
        'build/BlockTextureBuilder/BlockTextureBuilder.csproj'
    ) `
    @(
        'Servers/Survivalcraft.DedicatedServer.Hosting/Survivalcraft.DedicatedServer.Hosting.csproj',
        'Servers/Survivalcraft.Authoritative.Contracts/Survivalcraft.Authoritative.Contracts.csproj',
        'Servers/Survivalcraft.DedicatedServer.GameAdapter/Survivalcraft.DedicatedServer.GameAdapter.csproj'
    ) `
    $clientOnlyFragments

Write-Host '服务端项目边界检查通过。'
