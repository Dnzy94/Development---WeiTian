using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Spatial;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Tests
{
    /// <summary>S5.1（空间化的仓储与劳动力）测试的数据来源：只读 tests/Fixtures/spatial_v0 及 S5 的冻结夹具。不读取 content/。</summary>
    internal static class S51Fixture
    {
        public static string SpatialPath { get { return RepoPaths.Combine("tests", "Fixtures", "spatial_v0", "spatial.json"); } }

        public static SpatialParams Spatial() { return SpatialParamFile.Read(SpatialPath); }

        public static TerrainData Terrain(ulong seed)
        {
            return TerrainGen.Generate(seed, FixtureData.Params().ToWorldParams());
        }

        public static int Cell(TerrainData t, int x, int y) { return y * t.Width + x; }

        /// <summary>气候、水、土地、人口、空间、需求、健康、农业、仓储、工坊、劳动力十一个系统。</summary>
        public static Simulation Build(ulong seed, int ticksPerDay, HealthParams health, AgricultureParams agri, StorageParams storage,
            WorkforceParams workforce, WorkshopParams workshop, SpatialParams spatial)
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            SpatialSystem spatialSystem = new SpatialSystem(spatial, terrain, pop);
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem healthSystem = new HealthSystem(health, climate, water, pop, needs);
            AgricultureSystem agriculture = new AgricultureSystem(agri, terrain, climate, water, land, pop, needs, healthSystem, spatialSystem);
            StorageSystem storageSystem = new StorageSystem(storage, agriculture, spatialSystem);
            WorkshopSystem workshopSystem = new WorkshopSystem(workshop, workforce, pop, needs, healthSystem, storageSystem, spatialSystem);
            WorkforceSystem workforceSystem = new WorkforceSystem(workforce, pop, needs, healthSystem, agriculture, storageSystem, workshopSystem, spatialSystem);
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(land);
            systems.Add(pop);
            systems.Add(spatialSystem);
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
            return Build(seed, ticksPerDay, HealthFixture.Params(), AgriFixture.Agri(), S5Fixture.Storage(), S5Fixture.Workforce(), S5Fixture.Workshop(), Spatial());
        }

        public static Simulation Make(ulong seed, int tpd, Action<AgricultureParams> agri, Action<StorageParams> storage, Action<WorkforceParams> workforce,
            Action<WorkshopParams> workshop, Action<SpatialParams> spatial, HealthParams health)
        {
            AgricultureParams a = AgriFixture.Agri();
            StorageParams s = S5Fixture.Storage();
            WorkforceParams w = S5Fixture.Workforce();
            WorkshopParams p = S5Fixture.Workshop();
            SpatialParams sp = Spatial();
            if (agri != null) agri(a);
            if (storage != null) storage(s);
            if (workforce != null) workforce(w);
            if (workshop != null) workshop(p);
            if (spatial != null) spatial(sp);
            return Build(seed, tpd, health == null ? HealthFixture.Params() : health, a, s, w, p, sp);
        }

        public static SpatialOracleView SpatialOracle(Simulation sim) { return sim.Oracle.Get<SpatialOracleView>(); }
        public static SpatialPlayerView SpatialPlayer(Simulation sim) { return sim.Player.Get<SpatialPlayerView>(); }

        /// <summary>S5 的全部可观察状态加上空间位置。</summary>
        public static long[] Flatten(Simulation sim)
        {
            long[] basis = S5Fixture.Flatten(sim);
            SpatialOracleView sp = SpatialOracle(sim);
            List<long> v = new List<long>(basis);
            for (int h = 1; h <= sp.HouseholdCount; h++) v.Add(sp.HomeCell(h));
            for (int c = 0; c < SpatialParams.MaxContainers; c++) v.Add(sp.ContainerCell(c));
            for (int j = 1; j <= SpatialParams.Jobs; j++) v.Add(sp.WorkplaceCell(j));
            return v.ToArray();
        }

        public static byte[] Save(SpatialModel m)
        {
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
            {
                using (System.IO.BinaryWriter w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, true)) { m.Serialize(new BinarySerializer(w)); }
                return ms.ToArray();
            }
        }

        public static void Load(SpatialModel m, byte[] bytes)
        {
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream(bytes, false))
            using (System.IO.BinaryReader r = new System.IO.BinaryReader(ms)) { m.Serialize(new BinarySerializer(r)); }
        }
    }
}
