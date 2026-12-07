param(
    [ValidateRange(1, [int]::MaxValue)]
    [int] $Runs = 3,
    [string] $RuntimeDirectory
)
$ErrorActionPreference = 'Stop'
$binDirectory = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'bin/Release/net10.0-windows/win-x64')).Path
foreach ($dependency in @('xunit.assert','xunit.core','Survivalcraft.Test')) {
    $null = [Reflection.Assembly]::LoadFrom((Join-Path $binDirectory "$dependency.dll"))
}

if ([string]::IsNullOrEmpty($RuntimeDirectory)) {
    $RuntimeDirectory = Join-Path $binDirectory 'GameHost'
}
$RuntimeDirectory = (Resolve-Path -LiteralPath $RuntimeDirectory).Path
$gameAssemblyPath = Join-Path $RuntimeDirectory 'Survivalcraft.dll'
"binary=$gameAssemblyPath sha256=$((Get-FileHash -LiteralPath $gameAssemblyPath).Hash)"

$probe = @'
const float radius = 64f;
int startFrame = -1;
double startTime = 0;
Engine.Vector2 center = default;
int expected = 0;
int generatedFrame = -1;
int meshFrame = -1;
var sectionField = typeof(Game.TerrainColumn).GetField("m_sections",
    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
    ?? throw new InvalidOperationException("TerrainColumn.m_sections is required by the terrain streaming probe.");
double elapsedCpu = 0;
float peakFrame = 0;
var cpuFrames = new List<float>();
var wallFrames = new List<float>();
Engine.Point2 minimum = default;
Engine.Point2 maximum = default;
Action sample = null;
sample = () => {
    var project = Game.GameManager.Project;
    var terrain = project?.FindSubsystem<Game.SubsystemTerrain>();
    var player = project?.FindSubsystem<Game.SubsystemPlayers>()?.PlayersData.FirstOrDefault(data => data.IsMainPlayer);
    if (terrain?.TerrainUpdater == null || player == null
        || !terrain.TerrainUpdater.UpdateLocations.TryGetValue(player.PlayerIndex, out var location)
        || MathF.Abs(location.VisibilityDistance - radius) > 0.01f) {
        Engine.Time.QueueFrameIndexDelayedExecution(Engine.Time.FrameIndex + 1, sample);
        return;
    }

    int frame = Engine.Time.FrameIndex;
    double elapsed = Engine.Time.RealTime;
    if (startFrame < 0) {
        startFrame = frame;
        startTime = elapsed;
        center = location.Center;
        Engine.Voxels.VoxelStreamingWindow.GetColumnBounds(center, radius, out minimum, out maximum);
    } else if (meshFrame < 0) {
        elapsedCpu += Engine.Time.CpuFrameDuration;
        peakFrame = MathF.Max(peakFrame, Engine.Time.FrameDuration);
        cpuFrames.Add(Engine.Time.CpuFrameDuration);
        wallFrames.Add(Engine.Time.FrameDuration);
    }

    int allocated = 0;
    int generated = 0;
    int valid = 0;
    expected = 0;
    for (int x = minimum.X; x <= maximum.X; x++) {
        for (int z = minimum.Y; z <= maximum.Y; z++) {
            var chunkCenter = Engine.Voxels.VoxelStreamingWindow.GetColumnCenter(x, z);
            if (!Engine.Voxels.VoxelStreamingWindow.ContainsColumn(center, chunkCenter, radius))
                continue;
            expected++;
            var chunk = terrain.Terrain.GetColumnAtCoords(x, z);
            if (chunk == null)
                continue;
            allocated++;
            var state = chunk.ThreadState;
            if (state > Game.TerrainColumnState.InvalidContents4)
                generated++;
            if (state >= Game.TerrainColumnState.Valid)
                valid++;
        }
    }
    if (frame == startFrame)
        Mark("started");
    if (generatedFrame < 0 && expected > 0 && generated == expected) {
        generatedFrame = frame;
        Mark("contents");
    }
    if (meshFrame < 0 && expected > 0 && valid == expected) {
        meshFrame = frame;
        Mark("mesh");
    }
    if (meshFrame >= 0 && frame - meshFrame >= 120) {
        Mark("settled");
        return;
    }
    Engine.Time.QueueFrameIndexDelayedExecution(Engine.Time.FrameIndex + 1, sample);

    void Mark(string phase) {
        cpuFrames.Sort();
        wallFrames.Sort();
        int worldSeed = project.FindSubsystem<Game.SubsystemGameInfo>().WorldSeed;
        string sectionStats = "";
        int allAbsent = 0, allUniform = 0, allDense = 0;
        int windowAbsent = 0, windowUniform = 0, windowDense = 0;
        if (phase is "mesh" or "settled") {
            foreach (var chunk in terrain.Terrain.AllocatedColumns) {
                bool inWindow = Engine.Voxels.VoxelStreamingWindow.ContainsColumn(center, chunk.Center, radius);
                var column = (Engine.Voxels.VoxelChunkColumn)sectionField.GetValue(chunk);
                for (int y = 0; y < Game.TerrainColumn.SlicesCount; y++) {
                    var section = column.GetChunk(y);
                    if (section == null) {
                        allAbsent++;
                        if (inWindow) windowAbsent++;
                    } else if (section.TryGetUniformValue(out _)) {
                        allUniform++;
                        if (inWindow) windowUniform++;
                    } else {
                        allDense++;
                        if (inWindow) windowDense++;
                    }
                }
            }
            sectionStats = FormattableString.Invariant($" windowAbsent={windowAbsent} windowUniform={windowUniform} windowDense={windowDense} allAbsent={allAbsent} allUniform={allUniform} allDense={allDense}");
        }
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var gc = GC.GetGCMemoryInfo();
        long managed = GC.GetTotalMemory(false);
        Engine.Log.Information(FormattableString.Invariant($"VOXEL_PROFILE phase={phase} seed={worldSeed} centerX={center.X:R} centerZ={center.Y:R} radius={radius:R} frame={frame} frames={frame - startFrame} elapsedMs={(elapsed - startTime) * 1000:R} cpuMs={elapsedCpu * 1000:R} peakFrameMs={peakFrame * 1000:R} frameP50Ms={Quantile(wallFrames, 0.50):R} frameP95Ms={Quantile(wallFrames, 0.95):R} cpuFrameP50Ms={Quantile(cpuFrames, 0.50):R} cpuFrameP95Ms={Quantile(cpuFrames, 0.95):R} expected={expected} allocated={allocated} generated={generated} meshReady={valid} managedBytes={managed} gcCommittedBytes={gc.TotalCommittedBytes} gen2={GC.CollectionCount(2)}{sectionStats} workingBytes={process.WorkingSet64} privateBytes={process.PrivateMemorySize64} peakWorkingBytes={process.PeakWorkingSet64}"));
    }
};
float Quantile(List<float> sorted, double fraction) =>
    sorted.Count == 0 ? 0f : sorted[Math.Max(0, (int)Math.Ceiling(sorted.Count * fraction) - 1)] * 1000f;
Engine.Time.QueueFrameIndexDelayedExecution(Engine.Time.FrameIndex + 1, sample);
return true;
'@

for ($reportRun = 1; $reportRun -le $Runs; $reportRun++) {
    if (Get-Process Survivalcraft -ErrorAction SilentlyContinue) {
        throw 'Close other Survivalcraft instances before a benchmark run.'
    }

    $reportPath = Join-Path (Join-Path (Join-Path $env:TEMP 'Survivalcraft.Test') ([Guid]::NewGuid().ToString('N'))) ProfileServer
    $reportContext = [Survivalcraft.Test.GameContext]::new('ProfileServer', $RuntimeDirectory, $reportPath)
    try {
        $reportContext.Start([string[]]@())
        if (!$reportContext.WaitLog('Entered screen "MainMenu"', 60)) {
            throw "Could not reach MainMenu.$([Environment]::NewLine)$($reportContext.GetRecentLogText(20))"
        }

        $null = [Survivalcraft.Test.TerrainStreamingTools]::SetVisibilityDistanceAsync($reportContext, [single]64).GetAwaiter().GetResult()
        if ($reportContext.PushCommand("FUNC $probe") -ne $true) {
            throw 'Could not install the terrain frame probe.'
        }

        $null = [Survivalcraft.Test.GameTools]::CreateTestWorld($reportContext, 'terrain-streaming-64').GetAwaiter().GetResult()
        if (!$reportContext.WaitLog('VOXEL_PROFILE phase=settled', 50)) {
            throw "The 64-block radius did not reach the settled sample.$([Environment]::NewLine)$($reportContext.GetRecentLogText(25))"
        }

        if ($null -ne $reportContext.FatalException) {
            throw $reportContext.FatalException
        }

        $reportMatches = [regex]::Matches($reportContext.GetRecentLogText(500), 'VOXEL_PROFILE phase=(?:started|contents|mesh|settled)[^\r\n]+')
        foreach ($reportMatch in $reportMatches) {
            "run=$reportRun $($reportMatch.Value)"
        }

        $reportExecutable = Join-Path $reportPath 'Survivalcraft.Windows.exe'
        Get-Process 'Survivalcraft.Windows' | Where-Object Path -eq $reportExecutable | ForEach-Object {
            "run=$reportRun VOXEL_PROFILE_PROCESS workingBytes=$($_.WorkingSet64) privateBytes=$($_.PrivateMemorySize64) peakWorkingBytes=$($_.PeakWorkingSet64)"
        }
    }
    finally {
        $reportContext.Dispose()
    }
}

