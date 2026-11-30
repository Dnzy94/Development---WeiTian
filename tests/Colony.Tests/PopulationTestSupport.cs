using System.Collections.Generic;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Tests
{
    /// <summary>人口测试的数据来源：只读 tests/Fixtures/population_v0（冻结的人口参数）。不读取 content/。</summary>
    internal static class PopulationFixture
    {
        public static string Path
        {
            get { return RepoPaths.Combine("tests", "Fixtures", "population_v0", "population.json"); }
        }

        public static PopulationParams Params()
        {
            return PopulationParamFile.Read(Path);
        }

        /// <summary>只有人口系统的 Simulation（人口与环境没有耦合）。</summary>
        public static Simulation Alone(ulong seed, int ticksPerDay, PopulationParams parameters)
        {
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(new PopulationSystem(parameters));
            return new Simulation(config, seed, systems, new CommandRegistry());
        }

        public static Simulation Alone(ulong seed)
        {
            return Alone(seed, 4, Params());
        }

        /// <summary>气候、水、土地、人口四个系统（人口排在最后）。</summary>
        public static Simulation WithEnvironment(ulong seed, int ticksPerDay)
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(land);
            systems.Add(new PopulationSystem(Params()));
            return new Simulation(config, seed, systems, new CommandRegistry());
        }

        public static PopulationOracleView Oracle(Simulation sim)
        {
            return sim.Oracle.Get<PopulationOracleView>();
        }

        public static PopulationPlayerView Player(Simulation sim)
        {
            return sim.Player.Get<PopulationPlayerView>();
        }

        /// <summary>每个人的全部可观察字段拼成一个数组，用于逐字段对照。</summary>
        public static int[] Flatten(PopulationOracleView o)
        {
            List<int> values = new List<int>();
            values.Add(o.PersonCount);
            values.Add(o.HouseholdCount);
            for (int id = 1; id <= o.PersonCount; id++)
            {
                values.Add(o.IsAlive(id) ? 1 : 0);
                values.Add(o.AgeDays(id));
                values.Add(o.Health(id));
                values.Add(o.Stamina(id));
                values.Add(o.HouseholdOf(id));
                values.Add(o.JobOf(id));
                for (int k = 0; k < o.SkillCount; k++) values.Add(o.Skill(id, k));
            }
            for (int h = 1; h <= o.HouseholdCount; h++)
            {
                values.Add(o.HouseholdMemberCount(h));
                for (int i = 0; i < o.HouseholdMemberCount(h); i++) values.Add(o.HouseholdMemberAt(h, i));
            }
            return values.ToArray();
        }

        public static byte[] SerializeModel(PopulationModel model)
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

        public static void DeserializeModel(PopulationModel model, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms))
            {
                model.Serialize(new BinarySerializer(r));
            }
        }
    }
}
