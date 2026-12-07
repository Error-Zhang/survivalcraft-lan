$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$mathematics = 'Engine/Foundations/Mathematics/Engine.Mathematics.csproj'
$core = 'Engine/Foundations/Core/Engine.Core.csproj'
$runtime = 'Engine/Runtime/Engine.csproj'
$voxels = 'Engine/Voxels/Engine.Voxels.csproj'
$entitySystem = 'EntitySystem/EntitySystem/EntitySystem.csproj'
$game = 'Game/Survivalcraft/Survivalcraft.csproj'
$scripting = 'Game/Survivalcraft.Scripting/Survivalcraft.Scripting.csproj'
$transport = 'Networking/Transport/Survivalcraft.Transport.csproj'
$allowedReferences = [ordered]@{
    $mathematics = @()
    $core = @($mathematics)
    $runtime = @($core, $mathematics)
    $voxels = @($mathematics)
    $entitySystem = @($core, $mathematics)
    $game = @($runtime, $voxels, $entitySystem, 'build/ResourceBindingGenerator/ResourceBindingGenerator.csproj')
    $scripting = @($game)
    $transport = @()
    'Networking/LiteNetLib/Survivalcraft.Transport.LiteNetLib.csproj' = @($transport)
    'Networking/Matchmaking/Survivalcraft.Networking.Matchmaking.csproj' = @()
    'Mods/Survivalcraft.Multiplayer/Survivalcraft.Multiplayer.csproj' = @(
        'Networking/Matchmaking/Survivalcraft.Networking.Matchmaking.csproj',
        $transport,
        'Networking/LiteNetLib/Survivalcraft.Transport.LiteNetLib.csproj',
        $runtime,
        $entitySystem,
        $voxels,
        $game
    )
    'Mods/Survivalcraft.CompatNet/Survivalcraft.CompatNet.csproj' = @($game, 'Mods/Survivalcraft.Multiplayer/Survivalcraft.Multiplayer.csproj')
}

foreach ($project in $allowedReferences.Keys) {
    $projectPath = Join-Path $repository $project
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
        $relative = [IO.Path]::GetRelativePath($repository, $source.FullPath).Replace('\', '/')
        if ($relative.StartsWith('Platforms/', [StringComparison]::OrdinalIgnoreCase)) {
            throw "$project 直接编译了平台源码：$relative"
        }
    }
}

Write-Output "已检查 $($allowedReferences.Count) 个无宿主项目的项目引用和平台源码链接。"

$gameHosts = [ordered]@{
    Windows = @{ Suffix = 'Windows'; ExtraReferences = @($scripting, 'build/BlockTextureBuilder/BlockTextureBuilder.csproj') }
    Linux = @{ Suffix = 'Linux'; ExtraReferences = @($scripting) }
    Android = @{ Suffix = 'Android'; ExtraReferences = @($scripting) }
    Browser = @{ Suffix = 'Browser'; ExtraReferences = @() }
    iOS = @{ Suffix = 'IOS'; ExtraReferences = @() }
}
foreach ($platform in $gameHosts.Keys) {
    $suffix = $gameHosts[$platform].Suffix
    $engineHost = "Platforms/$platform/Engine/Engine.$suffix.csproj"
    $application = "Platforms/$platform/Game/Survivalcraft.$suffix.csproj"
    $raw = & dotnet msbuild (Join-Path $repository $application) -nologo '-getItem:ProjectReference,Compile' -getProperty:AssemblyName -p:MSBuildEnableWorkloadResolver=false
    if ($LASTEXITCODE -ne 0) {
        throw "无法读取游戏宿主依赖：$application"
    }
    $evaluation = ConvertFrom-Json -InputObject ($raw -join [Environment]::NewLine)
    if ($evaluation.Properties.AssemblyName -cne "Survivalcraft.$suffix") {
        throw "$application 必须使用独立的宿主程序集名称。"
    }
    $references = $evaluation.Items.ProjectReference | ForEach-Object {
        [IO.Path]::GetRelativePath($repository, $_.FullPath).Replace('\', '/')
    }
    if ($game -notin $references -or $engineHost -notin $references) {
        throw "$application 缺少共享游戏库或对应的引擎宿主引用。"
    }
    $allowed = @($game, $engineHost) + $gameHosts[$platform].ExtraReferences
    foreach ($reference in $references) {
        if ($reference -notin $allowed) {
            throw "$application 直接引用了宿主层之外的项目：$reference"
        }
    }
    foreach ($source in $evaluation.Items.Compile) {
        $relative = [IO.Path]::GetRelativePath($repository, $source.FullPath).Replace('\', '/')
        if ($relative -notlike "Platforms/$platform/Game/*" -and $relative -notlike 'Platforms/Shared/Game/*') {
            throw "$application 直接编译了宿主层之外的源码：$relative"
        }
    }
}

Write-Output "已检查 $($gameHosts.Count) 个游戏宿主的程序集名称、项目引用和源码归属。"
