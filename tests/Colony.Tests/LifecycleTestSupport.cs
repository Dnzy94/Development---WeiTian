using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Spatial;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Tests
{
    /// <summary>S7（人口生命周期与后果沉淀）测试的数据来源：只读 tests/Fixtures/lifecycle_v0 及更早的冻结夹具。</summary>
    internal static class S7Fixture
    {
        /// <summary>
        /// K3（DD-013）：只有有效伴侣能生育。测试链与测试台不做开局家庭生成（保持冻结夹具的家户），
        /// 而是在每个家户里把成年女性与成年男性按 ID 依次配对登记为伴侣（第 1 名女性配第 1 名男性……）：这是测试数据设定，不是游戏规则。
        /// </summary>
        public static void DeclareTestCouples(PopulationModel pop, KinshipModel kin)
        {
            for (int h = 1; h <= pop.HouseholdCount; h++)
            {
                List<int> women = new List<int>(), men = new List<int>();
                for (int i = 0; i < pop.HouseholdMemberCount(h); i++)
                {
                    int id = pop.HouseholdMemberAt(h, i);
                    if (pop.AgeDays(id) < 16 * 360 || kin.ActivePartner(id) != 0) continue;
                    if (kin.SexOf(id) == BiologicalSex.Female) women.Add(id); else men.Add(id);
                }
                for (int i = 0; i < women.Count && i < men.Count; i++) kin.AddPartner(women[i], men[i], 0);
            }
        }

        public static string LifecyclePath { get { return RepoPaths.Combine("tests", "Fixtures", "lifecycle_v0", "lifecycle.json"); } }

        public static LifecycleParams Lifecycle() { return LifecycleParamFile.Read(LifecyclePath); }

        /// <summary>十四个系统：十二系统链路（人口带预留出生位）之后加记录（接受扩展事件）与生命周期。</summary>
        public static Simulation Build(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health)
        {
            return Build(seed, ticksPerDay, life, health, null);
        }

        public static Simulation Build(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health, Action<EducationParams> education)
        {
            return BuildMode(seed, ticksPerDay, life, health, education, 0);
        }

        /// <summary>mode 0 正常；1 记录系统不接受扩展事件；2 人口预留位与参数不一致；3 生命周期排在记录之前。后三种用来验证装配守卫。</summary>
        public static Simulation BuildMode(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health, Action<EducationParams> education, int mode)
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params(), mode == 2 ? life.ReserveSlots + 1 : life.ReserveSlots);
            SpatialSystem spatial = new SpatialSystem(S51Fixture.Spatial(), terrain, pop);
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem healthSystem = new HealthSystem(health, climate, water, pop, needs);
            AgricultureSystem agriculture = new AgricultureSystem(AgriFixture.Agri(), terrain, climate, water, land, pop, needs, healthSystem, spatial);
            StorageSystem storage = new StorageSystem(S5Fixture.Storage(), agriculture, spatial);
            WorkforceParams workforce = S5Fixture.Workforce();
            WorkshopSystem workshop = new WorkshopSystem(S5Fixture.Workshop(), workforce, pop, needs, healthSystem, storage, spatial);
            WorkforceSystem work = new WorkforceSystem(workforce, pop, needs, healthSystem, agriculture, storage, workshop, spatial);
            EducationParams eduParams = S6Fixture.Education();
            if (education != null) education(eduParams);
            EducationSystem edu = new EducationSystem(eduParams, pop, needs, work, workshop, spatial);
            RecordsSystem records = new RecordsSystem(RecordsFixture.Params(), climate, water, pop, needs, healthSystem, mode != 1);
            LifecycleSystem lifecycle = new LifecycleSystem(life, pop, spatial, needs, healthSystem, agriculture, water, edu, records);
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(land);
            systems.Add(pop);
            systems.Add(spatial);
            systems.Add(needs);
            systems.Add(healthSystem);
            systems.Add(agriculture);
            systems.Add(storage);
            systems.Add(workshop);
            systems.Add(work);
            systems.Add(edu);
            if (mode == 3) { systems.Add(lifecycle); systems.Add(records); }
            else { systems.Add(records); systems.Add(lifecycle); }
            CommandRegistry registry = new CommandRegistry();
            WorkshopSystem.RegisterCommands(registry);
            WorkforceSystem.RegisterCommands(registry);
            EducationSystem.RegisterCommands(registry);
            RecordsSystem.RegisterCommands(registry);
            LifecycleSystem.RegisterCommands(registry);
            Simulation sim = new Simulation(config, seed, systems, registry);
            S7Fixture.DeclareTestCouples(pop.Model, pop.Kinship); // K3：测试链没有开局家庭生成，声明测试用伴侣
            return sim;
        }

        public static Simulation Build(ulong seed, int ticksPerDay)
        {
            return Build(seed, ticksPerDay, Lifecycle(), HealthFixture.Params());
        }

        public static Simulation Make(ulong seed, int tpd, Action<LifecycleParams> life, Func<HealthParams> health)
        {
            return Make(seed, tpd, life, health, null);
        }

        public static Simulation Make(ulong seed, int tpd, Action<LifecycleParams> life, Func<HealthParams> health, Action<EducationParams> education)
        {
            LifecycleParams l = Lifecycle();
            if (life != null) life(l);
            return Build(seed, tpd, l, health == null ? HealthFixture.Params() : health(), education);
        }

        /// <summary>让生命周期事件频繁发生的设定：高生育、高龄风险大、技能里程碑密、死亡时家户困境大。</summary>
        public static void Lively(LifecycleParams p)
        {
            p.BirthChance10k = 400;
            p.BirthSpacingDays = 30;
            p.BirthMinHealth = 0;
            p.AgeStartYears = 50;
            p.AgeHazard = 20;
            p.MilestoneStep = 10;
            p.OutbreakMinOnsets = 2;
        }

        public static LifecycleOracleView Oracle(Simulation sim) { return sim.Oracle.Get<LifecycleOracleView>(); }
        public static LifecyclePlayerView Player(Simulation sim) { return sim.Player.Get<LifecyclePlayerView>(); }
        public static RecordsOracleView Records(Simulation sim) { return sim.Oracle.Get<RecordsOracleView>(); }

        /// <summary>S6 的全部可观察状态，加上记录（事件、记忆、关系、故事）与生命周期（人、家户、土地、后果、知情）。</summary>
        public static long[] Flatten(Simulation sim)
        {
            List<long> v = new List<long>(S6Fixture.Flatten(sim));
            v.AddRange(RecordsFixture.Flatten(sim));
            LifecycleOracleView o = Oracle(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            v.Add(o.ProcessedDays);
            v.Add(o.ScannedEvents);
            v.Add(o.Rejected);
            v.Add(o.DroppedConsequences);
            v.Add(o.BirthsTotal);
            v.Add(o.DeathsTotal);
            v.Add(o.Adoptions);
            v.Add(o.Transitions);
            v.Add(o.Outbreaks);
            v.Add(o.FloodsProcessed);
            v.Add(o.OrphansWaiting);
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                v.Add(pop.IsAlive(id) ? 1 : 0);
                v.Add(pop.AgeDays(id));
                v.Add(pop.HouseholdOf(id));
                v.Add(o.BandOfPerson(id));
                v.Add(o.DeathEvent(id));
                v.Add(o.DeathDay(id));
                v.Add(o.CauseCount(id));
                for (int k = 0; k < o.CauseCount(id); k++) { v.Add(o.CauseAt(id, k)); v.Add(o.CauseMagnitudeAt(id, k)); }
                v.Add(o.BirthEvent(id));
                v.Add(o.SkillHistoryCount(id));
                v.Add(o.LastSkillEvent(id));
            }
            for (int h = 1; h <= pop.HouseholdCount; h++)
            {
                v.Add(o.Hardship(h));
                v.Add(o.BirthsOf(h));
                v.Add(o.BereavedOf(h));
                v.Add(o.LastEventOf(h));
                v.Add(o.FloodHitsOf(h));
                v.Add(o.AliveCountOf(h));
            }
            for (int i = 0; i < o.ConsequenceTotal; i++)
            {
                v.Add(o.ConsequenceEventAt(i));
                v.Add(o.ConsequenceChannelAt(i));
                v.Add(o.ConsequenceKindAt(i));
                v.Add(o.ConsequenceMagnitudeAt(i));
                v.Add(o.ConsequenceTargetAt(i));
            }
            v.Add((long)o.Digest());
            return v.ToArray();
        }

        public static string Diff(Simulation a, Simulation b) { return NeedsFixture.Diff(Flatten(a), Flatten(b)); }

        public static byte[] Payload(Simulation sim)
        {
            using (MemoryStream compressed = new MemoryStream(SaveBytes.Save(sim), false))
            using (GZipStream gzip = new GZipStream(compressed, CompressionMode.Decompress))
            using (MemoryStream plain = new MemoryStream())
            {
                gzip.CopyTo(plain);
                return plain.ToArray();
            }
        }

        public static byte[] Recompress(byte[] payload)
        {
            using (MemoryStream output = new MemoryStream())
            {
                using (GZipStream gzip = new GZipStream(output, CompressionLevel.Optimal, true)) { gzip.Write(payload, 0, payload.Length); }
                return output.ToArray();
            }
        }

        public static int IndexOf(byte[] data, byte[] pattern)
        {
            for (int i = 0; i + pattern.Length <= data.Length; i++)
            {
                bool match = true;
                for (int k = 0; k < pattern.Length && match; k++) match = data[i + k] == pattern[k];
                if (match) return i;
            }
            return -1;
        }

        public static byte[] Eight(ulong value)
        {
            byte[] b = new byte[8];
            for (int i = 0; i < 8; i++) b[i] = (byte)(value >> (8 * i));
            return b;
        }

        public static byte[] Poke4(byte[] payload, int offset, int value)
        {
            byte[] bad = (byte[])payload.Clone();
            bad[offset] = (byte)value;
            bad[offset + 1] = (byte)(value >> 8);
            bad[offset + 2] = (byte)(value >> 16);
            bad[offset + 3] = (byte)(value >> 24);
            return bad;
        }

        /// <summary>找到第一个满足条件的事件（按编号），没有返回 0。</summary>
        public static int FirstEvent(Simulation sim, int type)
        {
            RecordsOracleView r = Records(sim);
            for (int id = 1; id <= r.EventCount; id++) { if (r.Event(id).Type == type) return id; }
            return 0;
        }

        public static int CountEvents(Simulation sim, int type)
        {
            RecordsOracleView r = Records(sim);
            int n = 0;
            for (int id = 1; id <= r.EventCount; id++) { if (r.Event(id).Type == type) n++; }
            return n;
        }

        /// <summary>推进到满足条件或天数用尽，返回是否满足。</summary>
        public static bool RunUntil(Simulation sim, int ticksPerDay, int maxDays, Func<bool> condition)
        {
            for (int d = 0; d < maxDays; d++)
            {
                if (condition()) return true;
                sim.Step(ticksPerDay);
            }
            return condition();
        }
    }

    /// <summary>不经过 Simulation 的生命周期装配：人口（带预留位）、需求、健康、记录（扩展）、空间、农业、水、生命周期，逐日手动推进。</summary>
    internal sealed class S7Rig
    {
        public PopulationModel Pop;
        public NeedsModel Needs;
        public HealthModel Health;
        public RecordsModel Records;
        public SpatialModel Space;
        public AgricultureModel Agri;
        public WaterModel Water;
        public LifecycleModel Life;
        public KinshipModel Kin;
        public LifecycleParams Params;
        public ulong Seed;
        public int Day;
        public HealthDayEnv Env = new HealthDayEnv(200, 0, 0, 0);
        /// <summary>记录观察之后、生命周期之前调用（测试用来注入事件）。</summary>
        public Action BeforeLife;

        /// <summary>rainDays 大于 0 时先用大雨喂水模型，让它出现积水格子；第一块田放在一个积水格上。</summary>
        public static S7Rig Create(ulong seed, Action<LifecycleParams> life, HealthParams health, int rainDays)
        {
            return Create(seed, life, health, rainDays, null);
        }

        public static S7Rig Create(ulong seed, Action<LifecycleParams> life, HealthParams health, int rainDays, Action<PopulationParams> population)
        {
            S7Rig r = new S7Rig();
            r.Seed = seed;
            r.Params = S7Fixture.Lifecycle();
            if (life != null) life(r.Params);
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = S51Fixture.Terrain(seed);
            r.Water = new WaterModel(files.ToWaterParams(), terrain);
            for (int d = 0; d < rainDays && r.Water.WetCells == 0; d++) r.Water.StepDay(200, 3000);
            PopulationParams popParams = PopulationFixture.Params();
            if (population != null) population(popParams);
            r.Pop = new PopulationModel(seed, popParams, r.Params.ReserveSlots);
            r.Needs = new NeedsModel(NeedsFixture.Params(), r.Pop);
            r.Health = new HealthModel(seed, health == null ? HealthFixture.Params() : health, r.Pop, r.Needs);
            r.Records = new RecordsModel(seed, RecordsFixture.Params(), r.Pop, true);
            r.Space = new SpatialModel(S51Fixture.Spatial(), terrain, r.Pop.HouseholdCount);
            int wet = -1;
            for (int c = 0; c < r.Water.CellCount && wet < 0; c++) { if (r.Water.DepthMm(c) > 0) wet = c; }
            int[] cells = new int[3];
            for (int i = 0; i < cells.Length; i++) cells[i] = wet >= 0 && i == 0 ? wet : 100 + i;
            r.Agri = new AgricultureModel(AgriFixture.Agri(), cells);
            // ADR-0045：田归聚落，田被淹不再让"田主家户"受灾；受灾家户只来自住所被淹。测试台把家户 1 的住所放在积水格上
            if (wet >= 0 && r.Pop.HouseholdCount >= ExposedHousehold) MoveHome(r.Space, ExposedHousehold, wet);
            // K3（DD-013）：只有有效伴侣能生育。测试台不做开局家庭生成（保持冻结夹具的家户），
            // 而是在每个家户里把第一名成年女性与第一名成年男性（按 ID）登记为伴侣：这是测试数据设定，不是游戏规则。
            r.Kin = new KinshipModel(seed, r.Pop.PersonCount);
            S7Fixture.DeclareTestCouples(r.Pop, r.Kin);
            r.Life = new LifecycleModel(seed, r.Params, r.Pop, r.Needs, r.Health, r.Records, r.Space, r.Agri, r.Water, r.Kin);
            return r;
        }

        /// <summary>洪水测试中住所在积水格上的家户。</summary>
        public const int ExposedHousehold = 1;

        /// <summary>经由公开的读档路径改写一个家户的住所格（其余位置不变）。只用于测试。</summary>
        public static void MoveHome(SpatialModel m, int household, int cell)
        {
            byte[] bytes;
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true))
                {
                    BinarySerializer s = new BinarySerializer(w);
                    int width = m.Width, height = m.Height, homes = m.HouseholdCount;
                    s.Serialize(ref width);
                    s.Serialize(ref height);
                    s.Serialize(ref homes);
                    for (int h = 1; h <= homes; h++) { int c = h == household ? cell : m.HomeCell(h); s.Serialize(ref c); }
                    for (int k = 0; k < SpatialParams.MaxContainers; k++) { int c = m.ContainerCell(k); s.Serialize(ref c); }
                    for (int j = 1; j <= SpatialParams.Jobs; j++) { int c = m.WorkplaceCell(j); s.Serialize(ref c); }
                }
                bytes = ms.ToArray();
            }
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms)) { m.Serialize(new BinarySerializer(r)); }
        }

        public static S7Rig Create(ulong seed) { return Create(seed, null, null, 0); }

        public int GlobalDay { get { return 360 + Day - 1; } }

        /// <summary>推进一天：人口、需求、健康、记录观察、生命周期，按链路顺序。</summary>
        public void StepDay()
        {
            Day++;
            Pop.StepDay();
            Needs.StepDay(Day, Env.Temperature01C);
            Health.StepDay(GlobalDay, Day, Env);
            Records.ObserveDay(GlobalDay, Day, Env.WetCells, 1024, Health);
            if (BeforeLife != null) BeforeLife();
            Life.StepDay(GlobalDay);
        }

        public void Days(int n) { for (int i = 0; i < n; i++) StepDay(); }

        public byte[] Save()
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) { Life.Serialize(new BinarySerializer(w)); }
                return ms.ToArray();
            }
        }

        public void Load(byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms)) { Life.Serialize(new BinarySerializer(r)); }
        }
    }
}
