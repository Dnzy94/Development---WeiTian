using System.Collections.Generic;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Tests
{
    /// <summary>健康测试的数据来源：只读 tests/Fixtures/health_v0（冻结的健康参数）。不读取 content/。</summary>
    internal static class HealthFixture
    {
        public static string Path
        {
            get { return RepoPaths.Combine("tests", "Fixtures", "health_v0", "health.json"); }
        }

        public static HealthParams Params()
        {
            return HealthParamFile.Read(Path);
        }

        /// <summary>所有风险置零、供给全部满足：没有任何暴露条件的参数。</summary>
        public static HealthParams NoRisk()
        {
            HealthParams p = Params();
            p.IntestinalBaseRisk10k = 0;
            p.IntestinalUnsafeWaterRisk10k = 0;
            p.IntestinalFloodRisk10k = 0;
            p.CrowdRisk10kPerExtra = 0;
            p.RespiratoryBaseRisk10k = 0;
            p.ColdRisk10kPer01C = 0;
            p.WetRisk10kPerCell = 0;
            p.WetRisk10kCap = 0;
            p.NutritionRisk10kAtFullDeficit = 0;
            p.WoundRisk10kWorker = 0;
            p.WoundRisk10kOther = 0;
            p.FoodSupplyPermille = 1000;
            p.SafeWaterPermille = 1000;
            p.FuelSupplyPermille = 1000;
            return p;
        }

        /// <summary>供给不足的世界：食物、安全水、燃料都不够，疾病会大量出现。</summary>
        public static HealthParams Harsh()
        {
            HealthParams p = Params();
            p.FoodSupplyPermille = 600;
            p.SafeWaterPermille = 500;
            p.FuelSupplyPermille = 0;
            return p;
        }

        public static Simulation Build(ulong seed, int ticksPerDay, HealthParams health)
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem healthSystem = new HealthSystem(health, climate, water, pop, needs);
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(land);
            systems.Add(pop);
            systems.Add(needs);
            systems.Add(healthSystem);
            return new Simulation(config, seed, systems, new CommandRegistry());
        }

        public static HealthOracleView Oracle(Simulation sim)
        {
            return sim.Oracle.Get<HealthOracleView>();
        }

        public static HealthPlayerView Player(Simulation sim)
        {
            return sim.Player.Get<HealthPlayerView>();
        }

        /// <summary>疾病与健康的全部可观察状态拼成数组，用于逐字段对照。</summary>
        public static long[] Flatten(Simulation sim)
        {
            HealthOracleView h = Oracle(sim);
            PopulationOracleView p = PopulationFixture.Oracle(sim);
            List<long> values = new List<long>();
            values.Add(h.ProcessedDays);
            values.Add(h.SickCount);
            values.Add(h.IncapacitatedCount);
            for (int d = 0; d < HealthParams.DiseaseCount; d++) values.Add(h.CountWith(d));
            for (int id = 1; id <= p.PersonCount; id++)
            {
                values.Add(p.Health(id));
                values.Add(p.Stamina(id));
                for (int d = 0; d < HealthParams.DiseaseCount; d++) values.Add(h.Severity(id, d));
            }
            for (int hh = 1; hh <= p.HouseholdCount; hh++)
            {
                values.Add(h.HouseholdSick(hh));
                values.Add(h.HouseholdIncapacitatedWorkers(hh));
                values.Add(h.EffectiveLoadPermille(hh));
                values.Add(h.NeedPressurePermille(hh));
                values.Add(h.EffectiveFood(hh));
                values.Add(h.EffectiveWater(hh));
            }
            return values.ToArray();
        }

        public static byte[] SerializeModel(HealthModel model)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true))
                {
                    model.Serialize(new BinarySerializer(w));
                }
                return ms.ToArray();
            }
        }

        public static void DeserializeModel(HealthModel model, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms))
            {
                model.Serialize(new BinarySerializer(r));
            }
        }
    }

    /// <summary>不经过 Simulation 的模型装配：人口、需求、健康三个模型，逐日手动推进，环境由测试给定。</summary>
    internal sealed class HealthRig
    {
        public PopulationModel Pop;
        public NeedsModel Needs;
        public HealthModel Health;
        public ulong Seed;
        public int Day;

        public static HealthRig Create(ulong seed, HealthParams health)
        {
            return Create(seed, PopulationFixture.Params(), health);
        }

        public static HealthRig Create(ulong seed, PopulationParams population, HealthParams health)
        {
            HealthRig rig = new HealthRig();
            rig.Seed = seed;
            rig.Pop = new PopulationModel(seed, population);
            rig.Needs = new NeedsModel(NeedsFixture.Params(), rig.Pop);
            rig.Health = new HealthModel(seed, health, rig.Pop, rig.Needs);
            return rig;
        }

        /// <summary>推进一天：人口、需求、健康按系统顺序依次结算。</summary>
        public void Step(HealthDayEnv env)
        {
            Day++;
            Pop.StepDay();
            Needs.StepDay(Day, env.Temperature01C);
            Health.StepDay(360 + Day - 1, Day, env);
        }

        public static readonly HealthDayEnv Calm = new HealthDayEnv(200, 0, 0, 0);
    }
}
