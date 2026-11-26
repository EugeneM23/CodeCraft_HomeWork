// A/B of runtime switches in one Play (perf-150, 2026-11-23). Run-to-run noise of the stress load (where the tank
// and the crowd are, who fights) is far bigger than most single optimisations; alternating windows in one Play
// under the same load are not. In VoxelSandbox Play:
//   AppDomain "ab_switches" = "Game.TankTreadDrawer.Enabled;Game.Voxels.Foo.Bar" (static bool properties or fields,
//   type names with namespace; the assembly is searched), optional "ab_load" = true to spawn the stress load first
//   (200 zombies, 2 swarms, 2 allies, topped up), "ab_windows" (default 20), "ab_window" seconds (default 3).
// Windows alternate: all switches on (A), all off (B). The profiler stays off. The tank drives forward/back 3 s.
// Read: AppDomain "ab_result" (null while running).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;

// The sandbox's horde and tank spawner are values of the scene's GameContext (AIContextAPI), looked up when used.
Game.AIKit.Adapters.SandboxHordeBehaviour SandboxHordeNow() =>
    Game.GameContext.TryGetInstance(out var hordeCtx) && Game.AIKit.Adapters.AIContextAPI.TryGetSandboxHorde(hordeCtx, out var hordeNow) ? hordeNow : null;
Game.AIKit.Adapters.EnemyTankSpawner SpawnerNow() =>
    Game.GameContext.TryGetInstance(out var spawnerCtx) && Game.AIKit.Adapters.AIContextAPI.TryGetEnemyTankSpawner(spawnerCtx, out var spawnerNow) && spawnerNow != null ? spawnerNow : null;

var domain = AppDomain.CurrentDomain;
if (!EditorApplication.isPlaying) return "ERROR not in Play";
if (domain.GetData("ab_update") is EditorApplication.CallbackFunction old) EditorApplication.update -= old;
if (domain.GetData("ab_render") is UnityEngine.Events.UnityAction oldR) Application.onBeforeRender -= oldR;
string spec = domain.GetData("ab_switches") as string ?? "";
int windows = domain.GetData("ab_windows") is int w ? w : 20;
float windowLen = domain.GetData("ab_window") is float wl ? wl : 3f;
bool load = domain.GetData("ab_load") is bool l && l;

var setters = new List<Action<bool>>();
var names = new List<string>();
foreach (string full in spec.Split(';', StringSplitOptions.RemoveEmptyEntries))
{
    int dot = full.LastIndexOf('.');
    string typeName = full.Substring(0, dot), member = full.Substring(dot + 1);
    Type type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(typeName)).FirstOrDefault(t => t != null);
    if (type == null) return "ERROR no type " + typeName;
    const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    PropertyInfo p = type.GetProperty(member, F);
    FieldInfo f = type.GetField(member, F);
    if (p != null) setters.Add(v => p.SetValue(null, v));
    else if (f != null) setters.Add(v => f.SetValue(null, v));
    else return "ERROR no member " + full;
    names.Add(full);
}
void Set(bool on) { foreach (var s in setters) s(on); }
int Mode(int k) => (k / 2) % 2 == 0 ? k % 2 : 1 - k % 2;

// The tank drives (as stress_bench: DriveInput written before render, after the controller zeroed it).
var asm = typeof(Game.EntityAPI).Assembly;
MethodInfo FindExt(string name)
{
    foreach (var t in asm.GetTypes()) { var m = t.GetMethod(name, BindingFlags.Public | BindingFlags.Static); if (m != null) return m; }
    return null;
}
object ctx = FindExt("GetPlayerContext").Invoke(null, new object[] { Game.GameContext.Instance });
object charVar = FindExt("GetCharacter").Invoke(null, new object[] { ctx });
object character = charVar.GetType().GetProperty("Value").GetValue(charVar);
var dargs = new object[] { character, null };
FindExt("TryGetDriveInput").Invoke(null, dargs);
var driveInput = (Atomic.Elements.IReactiveVariable<Vector2>)dargs[1];
// The player's tank is made immortal (the debug panel's «Бессмертие»): killed, the run ends, the results screen
// pauses the game and the "load" is a paused game (seen 2026-11-23).
typeof(Game.EntityAPI).Assembly.GetType("Game.TankDebugCommands")?.GetMethod("SetGod", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, new object[] { true });
float drive = 0f;
UnityEngine.Events.UnityAction onRender = () => { if (drive != 0) driveInput.Value = new Vector2(0, drive); };
Application.onBeforeRender += onRender;

