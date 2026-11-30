using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Tests
{
    /// <summary>S5（仓储、劳动力、工坊）测试的数据来源：只读 tests/Fixtures/{storage,workforce,workshop}_v0（冻结的参数）。不读取 content/。</summary>
    internal static class S5Fixture
    {
        public static string StoragePath { get { return RepoPaths.Combine("tests", "Fixtures", "storage_v0", "storage.json"); } }
        public static string WorkforcePath { get { return RepoPaths.Combine("tests", "Fixtures", "workforce_v0", "workforce.json"); } }
        public static string WorkshopPath { get { return RepoPaths.Combine("tests", "Fixtures", "workshop_v0", "workshop.json"); } }

        public static StorageParams Storage() { return StorageParamFile.Read(StoragePath); }
        public static WorkforceParams Workforce() { return WorkforceParamFile.Read(WorkforcePath); }
        public static WorkshopParams Workshop() { return WorkshopParamFile.Read(WorkshopPath); }

        /// <summary>13 种资源的初始库存：前 9 种来自农业参数，后 4 种来自仓储参数。</summary>
        public static long[] Initial(AgricultureParams agri, StorageParams storage)
        {
            long[] initial = new long[ResourceKind.ExtendedCount];
            for (int k = 0; k < ResourceKind.Count; k++) initial[k] = agri.InitialStock[k];
            for (int k = 0; k < StorageParams.ExtraKinds; k++) initial[ResourceKind.Count + k] = storage.ExtraStock[k];
            return initial;
        }

        public static ResourceModel NewResources()
        {
            StorageParams storage = Storage();
            return new ResourceModel(Initial(AgriFixture.Agri(), storage), storage);
        }

        public static ResourceModel NewResources(StorageParams storage, long[] initial)
        {
            return new ResourceModel(initial, storage);
        }

        /// <summary>气候、水、土地、人口、需求、健康、农业、仓储、工坊、劳动力十个系统；命令注册表里登记了工坊与劳动力的命令。</summary>
        public static Simulation Build(ulong seed, int ticksPerDay, HealthParams health, AgricultureParams agri, StorageParams storage, WorkforceParams workforce, WorkshopParams workshop)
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
            StorageSystem storageSystem = new StorageSystem(storage, agriculture);
            WorkshopSystem workshopSystem = new WorkshopSystem(workshop, workforce, pop, needs, healthSystem, storageSystem);
            WorkforceSystem workforceSystem = new WorkforceSystem(workforce, pop, needs, healthSystem, agriculture, storageSystem, workshopSystem);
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
            systems.Add(storageSystem);
            systems.Add(workshopSystem);
            systems.Add(workforceSystem);
            CommandRegistry registry = new CommandRegistry();
            WorkshopSystem.RegisterCommands(registry);
            WorkforceSystem.RegisterCommands(registry);
            return new Simulation(config, seed, systems, registry);
        }

        public static Simulation Build(ulong seed, int ticksPerDay)
        {
            return Build(seed, ticksPerDay, HealthFixture.Params(), AgriFixture.Agri(), Storage(), Workforce(), Workshop());
        }

        public static Simulation Make(ulong seed, int tpd, Action<AgricultureParams> agri, Action<StorageParams> storage, Action<WorkforceParams> workforce, Action<WorkshopParams> workshop, HealthParams health)
        {
            AgricultureParams a = AgriFixture.Agri();
            StorageParams s = Storage();
            WorkforceParams w = Workforce();
            WorkshopParams p = Workshop();
            if (agri != null) agri(a);
            if (storage != null) storage(s);
            if (workforce != null) workforce(w);
            if (workshop != null) workshop(p);
            return Build(seed, tpd, health == null ? HealthFixture.Params() : health, a, s, w, p);
        }

        public static StorageOracleView StorageOracle(Simulation sim) { return sim.Oracle.Get<StorageOracleView>(); }
        public static StoragePlayerView StoragePlayer(Simulation sim) { return sim.Player.Get<StoragePlayerView>(); }
        public static WorkforceOracleView WorkforceOracle(Simulation sim) { return sim.Oracle.Get<WorkforceOracleView>(); }
        public static WorkforcePlayerView WorkforcePlayer(Simulation sim) { return sim.Player.Get<WorkforcePlayerView>(); }
        public static WorkshopOracleView WorkshopOracle(Simulation sim) { return sim.Oracle.Get<WorkshopOracleView>(); }
        public static WorkshopPlayerView WorkshopPlayer(Simulation sim) { return sim.Player.Get<WorkshopPlayerView>(); }

        /// <summary>S5 四个新系统与农业的全部可观察真相拼成数组，用于逐字段对照。</summary>
        public static long[] Flatten(Simulation sim)
        {
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            StorageOracleView st = StorageOracle(sim);
            WorkshopOracleView ws = WorkshopOracle(sim);
            WorkforceOracleView wf = WorkforceOracle(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            List<long> v = new List<long>();
            v.Add(a.ProcessedDays);
            v.Add(a.Harvests);
            v.Add(a.CropsLost);
            v.Add(a.DeficitDays);
            v.Add(a.LastFoodPermille);
            for (int i = 0; i < a.FieldCount; i++)
            {
                v.Add(a.FieldCell(i));
                v.Add(a.FieldStage(i));
                v.Add(a.FieldCrop(i));
                v.Add(a.FieldGrowth(i));
                v.Add(a.FieldRipeDays(i));
                v.Add(a.FieldRest(i));
                v.Add(a.FieldLastYield(i));
            }
            v.Add(st.ProcessedDays);
            for (int k = 0; k < ResourceKind.ExtendedCount; k++)
            {
                v.Add(st.Stock(k));
                v.Add(st.Produced(k));
                v.Add(st.Consumed(k));
                for (int c = 0; c < FlowCause.Count; c++)
                {
                    v.Add(st.Flow(k, c));
                    v.Add(st.DayFlow(k, c));
                    v.Add(st.LastDayFlow(k, c));
                }
            }
            for (int c = 0; c < st.ContainerCount; c++)
            {
                for (int k = 0; k < ResourceKind.ExtendedCount; k++)
                {
                    v.Add(st.ContainerStock(c, k));
                    v.Add(st.ContainerCarry(c, k));
                }
            }
            v.Add(ws.ProcessedDays);
            v.Add(ws.QueueLength);
            for (int i = 0; i < ws.QueueLength; i++)
            {
                v.Add(ws.OrderRecipe(i));
                v.Add(ws.OrderBatches(i));
                v.Add(ws.OrderProgress(i));
                v.Add(ws.OrderBlockedDays(i));
                v.Add(ws.OrderStatus(i));
            }
            for (int r = 0; r < Craft.Count; r++) v.Add(ws.BatchesDone(r));
            v.Add(ws.Cancelled);
            v.Add(ws.Rejected);
            v.Add(ws.LastFuelPermille);
            v.Add(wf.ProcessedDays);
            for (int j = 1; j <= Job.Count; j++)
            {
                v.Add(wf.Quota(j));
                v.Add(wf.Priority(j));
                v.Add(wf.Filled(j));
            }
            v.Add(wf.TotalMoves);
            v.Add(wf.TotalReleased);
            v.Add(wf.LastMoves);
            v.Add(wf.LastReleased);
            v.Add(wf.Rejected);
            for (int person = 1; person <= pop.PersonCount; person++) v.Add(pop.JobOf(person));
            return v.ToArray();
        }

        public static byte[] Save(ResourceModel m)
        {
            return AgriRig.Save(m);
        }

        public static void Load(ResourceModel m, byte[] bytes)
        {
            AgriRig.Load(m, bytes);
        }

        public static byte[] Save(WorkshopModel m)
        {
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
            {
                using (System.IO.BinaryWriter w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, true)) { m.Serialize(new BinarySerializer(w)); }
                return ms.ToArray();
            }
        }

        public static void Load(WorkshopModel m, byte[] bytes)
        {
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream(bytes, false))
            using (System.IO.BinaryReader r = new System.IO.BinaryReader(ms)) { m.Serialize(new BinarySerializer(r)); }
        }

        public static byte[] Save(WorkforceModel m)
        {
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
            {
                using (System.IO.BinaryWriter w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, true)) { m.Serialize(new BinarySerializer(w)); }
                return ms.ToArray();
            }
        }

        public static void Load(WorkforceModel m, byte[] bytes)
        {
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream(bytes, false))
            using (System.IO.BinaryReader r = new System.IO.BinaryReader(ms)) { m.Serialize(new BinarySerializer(r)); }
        }
    }
}
