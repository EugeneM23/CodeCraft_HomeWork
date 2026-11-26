// Stress bench (perf-150, 2026-11-23). Arm in Play with
//   unity cmd --project-path <worktree> script eval --file Tools/PerfCheck/Bench/stress_bench.cs
// and read with stress_bench_read.cs. Counts: AppDomain data "stress_zombies"/"stress_swarms"/"stress_allies".
// Stress bench: in VoxelSandbox Play. Phase "idle" (nothing spawned, tank drives), then "load"
// (200 zombies + 2 roach swarms + 2 ally tanks, tank drives). Per phase: frame/PlayerLoop/GPU stats and
// the markers under PlayerLoop that cost most (avg ms per frame, total and self). Result in AppDomain "stress_result".
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

// The sandbox's horde and tank spawner are values of the scene's GameContext (AIContextAPI), looked up when used.
Game.AIKit.Adapters.SandboxHordeBehaviour SandboxHordeNow() =>
    Game.GameContext.TryGetInstance(out var hordeCtx) && Game.AIKit.Adapters.AIContextAPI.TryGetSandboxHorde(hordeCtx, out var hordeNow) ? hordeNow : null;
Game.AIKit.Adapters.EnemyTankSpawner SpawnerNow() =>
    Game.GameContext.TryGetInstance(out var spawnerCtx) && Game.AIKit.Adapters.AIContextAPI.TryGetEnemyTankSpawner(spawnerCtx, out var spawnerNow) && spawnerNow != null ? spawnerNow : null;

var domain = AppDomain.CurrentDomain;
if (!EditorApplication.isPlaying) return "ERROR not in Play";
if (domain.GetData("stress_update") is EditorApplication.CallbackFunction oldU) EditorApplication.update -= oldU;
if (domain.GetData("stress_render") is UnityEngine.Events.UnityAction oldR) Application.onBeforeRender -= oldR;
var inv = System.Globalization.CultureInfo.InvariantCulture;
int zombies = domain.GetData("stress_zombies") is int zz ? zz : 200;
int swarms = domain.GetData("stress_swarms") is int ss ? ss : 2;
int allies = domain.GetData("stress_allies") is int aa ? aa : 2;
const float MEASURE = 8f;
const float CLEAN = 8f;
// "stress_profiledFirst": the load is profiled first, then measured clean (the first seconds of the fight are the heaviest).
bool profiledFirst = domain.GetData("stress_profiledFirst") is bool pf && pf;

var asm = typeof(Game.EntityAPI).Assembly;
MethodInfo FindExt(string name)
{
    foreach (var t in asm.GetTypes())
    {
        var m = t.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
        if (m != null) return m;
    }
    return null;
}
object ctx = FindExt("GetPlayerContext").Invoke(null, new object[] { Game.GameContext.Instance });
object charVar = FindExt("GetCharacter").Invoke(null, new object[] { ctx });
object character = charVar.GetType().GetProperty("Value").GetValue(charVar);
var dargs = new object[] { character, null };
if (!(bool)FindExt("TryGetDriveInput").Invoke(null, dargs)) return "ERROR no DriveInput";
var driveInput = (Atomic.Elements.IReactiveVariable<Vector2>)dargs[1];

