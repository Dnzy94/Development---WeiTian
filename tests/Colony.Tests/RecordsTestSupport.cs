using System.Collections.Generic;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Tests
{
    /// <summary>记录系统测试的数据来源：只读 tests/Fixtures/records_v0（冻结的记录参数）。不读取 content/。</summary>
    internal static class RecordsFixture
    {
        public static string Path
        {
            get { return RepoPaths.Combine("tests", "Fixtures", "records_v0", "records.json"); }
        }

        public static RecordsParams Params()
        {
            return RecordsParamFile.Read(Path);
        }

        /// <summary>气候、水、土地、人口、需求、健康、记录七个系统；命令注册表里登记了记录系统的命令。</summary>
        public static Simulation Build(ulong seed, int ticksPerDay, HealthParams health, RecordsParams records)
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem healthSystem = new HealthSystem(health, climate, water, pop, needs);
            RecordsSystem recordsSystem = new RecordsSystem(records, climate, water, pop, needs, healthSystem);
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(land);
            systems.Add(pop);
            systems.Add(needs);
            systems.Add(healthSystem);
            systems.Add(recordsSystem);
            CommandRegistry registry = new CommandRegistry();
            RecordsSystem.RegisterCommands(registry);
            return new Simulation(config, seed, systems, registry);
        }

        public static Simulation BuildHarsh(ulong seed, int ticksPerDay)
        {
            return Build(seed, ticksPerDay, HealthFixture.Harsh(), Params());
        }

        public static RecordsOracleView Oracle(Simulation sim)
        {
            return sim.Oracle.Get<RecordsOracleView>();
        }

        public static RecordsPlayerView Player(Simulation sim)
        {
            return sim.Player.Get<RecordsPlayerView>();
        }

        /// <summary>记录系统的全部可观察真相拼成数组，用于逐字段对照。</summary>
        public static long[] Flatten(Simulation sim)
        {
            RecordsOracleView r = Oracle(sim);
            PopulationOracleView p = PopulationFixture.Oracle(sim);
            List<long> values = new List<long>();
            values.Add(r.ProcessedDays);
            values.Add(r.RejectedCommands);
            values.Add(r.DroppedEvents);
            values.Add(r.OpenFlood);
            values.Add(r.RelationshipCount);
            for (int i = 0; i < r.RelationshipCount; i++)
            {
                values.Add(r.RelationFrom(i));
                values.Add(r.RelationTo(i));
                values.Add(r.RelationKindAt(i));
                values.Add(r.RelationStrengthAt(i));
            }
            values.Add(r.EventCount);
            for (int id = 1; id <= r.EventCount; id++)
            {
                EventRecord e = r.Event(id);
                values.Add(e.Day);
                values.Add(e.Type);
                values.Add(e.Location);
                values.Add(e.Parent);
                values.Add(e.Severity);
                values.Add(e.Channels);
                values.Add((long)e.Key);
                values.Add(e.ParticipantCount);
                for (int k = 0; k < e.ParticipantCount; k++) values.Add(r.EventParticipant(id, k));
            }
            for (int person = 1; person <= p.PersonCount; person++)
            {
                values.Add(r.MemoryCount(person));
                for (int k = 0; k < r.MemoryCount(person); k++)
                {
                    values.Add(r.MemoryEvent(person, k));
                    values.Add(r.MemorySourceAt(person, k));
                    values.Add(r.MemoryConfidence(person, k));
                    values.Add(r.MemoryEmotion(person, k));
                    values.Add(r.MemoryLoss(person, k));
                    values.Add(r.MemoryLocation(person, k));
                }
            }
            for (int h = 1; h <= p.HouseholdCount; h++)
            {
                values.Add(r.StoryCount(h));
                for (int k = 0; k < r.StoryCount(h); k++)
                {
                    values.Add(r.StoryEvent(h, k));
                    values.Add(r.StoryWeight(h, k));
                    values.Add(r.StoryFirsthand(h, k));
                    values.Add(r.StoryHeard(h, k));
                    values.Add(r.StoryTradition(h, k));
                    values.Add(r.StoryFirstPerson(h, k));
                }
            }
            return values.ToArray();
        }

        public static byte[] SerializeModel(RecordsModel model, HealthModel health)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true))
                {
                    model.Serialize(new BinarySerializer(w), health);
                }
                return ms.ToArray();
            }
        }

        public static void DeserializeModel(RecordsModel model, HealthModel health, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms))
            {
                model.Serialize(new BinarySerializer(r), health);
            }
        }

        public static byte[] SerializeEventLog(EventLog log)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true))
                {
                    log.Serialize(new BinarySerializer(w));
                }
                return ms.ToArray();
            }
        }

        public static void DeserializeEventLog(EventLog log, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms))
            {
                log.Serialize(new BinarySerializer(r));
            }
        }
    }

    /// <summary>不经过 Simulation 的模型装配：人口、需求、健康、记录四个模型，逐日手动推进，环境由测试给定。</summary>
    internal sealed class RecordsRig
    {
        public const int GridCells = 1024;
        public HealthRig Base;
        public RecordsModel Records;
        public RecordsParams Params;

        public static RecordsRig Create(ulong seed, HealthParams health, RecordsParams records)
        {
            RecordsRig rig = new RecordsRig();
            rig.Base = HealthRig.Create(seed, health);
            rig.Params = records;
            rig.Records = new RecordsModel(seed, records, rig.Base.Pop);
            return rig;
        }

        public int Day { get { return Base.Day; } }

        /// <summary>推进一天：人口、需求、健康依次结算，然后记录模型观察当天。</summary>
        public void Step(HealthDayEnv env)
        {
            Base.Step(env);
            Records.ObserveDay(360 + Base.Day - 1, Base.Day, env.WetCells, GridCells, Base.Health);
        }

        public static HealthDayEnv Calm()
        {
            return HealthRig.Calm;
        }

        public static RecordsRig Create(ulong seed, Colony.Core.Population.PopulationParams population, HealthParams health, RecordsParams records)
        {
            RecordsRig rig = new RecordsRig();
            rig.Base = HealthRig.Create(seed, population, health);
            rig.Params = records;
            rig.Records = new RecordsModel(seed, records, rig.Base.Pop);
            return rig;
        }

        public static HealthDayEnv Flood(int wetCells)
        {
            return new HealthDayEnv(200, 0, wetCells, wetCells);
        }
    }
}
