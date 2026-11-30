using System.Collections.Generic;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Tests
{
    /// <summary>需求测试的数据来源：只读 tests/Fixtures/needs_v0（冻结的需求参数）与 population_v0。不读取 content/。</summary>
    internal static class NeedsFixture
    {
        public static string Path
        {
            get { return RepoPaths.Combine("tests", "Fixtures", "needs_v0", "needs.json"); }
        }

        public static NeedsParams Params()
        {
            return NeedsParamFile.Read(Path);
        }

        /// <summary>气候、水、土地、人口、需求五个系统（土地与水只是为了和真实链路一致）。</summary>
        public static Simulation Build(ulong seed, int ticksPerDay, PopulationParams population, NeedsParams needs)
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(population);
            NeedsSystem needsSystem = new NeedsSystem(needs, climate, pop);
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(land);
            systems.Add(pop);
            systems.Add(needsSystem);
            return new Simulation(config, seed, systems, new CommandRegistry());
        }

        public static Simulation Build(ulong seed, int ticksPerDay)
        {
            return Build(seed, ticksPerDay, PopulationFixture.Params(), Params());
        }

        public static NeedsOracleView Oracle(Simulation sim)
        {
            return sim.Oracle.Get<NeedsOracleView>();
        }

        public static NeedsPlayerView Player(Simulation sim)
        {
            return sim.Player.Get<NeedsPlayerView>();
        }

        /// <summary>需求系统全部可观察状态拼成数组，用于逐字段对照。</summary>
        public static long[] Flatten(Simulation sim)
        {
            NeedsOracleView n = Oracle(sim);
            PopulationOracleView p = PopulationFixture.Oracle(sim);
            List<long> values = new List<long>();
            values.Add(n.ProcessedDays);
            values.Add(n.Temperature01C);
            values.Add(n.TotalFood);
            values.Add(n.TotalWater);
            values.Add(n.TotalFuel);
            for (int h = 1; h <= p.HouseholdCount; h++)
            {
                values.Add(n.Children(h));
                values.Add(n.Workers(h));
                values.Add(n.Elderly(h));
                values.Add(n.LoadPermille(h));
                values.Add(n.Food(h));
                values.Add(n.Water(h));
                values.Add(n.Fuel(h));
            }
            for (int id = 1; id <= p.PersonCount; id++)
            {
                values.Add(n.BandOf(id));
                values.Add(n.FoodDemandOf(id));
                values.Add(n.WaterDemandOf(id));
            }
            return values.ToArray();
        }

        public static string Diff(long[] a, long[] b)
        {
            if (a.Length != b.Length) return "长度 " + a.Length + " vs " + b.Length;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return "第 " + i + " 项 " + a[i] + " vs " + b[i];
            }
            return null;
        }

        public static byte[] SerializeModel(NeedsModel model)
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

        public static void DeserializeModel(NeedsModel model, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms))
            {
                model.Serialize(new BinarySerializer(r));
            }
        }

        public static void WriteInt(byte[] bytes, int offset, int value)
        {
            bytes[offset] = (byte)(value & 0xFF);
            bytes[offset + 1] = (byte)((value >> 8) & 0xFF);
            bytes[offset + 2] = (byte)((value >> 16) & 0xFF);
            bytes[offset + 3] = (byte)((value >> 24) & 0xFF);
        }
    }
}
