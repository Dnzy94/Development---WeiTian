using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Production;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Tests
{
    /// <summary>农业与生产测试的数据来源：只读 tests/Fixtures/agriculture_v0 与 production_v0（冻结的参数）。不读取 content/。</summary>
    internal static class AgriFixture
    {
        public static string AgriPath { get { return RepoPaths.Combine("tests", "Fixtures", "agriculture_v0", "agriculture.json"); } }
        public static string ProdPath { get { return RepoPaths.Combine("tests", "Fixtures", "production_v0", "production.json"); } }

        public static AgricultureParams Agri() { return AgricultureParamFile.Read(AgriPath); }
        public static ProductionParams Prod() { return ProductionParamFile.Read(ProdPath); }

        /// <summary>气候、水、土地、人口、需求、健康、农业、生产八个系统；命令注册表里登记了生产系统的命令。</summary>
        public static Simulation Build(ulong seed, int ticksPerDay, HealthParams health, AgricultureParams agri, ProductionParams prod)
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem healthSystem = new HealthSystem(health, climate, water, pop, needs);
            AgricultureSystem agriculture = new AgricultureSystem(agri, terrain, climate, water, land, pop, needs, healthSystem);
            ProductionSystem production = new ProductionSystem(prod, agriculture, needs, healthSystem);
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(land);
            systems.Add(pop);
            systems.Add(needs);
            systems.Add(healthSystem);
            systems.Add(agriculture);
            systems.Add(production);
            CommandRegistry registry = new CommandRegistry();
            ProductionSystem.RegisterCommands(registry);
            return new Simulation(config, seed, systems, registry);
        }

        public static Simulation Build(ulong seed, int ticksPerDay)
        {
            return Build(seed, ticksPerDay, HealthFixture.Params(), Agri(), Prod());
        }

        public static AgricultureOracleView AgriOracle(Simulation sim) { return sim.Oracle.Get<AgricultureOracleView>(); }
        public static ProductionOracleView ProdOracle(Simulation sim) { return sim.Oracle.Get<ProductionOracleView>(); }
        public static AgriculturePlayerView AgriPlayer(Simulation sim) { return sim.Player.Get<AgriculturePlayerView>(); }
        public static ProductionPlayerView ProdPlayer(Simulation sim) { return sim.Player.Get<ProductionPlayerView>(); }

        /// <summary>农业与生产的全部可观察真相拼成数组，用于逐字段对照。</summary>
        public static long[] Flatten(Simulation sim)
        {
            AgricultureOracleView a = AgriOracle(sim);
            ProductionOracleView p = ProdOracle(sim);
            List<long> v = new List<long>();
            v.Add(a.ProcessedDays);
            v.Add(a.Harvests);
            v.Add(a.CropsLost);
            v.Add(a.DeficitDays);
            v.Add(a.LastFoodPermille);
            for (int i = 0; i < a.FieldCount; i++)
            {
                v.Add(a.FieldCell(i));
                v.Add(a.FieldOwner(i));
                v.Add(a.FieldStage(i));
                v.Add(a.FieldCrop(i));
                v.Add(a.FieldGrowth(i));
                v.Add(a.FieldRipeDays(i));
                v.Add(a.FieldDroughtDays(i));
                v.Add(a.FieldFloodDays(i));
                v.Add(a.FieldRest(i));
                v.Add(a.FieldLastCrop(i));
                v.Add(a.FieldRepeat(i) ? 1 : 0);
                v.Add(a.FieldLastYield(i));
            }
            for (int k = 0; k < ResourceKind.Count; k++)
            {
                v.Add(a.Stock(k));
                v.Add(a.Produced(k));
                v.Add(a.Consumed(k));
            }
            v.Add(p.ProcessedDays);
            v.Add(p.QueueLength);
            for (int i = 0; i < p.QueueLength; i++)
            {
                v.Add(p.OrderRecipe(i));
                v.Add(p.OrderBatches(i));
                v.Add(p.OrderBlockedDays(i));
            }
            for (int r = 0; r < Recipe.Count; r++) v.Add(p.BatchesDone(r));
            v.Add(p.Cancelled);
            v.Add(p.Rejected);
            v.Add(p.LastFuelPermille);
            return v.ToArray();
        }
    }

    /// <summary>不经过 Simulation 的农业模型装配：合成的田、环境与劳动点，由测试逐日给定。</summary>
    internal sealed class AgriRig
    {
        public AgricultureParams P;
        public AgricultureModel M;
        public ResourceModel R;
        public int[] Fert;
        public int[] Moist;
        public int[] Depth;
        public int Households;

        public static AgriRig Create(int fields, int households, Action<AgricultureParams> tweak)
        {
            AgriRig rig = new AgriRig();
            rig.P = AgriFixture.Agri();
            if (tweak != null) tweak(rig.P);
            int[] cells = new int[fields];
            for (int i = 0; i < fields; i++) cells[i] = 100 + i;
            rig.M = new AgricultureModel(rig.P, cells); // ADR-0045：田归聚落；households 只决定测试里汇入聚落劳动池的人数
            rig.R = new ResourceModel(rig.P.InitialStock);
            rig.Households = households;
            rig.Fert = new int[fields];
            rig.Moist = new int[fields];
            rig.Depth = new int[fields];
            for (int i = 0; i < fields; i++) { rig.Fert[i] = 1000; rig.Moist[i] = 500; }
            return rig;
        }

        /// <summary>ADR-0045：聚落劳动池（长度 = 聚落数 1）= households 个家户各贡献 each 点。</summary>
        public static int[] Labor(int households, int each)
        {
            return new int[] { households * each };
        }

        /// <summary>在年内第 doy 天结算一天（全局日 = 360 + doy，与游戏的日历一致）。</summary>
        public int[] Step(int doy, int temperature01C, int laborEach)
        {
            int[] labor = Labor(Households, laborEach);
            M.StepDay(360 + doy, temperature01C, Fert, Moist, Depth, labor, R);
            return labor;
        }

        public static byte[] Save(AgricultureModel m)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) { m.Serialize(new BinarySerializer(w)); }
                return ms.ToArray();
            }
        }

        public static void Load(AgricultureModel m, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms)) { m.Serialize(new BinarySerializer(r)); }
        }

        public static byte[] Save(ResourceModel m)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) { m.Serialize(new BinarySerializer(w)); }
                return ms.ToArray();
            }
        }

        public static void Load(ResourceModel m, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms)) { m.Serialize(new BinarySerializer(r)); }
        }

        public static byte[] Save(ProductionModel m)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) { m.Serialize(new BinarySerializer(w)); }
                return ms.ToArray();
            }
        }

        public static void Load(ProductionModel m, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms)) { m.Serialize(new BinarySerializer(r)); }
        }

        public static void Poke(byte[] bytes, int offset, long value, int width)
        {
            for (int i = 0; i < width; i++) bytes[offset + i] = (byte)(value >> (8 * i));
        }
    }
}
