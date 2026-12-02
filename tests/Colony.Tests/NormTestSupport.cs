using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Norms;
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
    /// <summary>一次装配出来的十五系统链路与其中要用的系统句柄。</summary>
    internal sealed class S8Chain
    {
        public Simulation Sim;
        public NormSystem Norms;
        public WorkforceSystem Work;
    }

    /// <summary>S8（规范、代际记忆、调查）测试的数据来源：只读 tests/Fixtures/norms_v0 及更早的冻结夹具。</summary>
    internal static class S8Fixture
    {
        public static string NormsPath { get { return RepoPaths.Combine("tests", "Fixtures", "norms_v0", "norms.json"); } }

        public static NormParams Norms() { return NormParamFile.Read(NormsPath); }

        /// <summary>mode 0 正常；1 规范排在生命周期之前（装配守卫应拒绝）。</summary>
        public static S8Chain BuildChain(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health, NormParams norms, int mode)
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params(), life.ReserveSlots);
            SpatialSystem spatial = new SpatialSystem(S51Fixture.Spatial(), terrain, pop);
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem healthSystem = new HealthSystem(health, climate, water, pop, needs);
            AgricultureSystem agriculture = new AgricultureSystem(AgriFixture.Agri(), terrain, climate, water, land, pop, needs, healthSystem, spatial);
            StorageSystem storage = new StorageSystem(S5Fixture.Storage(), agriculture, spatial);
            WorkforceParams workforce = S5Fixture.Workforce();
            WorkshopSystem workshop = new WorkshopSystem(S5Fixture.Workshop(), workforce, pop, needs, healthSystem, storage, spatial);
            WorkforceSystem work = new WorkforceSystem(workforce, pop, needs, healthSystem, agriculture, storage, workshop, spatial);
            EducationSystem edu = new EducationSystem(S6Fixture.Education(), pop, needs, work, workshop, spatial);
            RecordsSystem records = new RecordsSystem(RecordsFixture.Params(), climate, water, pop, needs, healthSystem, true);
            LifecycleSystem lifecycle = new LifecycleSystem(life, pop, spatial, needs, healthSystem, agriculture, water, edu, records);
            NormSystem normSystem = new NormSystem(norms, pop, spatial, healthSystem, water, work, records, lifecycle);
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
            systems.Add(records);
            if (mode == 1) { systems.Add(normSystem); systems.Add(lifecycle); }
            else { systems.Add(lifecycle); systems.Add(normSystem); }
            CommandRegistry registry = new CommandRegistry();
            WorkshopSystem.RegisterCommands(registry);
            WorkforceSystem.RegisterCommands(registry);
            EducationSystem.RegisterCommands(registry);
            RecordsSystem.RegisterCommands(registry);
            LifecycleSystem.RegisterCommands(registry);
            NormSystem.RegisterCommands(registry);
            S8Chain chain = new S8Chain();
            chain.Sim = new Simulation(config, seed, systems, registry);
            S7Fixture.DeclareTestCouples(pop.Model, pop.Kinship); // K3：测试链没有开局家庭生成，声明测试用伴侣
            chain.Norms = normSystem;
            chain.Work = work;
            return chain;
        }

        public static Simulation Make(ulong seed, int tpd, Action<LifecycleParams> life, Func<HealthParams> health, Action<NormParams> norms)
        {
            return MakeChain(seed, tpd, life, health, norms).Sim;
        }

        public static S8Chain MakeChain(ulong seed, int tpd, Action<LifecycleParams> life, Func<HealthParams> health, Action<NormParams> norms)
        {
            LifecycleParams l = S7Fixture.Lifecycle();
            if (life != null) life(l);
            NormParams n = Norms();
            if (norms != null) norms(n);
            return BuildChain(seed, tpd, l, health == null ? HealthFixture.Params() : health(), n, 0);
        }

        public static NormOracleView Oracle(Simulation sim) { return sim.Oracle.Get<NormOracleView>(); }
        public static NormPlayerView Player(Simulation sim) { return sim.Player.Get<NormPlayerView>(); }

        /// <summary>S7 的全部可观察状态，加上规范、历史、证据、传承与玩家知情。</summary>
        public static long[] Flatten(Simulation sim)
        {
            List<long> v = new List<long>(S7Fixture.Flatten(sim));
            NormOracleView o = Oracle(sim);
            v.Add(o.Count);
            v.Add(o.ProcessedDays);
            v.Add(o.Rejected);
            v.Add(o.DroppedNorms);
            v.Add(o.DroppedLog);
            v.Add(o.CostTotal);
            v.Add(o.InheritedMemories);
            v.Add(o.DryDays);
            for (int id = 1; id <= o.Count; id++)
            {
                v.Add(o.TypeOf(id));
                v.Add(o.ScopeOf(id));
                v.Add(o.OwnerOf(id));
                v.Add(o.ContextOf(id));
                v.Add(o.OriginOf(id));
                v.Add(o.SourceCount(id));
                v.Add(o.StrengthOf(id));
                v.Add(o.StatusOf(id));
                v.Add(o.StanceOf(id));
                v.Add(o.SupportsOf(id));
                v.Add(o.EvidenceOf(id));
                v.Add(o.ContradictionsOf(id));
                v.Add(o.CostPaid(id));
                v.Add(o.Noticed(id) ? 1 : 0);
                v.Add(o.PlayerConfidence(id));
                v.Add(o.ResidentVersion(id));
                v.Add(o.Truth(id));
            }
            for (int i = 0; i < o.HistoryCount; i++)
            {
                v.Add(o.HistoryNorm(i)); v.Add(o.HistoryDay(i)); v.Add(o.HistoryKind(i)); v.Add(o.HistoryA(i)); v.Add(o.HistoryB(i)); v.Add(o.HistoryStrength(i));
            }
            for (int i = 0; i < o.EvidenceCount; i++)
            {
                v.Add(o.EvidenceNorm(i)); v.Add(o.EvidenceMethod(i)); v.Add(o.EvidenceValue(i)); v.Add(o.EvidenceResident(i));
                v.Add(o.EvidenceOutcome(i)); v.Add(o.EvidenceConfidence(i)); v.Add(o.EvidenceNewNorm(i));
            }
            for (int i = 0; i < o.TransmissionCount; i++)
            {
                v.Add(o.TransPerson(i)); v.Add(o.TransEvent(i)); v.Add(o.TransHolder(i)); v.Add(o.TransDepth(i));
                v.Add(o.TransDay(i)); v.Add(o.TransConfidence(i)); v.Add(o.TransDirection(i));
            }
            v.Add((long)o.Digest());
            return v.ToArray();
        }

        public static string Diff(Simulation a, Simulation b) { return NeedsFixture.Diff(Flatten(a), Flatten(b)); }

        /// <summary>找第一个满足条件的规范，没有返回 0。</summary>
        public static int FindNorm(NormOracleView o, Func<int, bool> match)
        {
            for (int id = 1; id <= o.Count; id++) { if (match(id)) return id; }
            return 0;
        }
    }

    /// <summary>不经过 Simulation 的规范装配：S7 的模型级装配加一个规范模型，逐日手动推进（生命周期之后推进规范）。</summary>
    internal sealed class S8Rig
    {
        public S7Rig Base;
        public NormModel Norms;
        public NormParams Params;

        public static S8Rig Create(ulong seed, Action<LifecycleParams> life, HealthParams health, int rainDays, Action<NormParams> norm)
        {
            S8Rig r = new S8Rig();
            r.Base = S7Rig.Create(seed, life, health, rainDays);
            r.Params = S8Fixture.Norms();
            if (norm != null) norm(r.Params);
            r.Norms = new NormModel(r.Params, RecordsFixture.Params(), r.Base.Pop, r.Base.Health, r.Base.Records, r.Base.Life, r.Base.Space, r.Base.Water);
            return r;
        }

        public static S8Rig Calm(ulong seed, Action<NormParams> norm)
        {
            return Create(seed, delegate (LifecycleParams p) { p.BirthChance10k = 0; p.AgeHazard = 0; }, HealthFixture.NoRisk(), 90, norm);
        }

        public PopulationModel Pop { get { return Base.Pop; } }
        public RecordsModel Records { get { return Base.Records; } }
        public LifecycleModel Life { get { return Base.Life; } }
        public int GlobalDay { get { return Base.GlobalDay; } }

        public void StepDay()
        {
            Base.StepDay();
            Norms.StepDay(Base.GlobalDay);
        }

        public void Days(int n) { for (int i = 0; i < n; i++) StepDay(); }

        /// <summary>一场洪水：先一天大面积积水（记录系统追加洪水事件，所有在世者亲历），再一天退水。返回洪水事件号。</summary>
        public int Flood()
        {
            Base.Env = new HealthDayEnv(200, 0, 0, 50);
            StepDay();
            int id = 0;
            for (int e = Records.Log.Count; e >= 1 && id == 0; e--) { if (Records.Log.TypeOf(e) == EventType.Flood) id = e; }
            Base.Env = new HealthDayEnv(200, 0, 0, 0);
            StepDay();
            return id;
        }

        /// <summary>被洪水波及的家户（农田 0 的主人）。</summary>
        public int ExposedHousehold { get { return S7Rig.ExposedHousehold; } } // ADR-0045：住所在积水格上的家户

        public int AliveMember(int household, int skip)
        {
            int seen = 0;
            for (int m = 0; m < Pop.HouseholdMemberCount(household); m++)
            {
                int id = Pop.HouseholdMemberAt(household, m);
                if (!Pop.IsAlive(id)) continue;
                if (seen == skip) return id;
                seen++;
            }
            return 0;
        }

        /// <summary>直接给记录系统注入一条事件，让 holder 亲历/听说并写进家户故事（模拟已经发生的经历）。返回事件号。</summary>
        public int Inject(int type, int location, int[] participants, int severity, int holder, int source, int emotion, int loss)
        {
            int e = Records.Log.Append(GlobalDay, type, location, participants, 0, severity);
            Records.Memory.Insert(holder, e, source, source == MemorySource.Firsthand ? 900 : 600, emotion, loss, location);
            Records.Stories.Record(Pop.HouseholdOf(holder), e, source, MemoryModel.Salience(emotion, loss), holder);
            return e;
        }
    }
}
