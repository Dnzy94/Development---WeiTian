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
