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
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-weitianCapturePlaces") >= 0)
            {
                yield return PlaceShots(host, world, cam, res);
                Application.Quit(0);
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-weitianCaptureResident") >= 0)
            {
                yield return ResidentShots(host, world, cam, res);
                Application.Quit(0);
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-weitianCaptureA1") >= 0)
            {
                yield return A1Shots(host, world, cam, res);
                Application.Quit(0);
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-weitianMeasure") >= 0)
            {
                yield return Measure(host, world, cam, res);
                Application.Quit(0);
                yield break;
            }
            // 015：默认四季；-weitianCaptureDays 120 只截指定日期（比较显示格距时用）
            int[] allDays = { 30, 120, 210, 300 };
            string[] allNames = { "spring", "summer", "autumn", "winter" };
            System.Collections.Generic.List<int> dl = new System.Collections.Generic.List<int>();
            System.Collections.Generic.List<string> nl = new System.Collections.Generic.List<string>();
            string daysArg = null;
            string[] cl = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < cl.Length; i++) if (cl[i] == "-weitianCaptureDays") daysArg = cl[i + 1];
            if (daysArg == null) { dl.AddRange(allDays); nl.AddRange(allNames); }
            else foreach (string ds in daysArg.Split(',')) { int dd = int.Parse(ds); dl.Add(dd); int ix = Array.IndexOf(allDays, dd); nl.Add(ix >= 0 ? allNames[ix] : "d" + dd); }
            int[] days = dl.ToArray();
            string[] names = nl.ToArray();
            int done = 0;
            for (int s = 0; s < days.Length; s++)
            {
                int target = days[s] - 1;
                int now = (int)(host.Session.Simulation.Tick / host.Session.TicksPerDay);
                if (target > now) host.Session.StepDays(target - now);
                for (int f = 0; f < 15; f++) yield return null;
                Vector3 center = world.CellCenter(world.World.CenterCell);
                // 015：截图一律用「拉远」「拉近」两个固定视角（docs/U11_SCALE_SPEC.md）
                // 015 阶段 5：加最远缩放的整图；016：加「树」近景（「拉近」高度，对准离中心最近的 Core 森林格，对照 Aftermath 近景的树）
                string[] views = { "far", "near", "max", "trees", "village-edge", "zoom120", "zoom060", "zoom030", "plaza" };   // 阶段 4：plaza = 中心空地 18 m（居民、篝火）；   // 016：拉近过程（同一位置 120 / 60 / 30 m），看近远交界
                float[] heights = { world.FarViewHeight(), world.NearViewHeight(), world.MaxCameraHeight(), 30f, 26f, 120f, 60f, 30f, 18f };   // 「树」：30 m 高看林边（17 m 会钻进 12–16 m 高的树冠里）
                Vector3 edgeFocus = VillageEdgeFocus(world);
                Vector3[] focus = { center, center, center, TreeFocus(world) - new Vector3(0f, 0f, world.CellSize), edgeFocus, edgeFocus, edgeFocus, edgeFocus, world.HasFire ? world.FirePosition : center };   // 016：village-edge = 房屋与树在同一画面（核对树高约为屋脊 7.9 m 的 1.5–2 倍）
                for (int v = 0; v < views.Length; v++)
                {
                    if (cam != null) cam.LookAt(focus[v], heights[v]);
                    for (int f = 0; f < 20; f++) yield return null;
                    yield return new WaitForSecondsRealtime(0.5f);
                    if (cam != null) perf.Append(names[s]).Append(' ').Append(views[v]).Append(" camera height ").Append(cam.Height.ToString("0.0")).Append(" m, pitch ").Append(cam.Pitch.ToString("0.0")).Append(" deg, metersPerCell ").Append(world.CellSize.ToString("0.#"))
                        .Append(", fov ").Append(Camera.main.fieldOfView.ToString("0.0")).Append(", aspect ").Append(Camera.main.aspect.ToString("0.000")).Append(", ortho ").Append(Camera.main.orthographic).Append(", P00 ").Append(Camera.main.projectionMatrix.m00.ToString("0.000")).Append(", cameras ").Append(Camera.allCamerasCount).Append('\n');
                    // 帧率：固定视角、暂停，5 秒
                    float t0 = Time.realtimeSinceStartup, worst = 0f;
                    int frames = 0;
                    while (Time.realtimeSinceStartup - t0 < 5f) { yield return null; frames++; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                    float elapsed = Time.realtimeSinceStartup - t0;
                    perf.Append(names[s]).Append(' ').Append(views[v]).Append(" [").Append(world.LodSummary).Append(", smoke ").Append(world.SmokeOn ? "on" : "off").Append("]").Append(' ').Append(res).Append(" avgFPS ").Append((frames / elapsed).ToString("0.0"))
                        .Append(" minFPS ").Append((worst > 0 ? 1f / worst : 0f).ToString("0.0")).Append('\n');
                    yield return Shot(Path.Combine(_dir, _tag + "-" + names[s] + "-" + views[v] + "-" + res + ".png"));
                    yield return new WaitForSecondsRealtime(0.6f);
                    done++;
                }
            }
            perf.Append("scene: core trees ").Append(world.TreeCount).Append(", decorative trees ").Append(world.DecorTreeCount).Append(" (broadleaf / conifer / shrub / dead ").Append(string.Join(" / ", Array.ConvertAll(world.SpeciesCounts, x => x.ToString()))).Append("), edge triangles ").Append(world.EdgeTriangles).Append(", edge trees ").Append(world.EdgeTreeCount).Append(", window glows ").Append(world.WindowGlowCount).Append(", fire ").Append(world.HasFire).Append(", resident models ").Append(ResidentModels.Available).Append(", vSyncCount ").Append(QualitySettings.vSyncCount).Append(", quality ").Append(QualitySettings.names[QualitySettings.GetQualityLevel()]).Append('\n');
            File.WriteAllText(Path.Combine(_dir, _tag + "-perf-" + res + ".txt"), perf.ToString());
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(0);
        }

        /// <summary>
        /// 016：同步截图。等到这一帧画完（WaitForEndOfFrame），读出屏幕、立刻写 PNG。
        /// ScreenCapture.CaptureScreenshot 是异步写文件的，帧时间不稳时会拍到别的视角（016 阶段 2 实际遇到过）。
        /// </summary>
        /// <summary>
        /// 016 阶段 4.1 诊断：对准一个居民，按几个相机高度截图并裁出人物周围，再在 12 m 处逐项替换（8x MSAA、关阴影、关雾、哑光材质）对比，
        /// 找近景"朦"的原因。另把人物材质参数与屏幕上的人物像素高度写进 txt。
        /// </summary>
        private IEnumerator ResidentShots(RuntimeHost host, WorldRenderer world, TopDownCamera cam, string res)
        {
            int now = (int)(host.Session.Simulation.Tick / host.Session.TicksPerDay);
            if (119 > now) host.Session.StepDays(119 - now);
            for (int f = 0; f < 30; f++) yield return null;
            StringBuilder o = new StringBuilder();
            Transform target = null;
            Vector3 c = world.HasFire ? world.FirePosition : world.CellCenter(world.World.CenterCell);
            float best = float.MaxValue;
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.StartsWith("Resident #") && (t.position - c).sqrMagnitude < best && t.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) { best = (t.position - c).sqrMagnitude; target = t; }
            if (target == null) { File.WriteAllText(Path.Combine(_dir, _tag + "-resident.txt"), "no resident"); yield break; }
            foreach (Renderer r in target.GetComponentsInChildren<Renderer>(true))
            {
                o.Append("renderer ").Append(r.name).Append(' ').Append(r.GetType().Name).Append(" active ").Append(r.gameObject.activeInHierarchy).Append('\n');
                foreach (Material m in r.sharedMaterials)
                    if (m != null) o.Append("  mat ").Append(m.name).Append(" shader ").Append(m.shader.name).Append(" color ").Append(m.HasProperty("_Color") ? m.color.ToString() : "-")
                        .Append(" tex ").Append(m.mainTexture == null ? "none" : m.mainTexture.name + " " + m.mainTexture.width).Append(" gloss ").Append(m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness").ToString("0.00") : "-")
                        .Append(" metal ").Append(m.HasProperty("_Metallic") ? m.GetFloat("_Metallic").ToString("0.00") : "-").Append('\n');
                if (r is SkinnedMeshRenderer) { SkinnedMeshRenderer sk = (SkinnedMeshRenderer)r; o.Append("  mesh ").Append(sk.sharedMesh.name).Append(" verts ").Append(sk.sharedMesh.vertexCount).Append(" tris ").Append(sk.sharedMesh.triangles.Length / 3).Append(" quality ").Append(sk.quality).Append('\n'); }
            }
            o.Append("quality ").Append(QualitySettings.names[QualitySettings.GetQualityLevel()]).Append(" AA ").Append(QualitySettings.antiAliasing).Append(" screen ").Append(Screen.width).Append('x').Append(Screen.height).Append(" fov ").Append(Camera.main.fieldOfView).Append('\n');
            float[] heights = { 8f, 12f, 18f, 30f, 60f, 120f };
            foreach (float h in heights) { yield return ResidentShot(cam, target, h, "h" + h.ToString("000"), o); }
            // 12 m 处逐项对比
            int aa = QualitySettings.antiAliasing;
            QualitySettings.antiAliasing = 8;
            yield return ResidentShot(cam, target, 12f, "h012-msaa8", o);
            QualitySettings.antiAliasing = aa;
            Light sun = RenderSettings.sun != null ? RenderSettings.sun : FindAnyObjectByType<Light>();
            LightShadows ls = sun != null ? sun.shadows : LightShadows.None;
            if (sun != null) sun.shadows = LightShadows.None;
            yield return ResidentShot(cam, target, 12f, "h012-noshadow", o);
            if (sun != null) sun.shadows = ls;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            yield return ResidentShot(cam, target, 12f, "h012-nofog", o);
            RenderSettings.fog = fog;
            List<KeyValuePair<Renderer, Material[]>> keep = new List<KeyValuePair<Renderer, Material[]>>();
            foreach (Renderer r in target.GetComponentsInChildren<Renderer>(true))
            {
                keep.Add(new KeyValuePair<Renderer, Material[]>(r, r.sharedMaterials));
                Material[] ms = r.materials;
                foreach (Material m in ms) { if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f); }
                r.materials = ms;
            }
            yield return ResidentShot(cam, target, 12f, "h012-matte", o);
            foreach (KeyValuePair<Renderer, Material[]> kv in keep) kv.Key.sharedMaterials = kv.Value;
            File.WriteAllText(Path.Combine(_dir, _tag + "-resident.txt"), o.ToString());
        }

        /// <summary>
        /// 016 阶段 4.1 诊断：按 Core 格坐标截地形问题的位置。参数 -weitianCapturePlaces "名字:x,y;名字:x,y"（格坐标），每处 30 m 与 60 m 两张；
        /// 另截一张整村远景。用夏天（第 120 天），地面最容易看清。
        /// </summary>
        private IEnumerator PlaceShots(RuntimeHost host, WorldRenderer world, TopDownCamera cam, string res)
        {
            int now = (int)(host.Session.Simulation.Tick / host.Session.TicksPerDay);
            if (119 > now) host.Session.StepDays(119 - now);
            for (int f = 0; f < 30; f++) yield return null;
            string[] args = Environment.GetCommandLineArgs();
            string spec = "";
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-weitianCapturePlaces") spec = args[i + 1];
            foreach (string item in spec.Split(';'))
            {
                string[] kv = item.Split(':');
                if (kv.Length != 2) continue;
                string[] xy = kv[1].Split(',');
                int cell = int.Parse(xy[1]) * world.World.Width + int.Parse(xy[0]);
                foreach (float h in new[] { 30f, 60f })
                {
                    if (cam != null) cam.LookAt(world.CellCenter(cell), h);
                    for (int f = 0; f < 20; f++) yield return null;
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Shot(Path.Combine(_dir, _tag + "-place-" + kv[0] + "-h" + h.ToString("000") + "-" + res + ".png"));
                }
            }
            if (cam != null) cam.LookAt(world.CellCenter(world.World.CenterCell), world.FarViewHeight());
            for (int f = 0; f < 20; f++) yield return null;
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot(Path.Combine(_dir, _tag + "-place-village-far-" + res + ".png"));
        }

        private IEnumerator ResidentShot(TopDownCamera cam, Transform target, float h, string label, StringBuilder o)
        {
            Vector3 p = target.position;
            if (cam != null) cam.LookAt(p, h);
            for (int f = 0; f < 15; f++) yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            p = target.position;
            Camera c = Camera.main;
            Vector3 s0 = c.WorldToScreenPoint(p), s1 = c.WorldToScreenPoint(p + Vector3.up * 1.8f * target.localScale.y);
            float px = Mathf.Abs(s1.y - s0.y);
            o.Append(label).Append(": camera height ").Append(cam.Height.ToString("0.0")).Append(" pitch ").Append(cam.Pitch.ToString("0.0")).Append(" distance ").Append(Vector3.Distance(c.transform.position, p).ToString("0.0"))
                .Append(" m, resident scale ").Append(target.localScale.y.ToString("0.00")).Append(", resident height on screen ").Append(px.ToString("0")).Append(" px\n");
            yield return new WaitForEndOfFrame();
            Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
            int half = Mathf.Clamp(Mathf.RoundToInt(px * 1.2f), 24, 400);
            int cx = Mathf.RoundToInt((s0.x + s1.x) * 0.5f), cy = Mathf.RoundToInt((s0.y + s1.y) * 0.5f);
            int x0 = Mathf.Clamp(cx - half, 0, t.width - 1), y0 = Mathf.Clamp(cy - half, 0, t.height - 1);
            int w = Mathf.Min(2 * half, t.width - x0), hh = Mathf.Min(2 * half, t.height - y0);
            Texture2D crop = new Texture2D(w, hh, TextureFormat.RGBA32, false);
            crop.SetPixels(t.GetPixels(x0, y0, w, hh));
            crop.Apply();
            File.WriteAllBytes(Path.Combine(_dir, _tag + "-resident-" + label + ".png"), crop.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(_dir, _tag + "-resident-" + label + "-full.png"), t.EncodeToPNG());
            Destroy(t); Destroy(crop);
        }

        private static IEnumerator Shot(string path)
        {
            yield return new WaitForEndOfFrame();
            Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Destroy(t);
        }

        /// <summary>016「village-edge」：离树最近的一座民居（Core 里有树的格，曼哈顿距离），焦点取它与那一格的中点。</summary>
        private static Vector3 VillageEdgeFocus(WorldRenderer world)
        {
            WorldView w = world.World;
            int bestD = int.MaxValue; Vector3 a = world.CellCenter(w.CenterCell), b = a;
            foreach (WorldObject o in w.Objects)
            {
                if (o.Kind != WorldObjectKind.House) continue;
                for (int c = 0; c < w.CellCount; c++)
                {
                    if (w.TreeCount(c) < 3 || w.IsWater(c)) continue;
                    int d = Math.Abs(w.CellX(c) - w.CellX(o.Cell)) + Math.Abs(w.CellY(c) - w.CellY(o.Cell));
                    if (d < bestD) { bestD = d; a = world.ObjectPosition(o.Kind, o.Id, o.Cell); b = world.CellCenter(c); }
                }
            }
            return (a + b) * 0.5f;
        }

        /// <summary>016：离聚落中心最近的 Core 森林格的中心（「树」近景的焦点）。</summary>
        private static Vector3 TreeFocus(WorldRenderer world)
        {
            WorldView w = world.World;
            int center = w.CenterCell, best = center, bestD = int.MaxValue;
            for (int c = 0; c < w.CellCount; c++)
            {
                if (w.TerrainClassAt(c) != Colony.Core.World.TerrainClass.Forest || w.IsWater(c) || w.TreeCount(c) == 0) continue;
                int d = Math.Abs(w.CellX(c) - w.CellX(center)) + Math.Abs(w.CellY(c) - w.CellY(center));
                if (d < bestD) { bestD = d; best = c; }
            }
            return world.CellCenter(best);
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
            float[] heights = { world.NearViewHeight(), world.FarViewHeight(), world.MaxCameraHeight() };   // 015：拉近、拉远、最高
            string[] cases = { "all", "rt-shadows", "no-shadows", "hard-shadows", "shadow-1cascade", "shadow-res-medium", "no-decor", "no-coretrees", "no-objects", "no-edge", "no-edgetrees", "no-residents", "no-warm", "no-hud", "only-ground", "floor" };   // 阶段 4：加地图外树冠、居民模型、暖光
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
                    System.Collections.Generic.List<GameObject> hidden = new System.Collections.Generic.List<GameObject>();
                    string hideName = c == "no-edgetrees" ? "Edge trees" : c == "no-residents" ? "Residents" : c == "no-warm" ? "Warm lights (presentation)" : null;
                    if (hideName != null) foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name == hideName && t.gameObject.activeSelf) { t.gameObject.SetActive(false); hidden.Add(t.gameObject); }
                    for (int f = 0; f < 20; f++) yield return null;
                    yield return new WaitForSecondsRealtime(0.4f);
                    float t0 = Time.realtimeSinceStartup;
                    int frames = 0;
                    while (Time.realtimeSinceStartup - t0 < 4f) { yield return null; frames++; }
                    float fps = frames / (Time.realtimeSinceStartup - t0);
                    o.Append("  ").Append(c.PadRight(14)).Append(" avgFPS ").Append(fps.ToString("0.0")).Append("  frame ").Append((1000f / fps).ToString("0.000")).Append(" ms\n");
                    foreach (GameObject h in hidden) h.SetActive(true);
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
            string[] views = { "far", "wide" };
            float[] heights = { world.FarViewHeight(), world.MaxCameraHeight() };
            Colony.Core.Storage.StoragePlayerView st = host.Session.Simulation.Player.Get<Colony.Core.Storage.StoragePlayerView>();
            for (int v = 0; v < views.Length; v++)
            {
                if (cam != null) cam.LookAt(center, heights[v]);
                for (int f = 0; f < 20; f++) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(Path.Combine(_dir, _tag + "-" + name + "-" + views[v] + "-" + res + ".png"));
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
                targets.Add(new KeyValuePair<string, KeyValuePair<Vector3, float>>("center", new KeyValuePair<Vector3, float>(world.CellCenter(world.World.CenterCell), world.ScaledHeight(90f))));
                if (d > 0) { targets.RemoveAll(t => t.Key.StartsWith("work") && t.Key != "work1" && t.Key != "work4"); }
                foreach (KeyValuePair<string, KeyValuePair<Vector3, float>> t in targets)
                {
                    if (cam != null) cam.LookAt(t.Value.Key, t.Value.Value);
                    for (int f = 0; f < 20; f++) yield return null;
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Shot(Path.Combine(_dir, _tag + "-close-" + t.Key + "-" + season + "-" + res + ".png"));
                    yield return new WaitForSecondsRealtime(0.6f);
                }
                SelectionController sel = GetComponent<SelectionController>();
                if (sel != null && houseIdx >= 0 && d < 2)
                {
                    sel.SelectObject(houseIdx);
                    if (cam != null) cam.LookAt(housePos, 20f);
                    for (int f = 0; f < 20; f++) yield return null;
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Shot(Path.Combine(_dir, _tag + "-close-house-selected-" + season + "-" + res + ".png"));
                    yield return new WaitForSecondsRealtime(0.6f);
                    sel.Clear();
                }
                o.Append(season).Append(": props ").Append(world.PropCount).Append(", models ").Append(world.ModelsOk).Append(", windows lit ").Append(world.WindowsLit).Append(", smoke ").Append(world.SmokeOn).Append("\n");
            }
            o.Append("megakit: ").Append(MegaKit.DebugInfo).Append("\n");
            File.WriteAllText(Path.Combine(_dir, _tag + "-close-" + res + ".txt"), o.ToString());
        }
    
        // ---------- A1 生产资产（-weitianCaptureA1）----------

        private struct A1Place { public int Def, Dx, Dy, Rot; public string Name; }

        /// <summary>
        /// A1 垂直切片截图（只用于测试）：在聚落旁找一块地，用与玩家相同的命令放下 草棚 / 木屋 / 瓦屋 / 柴棚（0°）与 四座草棚（0 / 90 / 180 / 270°），
        /// 修一组网格道路（直路、尽头、转角、T 字、十字）和一座过河的桥，然后逐日推进，按 Core 的施工阶段截：预览、地基、木结构、完工、各建筑、道路、桥、全景。
        /// 所有放置都经 Core 合法性检查（与预览同一套）；截图不改 Core 规则。另写 a1-report.txt（每座的状态、占地、模型包围盒）。
        /// </summary>
        private IEnumerator A1Shots(RuntimeHost host, WorldRenderer world, TopDownCamera cam, string res)
        {
            ConstructionController build = GetComponent<ConstructionController>();
            while (build.View == null) yield return null;
            ConstructionView view = build.View;
            Colony.Core.Construction.ConstructionPlayerView cp = view.Player;
            StringBuilder o = new StringBuilder();
            float lot = world.CellSize / 4f;
            o.Append("lot ").Append(lot.ToString("0.###")).Append(" m, catalog ").Append(ProductionCatalog.Instance == null ? "missing" : ProductionCatalog.Instance.Count + " entries").Append('\n');
            const int hut = 0, wood = 1, tile = 2, shed = 5;
            A1Place[] places = {
                new A1Place { Def = hut, Dx = 0, Dy = 0, Rot = 0, Name = "hut" }, new A1Place { Def = wood, Dx = 3, Dy = 0, Rot = 0, Name = "wood_house" },
                new A1Place { Def = tile, Dx = 6, Dy = 0, Rot = 0, Name = "tile_house" }, new A1Place { Def = shed, Dx = 9, Dy = 0, Rot = 0, Name = "woodshed" },
                new A1Place { Def = hut, Dx = 0, Dy = 9, Rot = 0, Name = "hut_r0" }, new A1Place { Def = hut, Dx = 3, Dy = 9, Rot = 1, Name = "hut_r90" },
                new A1Place { Def = hut, Dx = 7, Dy = 9, Rot = 2, Name = "hut_r180" }, new A1Place { Def = hut, Dx = 10, Dy = 9, Rot = 3, Name = "hut_r270" },
            };
            int[][] roads = { new[] { -1, 3, 12, 3 }, new[] { 5, 4, 5, 6 }, new[] { 8, -1, 8, 2 }, new[] { 8, 4, 8, 7 }, new[] { 12, 4, 12, 6 } };
            // 找地：聚落中心向外螺旋，整组放置都合法（非红）
            int cx = world.World.CellX(world.World.CenterCell) * 4 + 2, cy = world.World.CellY(world.World.CenterCell) * 4 + 2;
            int ax = -1, ay = -1;
            for (int r = 6; r < 90 && ax < 0; r++)
                for (int dy = -r; dy <= r && ax < 0; dy++)
                    for (int dx = -r; dx <= r && ax < 0; dx++)
                    {
                        if (Math.Abs(dx) + Math.Abs(dy) != r) continue;
                        int x0 = cx + dx, y0 = cy + dy;
                        bool ok = A1Clear(world, x0 - 2, y0 - 2, x0 + 14, y0 + 13);   // 整片没有 Core 树（树不随工地移除，A1 不处理）
                        if (ok) foreach (A1Place p in places) if (cp.CheckBuilding(p.Def, x0 + p.Dx, y0 + p.Dy, p.Rot).Status != Colony.Core.Construction.PlacementStatus.Valid) { ok = false; break; }
                        if (ok) foreach (int[] rd in roads) if (!cp.CheckRoad(x0 + rd[0], y0 + rd[1], x0 + rd[2], y0 + rd[3]).IsValid) { ok = false; break; }
                        if (ok) { ax = x0; ay = y0; }
                    }
            o.Append("anchor lot ").Append(ax).Append(',').Append(ay).Append('\n');
            if (ax < 0) { File.WriteAllText(Path.Combine(_dir, _tag + "-a1-report.txt"), o.Append("no valid area\n").ToString()); yield break; }
            Vector3 Center(int x, int y, int w, int h) { return new Vector3((x + w * 0.5f) * lot, 0f, (y + h * 0.5f) * lot); }

            // 1 预览（固定在第一座草棚的位置）
            build.DebugPreviewAt(hut, ax + 1, ay + 1, 0);
            if (cam != null) cam.LookAt(Center(ax, ay, 2, 3), 28f);
            for (int f = 0; f < 20; f++) yield return null;
            yield return Shot(Path.Combine(_dir, "a1-01-hut-preview-" + res + ".png"));
            build.ClearDebugPreview();

            // 放置（与玩家点击确认相同的命令），腾出人手、加施工目标
            for (int i = 0; i < 4; i++) view.ChangeBuilderTarget(+1);
            // 木屋要木料与石料、瓦屋要砖、桥要木料：开局库存都是 0，先放采石场、黏土坑、木工坊、砖窑（A2 范围，仍是方块），走真实生产链
            int[] supply = { 10, 11, 6, 7 };
            foreach (int d in supply)
            {
                int fx = -1, fy = -1;
                for (int r = 8; r < 120 && fx < 0; r++)
                    for (int dy = -r; dy <= r && fx < 0; dy++)
                        for (int dx = -r; dx <= r && fx < 0; dx++)
                        {
                            if (Math.Abs(dx) + Math.Abs(dy) != r) continue;
                            int x0 = cx + dx, y0 = cy + dy;
                            if (x0 + 5 >= ax - 3 && x0 <= ax + 16 && y0 + 5 >= ay - 3 && y0 <= ay + 15) continue;   // 不占 A1 那一片
                            if (cp.CheckBuilding(d, x0, y0, 0).Status == Colony.Core.Construction.PlacementStatus.Valid && !A1Planned(supplyAt, x0, y0)) { fx = x0; fy = y0; }
                        }
                if (fx >= 0) { view.PlaceBuilding(d, fx, fy, 0); supplyAt.Add(new Vector2Int(fx, fy)); }
                o.Append("supply ").Append(ConstructionView.DefKey(d)).Append(" at ").Append(fx).Append(',').Append(fy).Append('\n');
            }
            foreach (A1Place p in places) view.PlaceBuilding(p.Def, ax + p.Dx, ay + p.Dy, p.Rot);
            foreach (int[] rd in roads) view.PlaceRoad(ax + rd[0], ay + rd[1], ax + rd[2], ay + rd[3]);
            int b0x = -1, b0y = -1, b1x = -1;
            for (int dist = 0; dist < 200 && b0x < 0; dist++)
                for (int y = Math.Max(8, ay - dist); y <= Math.Min(cp.LotsHigh - 8, ay + dist) && b0x < 0; y++)
                    for (int x = 4; x < cp.LotsWide - 12 && b0x < 0; x++)
                    {
                        if (Math.Abs(y - ay) != dist) continue;
                        if (A1River(world, x, y) || !A1River(world, x + 1, y)) continue;
                        int e = x + 1;
                        while (e < cp.LotsWide - 4 && A1River(world, e, y)) e++;
                        if (cp.CheckRoad(x - 1, y, e + 1, y).IsValid) { b0x = x - 1; b0y = y; b1x = e + 1; }
                    }
            if (b0x >= 0) view.PlaceRoad(b0x, b0y, b1x, b0y);
            o.Append("bridge road ").Append(b0x).Append(',').Append(b0y).Append(" .. ").Append(b1x).Append('\n');
            host.Session.StepDays(1);
            for (int f = 0; f < 5; f++) yield return null;
            int first = 0;
            for (int s = 1; s <= cp.SiteCount; s++) if (cp.SiteDef(s) == hut && cp.SiteX(s) == ax && cp.SiteY(s) == ay) first = s;
            o.Append("sites ").Append(cp.SiteCount).Append(", first hut site ").Append(first).Append(", rejected ").Append(cp.Rejected).Append('\n');

            // 逐日推进，按阶段截图
            bool shotFound = false, shotFrame = false, shotHut = false, shotRoads = false, shotBridge = false;
            HashSet<string> shotDone = new HashSet<string>();
            int day = 0;
            for (; day < 1500; day++)
            {
                host.Session.StepDays(1);
                if (first > 0)
                {
                    int st = cp.SiteState(first), stage = cp.SiteStage(first);
                    if (!shotFound && stage == 0 && (st == Colony.Core.Construction.ConstructionState.UnderConstruction || st == Colony.Core.Construction.ConstructionState.DeliveringMaterials)) { shotFound = true; yield return A1Shot(cam, Center(ax, ay, 2, 3), 26f, "a1-02a-hut-construction-foundation", res, o, "day " + day); }
                    if (!shotFrame && stage >= 1 && st != Colony.Core.Construction.ConstructionState.Complete) { shotFrame = true; yield return A1Shot(cam, Center(ax, ay, 2, 3), 26f, "a1-02b-hut-construction-frame", res, o, "day " + day); }
                    if (!shotHut && st == Colony.Core.Construction.ConstructionState.Complete) { shotHut = true; yield return A1Shot(cam, Center(ax, ay, 2, 3), 26f, "a1-03-hut-completed", res, o, "day " + day); }
                }
                foreach (A1Place p in places)
                {
                    if (shotDone.Contains(p.Name)) continue;
                    int site = A1Site(cp, p.Def, ax + p.Dx, ay + p.Dy);
                    if (site <= 0 || cp.SiteState(site) != Colony.Core.Construction.ConstructionState.Complete) continue;
                    shotDone.Add(p.Name);
                    int w, h;
                    Colony.Core.Construction.ConstructionModel.Footprint(cp.Parameters, p.Def, p.Rot, out w, out h);
                    if (p.Name == "wood_house" || p.Name == "tile_house" || p.Name == "woodshed")
                        yield return A1Shot(cam, Center(ax + p.Dx, ay + p.Dy, w, h), 26f, "a1-" + (p.Name == "wood_house" ? "04" : p.Name == "tile_house" ? "05" : "06") + "-" + p.Name, res, o, "day " + day);
                }
                if (!shotRoads && A1RoadsDone(cp, ax, ay, roads))
                {
                    shotRoads = true;
                    yield return A1Shot(cam, Center(ax - 1, ay + 3, 7, 1), 22f, "a1-07-road-straight", res, o, "day " + day);
                    yield return A1Shot(cam, Center(ax + 4, ay + 2, 5, 3), 24f, "a1-08-road-intersection", res, o, "day " + day);
                    yield return A1Shot(cam, Center(ax + 11, ay + 2, 2, 5), 22f, "a1-08b-road-corner-end", res, o, "day " + day);
                }
                if (!shotBridge && b0x >= 0 && A1RoadsDone(cp, 0, 0, new[] { new[] { b0x, b0y, b1x, b0y } }))
                {
                    shotBridge = true;
                    yield return A1Shot(cam, Center(b0x, b0y, b1x - b0x + 1, 1), Mathf.Max(20f, (b1x - b0x + 1) * lot * 0.7f), "a1-09-bridge", res, o, "day " + day);
                }
                // 瓦屋的砖链太长，不等它（有 showcase 兜底）；越晚树长得越密，挡住切片
                if (shotHut && shotDone.Count + (shotDone.Contains("tile_house") ? 0 : 1) >= places.Length && shotRoads && (shotBridge || b0x < 0)) break;
            }
            o.Append("stopped at day ").Append(day).Append('\n');
            // 瓦屋没在天数内建成时（砖链太长）：在旁边空地用放置预览摆出完成态，文件名标明 showcase，不冒充 Core 建成
            if (!shotDone.Contains("tile_house"))
            {
                int tx = -1, ty = -1;
                for (int pass = 0; pass < 2 && tx < 0; pass++)   // 先要求镜头一侧（−z）也没有装饰树，找不到再放宽
                for (int r = 0; r < 60 && tx < 0; r++)
                    for (int dy = -r; dy <= r && tx < 0; dy++)
                        for (int dx = -r; dx <= r && tx < 0; dx++)
                        {
                            if (Math.Abs(dx) + Math.Abs(dy) != r) continue;
                            int x0 = ax + 15 + dx, y0 = ay + dy;
                            if (A1Clear(world, x0 - 1, y0 - 1, x0 + 3, y0 + 4) && A1NoDecor(world, x0 - 1, y0 - (pass == 0 ? 5 : 0), 4, pass == 0 ? 9 : 3) && cp.CheckBuilding(tile, x0, y0, 0).Status == Colony.Core.Construction.PlacementStatus.Valid) { tx = x0; ty = y0; }
                        }
                if (tx >= 0)
                {
                    build.DebugPreviewAt(tile, tx + 1, ty + 1, 0);
                    yield return A1Shot(cam, Center(tx, ty, 2, 3), 26f, "a1-05-tile_house-showcase-preview", res, o, "not completed by Core within the day limit; completed prefab shown as placement preview at " + (tx - ax) + "," + (ty - ay));
                    build.ClearDebugPreview();
                }
            }
            // 旋转：四座草棚
            yield return A1Shot(cam, Center(ax, ay + 9, 13, 3), 34f, "a1-10a-hut-rotations", res, o, "rotations");
            for (int i = 4; i < 8; i++)
            {
                A1Place p = places[i];
                int w, h;
                Colony.Core.Construction.ConstructionModel.Footprint(cp.Parameters, p.Def, p.Rot, out w, out h);
                yield return A1Shot(cam, Center(ax + p.Dx, ay + p.Dy, w, h), 22f, "a1-10b-" + p.Name, res, o, "rotation");
            }
            // 全景
            Vector3 mid = Vector3.Lerp(Center(ax, ay, 13, 12), world.CellCenter(world.World.CenterCell), 0.35f);
            yield return A1Shot(cam, mid, 90f, "a1-11-village-overview", res, o, "overview");
            yield return A1Shot(cam, Center(ax, ay - 1, 13, 13), 55f, "a1-12-slice-overview", res, o, "slice");
            // 报告：每座的状态与模型包围盒是否在占地内、是否着地
            foreach (A1Place p in places)
            {
                int site = A1Site(cp, p.Def, ax + p.Dx, ay + p.Dy);
                o.Append(p.Name).Append(": site ").Append(site);
                if (site <= 0) { o.Append(" (not placed)\n"); continue; }
                int w, h;
                Colony.Core.Construction.ConstructionModel.Footprint(cp.Parameters, p.Def, p.Rot, out w, out h);
                o.Append(", state ").Append(ConstructionView.StateName(cp.SiteState(site))).Append(", stage ").Append(cp.SiteStage(site)).Append(", rotation ").Append(p.Rot * 90).Append(", footprint ").Append(w).Append('x').Append(h)
                 .Append(" lots = ").Append((w * lot).ToString("0.0")).Append(" x ").Append((h * lot).ToString("0.0")).Append(" m");
                GameObject g = build.SiteObject(site);
                if (g != null)
                {
                    Bounds b = new Bounds(); bool any = false; string model = "-";
                    foreach (Renderer rr in g.GetComponentsInChildren<Renderer>()) { if (!any) { b = rr.bounds; any = true; model = rr.transform.parent.name; } else b.Encapsulate(rr.bounds); }
                    float x0 = (ax + p.Dx) * lot, z0 = (ay + p.Dy) * lot;
                    o.Append(", model ").Append(model).Append(", bounds ").Append(b.size.x.ToString("0.00")).Append(" x ").Append(b.size.z.ToString("0.00")).Append(" m, height ").Append(b.size.y.ToString("0.00"))
                     .Append(", min y ").Append(b.min.y.ToString("0.000")).Append(", margin x ").Append((b.min.x - x0).ToString("0.00")).Append('/').Append((x0 + w * lot - b.max.x).ToString("0.00"))
                     .Append(", z ").Append((b.min.z - z0).ToString("0.00")).Append('/').Append((z0 + h * lot - b.max.z).ToString("0.00"));
                    bool inside = b.min.x >= x0 - 0.01f && b.max.x <= x0 + w * lot + 0.01f && b.min.z >= z0 - 0.01f && b.max.z <= z0 + h * lot + 0.01f;
                    o.Append(inside ? " INSIDE" : " OUTSIDE");
                }
                o.Append('\n');
            }
            for (int s = 1; s <= cp.SiteCount; s++)
            {
                int d = cp.SiteDef(s);
                if (d != cp.RoadDef && d != cp.BridgeDef) continue;
                GameObject g = build.SiteObject(s);
                MeshRenderer mr = g == null ? null : g.GetComponentInChildren<MeshRenderer>();
                o.Append("road lot ").Append(cp.SiteX(s) - ax).Append(',').Append(cp.SiteY(s) - ay).Append(" shape ").Append(cp.RoadShapeAt(cp.SiteX(s), cp.SiteY(s))).Append(" mask ").Append(cp.RoadMask(cp.SiteX(s), cp.SiteY(s)))
                 .Append(" state ").Append(ConstructionView.StateName(cp.SiteState(s))).Append(" model ").Append(mr == null ? "-" : mr.transform.parent.name + " yaw " + mr.transform.parent.eulerAngles.y.ToString("0")).Append('\n');
            }
            o.Append("StateHash ").Append(host.Session.StateHash().ToString("X16")).Append(" tick ").Append(host.Session.Simulation.Tick).Append('\n');
            File.WriteAllText(Path.Combine(_dir, _tag + "-a1-report.txt"), o.ToString());
        }

        private readonly List<Vector2Int> supplyAt = new List<Vector2Int>();

        private static bool A1Planned(List<Vector2Int> at, int x, int y)
        {
            foreach (Vector2Int v in at) if (Math.Abs(v.x - x) < 6 && Math.Abs(v.y - y) < 6) return true;
            return false;
        }

        /// <summary>建造格矩形覆盖的 Core 格里都没有树。</summary>
        private static bool A1Clear(WorldRenderer world, int x0, int y0, int x1, int y1)
        {
            for (int cy = Math.Max(0, y0 / 4); cy <= y1 / 4 && cy < world.World.Height; cy++)
                for (int cx = Math.Max(0, x0 / 4); cx <= x1 / 4 && cx < world.World.Width; cx++)
                    if (world.World.TreeCount(cy * world.World.Width + cx) > 0) return false;
            return true;
        }

        /// <summary>占地矩形（建造格）内没有开局摆出的装饰树、灌木（它们不在 Core 里，不随工地移除）。</summary>
        private static bool A1NoDecor(WorldRenderer world, int x, int y, int w, int h)
        {
            float lot = world.CellSize / 4f;
            return !world.AnyStampIn(x * lot, y * lot, (x + w) * lot, (y + h) * lot);
        }

        private static bool A1River(WorldRenderer world, int lx, int ly)
        {
            int c = (ly / 4) * world.World.Width + lx / 4;
            return c >= 0 && c < world.World.CellCount && world.World.TerrainClassAt(c) == Colony.Core.World.TerrainClass.River;
        }

        private static int A1Site(Colony.Core.Construction.ConstructionPlayerView cp, int def, int x, int y)
        {
            for (int s = 1; s <= cp.SiteCount; s++) if (cp.SiteDef(s) == def && cp.SiteX(s) == x && cp.SiteY(s) == y && cp.SiteState(s) != Colony.Core.Construction.ConstructionState.Cancelled) return s;
            return -1;
        }

        private static bool A1RoadsDone(Colony.Core.Construction.ConstructionPlayerView cp, int ax, int ay, int[][] roads)
        {
            foreach (int[] rd in roads)
                for (int x = Math.Min(rd[0], rd[2]); x <= Math.Max(rd[0], rd[2]); x++)
                    for (int y = Math.Min(rd[1], rd[3]); y <= Math.Max(rd[1], rd[3]); y++)
                    {
                        int occ = cp.Occupant(ax + x, ay + y);
                        if (occ <= 0 || cp.SiteState(occ) != Colony.Core.Construction.ConstructionState.Complete) return false;
                    }
            return true;
        }

        private IEnumerator A1Shot(TopDownCamera cam, Vector3 focus, float height, string name, string res, StringBuilder o, string note)
        {
            if (cam != null) cam.LookAt(focus, height);
            for (int f = 0; f < 20; f++) yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(Path.Combine(_dir, name + "-" + res + ".png"));
            o.Append("shot ").Append(name).Append(" (").Append(note).Append(")\n");
        }

        // ---------- 015 量尺寸（-weitianMeasure）----------

        /// <summary>
        /// 量出画面里的尺寸（米），写进 &lt;tag&gt;-measure-&lt;分辨率&gt;.txt：显示格距、民居包围盒、门洞高（水平射线逐高度穿门测）、屋脊高、居民身高、
        /// 各类树的高与冠径、道路宽、中心空地直径、田块边长、细节物件尺寸、相机范围与两个固定视角。只用于测试。
        /// </summary>
        private IEnumerator Measure(RuntimeHost host, WorldRenderer world, TopDownCamera cam, string res)
        {
            StringBuilder o = new StringBuilder();
            Vector3 center = world.CellCenter(world.World.CenterCell);
            if (cam != null) cam.LookAt(center, world.NearViewHeight());
            for (int f = 0; f < 10; f++) yield return null;
            o.Append("metersPerCell (display) ").Append(world.CellSize.ToString("0.##")).Append(" m; Core cell ").Append(world.World.CellSizeM).Append(" m; display scale ").Append(world.DisplayScale.ToString("0.###")).Append('\n');
            o.Append("map ").Append((world.World.Width * world.CellSize).ToString("0")).Append(" x ").Append((world.World.Height * world.CellSize).ToString("0")).Append(" m\n");
            Bounds sb = world.SettlementBounds;
            o.Append("settlement (buildings) bounds ").Append(sb.size.x.ToString("0.0")).Append(" x ").Append(sb.size.z.ToString("0.0")).Append(" m\n");
            foreach (string label in new[] { "House (household 1)", "Storage (container 0)", WorldView.WorkplaceLabel(Colony.Core.Workforce.Job.Farming) })
            {
                GameObject g = GameObject.Find(label);
                if (g == null) { o.Append(label).Append(": not found\n"); continue; }
                Bounds b = new Bounds(g.transform.position, Vector3.zero);
                float ridge = 0f;
                foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) { b.Encapsulate(r.bounds); if (r.name == "MI_RoundTiles") ridge = Mathf.Max(ridge, r.bounds.max.y); }
                o.Append(label).Append(": bounds ").Append(b.size.x.ToString("0.0")).Append(" x ").Append(b.size.z.ToString("0.0")).Append(" m, top ").Append(b.max.y.ToString("0.0")).Append(" m (incl. chimney), ridge ").Append(ridge.ToString("0.0")).Append(" m\n");
            }
            o.Append("door opening height: ").Append(DoorHeight()).Append('\n');
            ResidentRenderer rr = GetComponent<ResidentRenderer>();
            if (rr != null && rr.View != null && rr.View.Residents.Count > 0)
            {
                float adult = 0f, child = 0f;
                foreach (ResidentViewModel r in rr.View.Residents)
                {
                    GameObject g = GameObject.Find("Resident #" + r.ResidentId);
                    if (g == null) continue;
                    Bounds b = new Bounds(g.transform.position, Vector3.zero);
                    foreach (Renderer x in g.GetComponentsInChildren<Renderer>()) b.Encapsulate(x.bounds);
                    float hgt = b.max.y - g.transform.position.y;
                    if (r.AgeBand == Colony.Core.Needs.AgeBand.Child) child = Mathf.Max(child, hgt); else adult = Mathf.Max(adult, hgt);
                }
                o.Append("resident height at near view: adult ").Append(adult.ToString("0.00")).Append(" m, child ").Append(child.ToString("0.00")).Append(" m\n");
                if (cam != null) cam.LookAt(center, world.FarViewHeight());
                for (int f = 0; f < 5; f++) yield return null;
                foreach (ResidentViewModel r in rr.View.Residents)
                {
                    GameObject g = GameObject.Find("Resident #" + r.ResidentId);
                    if (g == null || r.AgeBand == Colony.Core.Needs.AgeBand.Child) continue;
                    Bounds fb = new Bounds(g.transform.position, Vector3.zero);
                    foreach (Renderer x in g.GetComponentsInChildren<Renderer>()) fb.Encapsulate(x.bounds);
                    o.Append("resident display scale at far view: ").Append(g.transform.localScale.y.ToString("0.00")).Append(" (adult height ").Append((fb.max.y - g.transform.position.y).ToString("0.00")).Append(" m)\n");
                    break;
                }
            }
            o.Append(world.SizeStats());
            if (world.Trees != null) o.Append("trees available ").Append(world.Trees.Available).Append(", variants ").Append(world.Trees.VariantCount).Append('\n').Append(world.Trees.VariantInfo());
            int ro;
            o.Append(world.RoadUnderBuildingReport(out ro)).Append('\n');
            VisualConfig.DirtRing dr = VisualConfig.Load().dirtRing;
            o.Append("road (painted) width ").Append(dr.roadWidth.ToString("0.0")).Append(" m + 1.3 m soft edge each side; plaza (painted, irregular) diameter about ").Append((dr.plazaRadius * 2.5f).ToString("0.0")).Append(" m; dirt ring radius house ").Append(dr.houseRadius.ToString("0.0")).Append(" m / other ").Append(dr.otherRadius.ToString("0.0")).Append(" m; field side ").Append(((world.World.CellSizeM - 8f) * world.DisplayScale).ToString("0.0")).Append(" m\n");
            foreach (string m in new[] { "Prop_WoodenFence_Single", "Prop_Crate", "Prop_Wagon", "Prop_Brick1", "Prop_Chimney" })
            {
                MegaKit.Assembly a = new MegaKit.Assembly();
                if (!a.Add(m, Vector3.zero, 0f)) { o.Append(m).Append(": missing\n"); continue; }
                MegaKit.Built pb = a.Build("measure " + m);
                Bounds b = new Bounds(); bool any = false;
                foreach (System.Collections.Generic.KeyValuePair<string, Mesh> part in pb.Parts) { if (!any) { b = part.Value.bounds; any = true; } else b.Encapsulate(part.Value.bounds); }
                o.Append(m).Append(": ").Append(b.size.x.ToString("0.00")).Append(" x ").Append(b.size.z.ToString("0.00")).Append(" m, height ").Append(b.size.y.ToString("0.00")).Append(" m\n");
            }
            if (cam != null)
            {
                o.Append("camera: min height ").Append(cam.MinHeight.ToString("0")).Append(" m, max ").Append(cam.MaxHeight.ToString("0")).Append(" m\n");
                o.Append("view far: height ").Append(world.FarViewHeight().ToString("0.0")).Append(" m, pitch ").Append(cam.PitchAt(world.FarViewHeight()).ToString("0.0")).Append(" deg\n");
                o.Append("view near: height ").Append(world.NearViewHeight().ToString("0.0")).Append(" m, pitch ").Append(cam.PitchAt(world.NearViewHeight()).ToString("0.0")).Append(" deg\n");
            }
            o.Append("props placed ").Append(world.PropCount).Append(", core trees ").Append(world.TreeCount).Append(", decorative trees ").Append(world.DecorTreeCount).Append(", small plants ").Append(world.TuftCount).Append(", market stalls ").Append(world.StallCount).Append(", docks ").Append(world.DockCount).Append(", ground detail shader ").Append(world.GroundDetailOn).Append('\n');
            File.WriteAllText(Path.Combine(_dir, _tag + "-measure-" + res + ".txt"), o.ToString());
        }

        /// <summary>民居门洞高度：在第一座民居的门所在的墙段，从外面水平射向屋内，逐 2 cm 抬高；能穿过外墙的最高高度就是门洞顶。</summary>
        private static string DoorHeight()
        {
            GameObject g = GameObject.Find("House (household 1)");
            if (g == null) return "house not found";
            System.Collections.Generic.List<MeshCollider> temp = new System.Collections.Generic.List<MeshCollider>();
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.name.StartsWith("Outline") || mf.sharedMesh == null) continue;
                MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                temp.Add(mc);
            }
            Physics.SyncTransforms();
            // 模板 house = 3 × 4 模块：门在 +x 长边（本地 x = 3），z = -1 那一格
            float top = 0f;
            for (float y = 0.05f; y < 3.2f; y += 0.02f)
            {
                Vector3 from = g.transform.TransformPoint(new Vector3(8f, y, -1f));
                Vector3 to = g.transform.TransformPoint(new Vector3(-8f, y, -1f));
                RaycastHit[] hits = Physics.RaycastAll(from, (to - from).normalized, 16f);
                float nearest = float.MaxValue;
                foreach (RaycastHit h in hits)
                {
                    MeshCollider mc = h.collider as MeshCollider;
                    if (mc == null || !temp.Contains(mc)) continue;
                    nearest = Mathf.Min(nearest, h.distance);
                }
                // 外墙在本地 x = 3（距起点 5 m）；穿过门洞时最近的命中在屋里更远处
                if (nearest > 5.6f) top = y; else if (top > 0f) break;
            }
            foreach (MeshCollider mc in temp) Destroy(mc);
            return top > 0f ? top.ToString("0.00") + " m" : "not found (ray never passed the wall)";
        }
    }
}
