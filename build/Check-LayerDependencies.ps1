$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$mathematics = 'Engine/Foundations/Mathematics/Engine.Mathematics.csproj'
$core = 'Engine/Foundations/Core/Engine.Core.csproj'
$runtime = 'Engine/Runtime/Engine.csproj'
$audioCodecs = 'Engine/Audio.Codecs/Engine.Audio.Codecs.csproj'
$gltfModeling = 'Engine/Modeling/Gltf/Engine.Modeling.Gltf.csproj'
$modsContracts = 'Game/Survivalcraft.Mods.Contracts/Survivalcraft.Mods.Contracts.csproj'
$simulation = 'Game/Survivalcraft.Simulation/Survivalcraft.Simulation.csproj'
$voxels = 'Engine/Voxels/Engine.Voxels.csproj'
$entitySystem = 'EntitySystem/EntitySystem/EntitySystem.csproj'
$game = 'Game/Survivalcraft/Survivalcraft.csproj'
$scripting = 'Game/Survivalcraft.Scripting/Survivalcraft.Scripting.csproj'
$transport = 'Networking/Transport/Survivalcraft.Transport.csproj'
$liteNetLib = 'Networking/LiteNetLib/Survivalcraft.Transport.LiteNetLib.csproj'
$matchmaking = 'Networking/Matchmaking/Survivalcraft.Networking.Matchmaking.csproj'
$relayServer = 'Servers/Survivalcraft.RelayServer/Survivalcraft.RelayServer.csproj'
$centerServer = 'Servers/Survivalcraft.CenterServer/Survivalcraft.CenterServer.csproj'
$webTransportGateway = 'Servers/Survivalcraft.WebTransportGateway/Survivalcraft.WebTransportGateway.csproj'
$dedicatedServerHosting = 'Servers/Survivalcraft.DedicatedServer.Hosting/Survivalcraft.DedicatedServer.Hosting.csproj'
$authoritativeContracts = 'Servers/Survivalcraft.Authoritative.Contracts/Survivalcraft.Authoritative.Contracts.csproj'
$authoritativeProject = 'Servers/Survivalcraft.Authoritative/Survivalcraft.Authoritative.csproj'
$dedicatedServerGameAdapter = 'Servers/Survivalcraft.DedicatedServer.GameAdapter/Survivalcraft.DedicatedServer.GameAdapter.csproj'
$allowedReferences = [ordered]@{
    $mathematics = @()
    $core = @($mathematics)
    $runtime = @($core, $mathematics)
    $audioCodecs = @($runtime)
    $gltfModeling = @($runtime)
    $modsContracts = @()
    $voxels = @($mathematics)
    $entitySystem = @($core, $mathematics)
    $simulation = @($mathematics, $entitySystem)
    $game = @($modsContracts, $simulation, $runtime, $voxels, $entitySystem, $transport, $liteNetLib, $matchmaking, $authoritativeContracts, $authoritativeProject, 'build/ResourceBindingGenerator/ResourceBindingGenerator.csproj')
    $scripting = @($game, $simulation)
    $transport = @()
    $liteNetLib = @($transport)
    $matchmaking = @()
    $authoritativeProject = @($mathematics, $core, $voxels, $entitySystem, $simulation, $modsContracts, $authoritativeContracts)
    $relayServer = @($transport, $liteNetLib)
    $centerServer = @($matchmaking)
    $webTransportGateway = @($transport, $liteNetLib)
    $dedicatedServerHosting = @($core, $authoritativeContracts)
    $dedicatedServerGameAdapter = @($game, $authoritativeContracts)
    'Servers/Survivalcraft.DedicatedServer/Survivalcraft.DedicatedServer.csproj' = @(
        $dedicatedServerHosting,
        $authoritativeContracts,
        $dedicatedServerGameAdapter,
        $game,
        'build/BlockTextureBuilder/BlockTextureBuilder.csproj'
    )
}
foreach ($project in $allowedReferences.Keys) {
    $projectPath = Join-Path $repository $project
    $projectDirectory = [IO.Path]::GetDirectoryName($projectPath)
    $raw = & dotnet msbuild $projectPath -nologo '-getItem:ProjectReference,Compile' -getProperty:TargetFramework
    if ($LASTEXITCODE -ne 0) {
        throw "无法读取项目依赖：$project"
    }
    $evaluation = ConvertFrom-Json -InputObject ($raw -join [Environment]::NewLine)
    if ($evaluation.Properties.TargetFramework -ne 'net10.0') {
        throw "$project 必须能在无平台宿主的 .NET 上构建。"
    }

    foreach ($reference in $evaluation.Items.ProjectReference) {
        $relative = [IO.Path]::GetRelativePath($repository, $reference.FullPath).Replace('\', '/')
        if ($relative -notin $allowedReferences[$project]) {
            throw "$project 引用了不属于该层的项目：$relative"
        }
    }

    foreach ($source in $evaluation.Items.Compile) {
        $sourceFromProject = [IO.Path]::GetRelativePath($projectDirectory, $source.FullPath).Replace('\', '/')
        if ([IO.Path]::IsPathRooted($sourceFromProject) -or
            $sourceFromProject -ceq '..' -or
            $sourceFromProject.StartsWith('../', [StringComparison]::Ordinal)) {
            $relative = [IO.Path]::GetRelativePath($repository, $source.FullPath).Replace('\', '/')
            throw "$project 直接编译了项目目录之外的源码：$relative"
        }
    }
}

Write-Output "已检查 $($allowedReferences.Count) 个无宿主项目的项目引用和源码归属。"

$gameHosts = [ordered]@{
    Windows = @{ Suffix = 'Windows'; ExtraReferences = @($scripting, 'build/BlockTextureBuilder/BlockTextureBuilder.csproj') }
    Linux = @{ Suffix = 'Linux'; ExtraReferences = @($scripting) }
    Android = @{ Suffix = 'Android'; ExtraReferences = @($scripting) }
    Browser = @{ Suffix = 'Browser'; ExtraReferences = @($transport) }
    iOS = @{ Suffix = 'IOS'; ExtraReferences = @() }
}
function Assert-HostProject([string] $Project, [string] $Assembly, [string] $SourceRoot, [string] $SharedRoot,
    [string[]] $RequiredReferences, [string[]] $AdditionalReferences) {
    $raw = & dotnet msbuild (Join-Path $repository $Project) -nologo '-getItem:ProjectReference,Compile' -getProperty:AssemblyName -p:MSBuildEnableWorkloadResolver=false
    if ($LASTEXITCODE -ne 0) {
        throw "无法读取宿主依赖：$Project"
    }
    $evaluation = ConvertFrom-Json -InputObject ($raw -join [Environment]::NewLine)
    if ($evaluation.Properties.AssemblyName -cne $Assembly) {
        throw "$Project 必须使用独立程序集名称 $Assembly。"
    }
    $references = $evaluation.Items.ProjectReference | ForEach-Object {
        [IO.Path]::GetRelativePath($repository, $_.FullPath).Replace('\', '/')
    }
    foreach ($required in $RequiredReferences) {
        if ($required -notin $references) {
            throw "$Project 缺少项目引用：$required"
        }
    }
    $allowed = $RequiredReferences + $AdditionalReferences
    foreach ($reference in $references) {
        if ($reference -notin $allowed) {
            throw "$Project 直接引用了宿主层之外的项目：$reference"
        }
    }
    foreach ($source in $evaluation.Items.Compile) {
        $relative = [IO.Path]::GetRelativePath($repository, $source.FullPath).Replace('\', '/')
        if ($relative -notlike "$SourceRoot/*" -and $relative -notlike "$SharedRoot/*") {
            throw "$Project 直接编译了宿主层之外的源码：$relative"
        }
    }
}

foreach ($platform in $gameHosts.Keys) {
    $hostConfig = $gameHosts[$platform]
    $suffix = $hostConfig.Suffix
    $engineRoot = "Platforms/$platform/Engine"
    $gameRoot = "Platforms/$platform/Game"
    $engineHost = "$engineRoot/Engine.$suffix.csproj"
    Assert-HostProject $engineHost "Engine.$suffix" $engineRoot 'Platforms/Shared/Engine' @($runtime)
    Assert-HostProject "$gameRoot/Survivalcraft.$suffix.csproj" "Survivalcraft.$suffix" $gameRoot 'Platforms/Shared/Game' @($game, $engineHost, $audioCodecs, $gltfModeling) $hostConfig.ExtraReferences
}

Write-Output "已检查 $($gameHosts.Count) 组引擎与游戏宿主的程序集名称、项目引用和源码归属。"
