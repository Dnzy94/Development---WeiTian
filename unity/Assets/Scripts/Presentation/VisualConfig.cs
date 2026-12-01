using System;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// U8 视觉配置（只属于表现层，Provisional / Not User Frozen）。从 Resources/WeitianVisual.json 读取；缺文件或缺字段时用这里的默认值。
    /// 不进 Core、不进存档、不影响 StateHash。颜色是 [r, g, b]（0–1）。
    /// </summary>
    [Serializable]
    public sealed class VisualConfig
    {
        [Serializable]
        public sealed class SeasonPalette
        {
            public float[] floodplain, terrace, forestGround, hills, bank, water, waterDeep;
            public float[] treeNear, treeFar, treeCore;
            public float[] sun; public float sunIntensity;
            public float[] ambientSky, ambientEquator, ambientGround;
            public float[] fog;
            /// <summary>屋顶、空地、田地向雪色混合的比例（0 = 不混合）。</summary>
            public float snow;
            /// <summary>012 装饰树种（阔叶两种色调、针叶、灌木、枯树）与地图外远景林冠两种色调。</summary>
            public float[] broadleafA, broadleafB, conifer, shrub, deadwood, canopyA, canopyB;
            /// <summary>012 田块：生长、成熟、空闲（Core 的三种阶段），按季节配色。</summary>
            public float[] fieldGrowing, fieldRipe, fieldIdle;
        }

        /// <summary>012 分级细节：装饰树与 Core 树按区块（chunkCells × chunkCells 格）合并；区块离相机超过 nearDistance 米用低细节网格。</summary>
        [Serializable]
        public sealed class Lod
        {
            public int chunkCells = 8;
            public float nearDistance = 150f;   // 016：430 → 150（细节物件在「拉远」视角下太小，不画；树木由 TreeSystem 另管）
            /// <summary>true：近处的树用低细节网格投射阴影（看不出差别，阴影开销小很多）。</summary>
            public bool lowDetailShadows = true;
        }

        /// <summary>
        /// 012 阴影：级联数；阴影距离 = 相机高度 × distancePerHeight（夹在 min 与 max 之间）。
        /// 相机高于 offAboveHeight 时关闭实时阴影，改用烘进地面贴图的阴影（实测：1920×1080 下实时阴影固定开销约 0.5 ms / 帧，与阴影内物体多少关系不大）。
        /// </summary>
        [Serializable]
        public sealed class Shadows
        {
            public int cascades = 2;
            public float distancePerHeight = 1.6f;
            public float minDistance = 60f;
            public float maxDistance = 450f;
            public float offAboveHeight = 200f;
            /// <summary>实时阴影关闭时，烘进地面贴图的树与建筑阴影的深浅（0 = 不画）。</summary>
            public float bakedStrength = 0.5f;
            /// <summary>烘焙阴影的大小（相对树冠半径）与沿太阳方向的拉长。</summary>
            public float bakedRadius = 1.3f, bakedStretch = 1.7f;
        }

        /// <summary>012 地图边缘：地图外的远景林冠（一块起伏的网格），越远越稀、由雾吞没。只显示，相机范围不变。</summary>
        [Serializable]
        public sealed class Edge
        {
            public float extentMeters = 9000f;
            public float denseMeters = 1400f, denseStep = 25f;
            public float midMeters = 3200f, midStep = 160f;
            public float farStep = 900f;
            /// <summary>林冠从地图边缘外 startCells 格开始升起，到 fullCells 格达到全高。</summary>
            public float startCells = 2f, fullCells = 4.5f;
            public float canopyHeight = 12f, bumpHeight = 6f;
            public float hillHeight = 60f, hillScale = 900f;
        }

        /// <summary>014 模型建筑（Quaternius MegaKit，CC0）。enabled = false 回退到 012 的方块建筑。屋顶色只有三种（橘红、褐、蓝灰），份额由（种子，家户）确定。</summary>
        [Serializable]
        public sealed class Models
        {
            public bool enabled = true;
            public float[] roofBrown = { 0.62f, 0.52f, 0.44f };
            public float[] roofGrey = { 0.55f, 0.62f, 0.78f };
            public float roofBrownShare = 0.25f, roofGreyShare = 0.15f;
        }

        /// <summary>014 细节物件：概率与间距。木箱、板车、石块、栅栏；离路至少 roadClearance 米。</summary>
        [Serializable]
        public sealed class Props
        {
            public float fenceChance = 0.9f, crateChance = 0.9f, wagonChance = 0.75f, stoneChance = 0.8f;
            public float roadClearance = 3.5f;
        }

        /// <summary>014 踩出的泥土圈（画进地面贴图）：半径（米）与强度。</summary>
        [Serializable]
        public sealed class DirtRing
        {
            public float houseRadius = 7.5f, otherRadius = 9f, strength = 0.85f;
            /// <summary>015：中心空地半径（米）、画进地面的道路宽度（米）。</summary>
            public float plazaRadius = 6.5f, roadWidth = 3.5f;
        }

        /// <summary>012 炊烟：秋冬、聚落燃料档位不为空时，所有房屋一致冒烟（聚落级事实）；数量有上限。</summary>
        [Serializable]
        public sealed class Smoke
        {
            public int maxChimneys = 48;
            public int puffsPerChimney = 7;
            public float rise = 10f, size = 0.6f, period = 8f, drift = 5f;   // 015：1.25 → 0.6 m（近景里与 1.8 m 的居民相比太大）
            public float opacity = 0.55f;   // 016：柔和烟片的不透明度
            public float[] color = { 0.76f, 0.75f, 0.74f };
        }

        /// <summary>012 暖色光晕：秋冬、聚落燃料档位不为空时，房屋周围地面整体略偏暖（聚落级事实）；燃料为 0 时消失。</summary>
        [Serializable]
        public sealed class Glow
        {
            public float radiusMeters = 34f;
            public float strength = 0.14f;
            public float[] color = { 1.0f, 0.66f, 0.30f };
        }

        /// <summary>016 阶段 4 冬季屋顶：露出瓦色的屋檐 / 屋脊占屋顶高度的比例（雪只盖中间朝上的坡面）。</summary>
        [Serializable]
        public sealed class RoofSnow
        {
            public float eave = 0.16f, ridge = 0.09f;
        }

        /// <summary>
        /// 016 阶段 4 暖光（与 012 的暖窗同一个条件：秋冬、燃料档位不为空）：每扇窗外一团柔和的加色光晕（面向相机，远景放大到最少 minPixels 像素那么大，
        /// 所以拉远也看得见），中心空地一堆篝火（火苗 + 光晕 + 地面暖色）。冬季另把环境光略压冷（coldAmbient），形成冷暖对比。
        /// </summary>
        [Serializable]
        public sealed class WarmLight
        {
            public float windowGlowMeters = 1.6f;
            public float windowGlowOpacity = 0.75f;
            public float minPixels = 7f;
            public float fireGlowMeters = 4.5f;
            public float fireGroundRadius = 9f;
            public float fireGroundStrength = 1.0f;
            public float coldAmbient = 0.12f;
            public float[] color = { 1.0f, 0.70f, 0.32f };
        }

        /// <summary>
        /// 016 阶段 4 地图边缘：地图外再种一圈低细节的树冠（与 D 方案远景同样的圆冠 / 圆锥，不投影、不可点选），
        /// 从装饰林外沿往外 bandMeters 米，密度从 startPer100m2 渐降到 endPer100m2，接上 012 的远景林冠网格，再由雾吞没。
        /// </summary>
        [Serializable]
        public sealed class EdgeTrees
        {
            public bool enabled = true;
            public float bandMeters = 360f;
            public float startPer100m2 = 1.1f, endPer100m2 = 0.25f;
            public float coniferShare = 0.55f;
        }

        [Serializable]
        public sealed class Forest
        {
            /// <summary>聚落中心这么多格以内不放装饰树。</summary>
            public float clearRadiusCells = 2.5f;
            /// <summary>从 clearRadius 到这么多格，密度从 0 线性升到 maxPerCell。</summary>
            public float fullDensityAtCells = 7f;
            public int maxPerCell = 60;   // 015：24 → 60（树冠缩到 5–9 m 后加密）
            /// <summary>建筑、田地、道路所在格的邻格密度系数（让聚落边缘稀疏）。</summary>
            public float nearSettlementFactor = 0.35f;
            /// <summary>地图外围一圈装饰森林的宽度（格）与每格棵数。</summary>
            public int skirtCells = 5;   // 012：6 → 5（更外面由远景林冠接上）
            public int skirtPerCell = 55;
        }

        [Serializable]
        public sealed class Ui
        {
            /// <summary>正文字体（操作系统字体名，按顺序取第一个存在的，后面的作为缺字回退；含中文字体，010 换中文界面时不用改代码）。
            /// 换字体只改 WeitianVisual.json 的这一行，不改代码。不下载、不打包任何字体文件。</summary>
            public string[] fontNames = { "Segoe UI", "Microsoft YaHei UI", "Microsoft YaHei", "SimSun", "Arial" };
            /// <summary>标题字体（衬线体，用于横幅日期、面板标题）。</summary>
            public string[] titleFontNames = { "Georgia", "Palatino Linotype", "Times New Roman", "SimSun", "Microsoft YaHei" };
            public float[] panel = { 0.16f, 0.12f, 0.09f, 0.93f };
            public float[] panelBorder = { 0.58f, 0.46f, 0.26f, 1f };
            public float[] card = { 0.20f, 0.15f, 0.11f, 0.92f };
            public float[] bar = { 0.13f, 0.10f, 0.08f, 0.94f };
            public float[] button = { 0.27f, 0.21f, 0.15f, 1f };
            public float[] buttonHover = { 0.36f, 0.28f, 0.19f, 1f };
            public float[] buttonOn = { 0.62f, 0.48f, 0.22f, 1f };
            public float[] text = { 0.94f, 0.90f, 0.82f, 1f };
            public float[] textDim = { 0.76f, 0.71f, 0.62f, 1f };
            public float[] accent = { 0.95f, 0.80f, 0.40f, 1f };
            public float[] warning = { 0.93f, 0.62f, 0.28f, 1f };
            public float[] critical = { 0.86f, 0.30f, 0.24f, 1f };
            public float[] banner = { 0.46f, 0.18f, 0.14f, 0.96f };
            public float[] buttonOnText = { 0.14f, 0.10f, 0.06f, 1f };
            public float[] pending = { 0.36f, 0.44f, 0.52f, 1f };
            public float[] pendingText = { 0.66f, 0.80f, 0.92f, 1f };
            public float[] tip = { 0.09f, 0.07f, 0.05f, 0.97f };
        }

        /// <summary>
        /// 015 显示格距（Provisional）：Core 的一格在画面上画多少米。Core 的格子坐标、格子大小（content 里的 cell_size_m）都不变；
        /// 渲染、相机、点选、居民、截图、自检全部经过 WorldRenderer 的同一个换算（CellCenter / CellAt / DisplayScale）。
        /// 建筑、居民、树等物体的尺寸仍以米为单位，不随格距缩放；随格距缩放的只有"格内的相对位置"（槽位、散布、田块、中心空地）。
        /// </summary>
        [Serializable]
        public sealed class Display
        {
            public float metersPerCell = 50f;
            /// <summary>「拉远」视角：聚落（建筑包围盒）占画面宽度的比例。</summary>
            public float farSettlementFraction = 0.37f;
            /// <summary>「拉近」视角的相机高度（米，物体尺寸不随格距变，所以是固定值）。</summary>
            public float nearHeight = 17f;
            /// <summary>相机俯角：高处 pitchFar（012 起的 53.13°），低处渐变到 pitchNear；在 pitchLowHeight 以下全为 pitchNear，pitchHighHeight 以上全为 pitchFar。</summary>
            public float pitchFar = 53.13f, pitchNear = 45f, pitchLowHeight = 12f, pitchHighHeight = 70f;
            /// <summary>相机最高高度 = max(maxHeightMin, maxHeightAt50 × 格距 / 50)。</summary>
            public float maxHeightAt50 = 1100f, maxHeightMin = 250f;
        }

        public string note = "Provisional / Not User Frozen";
        public Display display = new Display();
        public SeasonPalette spring, summer, autumn, winter;
        public Forest forest = new Forest();
        public Ui ui = new Ui();
        public Lod lod = new Lod();
        public Shadows shadows = new Shadows();
        public Edge edge = new Edge();
        public Smoke smoke = new Smoke();
        public Models models = new Models();
        public Props props = new Props();
        public DirtRing dirtRing = new DirtRing();
        public Glow glow = new Glow();
        public RoofSnow roofSnow = new RoofSnow();
        public WarmLight warmLight = new WarmLight();
        public EdgeTrees edgeTrees = new EdgeTrees();

        /// <summary>015 地面近景细节（Provisional）：细节贴图平铺尺寸（米）、强度、淡出距离（米）；路边草丛的出现概率。</summary>
        [Serializable]
        public sealed class GroundDetail
        {
            public float tileMeters = 6f, strength = 0.5f, fadeNear = 50f, fadeFar = 150f;
            /// <summary>016 Poly Haven 纹理：平铺尺寸（米）、强度、平均色（sRGB，用来只取纹理的起伏、不改季节底色）。</summary>
            public float grassMeters = 3.5f, dirtMeters = 7f, pathMeters = 3.5f, macroMeters = 45f;
            public float grassStrength = 0.6f, dirtStrength = 0.7f, pathStrength = 0.7f, macroStrength = 0.35f;
            public float[] grassAvg = { 0.592f, 0.515f, 0.35f }, dirtAvg = { 0.484f, 0.369f, 0.254f }, pathAvg = { 0.554f, 0.505f, 0.388f };
            public float tuftChance = 0.45f;
        }

        public GroundDetail groundDetail = new GroundDetail();

        /// <summary>
        /// 016 树（Quaternius Stylized Nature MegaKit，Provisional）：阔叶 / 针叶树高 heightMin–heightMax 米（民居屋脊 7.9 m 的约 1.5–2 倍），
        /// 冠径不超过 maxCrown 米；离相机 nearMeters 米以内的区块画真模型（实例化），更远的画烘焙面片；区块边长 chunkMeters 米；
        /// Core 可伐的树颜色另乘 coreTint（略浅偏暖，与装饰树区分）。
        /// </summary>
        [Serializable]
        public sealed class Trees
        {
            public float heightMin = 12f, heightMax = 16f, maxCrown = 9f;
            public float nearMeters = 40f, chunkMeters = 32f;
            public float plantMeters = 28f;
            /// <summary>016 树的外观比选：A = 015 团块树，B = 016 原样，C = 调整版，D = 混合版（见 TreeSystem.Style）；C / D 的树冠水平放大倍数。</summary>
            public string style = "D";   // 016：Danny 选定 D（混合版）
            public float crownScale = 1.4f;   // 016：草丛、花丛、蕨类、石块只在这个距离内画（不投影）
            public float[] coreTint = { 1.08f, 1.10f, 0.92f };
        }

        public Trees trees = new Trees();

        /// <summary>016 田块（Provisional）：田埂宽（米，只在不挨着别的田格的一边留）、垄距（米）、土色。</summary>
        [Serializable]
        public sealed class Fields
        {
            public float edgeMeters = 1.0f, rowMeters = 0.9f;
            public float[] soil = { 0.40f, 0.30f, 0.20f };
        }

        public Fields fields = new Fields();
        /// <summary>012 不同建筑类型的屋顶色（远景区分）：仓库、作坊、田屋、林场。</summary>
        public float[] roofStorage = { 0.34f, 0.37f, 0.42f };
        public float[] roofWorkshop = { 0.47f, 0.19f, 0.13f };
        public float[] roofFarm = { 0.74f, 0.60f, 0.30f };
        public float[] roofForestry = { 0.36f, 0.27f, 0.19f };
        public float[] roofTile = { 0.62f, 0.26f, 0.15f };
        public float[] roofThatch = { 0.66f, 0.52f, 0.26f };
        public float[] wall = { 0.70f, 0.62f, 0.48f };
        public float[] dirt = { 0.56f, 0.46f, 0.32f };
        public float[] snowColor = { 0.90f, 0.92f, 0.95f };
        public float[] windowLit = { 1.0f, 0.72f, 0.32f };
        public float[] windowDark = { 0.16f, 0.14f, 0.12f };
        public float fogStartPerHeight = 1.8f, fogStartBase = 450f, fogEndPerHeight = 5.5f, fogEndBase = 1600f;
        public float shadowStrength = 0.55f, shadowDistance = 450f;
        public float groundNoise = 0.07f;

        private static VisualConfig _loaded;

        /// <summary>全部默认值（编辑器用它生成可编辑的 WeitianVisual.json）。</summary>
        public static VisualConfig Defaults() { VisualConfig c = new VisualConfig(); c.FillDefaults(); return c; }

        public static VisualConfig Load()
        {
            if (_loaded != null) return _loaded;
            VisualConfig c = null;
            TextAsset t = Resources.Load<TextAsset>("WeitianVisual");
            if (t != null) { try { c = JsonUtility.FromJson<VisualConfig>(t.text); } catch (Exception e) { Debug.LogWarning("WeitianVisual.json: " + e.Message); } }
            if (c == null) c = new VisualConfig();
            c.FillDefaults();
            if (c.display == null) c.display = new Display();
            // 015：测试用覆盖（同一个构建里比较几个显示格距）：-weitianMetersPerCell <米>
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                float v;
                if (args[i] == "-weitianMetersPerCell" && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && v >= 4f && v <= 200f)
                    c.display.metersPerCell = v;
            }
            _loaded = c;
            return c;
        }

        public SeasonPalette For(Colony.Core.Kernel.Season s)
        {
            switch (s)
            {
                case Colony.Core.Kernel.Season.Spring: return spring;
                case Colony.Core.Kernel.Season.Summer: return summer;
                case Colony.Core.Kernel.Season.Autumn: return autumn;
                default: return winter;
            }
        }

        private void FillDefaults()
        {
            if (spring == null || spring.terrace == null) spring = Palette(new[] { 0.52f, 0.62f, 0.36f }, new[] { 0.45f, 0.58f, 0.32f }, new[] { 0.30f, 0.42f, 0.24f }, new[] { 0.50f, 0.50f, 0.40f },
                new[] { 0.30f, 0.46f, 0.24f }, new[] { 0.22f, 0.36f, 0.20f }, new[] { 0.34f, 0.50f, 0.26f }, new[] { 1.0f, 0.95f, 0.86f }, 0.95f, new[] { 0.66f, 0.74f, 0.76f }, 0f);
            if (summer == null || summer.terrace == null) summer = Palette(new[] { 0.46f, 0.56f, 0.30f }, new[] { 0.40f, 0.52f, 0.27f }, new[] { 0.25f, 0.37f, 0.20f }, new[] { 0.47f, 0.47f, 0.37f },
                new[] { 0.24f, 0.38f, 0.19f }, new[] { 0.17f, 0.29f, 0.16f }, new[] { 0.27f, 0.42f, 0.21f }, new[] { 1.0f, 0.94f, 0.82f }, 1.0f, new[] { 0.64f, 0.72f, 0.72f }, 0f);
            if (autumn == null || autumn.terrace == null) autumn = Palette(new[] { 0.58f, 0.56f, 0.32f }, new[] { 0.55f, 0.52f, 0.30f }, new[] { 0.38f, 0.36f, 0.20f }, new[] { 0.52f, 0.46f, 0.36f },
                new[] { 0.50f, 0.40f, 0.18f }, new[] { 0.30f, 0.30f, 0.16f }, new[] { 0.62f, 0.42f, 0.18f }, new[] { 1.0f, 0.86f, 0.68f }, 0.92f, new[] { 0.72f, 0.71f, 0.66f }, 0f);
            if (winter == null || winter.terrace == null) winter = Palette(new[] { 0.84f, 0.86f, 0.88f }, new[] { 0.82f, 0.85f, 0.88f }, new[] { 0.66f, 0.70f, 0.72f }, new[] { 0.74f, 0.76f, 0.78f },
                new[] { 0.24f, 0.32f, 0.28f }, new[] { 0.16f, 0.24f, 0.22f }, new[] { 0.36f, 0.42f, 0.40f }, new[] { 0.84f, 0.90f, 1.0f }, 0.80f, new[] { 0.76f, 0.81f, 0.87f }, 0.7f);
            // 012 新字段（旧的 json 里没有时补默认值）
            Species(spring, new[] { 0.30f, 0.46f, 0.24f }, new[] { 0.38f, 0.52f, 0.24f }, new[] { 0.17f, 0.31f, 0.20f }, new[] { 0.36f, 0.48f, 0.25f }, new[] { 0.42f, 0.37f, 0.31f },
                new[] { 0.25f, 0.40f, 0.21f }, new[] { 0.18f, 0.32f, 0.20f }, new[] { 0.52f, 0.66f, 0.30f }, new[] { 0.76f, 0.66f, 0.32f }, new[] { 0.42f, 0.31f, 0.21f });
            Species(summer, new[] { 0.24f, 0.38f, 0.19f }, new[] { 0.30f, 0.44f, 0.20f }, new[] { 0.14f, 0.26f, 0.17f }, new[] { 0.30f, 0.42f, 0.21f }, new[] { 0.40f, 0.35f, 0.29f },
                new[] { 0.20f, 0.33f, 0.18f }, new[] { 0.15f, 0.28f, 0.17f }, new[] { 0.40f, 0.55f, 0.21f }, new[] { 0.80f, 0.66f, 0.28f }, new[] { 0.52f, 0.42f, 0.28f });
            Species(autumn, new[] { 0.62f, 0.36f, 0.14f }, new[] { 0.70f, 0.55f, 0.18f }, new[] { 0.17f, 0.28f, 0.18f }, new[] { 0.52f, 0.34f, 0.17f }, new[] { 0.42f, 0.36f, 0.30f },
                new[] { 0.40f, 0.33f, 0.17f }, new[] { 0.19f, 0.29f, 0.18f }, new[] { 0.56f, 0.58f, 0.26f }, new[] { 0.82f, 0.62f, 0.24f }, new[] { 0.62f, 0.54f, 0.36f });
            Species(winter, new[] { 0.25f, 0.29f, 0.26f }, new[] { 0.30f, 0.30f, 0.27f }, new[] { 0.13f, 0.23f, 0.20f }, new[] { 0.36f, 0.34f, 0.31f }, new[] { 0.40f, 0.38f, 0.36f },
                new[] { 0.21f, 0.26f, 0.24f }, new[] { 0.15f, 0.24f, 0.21f }, new[] { 0.46f, 0.52f, 0.36f }, new[] { 0.76f, 0.66f, 0.40f }, new[] { 0.86f, 0.88f, 0.90f });
        }

        private static bool Missing(float[] v) { return v == null || v.Length < 3; }

        private static void Species(SeasonPalette p, float[] bA, float[] bB, float[] con, float[] shrub, float[] dead, float[] cA, float[] cB, float[] fg, float[] fr, float[] fi)
        {
            if (Missing(p.broadleafA)) p.broadleafA = bA;
            if (Missing(p.broadleafB)) p.broadleafB = bB;
            if (Missing(p.conifer)) p.conifer = con;
            if (Missing(p.shrub)) p.shrub = shrub;
            if (Missing(p.deadwood)) p.deadwood = dead;
            if (Missing(p.canopyA)) p.canopyA = cA;
            if (Missing(p.canopyB)) p.canopyB = cB;
            if (Missing(p.fieldGrowing)) p.fieldGrowing = fg;
            if (Missing(p.fieldRipe)) p.fieldRipe = fr;
            if (Missing(p.fieldIdle)) p.fieldIdle = fi;
        }

        private static SeasonPalette Palette(float[] flood, float[] terrace, float[] forestGround, float[] hills, float[] treeNear, float[] treeFar, float[] treeCore,
            float[] sun, float sunIntensity, float[] fog, float snow)
        {
            SeasonPalette p = new SeasonPalette();
            p.floodplain = flood; p.terrace = terrace; p.forestGround = forestGround; p.hills = hills;
            p.bank = new[] { 0.55f, 0.52f, 0.38f };
            p.water = snow > 0 ? new[] { 0.46f, 0.60f, 0.70f } : new[] { 0.22f, 0.46f, 0.56f };
            p.waterDeep = snow > 0 ? new[] { 0.36f, 0.52f, 0.66f } : new[] { 0.16f, 0.38f, 0.52f };
            p.treeNear = treeNear; p.treeFar = treeFar; p.treeCore = treeCore;
            p.sun = sun; p.sunIntensity = sunIntensity;
            p.ambientSky = snow > 0 ? new[] { 0.58f, 0.64f, 0.74f } : new[] { 0.50f, 0.56f, 0.62f };
            p.ambientEquator = snow > 0 ? new[] { 0.50f, 0.54f, 0.60f } : new[] { 0.42f, 0.45f, 0.40f };
            p.ambientGround = snow > 0 ? new[] { 0.40f, 0.42f, 0.46f } : new[] { 0.25f, 0.23f, 0.20f };
            p.fog = fog; p.snow = snow;
            return p;
        }

        public static Color C(float[] v) { return v == null || v.Length < 3 ? Color.magenta : new Color(v[0], v[1], v[2], v.Length > 3 ? v[3] : 1f); }
    }
}