int zBase = 0, rBase = 0;
if (load)
{
    zBase = SandboxHordeNow()?.Alive ?? 0;
    rBase = Game.AIKit.Adapters.SandboxRoaches.Active?.Horde?.AliveCount ?? 0;
    Game.AIKit.Adapters.SandboxHorde.GroupSize = 200;
    SandboxHordeNow()?.SpawnGroup();
    Game.AIKit.Adapters.SandboxRoaches.Active?.Release();
    Game.AIKit.Adapters.SandboxRoaches.Active?.Release();
    SpawnerNow()?.SpawnAlly();
    SpawnerNow()?.SpawnAlly();
}
void TopUp()
{
    if (!load) return;
    var sh = SandboxHordeNow();
    int missing = sh != null ? zBase + 200 - sh.Alive : 0;
    if (missing >= 10) { Game.AIKit.Adapters.SandboxHorde.GroupSize = missing; sh.SpawnGroup(); }
    var ro = Game.AIKit.Adapters.SandboxRoaches.Active;
    if (ro?.Horde != null && ro.Horde.AliveCount < rBase + 80) ro.Release();
}

// Markers timed per window ("ab_markers" = "Name;Name"): the time of the code switched, without the frame's noise.
string[] markerNames = (domain.GetData("ab_markers") as string ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
var markers = markerNames.Select(nm => ProfilerRecorder.StartNew(new ProfilerCategory("Scripts"), nm, 8)).ToArray();
var markerSum = new[] { new double[markerNames.Length], new double[markerNames.Length] };
var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Main Thread Frame Time", 8);
var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 8);
var mainBy = new[] { new List<double>(), new List<double>() };
var dtBy = new[] { new List<double>(), new List<double>() };
var batchBy = new[] { new List<double>(), new List<double>() };
int window = -2; // two warm-up windows (the load settles) before measuring
float start = Time.realtimeSinceStartup, nextTop = 0f, driveStart = Time.time;
int skip = 0;
Set(true);
EditorApplication.CallbackFunction upd = null;
void Finish(string text)
{
    EditorApplication.update -= upd;
    Application.onBeforeRender -= onRender;
    Set(true);
    main.Dispose(); batches.Dispose();
    foreach (var r in markers) r.Dispose();
    domain.SetData("ab_result", text);
}
upd = () =>
{
    try
    {
        if (!EditorApplication.isPlaying) { Finish("aborted"); return; }
        drive = ((int)((Time.time - driveStart) / 3f)) % 2 == 0 ? 1f : -1f;
        if (Time.time >= nextTop) { nextTop = Time.time + 0.5f; TopUp(); }
        // A B B A A B B A ...: a drift of the load over the run falls on both alike.
        int m = window < 0 ? -1 : Mode(window); // 0: A (on), 1: B (off)
        if (skip > 0) skip--;
        else if (m >= 0)
        {
            mainBy[m].Add(main.LastValue * 1e-6);
            for (int k = 0; k < markers.Length; k++) markerSum[m][k] += markers[k].LastValue * 1e-6;
            batchBy[m].Add(batches.LastValue);
            dtBy[m].Add(Time.unscaledDeltaTime * 1000.0);
        }
        if (Time.realtimeSinceStartup - start < windowLen) return;
        window++; start = Time.realtimeSinceStartup; skip = 3;
        if (window >= windows)
        {
            string S(List<double> a)
            {
                if (a.Count == 0) return "n/a";
                var s = a.OrderBy(x => x).ToArray();
                return $"avg {s.Average():F2} p50 {s[s.Length / 2]:F2} p95 {s[(int)(s.Length * 0.95)]:F2} max {s[^1]:F2}";
            }
            var sb = new System.Text.StringBuilder($"switches {string.Join(", ", names)}; load {load}; windows {windows}x{windowLen}s\n");
            for (int k = 0; k < 2; k++)
                sb.AppendLine($"{(k == 0 ? "A on " : "B off")}: frames {dtBy[k].Count}; cpuMain {S(mainBy[k])}; frame dt {S(dtBy[k])}; batches {batchBy[k].DefaultIfEmpty().Average():F0}");
            double d = mainBy[1].DefaultIfEmpty().Average() - mainBy[0].DefaultIfEmpty().Average();
            sb.AppendLine($"on saves {d:F2} ms cpuMain; zombies {SandboxHordeNow()?.Alive}, roaches {Game.AIKit.Adapters.SandboxRoaches.Active?.Horde?.AliveCount}, allies {Game.AIKit.Adapters.AllyTankBrain.Alive}");
            for (int k = 0; k < markerNames.Length; k++)
                sb.AppendLine($"  marker {markerNames[k]}: A {markerSum[0][k] / Math.Max(1, dtBy[0].Count):F3} ms/frame, B {markerSum[1][k] / Math.Max(1, dtBy[1].Count):F3} ms/frame");
            Finish(sb.ToString());
            return;
        }
        Set(window < 0 || Mode(window) == 0);
    }
    catch (Exception e) { Finish("exception " + e); }
};
EditorApplication.update += upd;
domain.SetData("ab_update", upd);
domain.SetData("ab_render", onRender);
domain.SetData("ab_result", null);
return $"armed {string.Join(", ", names)}";