bool profWasEnabled = ProfilerDriver.enabled;
bool profWasEditor = ProfilerDriver.profileEditor;
ProfilerDriver.profileEditor = false;
ProfilerDriver.enabled = true;
try
{
    var pus = typeof(ProfilerDriver).Assembly.GetType("UnityEditor.Profiling.ProfilerUserSettings");
    var fc = pus?.GetProperty("frameCount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
    if (fc != null && (int)fc.GetValue(null) < 2000) fc.SetValue(null, 2000);
}
catch (Exception) { }

var counterNames = new (ProfilerCategory cat, string name, string key, bool time)[]
{
    (ProfilerCategory.Internal, "GPU Frame Time", "gpu", true),
    (ProfilerCategory.Internal, "CPU Main Thread Frame Time", "cpuMain", true),
    (ProfilerCategory.Internal, "CPU Render Thread Frame Time", "cpuRender", true),
    (ProfilerCategory.Render, "Batches Count", "batches", false),
    (ProfilerCategory.Render, "SetPass Calls Count", "setpass", false),
    (ProfilerCategory.Render, "Triangles Count", "tris", false),
    (ProfilerCategory.Render, "Shadow Casters Count", "shadowCasters", false),
    (ProfilerCategory.Render, "Visible Skinned Meshes Count", "skinned", false),
    (ProfilerCategory.Memory, "GC Allocated In Frame", "gcFrame", false),
};
var recorders = new List<ProfilerRecorder>();

var frames = new List<double[]>(); // frameTime, playerLoop
var totalBy = new Dictionary<string, double>();
var selfBy = new Dictionary<string, double>();
var nameBy = new Dictionary<string, double>();
var gcBy = new Dictionary<string, double>();
var pairBy = new Dictionary<string, double>();
var spikes = new List<string>();
double frameGc = 0;
var frameGcBy = new Dictionary<string, double>();
int readUpTo = -1;
var skip = new HashSet<int>();
var kids = new List<int>();
string Short(string nm)
{
    int k = nm.LastIndexOf("::", StringComparison.Ordinal);
    if (k >= 0) nm = nm.Substring(k + 2);
    return nm.Replace(" [Invoke]", "").Replace("\"", "'");
}
void Walk(HierarchyFrameDataView v, int id, int depth, string path)
{
    var ch = new List<int>();
    v.GetItemChildren(id, ch);
    foreach (int c in ch)
    {
        string nm = Short(v.GetItemName(c));
        if (nm == "GC.Alloc")
        {
            double gb = v.GetItemColumnDataAsDouble(c, HierarchyFrameDataView.columnGcMemory);
            gcBy[path] = (gcBy.TryGetValue(path, out var g) ? g : 0) + gb;
            frameGc += gb;
            frameGcBy[path] = (frameGcBy.TryGetValue(path, out var fg) ? fg : 0) + gb;
            continue;
        }
        double t = v.GetItemColumnDataAsDouble(c, HierarchyFrameDataView.columnTotalTime);
        double s = v.GetItemColumnDataAsDouble(c, HierarchyFrameDataView.columnSelfTime);
        if (t < 0.02) continue;
        string key = path + " > " + nm;
        if (depth <= 3) totalBy[key] = (totalBy.TryGetValue(key, out var a) ? a : 0) + t;
        pairBy[key] = (pairBy.TryGetValue(key, out var pp) ? pp : 0) + t;
        selfBy[nm] = (selfBy.TryGetValue(nm, out var b) ? b : 0) + s;
        nameBy[nm] = (nameBy.TryGetValue(nm, out var q) ? q : 0) + t;
        Walk(v, c, depth + 1, nm);
    }
}
void Read(int upTo)
{
    int first = Math.Max(readUpTo + 1, ProfilerDriver.firstFrameIndex);
    for (int f = first; f <= upTo; f++)
    {
        if (skip.Contains(f)) continue;
        using var v = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false);
        if (v == null || !v.valid) continue;
        int pl = -1;
        kids.Clear();
        v.GetItemChildren(v.GetRootItemID(), kids);
        foreach (int c in kids) if (v.GetItemName(c) == "PlayerLoop") { pl = c; break; }
        if (pl < 0) continue;
        frames.Add(new[] { v.frameTimeMs, v.GetItemColumnDataAsDouble(pl, HierarchyFrameDataView.columnTotalTime) });
        frameGc = 0;
        frameGcBy.Clear();
        Walk(v, pl, 1, "");
        if (frameGc > 256 * 1024 && spikes.Count < 12)
            spikes.Add($"frame {f} PL {frames[^1][1]:F1} ms GC {frameGc / 1024:F0} KB: " + string.Join("; ",
                frameGcBy.OrderByDescending(k => k.Value).Take(5).Select(k => $"{k.Key} {k.Value / 1024:F0}KB")));
    }
    readUpTo = Math.Max(readUpTo, upTo);
}
string Stats(int col)
{
    if (frames.Count == 0) return "n/a";
    var a = frames.Select(r => r[col]).OrderBy(x => x).ToArray();
    return $"avg {a.Average():F2} p50 {a[a.Length / 2]:F2} p95 {a[(int)(a.Length * 0.95)]:F2} max {a[^1]:F2} over6.7 {a.Count(x => x > 6.7)}";
}
string Counter(ProfilerRecorder r, bool time)
{
    int n = r.Count;
    if (n == 0) return "n/a";
    double sum = 0, max = 0;
    for (int k = 0; k < n; k++) { double x = r.GetSample(k).Value; sum += x; max = Math.Max(max, x); }
    double s = time ? 1e-6 : 1;
    return time ? $"avg {sum / n * s:F2} max {max * s:F2}" : $"avg {sum / n:F0} max {max:F0}";
}
string Report(string phase)
{
    int n = Math.Max(1, frames.Count);
    var sb = new System.Text.StringBuilder();
    sb.AppendLine($"== {phase}: {frames.Count} frames; frame {Stats(0)}; PlayerLoop {Stats(1)}; fps(avg frame) {1000.0 / frames.Average(r => r[0]):F0}");
    for (int i = 0; i < counterNames.Length; i++) sb.AppendLine($"  {counterNames[i].key}: {Counter(recorders[i], counterNames[i].time)}");
    var hz = SandboxHordeNow()?.Horde;
    sb.AppendLine($"  zombies alive {hz?.AliveCount ?? -1}, roaches alive {Game.AIKit.Adapters.SandboxRoaches.Active?.Horde?.AliveCount ?? -1}, allies {Game.AIKit.Adapters.AllyTankBrain.Alive}, topped up so far {topUps}");
    sb.AppendLine("  -- total ms/frame (depth<=4) top 45:");
    foreach (var kv in totalBy.OrderByDescending(k => k.Value).Take(45)) sb.AppendLine($"  {kv.Value / n,6:F2}  {kv.Key}");
    sb.AppendLine("  -- total by name (any depth) top 50:");
    foreach (var kv in nameBy.OrderByDescending(k => k.Value).Take(50)) sb.AppendLine($"  {kv.Value / n,6:F2}  {kv.Key}");
    sb.AppendLine("  -- GC bytes/frame by parent top 15:");
    foreach (var kv in gcBy.OrderByDescending(k => k.Value).Take(15)) sb.AppendLine($"  {kv.Value / n,9:F0}  {kv.Key}");
    sb.AppendLine("  -- parent > child total ms/frame (any depth) top 80:");
    foreach (var kv in pairBy.OrderByDescending(k => k.Value).Take(80)) sb.AppendLine($"  {kv.Value / n,6:F3}  {kv.Key}");
    sb.AppendLine("  -- GC spikes (>256 KB in a frame):");
    foreach (var sp in spikes) sb.AppendLine("  " + sp);
    sb.AppendLine("  -- self ms/frame top 30:");
    foreach (var kv in selfBy.OrderByDescending(k => k.Value).Take(30)) sb.AppendLine($"  {kv.Value / n,6:F2}  {kv.Key}");
    return sb.ToString();
}

