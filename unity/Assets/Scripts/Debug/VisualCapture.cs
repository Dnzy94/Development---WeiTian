using System.Collections.Generic;
using System;
using System.Collections;
using System.IO;
using System.Text;
using Colony.Runtime;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// U8 画面对照工具（只用于测试，命令行 -weitianVisualCapture &lt;目录&gt; 才启用）：
    /// 推进到四季的固定日期（春第 30 天、夏 120、秋 210、冬 300），在两个固定视角各截一张，
    /// 并在固定视角下统计帧率（暂停状态，5 秒；平均 = 帧数 / 时间，最低 = 1 / 最长帧时间）。结束后退出。
    /// 推进用 GameSession.StepDays（与自检一样直接推进模拟），不影响模拟规则。
    /// </summary>
    public sealed class VisualCapture : MonoBehaviour
    {
        public static string RequestedDir()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-weitianVisualCapture") return args[i + 1];
            return null;
        }

        private string _dir;
        private string _tag;

        private void Start()
        {
            _dir = RequestedDir();
            string[] args = Environment.GetCommandLineArgs();
            _tag = "shot";
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-weitianCaptureTag") _tag = args[i + 1];
            Directory.CreateDirectory(_dir);
            bool keepVsync = Array.IndexOf(args, "-weitianCaptureKeepVsync") >= 0; // 加这个参数：按游戏默认的垂直同步测（玩家实际看到的帧率）
            if (!keepVsync)
            {
                QualitySettings.vSyncCount = 0;          // 默认（只在测试模式）：不锁刷新率，量出真实渲染开销
                Application.targetFrameRate = -1;
            }
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            RuntimeHost host = GetComponent<RuntimeHost>();
            PlayerHud hud = GetComponent<PlayerHud>();
            WorldRenderer world = GetComponent<WorldRenderer>();
            while (host == null || host.Session == null || world == null || world.World == null) yield return null;
            for (int f = 0; f < 10; f++) yield return null;
            if (hud != null) { hud.ShowPicker(false); hud.ShowTooltips = false; }
            host.SetSpeed(SimSpeed.Paused);
            TopDownCamera cam = Camera.main == null ? null : Camera.main.GetComponent<TopDownCamera>();
            StringBuilder perf = new StringBuilder();
            string res = Screen.width + "x" + Screen.height;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-weitianCaptureFuelOut") >= 0)
            {
                yield return FuelOut(host, world, cam, res);
                Application.Quit(0);
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-weitianCaptureClose") >= 0)
            {
                yield return CloseShots(host, world, cam, res);
                Application.Quit(0);
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-weitianPerfBreakdown") >= 0)
            {
                yield return Breakdown(host, world, cam, res);
                Application.Quit(0);
                yield break;
            }
            int[] days = { 30, 120, 210, 300 };
            string[] names = { "spring", "summer", "autumn", "winter" };
            int done = 0;
            for (int s = 0; s < days.Length; s++)
            {
                int target = days[s] - 1;
                int now = (int)(host.Session.Simulation.Tick / host.Session.TicksPerDay);
                if (target > now) host.Session.StepDays(target - now);
                for (int f = 0; f < 15; f++) yield return null;
                Vector3 center = world.CellCenter(world.World.CenterCell);
                string[] views = { "overview", "wide" };
                float[] heights = { 260f, 900f };
                for (int v = 0; v < views.Length; v++)
                {
                    if (cam != null) cam.LookAt(center, heights[v]);
                    for (int f = 0; f < 20; f++) yield return null;
                    yield return new WaitForSecondsRealtime(0.5f);
                    // 帧率：固定视角、暂停，5 秒
                    float t0 = Time.realtimeSinceStartup, worst = 0f;
                    int frames = 0;
                    while (Time.realtimeSinceStartup - t0 < 5f) { yield return null; frames++; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                    float elapsed = Time.realtimeSinceStartup - t0;
                    perf.Append(names[s]).Append(' ').Append(views[v]).Append(" [").Append(world.LodSummary).Append(", smoke ").Append(world.SmokeOn ? "on" : "off").Append("]").Append(' ').Append(res).Append(" avgFPS ").Append((frames / elapsed).ToString("0.0"))
                        .Append(" minFPS ").Append((worst > 0 ? 1f / worst : 0f).ToString("0.0")).Append('\n');
                    ScreenCapture.CaptureScreenshot(Path.Combine(_dir, _tag + "-" + names[s] + "-" + views[v] + "-" + res + ".png"));
                    yield return new WaitForSecondsRealtime(0.6f);
                    done++;
                }
            }
            perf.Append("scene: core trees ").Append(world.TreeCount).Append(", decorative trees ").Append(world.DecorTreeCount).Append(" (broadleaf / conifer / shrub / dead ").Append(string.Join(" / ", Array.ConvertAll(world.SpeciesCounts, x => x.ToString()))).Append("), edge triangles ").Append(world.EdgeTriangles).Append(", vSyncCount ").Append(QualitySettings.vSyncCount).Append(", quality ").Append(QualitySettings.names[QualitySettings.GetQualityLevel()]).Append('\n');
            File.WriteAllText(Path.Combine(_dir, _tag + "-perf-" + res + ".txt"), perf.ToString());
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(0);
        }

        // ---------- 012 性能分解（-weitianPerfBreakdown）----------

        /// <summary>
        /// 夏季第 120 天，overview 与 wide 两个视角：先统计场景（渲染器数、视锥内渲染器与三角形、阴影投射者），
        /// 再逐类关闭显示（阴影、装饰树、Core 树、建筑与田、远景边缘）各量 4 秒帧率，差值就是该类的开销。只用于测试。
        /// </summary>
        private IEnumerator Breakdown(RuntimeHost host, WorldRenderer world, TopDownCamera cam, string res)
        {
            int now = (int)(host.Session.Simulation.Tick / host.Session.TicksPerDay);
            if (119 > now) host.Session.StepDays(119 - now);
            for (int f = 0; f < 15; f++) yield return null;
            StringBuilder o = new StringBuilder();
            Vector3 center = world.CellCenter(world.World.CenterCell);
            string[] views = { "close", "overview", "wide" };
            float[] heights = { 120f, 260f, 900f };
            string[] cases = { "all", "rt-shadows", "no-shadows", "hard-shadows", "shadow-1cascade", "shadow-res-medium", "no-decor", "no-coretrees", "no-objects", "no-edge", "no-hud", "only-ground", "floor" };
            for (int v = 0; v < views.Length; v++)
            {
                if (cam != null) cam.LookAt(center, heights[v]);
                for (int f = 0; f < 20; f++) yield return null;
                o.Append(world.LodSummary).Append('\n');
                o.Append("== ").Append(views[v]).Append(' ').Append(res).Append('\n').Append(SceneStats(world)).Append('\n');
                foreach (string c in cases)
                {
                    LightShadows keep = LightShadows.Soft;
                    Light sun = RenderSettings.sun != null ? RenderSettings.sun : FindAnyObjectByType<Light>();
                    if (sun != null) keep = sun.shadows;
                    if ((c == "no-shadows" || c == "floor") && sun != null) sun.shadows = LightShadows.None;
                    if (c == "hard-shadows" && sun != null) sun.shadows = LightShadows.Hard;
                    if (c == "rt-shadows" && sun != null) sun.shadows = LightShadows.Soft;
                    int keepCascades = QualitySettings.shadowCascades;
                    ShadowResolution keepRes = QualitySettings.shadowResolution;
                    if (c == "shadow-1cascade") QualitySettings.shadowCascades = 1;
                    if (c == "shadow-res-medium") QualitySettings.shadowResolution = ShadowResolution.Medium;
                    MonoBehaviour[] huds = { GetComponent<PlayerHud>(), GetComponent<DebugHud>() };
                    if (c == "no-hud" || c == "floor") foreach (MonoBehaviour m in huds) if (m != null) m.enabled = false;
                    bool bare = c == "only-ground" || c == "floor";
                    if (c == "no-decor" || bare) world.SetPerfGroup("decor", false);
                    if (c == "no-coretrees" || bare) world.SetPerfGroup("coretrees", false);
                    if (c == "no-objects" || bare) world.SetPerfGroup("objects", false);
                    if (c == "no-edge" || bare) world.SetPerfGroup("edge", false);
                    for (int f = 0; f < 20; f++) yield return null;
                    yield return new WaitForSecondsRealtime(0.4f);
                    float t0 = Time.realtimeSinceStartup;
                    int frames = 0;
                    while (Time.realtimeSinceStartup - t0 < 4f) { yield return null; frames++; }
                    float fps = frames / (Time.realtimeSinceStartup - t0);
                    o.Append("  ").Append(c.PadRight(14)).Append(" avgFPS ").Append(fps.ToString("0.0")).Append("  frame ").Append((1000f / fps).ToString("0.000")).Append(" ms\n");
                    if (sun != null) sun.shadows = keep;
                    QualitySettings.shadowCascades = keepCascades;
                    QualitySettings.shadowResolution = keepRes;
                    foreach (MonoBehaviour m in huds) if (m != null) m.enabled = true;
                    foreach (string g in new[] { "decor", "coretrees", "objects", "edge" }) world.SetPerfGroup(g, true);
                }
            }
            o.Append("settings: shadowDistance ").Append(QualitySettings.shadowDistance).Append(", cascades ").Append(QualitySettings.shadowCascades)
                .Append(", shadowResolution ").Append(QualitySettings.shadowResolution).Append(", AA ").Append(QualitySettings.antiAliasing)
                .Append(", vSyncCount ").Append(QualitySettings.vSyncCount).Append(", quality ").Append(QualitySettings.names[QualitySettings.GetQualityLevel()])
                .Append(", GPU ").Append(SystemInfo.graphicsDeviceName).Append(" / ").Append(SystemInfo.graphicsDeviceType).Append('\n');
            File.WriteAllText(Path.Combine(_dir, _tag + "-breakdown-" + res + ".txt"), o.ToString());
        }

        /// <summary>按根节点统计：渲染器总数、视锥内的渲染器与三角形、阴影距离内投射阴影的渲染器与三角形。</summary>
        private static string SceneStats(WorldRenderer world)
        {
            Camera cam = Camera.main;
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
            StringBuilder sb = new StringBuilder();
            float sd = QualitySettings.shadowDistance;
            foreach (Transform group in world.Root)
            {
                int all = 0, vis = 0, casters = 0; long visTris = 0, casterTris = 0;
                foreach (Renderer r in group.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled) continue;
                    LODGroup lg = r.GetComponentInParent<LODGroup>();
                    all++;
                    long tris = 0;
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) for (int sub = 0; sub < mf.sharedMesh.subMeshCount; sub++) tris += mf.sharedMesh.GetIndexCount(sub) / 3;
                    bool inView = GeometryUtility.TestPlanesAABB(planes, r.bounds);
                    if (inView && (lg == null || r.isVisible)) { vis++; visTris += tris; }
                    float d = Vector3.Distance(cam.transform.position, r.bounds.ClosestPoint(cam.transform.position));
                    if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off && d < sd && (lg == null || r.isVisible)) { casters++; casterTris += tris; }
                }
                sb.Append("  ").Append(group.name).Append(": renderers ").Append(all).Append(", in view ").Append(vis).Append(" (").Append(visTris).Append(" tris)")
                  .Append(", shadow casters ").Append(casters).Append(" (").Append(casterTris).Append(" tris)\n");
            }
            return sb.ToString();
        }

        // ---------- 012 燃料耗尽时的画面（-weitianCaptureFuelOut）----------

        /// <summary>
        /// 用玩家命令（与界面相同的 ManagementController：暂停林业）让燃料自然耗尽，逐日推进直到秋冬且聚落燃料档位为"空"（最多 4 年），
        /// 然后在 overview 与 wide 各截一张；同时记下最后一次"有燃料的秋冬日"也截一张作对照。不改模拟规则。只用于测试。
        /// </summary>
        private IEnumerator FuelOut(RuntimeHost host, WorldRenderer world, TopDownCamera cam, string res)
        {
            ManagementController m = new ManagementController(host.Session);
            m.SetPaused(Colony.Core.Workforce.Job.Forestry, true);
            Colony.Core.Storage.StoragePlayerView st = host.Session.Simulation.Player.Get<Colony.Core.Storage.StoragePlayerView>();
            StringBuilder o = new StringBuilder();
            bool litShot = false, found = false;
            Vector3 center = world.CellCenter(world.World.CenterCell);
            for (int d = 0; d < 4 * 360 && !found; d++)
            {
                host.Session.StepDays(1);
                Colony.Core.Kernel.Season season = host.Session.Simulation.Player.Time.Season;
                bool cold = season == Colony.Core.Kernel.Season.Autumn || season == Colony.Core.Kernel.Season.Winter;
                int band = st.StockBand(Colony.Core.Agriculture.ResourceKind.Fuel);
                if (!cold) continue;
                if (band > Colony.Core.Storage.StoragePlayerView.BandEmpty && !litShot)
                {
                    yield return Shots(world, cam, center, "fuel-lit", res, o, host);
                    litShot = true;
                }
                if (band == Colony.Core.Storage.StoragePlayerView.BandEmpty)
                {
                    found = true;
                    yield return Shots(world, cam, center, "fuel-empty", res, o, host);
                }
            }
            if (!found) o.Append("fuel never reached the empty band in autumn/winter within 4 years\n");
            File.WriteAllText(Path.Combine(_dir, _tag + "-fuel-" + res + ".txt"), o.ToString());
        }

        private IEnumerator Shots(WorldRenderer world, TopDownCamera cam, Vector3 center, string name, string res, StringBuilder o, RuntimeHost host)
        {
            for (int f = 0; f < 15; f++) yield return null;
            string[] views = { "overview", "wide" };
            float[] heights = { 260f, 900f };
            Colony.Core.Storage.StoragePlayerView st = host.Session.Simulation.Player.Get<Colony.Core.Storage.StoragePlayerView>();
            for (int v = 0; v < views.Length; v++)
            {
                if (cam != null) cam.LookAt(center, heights[v]);
                for (int f = 0; f < 20; f++) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, _tag + "-" + name + "-" + views[v] + "-" + res + ".png"));
                yield return new WaitForSecondsRealtime(0.6f);
            }
            o.Append(name).Append(": day ").Append(host.Session.Simulation.Tick / host.Session.TicksPerDay).Append(", season ").Append(host.Session.Simulation.Player.Time.Season)
             .Append(", fuel band ").Append(st.StockBand(Colony.Core.Agriculture.ResourceKind.Fuel)).Append(", windows lit ").Append(world.WindowsLit).Append(", smoke ").Append(world.SmokeOn).Append('\n');
        }

        // ---------- 014 近景（-weitianCaptureClose [-weitianCaptureDays 30,120,210,300]）----------

        /// <summary>
        /// 每个季节日期各截：第一座房屋近景（高 40 m）、聚落中心近景（高 90 m）、第一座仓库近景、各岗位建筑近景（高 40 m）。
        /// 只用于测试；与 012 的 overview / wide 配合做改前改后对照。
        /// </summary>
        private IEnumerator CloseShots(RuntimeHost host, WorldRenderer world, TopDownCamera cam, string res)
        {
            string[] args = Environment.GetCommandLineArgs();
            string daysArg = "30,120,210,300";
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-weitianCaptureDays") daysArg = args[i + 1];
            string[] dayStr = daysArg.Split(',');
            string[] names = { "spring", "summer", "autumn", "winter" };
            StringBuilder o = new StringBuilder();
            for (int d = 0; d < dayStr.Length; d++)
            {
                int target = int.Parse(dayStr[d]) - 1;
                int now = (int)(host.Session.Simulation.Tick / host.Session.TicksPerDay);
                if (target > now) host.Session.StepDays(target - now);
                for (int f = 0; f < 15; f++) yield return null;
                string season = d < names.Length ? names[d] : "d" + dayStr[d];
                System.Collections.Generic.List<KeyValuePair<string, KeyValuePair<Vector3, float>>> targets = new System.Collections.Generic.List<KeyValuePair<string, KeyValuePair<Vector3, float>>>();
                bool house = false, storage = false;
                int houseIdx = -1, objIdx = -1;
                Vector3 housePos = Vector3.zero;
                foreach (Colony.Runtime.WorldObject w in world.World.Objects)
                {
                    objIdx++;
                    Vector3 p = world.ObjectPosition(w.Kind, w.Id, w.Cell);
                    if (w.Kind == Colony.Runtime.WorldObjectKind.House && !house) { house = true; houseIdx = objIdx; housePos = p; targets.Add(new KeyValuePair<string, KeyValuePair<Vector3, float>>("house", new KeyValuePair<Vector3, float>(p, 20f))); }
                    else if (w.Kind == Colony.Runtime.WorldObjectKind.Storage && !storage) { storage = true; targets.Add(new KeyValuePair<string, KeyValuePair<Vector3, float>>("storage", new KeyValuePair<Vector3, float>(p, 40f))); }
                    else if (w.Kind == Colony.Runtime.WorldObjectKind.Workplace) targets.Add(new KeyValuePair<string, KeyValuePair<Vector3, float>>("work" + w.Id, new KeyValuePair<Vector3, float>(p, 40f)));
                }
                targets.Add(new KeyValuePair<string, KeyValuePair<Vector3, float>>("center", new KeyValuePair<Vector3, float>(world.CellCenter(world.World.CenterCell), 90f)));
                if (d > 0) { targets.RemoveAll(t => t.Key.StartsWith("work") && t.Key != "work1" && t.Key != "work4"); }
                foreach (KeyValuePair<string, KeyValuePair<Vector3, float>> t in targets)
                {
                    if (cam != null) cam.LookAt(t.Value.Key, t.Value.Value);
                    for (int f = 0; f < 20; f++) yield return null;
                    yield return new WaitForSecondsRealtime(0.4f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(_dir, _tag + "-close-" + t.Key + "-" + season + "-" + res + ".png"));
                    yield return new WaitForSecondsRealtime(0.6f);
                }
                SelectionController sel = GetComponent<SelectionController>();
                if (sel != null && houseIdx >= 0 && d < 2)
                {
                    sel.SelectObject(houseIdx);
                    if (cam != null) cam.LookAt(housePos, 20f);
                    for (int f = 0; f < 20; f++) yield return null;
                    yield return new WaitForSecondsRealtime(0.4f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(_dir, _tag + "-close-house-selected-" + season + "-" + res + ".png"));
                    yield return new WaitForSecondsRealtime(0.6f);
                    sel.Clear();
                }
                o.Append(season).Append(": props ").Append(world.PropCount).Append(", models ").Append(world.ModelsOk).Append(", windows lit ").Append(world.WindowsLit).Append(", smoke ").Append(world.SmokeOn).Append("\n");
            }
            o.Append("megakit: ").Append(MegaKit.DebugInfo).Append("\n");
            File.WriteAllText(Path.Combine(_dir, _tag + "-close-" + res + ".txt"), o.ToString());
        }
    }
}
