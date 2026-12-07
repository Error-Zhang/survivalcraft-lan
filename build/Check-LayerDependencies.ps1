$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$mathematics = 'Engine/Foundations/Mathematics/Engine.Mathematics.csproj'
$core = 'Engine/Foundations/Core/Engine.Core.csproj'
$runtime = 'Engine/Runtime/Engine.csproj'
$voxels = 'Engine/Voxels/Engine.Voxels.csproj'
$entitySystem = 'EntitySystem/EntitySystem/EntitySystem.csproj'
$game = 'Game/Survivalcraft/Survivalcraft.csproj'
$transport = 'Networking/Transport/Survivalcraft.Transport.csproj'
$desktopRuntimeSources = @(
    'Platforms/Shared/Engine/Browser/DesktopWebBrowser.cs',
    'Platforms/Shared/Engine/Graphics/SilkGraphicsContext.cs',
    'Platforms/Shared/Engine/Input/DesktopGamePad.cs',
    'Platforms/Shared/Engine/Input/DesktopKeyboard.cs',
    'Platforms/Shared/Engine/Input/DesktopMouse.cs',
    'Platforms/Shared/Engine/Window/DesktopWindow.cs',
    'Platforms/Shared/Engine/Window/SilkWindow.cs'
)
$allowedReferences = [ordered]@{
    $mathematics = @()
    $core = @($mathematics)
    $runtime = @($core, $mathematics)
    $voxels = @($mathematics)
    $entitySystem = @($core, $mathematics)
    $game = @($runtime, $voxels, $entitySystem, 'build/ResourceBindingGenerator/ResourceBindingGenerator.csproj')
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

    # 共享运行时尚有桌面窗口入口，其余无宿主项目只通过项目引用使用其他层。
    foreach ($source in $evaluation.Items.Compile) {
        $relative = [IO.Path]::GetRelativePath($repository, $source.FullPath).Replace('\', '/')
        if ($relative.StartsWith('Platforms/', [StringComparison]::OrdinalIgnoreCase) -and
            ($project -ne $runtime -or $relative -notin $desktopRuntimeSources)) {
            throw "$project 直接编译了平台源码：$relative"
        }
    }
}

Write-Output "已检查 $($allowedReferences.Count) 个无宿主项目的项目引用和平台源码链接。"
