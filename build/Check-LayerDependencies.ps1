$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$mathematics = 'Engine/Foundations/Mathematics/Engine.Mathematics.csproj'
$core = 'Engine/Foundations/Core/Engine.Core.csproj'
$transport = 'Networking/Transport/Survivalcraft.Transport.csproj'
$allowedReferences = [ordered]@{
    $mathematics = @()
    $core = @($mathematics)
    'Engine/Voxels/Engine.Voxels.csproj' = @($mathematics)
    'EntitySystem/EntitySystem/EntitySystem.csproj' = @($core, $mathematics)
    $transport = @()
    'Networking/LiteNetLib/Survivalcraft.Transport.LiteNetLib.csproj' = @($transport)
    'Networking/Matchmaking/Survivalcraft.Networking.Matchmaking.csproj' = @()
}

foreach ($project in $allowedReferences.Keys) {
    $projectPath = Join-Path $repository $project
    $raw = & dotnet msbuild $projectPath -nologo -getItem:ProjectReference -getProperty:TargetFramework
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
}

Write-Output "已检查 $($allowedReferences.Count) 个无宿主项目的依赖。"
