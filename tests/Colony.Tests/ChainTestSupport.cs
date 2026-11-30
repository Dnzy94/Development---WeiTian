using System.Collections.Generic;
using System.IO;
using System.Text;
using Colony.Core.Kernel;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Tests
{
    /// <summary>某一个已处理的游戏日结束时，气候 + 水 + 土地整条链的可观察状态（全部来自 Oracle 视图）。</summary>
    internal struct DayState
    {
        public int Day;
        public int Temperature;
        public int Rain;
        public int Stage;
        public int Extent;
        public int Wet;
        public int MaxWet;
        public int SettlementCount;
        public long Discharge;
        public long Snow;
        public long Soil;
        public long Quick;
        public long Base;
        public long Melt;
        public long Et;
        public long ExtentDepth;
        public long MonthRain;
        public long MonthEt;
        public ulong WetHash;
        public ulong LandDigest;

        /// <summary>两个状态相同则返回 null，否则返回第一个不同的字段名与两边的值。</summary>
        public static string Diff(DayState a, DayState b)
        {
            if (a.Day != b.Day) return "Day " + a.Day + " vs " + b.Day;
            if (a.Temperature != b.Temperature) return "Temperature " + a.Temperature + " vs " + b.Temperature;
            if (a.Rain != b.Rain) return "Rain " + a.Rain + " vs " + b.Rain;
            if (a.Stage != b.Stage) return "Stage " + a.Stage + " vs " + b.Stage;
            if (a.Discharge != b.Discharge) return "Discharge " + a.Discharge + " vs " + b.Discharge;
            if (a.Snow != b.Snow) return "Snow " + a.Snow + " vs " + b.Snow;
            if (a.Soil != b.Soil) return "Soil " + a.Soil + " vs " + b.Soil;
            if (a.Quick != b.Quick) return "Quick " + a.Quick + " vs " + b.Quick;
            if (a.Base != b.Base) return "Base " + a.Base + " vs " + b.Base;
            if (a.Melt != b.Melt) return "Melt " + a.Melt + " vs " + b.Melt;
            if (a.Et != b.Et) return "Et " + a.Et + " vs " + b.Et;
            if (a.Extent != b.Extent) return "Extent " + a.Extent + " vs " + b.Extent;
            if (a.Wet != b.Wet) return "Wet " + a.Wet + " vs " + b.Wet;
            if (a.MaxWet != b.MaxWet) return "MaxWet " + a.MaxWet + " vs " + b.MaxWet;
            if (a.ExtentDepth != b.ExtentDepth) return "ExtentDepth " + a.ExtentDepth + " vs " + b.ExtentDepth;
            if (a.WetHash != b.WetHash) return "逐格水深（WetHash）不同";
            if (a.SettlementCount != b.SettlementCount) return "SettlementCount " + a.SettlementCount + " vs " + b.SettlementCount;
            if (a.MonthRain != b.MonthRain) return "MonthRain " + a.MonthRain + " vs " + b.MonthRain;
            if (a.MonthEt != b.MonthEt) return "MonthEt " + a.MonthEt + " vs " + b.MonthEt;
            if (a.LandDigest != b.LandDigest) return "土地摘要（LandDigest）不同";
            return null;
        }
    }

    /// <summary>气候、水、土地三个系统按规定顺序装配成的一个 Simulation，加上读取 Oracle 视图的快捷方式。</summary>
    internal sealed class Chain
    {
        public const int Cells = 32 * 32;

        public ulong Seed;
        public int TicksPerDay;
        public Simulation Sim;
        public TerrainData Terrain;

        public static Chain Create(ulong seed, int ticksPerDay, ParamFiles files)
        {
            Chain chain = new Chain();
            chain.Seed = seed;
            chain.TicksPerDay = ticksPerDay;
            chain.Terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), chain.Terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), chain.Terrain, climate, water);
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(land);
            chain.Sim = new Simulation(config, seed, systems, new CommandRegistry());
            return chain;
        }

        public static Chain Create(ulong seed)
        {
            return Create(seed, 4, FixtureData.Params());
        }

        public ClimateOracleView C { get { return Sim.Oracle.Get<ClimateOracleView>(); } }
        public WaterOracleView W { get { return Sim.Oracle.Get<WaterOracleView>(); } }
        public LandOracleView L { get { return Sim.Oracle.Get<LandOracleView>(); } }

        public int ProcessedDay { get { return W.ProcessedThroughGlobalDay; } }

        /// <summary>推进到下一个游戏日被处理完（最多 TicksPerDay 个 tick），返回新的已处理日序号。</summary>
        public int StepToNextDay()
        {
            int target = ProcessedDay + 1;
            for (int i = 0; i < TicksPerDay + 1; i++)
            {
                Sim.Step();
                if (ProcessedDay >= target) return ProcessedDay;
            }
            throw new System.InvalidOperationException("推进了 " + (TicksPerDay + 1) + " 个 tick 仍没有处理新的一天");
        }

        public void StepThroughDay(int globalDay)
        {
            while (ProcessedDay < globalDay) StepToNextDay();
        }

        public DayState Capture()
        {
            return Probe.Capture(Sim);
        }
    }

    internal static class Probe
    {
        public static DayState Capture(Simulation sim)
        {
            ClimateOracleView c = sim.Oracle.Get<ClimateOracleView>();
            WaterOracleView w = sim.Oracle.Get<WaterOracleView>();
            LandOracleView l = sim.Oracle.Get<LandOracleView>();
            int day = w.ProcessedThroughGlobalDay;
            DayWeather weather = c.Weather(day);
            DayState s = new DayState();
            s.Day = day;
            s.Temperature = weather.Temperature01C;
            s.Rain = weather.Rain01mm;
            s.Stage = w.StageMm;
            s.Extent = w.ExtentCells;
            s.Wet = w.WetCells;
            s.MaxWet = w.MaxWetDepthMm;
            s.SettlementCount = l.SettlementCount;
            s.Discharge = w.Discharge01mmPerDay;
            s.Snow = w.SnowSwe01mm;
            s.Soil = w.SoilStore01mm;
            s.Quick = w.QuickStore01mm;
            s.Base = w.BaseStore01mm;
            s.Melt = w.LastMelt01mm;
            s.Et = w.LastEt01mm;
            s.ExtentDepth = w.ExtentDepthSumMm;
            s.MonthRain = l.MonthRain01mm;
            s.MonthEt = l.MonthEt01mm;
            HashSerializer hasher = new HashSerializer();
            for (int cell = 0; cell < Chain.Cells; cell++)
            {
                int depth = w.DepthMm(cell);
                hasher.Serialize(ref depth);
            }
            s.WetHash = hasher.Hash;
            s.LandDigest = l.Digest();
            return s;
        }
    }

    /// <summary>
    /// 影子链：不经过 Simulation，直接用三个模型按「同一天、先气候、再水、最后土地」手工装配。
    /// 用来证明 Simulation 里三个系统的装配与手工链路逐日一致（天气来自同一个全局日，水读当天天气，土地读更新后的水）。
    /// 土地不参与预热年（全局日 0 到 359）。
    /// </summary>
    internal sealed class ShadowChain
    {
        public ClimateModel Climate;
        public WaterModel Water;
        public LandModel Land;
        public int Day = -1;

        public ShadowChain(ulong seed, ParamFiles files)
        {
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            Climate = new ClimateModel(seed, files.ToClimateParams());
            Water = new WaterModel(files.ToWaterParams(), terrain);
            Land = new LandModel(seed, files.ToLandParams(), terrain);
        }

        public void StepDay()
        {
            int g = Day + 1;
            DayWeather weather = Climate.Weather(g);
            Water.StepDay(weather.Temperature01C, weather.Rain01mm);
            if (g >= ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear) Land.StepDay(Water, g, weather.Rain01mm);
            Day = g;
        }

        public void StepThrough(int globalDay)
        {
            while (Day < globalDay) StepDay();
        }

        public DayState Capture()
        {
            DayWeather weather = Climate.Weather(Day);
            DayState s = new DayState();
            s.Day = Day;
            s.Temperature = weather.Temperature01C;
            s.Rain = weather.Rain01mm;
            s.Stage = Water.StageMm;
            s.Extent = Water.ExtentCells;
            s.Wet = Water.WetCells;
            s.MaxWet = Water.MaxWetDepthMm;
            s.SettlementCount = Land.SettlementCount;
            s.Discharge = Water.Discharge01mmPerDay;
            s.Snow = Water.SnowSwe01mm;
            s.Soil = Water.SoilStore01mm;
            s.Quick = Water.QuickStore01mm;
            s.Base = Water.BaseStore01mm;
            s.Melt = Water.LastMelt01mm;
            s.Et = Water.LastEt01mm;
            s.ExtentDepth = Water.ExtentDepthSum;
            s.MonthRain = Land.MonthRain01mm;
            s.MonthEt = Land.MonthEt01mm;
            HashSerializer hasher = new HashSerializer();
            for (int cell = 0; cell < Chain.Cells; cell++)
            {
                int depth = Water.DepthMm(cell);
                hasher.Serialize(ref depth);
            }
            s.WetHash = hasher.Hash;
            s.LandDigest = Land.Digest();
            return s;
        }
    }

    internal static class SaveBytes
    {
        public static byte[] Save(Simulation sim)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                SaveFile.Write(sim, ms);
                return ms.ToArray();
            }
        }

        public static void Load(Simulation sim, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            {
                SaveFile.Read(sim, ms);
            }
        }

        public static string Hex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }
}