// The player's tank is made immortal (the debug panel's «Бессмертие»): killed, the run ends, the results screen
// pauses the game and the "load" is a paused game (seen 2026-11-23).
typeof(Game.EntityAPI).Assembly.GetType("Game.TankDebugCommands")?.GetMethod("SetGod", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, new object[] { true });
var drive = new float[2];
UnityEngine.Events.UnityAction onRender = () => { if (drive[1] != 0) driveInput.Value = new Vector2(0, drive[1]); };
Application.onBeforeRender += onRender;
string phase = "warm";
float nextTopUp = 0f;
int topUps = 0;
int zBase = 0, rBase = 0; // house zombies and house roaches are in the same hordes: the bench adds on top of them
float phaseStart = Time.time;
var output = new System.Text.StringBuilder();
output.AppendLine($"screen {Screen.width}x{Screen.height} quality {QualitySettings.names[QualitySettings.GetQualityLevel()]} sceneViews {SceneView.sceneViews.Count} gpu {SystemInfo.graphicsDeviceName} cpu {SystemInfo.processorType.Trim()} workers {Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount} vsync {QualitySettings.vSyncCount} targetFps {Application.targetFrameRate}");
EditorApplication.CallbackFunction onUpdate = null;
void Finish(string status)
{
    EditorApplication.update -= onUpdate;
    Application.onBeforeRender -= onRender;
    foreach (var r in recorders) r.Dispose();
    recorders.Clear();
    ProfilerDriver.enabled = profWasEnabled;
    ProfilerDriver.profileEditor = profWasEditor;
    domain.SetData("stress_result", output.ToString());
    domain.SetData("stress_status", status);
}
void StartMeasure(string next)
{
    frames.Clear(); pairBy.Clear(); spikes.Clear(); totalBy.Clear(); selfBy.Clear(); nameBy.Clear(); gcBy.Clear();
    foreach (var r in recorders) r.Dispose();
    recorders.Clear();
    foreach (var c in counterNames) recorders.Add(ProfilerRecorder.StartNew(c.cat, c.name, 4000));
    readUpTo = ProfilerDriver.lastFrameIndex;
    phase = next; phaseStart = Time.time;
}
// A clean phase: the profiler off (it costs the editor 2-3 ms a frame), only the frame's own time and the
// recorders' main thread and GC. What the user sees playing.
var cleanDt = new List<double>();
ProfilerRecorder cleanMain = default, cleanGc = default, cleanBatches = default;
void StartClean(string next)
{
    ProfilerDriver.enabled = false;
    cleanDt.Clear();
    cleanMain = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Main Thread Frame Time", 4000);
    cleanGc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 4000);
    cleanBatches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 4000);
    phase = next; phaseStart = Time.time;
}
string CleanReport(string title)
{
    var a = cleanDt.OrderBy(x => x).ToArray();
    var sb = new System.Text.StringBuilder();
    if (a.Length == 0) return title + ": no frames\n";
    sb.AppendLine($"== CLEAN {title}: {a.Length} frames, frame dt avg {a.Average():F2} p50 {a[a.Length / 2]:F2} p95 {a[(int)(a.Length * 0.95)]:F2} max {a[^1]:F2} over6.7 {a.Count(x => x > 6.7)}; fps {1000.0 / a.Average():F0}");
    sb.AppendLine($"  cpuMain: {Counter(cleanMain, true)}; gcFrame: {Counter(cleanGc, false)}; batches: {Counter(cleanBatches, false)}");
    int big = 0;
    for (int k = 0; k < cleanGc.Count; k++) if (cleanGc.GetSample(k).Value > 1 << 20) big++;
    sb.AppendLine($"  frames with > 1 MB GC: {big}; zombies alive {SandboxHordeNow()?.Alive ?? -1}, roaches {Game.AIKit.Adapters.SandboxRoaches.Active?.Horde?.AliveCount ?? -1}, allies {Game.AIKit.Adapters.AllyTankBrain.Alive}");
    cleanMain.Dispose(); cleanGc.Dispose(); cleanBatches.Dispose();
    ProfilerDriver.enabled = true;
    return sb.ToString();
}
void Tick(float t)
{
    drive[1] = ((int)(t / 3f)) % 2 == 0 ? 1f : -1f;
    // Read once at the end of a phase (2000-frame buffer): reading on the way allocated MBs in the editor
    // and showed up as GC spikes in the frame counter.
    if (ProfilerDriver.lastFrameIndex - readUpTo > 1800)
    {
        Read(ProfilerDriver.lastFrameIndex - 2);
        skip.Add(ProfilerDriver.lastFrameIndex + 1);
        skip.Add(ProfilerDriver.lastFrameIndex + 2);
    }
}
onUpdate = () =>
{
    try
    {
        if (!EditorApplication.isPlaying) { Finish("aborted"); return; }
        float t = Time.time - phaseStart;
        domain.SetData("stress_status", $"running {phase} {t:F1}");
        // Under load the crowd is kept up (the allies and the tank kill it): zombies topped up to the count twice a
        // second, a new swarm when half the roaches are gone. The load is a steady fight, not one that dies out.
        if ((phase == "settle" || phase == "loadClean" || phase == "load") && Time.time >= nextTopUp)
        {
            nextTopUp = Time.time + 0.5f;
            var sh = SandboxHordeNow();
            int missing = sh != null ? zBase + zombies - sh.Alive : 0;
            if (missing >= 10) { Game.AIKit.Adapters.SandboxHorde.GroupSize = missing; sh.SpawnGroup(); topUps += missing; }
            var ro = Game.AIKit.Adapters.SandboxRoaches.Active;
            if (ro?.Horde != null && swarms > 0 && ro.Horde.AliveCount < rBase + swarms * 80 / 2) topUps += ro.Release();
        }
        // The pond (VoxelWater, the water team's, not on game/develop) is left out of this bench.
        if (phase == "warm") { if (Time.timeSinceLevelLoad >= 10f) StartClean("idleClean"); return; }
        if (phase == "idleClean" || phase == "loadClean")
        {
            drive[1] = ((int)(t / 3f)) % 2 == 0 ? 1f : -1f;
            if (t > 0.2f) cleanDt.Add(Time.unscaledDeltaTime * 1000.0);
            if (t < CLEAN) return;
            output.Append(CleanReport(phase));
            if (phase == "loadClean" && profiledFirst) Finish("done"); else StartMeasure(phase == "idleClean" ? "idle" : "load");
            return;
        }
        if (phase == "idle")
        {
            Tick(t);
            if (t < MEASURE) return;
            Read(ProfilerDriver.lastFrameIndex);
            output.Append(Report("IDLE (no horde spawned, tank drives)"));
            drive[1] = 0;
            zBase = SandboxHordeNow()?.Alive ?? 0;
            rBase = Game.AIKit.Adapters.SandboxRoaches.Active?.Horde?.AliveCount ?? 0;
            Game.AIKit.Adapters.SandboxHorde.GroupSize = zombies;
            int z = SandboxHordeNow()?.SpawnGroup() ?? -1;
            int r = 0;
            for (int i = 0; i < swarms; i++) r += Game.AIKit.Adapters.SandboxRoaches.Active?.Release() ?? 0;
            for (int i = 0; i < allies; i++) SpawnerNow()?.SpawnAlly();
            output.AppendLine($"spawned zombies {z}, roaches {r}, allies {allies} (already there: zombies {zBase}, roaches {rBase})");
            phase = "settle"; phaseStart = Time.time;
            return;
        }
        if (phase == "settle") { if (t >= 6f) { if (profiledFirst) StartMeasure("load"); else StartClean("loadClean"); } return; }
        if (phase == "load")
        {
            Tick(t);
            if (t < MEASURE) return;
            Read(ProfilerDriver.lastFrameIndex);
            output.Append(Report("LOAD (200 zombies + roaches + 2 allies, tank drives)"));
            if (profiledFirst) StartClean("loadClean"); else Finish("done");
        }
    }
    catch (Exception e)
    {
        output.AppendLine("exception: " + e);
        Finish("failed");
    }
};
EditorApplication.update += onUpdate;
domain.SetData("stress_update", onUpdate);
domain.SetData("stress_render", onRender);
domain.SetData("stress_status", "armed");
domain.SetData("stress_result", null);
return "armed";
