using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.External;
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
    /// <summary>一次装配出来的十六系统链路与其中要用的句柄。</summary>
    internal sealed class S9Chain
    {
        public Simulation Sim;
        public ExternalSystem External;
        public StorageSystem Storage;
        /// <summary>S11.1：只有 BuildChain 传入人才参数时才有（追加在链路最后）。</summary>
        public Colony.Core.Talent.TalentSystem Talent;
        public WorkshopSystem Workshop;
        public WorkforceSystem Workforce;
        public AgricultureSystem Agriculture;
        public Colony.Core.Skills.SkillsSystem Skills;
        public EducationSystem Education;
        public PopulationSystem Population;
    }

    /// <summary>S9（外部世界）测试的数据来源：只读 tests/Fixtures/external_v0 及更早的冻结夹具。</summary>
    internal static class S9Fixture
    {
        public static string ExternalPath { get { return RepoPaths.Combine("tests", "Fixtures", "external_v0", "external.json"); } }

        public static ExternalParams External() { return ExternalParamFile.Read(ExternalPath); }

        public static int Index(string name)
        {
            int i = Array.IndexOf(ExternalParams.Names, name);
            if (i < 0) throw new ArgumentException("没有这个外部世界参数：" + name);
            return i;
        }

        public static void Set(ExternalParams p, string name, int value) { p.V[Index(name)] = value; }
        public static int Get(ExternalParams p, string name) { return p.V[Index(name)]; }

        /// <summary>mode 0 正常；1 外部世界排在规范之前（装配守卫应拒绝）。</summary>
        public static S9Chain BuildChain(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health, NormParams norms, ExternalParams external, int mode)
        {
            return BuildChain(seed, ticksPerDay, life, health, norms, external, mode, null, null);
        }

        public static S9Chain BuildChain(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health, NormParams norms, ExternalParams external, int mode, Colony.Core.Talent.TalentParams talent)
        {
            return BuildChain(seed, ticksPerDay, life, health, norms, external, mode, talent, null);
        }

        /// <summary>S11.1：talent 不为 null 时在冻结的 S9 链路之后追加人才系统；为 null 时与原链路完全相同。</summary>
        /// <summary>S11.2：efficiency 不为 null 时给工坊与劳动力配置技能效率曲线；为 null 时与原链路完全相同。</summary>
        public static S9Chain BuildChain(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health, NormParams norms, ExternalParams external, int mode, Colony.Core.Talent.TalentParams talent, Colony.Core.Skills.SkillEfficiencyParams efficiency)
        {
            return BuildChain(seed, ticksPerDay, life, health, norms, external, mode, talent, efficiency, null, null);
        }

        public static S9Chain BuildChain(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health, NormParams norms, ExternalParams external, int mode,
            Colony.Core.Talent.TalentParams talent, Colony.Core.Skills.SkillEfficiencyParams efficiency, Colony.Core.Skills.SkillRetentionParams retention, PopulationParams population)
        {
            return BuildChain(seed, ticksPerDay, life, health, norms, external, mode, talent, efficiency, retention, population, null, null);
        }

        public static S9Chain BuildChain(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health, NormParams norms, ExternalParams external, int mode,
            Colony.Core.Talent.TalentParams talent, Colony.Core.Skills.SkillEfficiencyParams efficiency, Colony.Core.Skills.SkillRetentionParams retention, PopulationParams population,
            Colony.Core.Skills.ApprenticeshipParams apprentice, EducationParams education)
        {
            return BuildChain(seed, ticksPerDay, life, health, norms, external, mode, talent, efficiency, retention, population, apprentice, education, null);
        }

        public static S9Chain BuildChain(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health, NormParams norms, ExternalParams external, int mode,
            Colony.Core.Talent.TalentParams talent, Colony.Core.Skills.SkillEfficiencyParams efficiency, Colony.Core.Skills.SkillRetentionParams retention, PopulationParams population,
            Colony.Core.Skills.ApprenticeshipParams apprentice, EducationParams education, Colony.Core.Skills.FormalEducationParams formal)
        {
            return BuildChain(seed, ticksPerDay, life, health, norms, external, mode, talent, efficiency, retention, population, apprentice, education, formal, null);
        }

        public static S9Chain BuildChain(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health, NormParams norms, ExternalParams external, int mode,
            Colony.Core.Talent.TalentParams talent, Colony.Core.Skills.SkillEfficiencyParams efficiency, Colony.Core.Skills.SkillRetentionParams retention, PopulationParams population,
            Colony.Core.Skills.ApprenticeshipParams apprentice, EducationParams education, Colony.Core.Skills.FormalEducationParams formal, Colony.Core.Skills.BookParams books)
        {
            return BuildChain(seed, ticksPerDay, life, health, norms, external, mode, talent, efficiency, retention, population, apprentice, education, formal, books, null);
        }

        /// <summary>S11.3：retention 不为 null 时在人才系统之后追加技能保持系统（需要 talent）；population 不为 null 时替换人口夹具参数（受控规模）。</summary>
        /// <summary>S11.4：apprentice 不为 null 时给技能保持系统接入师徒参数；education 不为 null 时替换教育夹具参数（受控师傅门槛等）。</summary>
        public static S9Chain BuildChain(ulong seed, int ticksPerDay, LifecycleParams life, HealthParams health, NormParams norms, ExternalParams external, int mode,
            Colony.Core.Talent.TalentParams talent, Colony.Core.Skills.SkillEfficiencyParams efficiency, Colony.Core.Skills.SkillRetentionParams retention, PopulationParams population,
            Colony.Core.Skills.ApprenticeshipParams apprentice, EducationParams education, Colony.Core.Skills.FormalEducationParams formal, Colony.Core.Skills.BookParams books,
            Colony.Core.Skills.InnovationParams innovation)
        {
            if (retention != null && talent == null) throw new ArgumentException("技能保持系统需要人才系统");
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(population ?? PopulationFixture.Params(), life.ReserveSlots);
            SpatialSystem spatial = new SpatialSystem(S51Fixture.Spatial(), terrain, pop);
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem healthSystem = new HealthSystem(health, climate, water, pop, needs);
            AgricultureSystem agriculture = new AgricultureSystem(AgriFixture.Agri(), terrain, climate, water, land, pop, needs, healthSystem, spatial);
            StorageSystem storage = new StorageSystem(S5Fixture.Storage(), agriculture, spatial);
            WorkforceParams workforce = S5Fixture.Workforce();
            WorkshopSystem workshop = new WorkshopSystem(S5Fixture.Workshop(), workforce, pop, needs, healthSystem, storage, spatial);
            WorkforceSystem work = new WorkforceSystem(workforce, pop, needs, healthSystem, agriculture, storage, workshop, spatial);
            if (efficiency != null)
            {
                workshop.ConfigureSkillEfficiency(efficiency);
                work.ConfigureSkillEfficiency(efficiency);
            }
            EducationSystem edu = new EducationSystem(education ?? S6Fixture.Education(), pop, needs, work, workshop, spatial);
            RecordsSystem records = new RecordsSystem(RecordsFixture.Params(), climate, water, pop, needs, healthSystem, true);
            LifecycleSystem lifecycle = new LifecycleSystem(life, pop, spatial, needs, healthSystem, agriculture, water, edu, records);
            NormSystem normSystem = new NormSystem(norms, pop, spatial, healthSystem, water, work, records, lifecycle);
            ExternalSystem ext = new ExternalSystem(external, water, climate, spatial, pop, needs, healthSystem, storage, work, records, lifecycle, normSystem);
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
            systems.Add(lifecycle);
            if (mode == 1) { systems.Add(ext); systems.Add(normSystem); }
            else { systems.Add(normSystem); systems.Add(ext); }
            Colony.Core.Talent.TalentSystem talentSystem = null;
            if (talent != null)
            {
                talentSystem = new Colony.Core.Talent.TalentSystem(talent, pop, edu);
                systems.Add(talentSystem);
            }
            Colony.Core.Skills.SkillsSystem skillsSystem = null;
            if (retention != null)
            {
                skillsSystem = new Colony.Core.Skills.SkillsSystem(retention, pop, talentSystem, edu, workshop, work, agriculture, apprentice, formal, books, innovation);
                systems.Add(skillsSystem);
            }
            CommandRegistry registry = new CommandRegistry();
            WorkshopSystem.RegisterCommands(registry);
            WorkforceSystem.RegisterCommands(registry);
            EducationSystem.RegisterCommands(registry);
            RecordsSystem.RegisterCommands(registry);
            LifecycleSystem.RegisterCommands(registry);
            NormSystem.RegisterCommands(registry);
            ExternalSystem.RegisterCommands(registry);
            S9Chain chain = new S9Chain();
            chain.Sim = new Simulation(config, seed, systems, registry);
            S7Fixture.DeclareTestCouples(pop.Model, pop.Kinship); // K3：测试链没有开局家庭生成，声明测试用伴侣
            chain.External = ext;
            chain.Storage = storage;
            chain.Talent = talentSystem;
            chain.Workshop = workshop;
            chain.Workforce = work;
            chain.Agriculture = agriculture;
            chain.Skills = skillsSystem;
            chain.Education = edu;
            chain.Population = pop;
            return chain;
        }

        public static S9Chain MakeChain(ulong seed, int tpd, Action<LifecycleParams> life, Func<HealthParams> health, Action<ExternalParams> external)
        {
            LifecycleParams l = S7Fixture.Lifecycle();
            if (life != null) life(l);
            ExternalParams e = External();
            if (external != null) external(e);
            return BuildChain(seed, tpd, l, health == null ? HealthFixture.Params() : health(), S8Fixture.Norms(), e, 0);
        }

        public static Simulation Make(ulong seed, int tpd, Action<LifecycleParams> life, Func<HealthParams> health, Action<ExternalParams> external)
        {
            return MakeChain(seed, tpd, life, health, external).Sim;
        }

        // ---------- 受控夹具：把"系统是否正确处理已存在的条件"和"随机过程是否会产生条件"分开 ----------

        /// <summary>每次远征都是大成功：噪声为 0，各档阈值取最低、撤退阈值取最高（危险度 ≥ 阈值才撤退，1000 只在得分为 0 时触发），不会受伤、生病或死亡。只用于夹具，不是生产参数。</summary>
        public static void GuaranteedMissions(ExternalParams p)
        {
            Set(p, "mission.noise", 0);
            Set(p, "mission.band_great", 0);
            Set(p, "mission.band_success", 0);
            Set(p, "mission.band_partial", 0);
            Set(p, "mission.retreat_conservative", 1000);
            Set(p, "mission.retreat_balanced", 1000);
            Set(p, "mission.retreat_aggressive", 1000);
            Set(p, "harm.injury_base_10k", 0);
            Set(p, "harm.injury_failure_add", 0);
            Set(p, "harm.injury_retreat_add", 0);
            Set(p, "harm.disease_base_10k", 0);
            Set(p, "harm.disease_water_add", 0);
            Set(p, "harm.death_chance_10k", 0);
        }

        /// <summary>每个站点都有种子和外来做法，大成功必然带回。</summary>
        public static void SitesWithSeedsAndPractices(ExternalParams p)
        {
            Set(p, "site.seed_site_permille", 1000);
            Set(p, "site.practice_site_permille", 1000);
            Set(p, "practice.chance_success_10k", 10000);
            Set(p, "practice.chance_great_10k", 10000);
        }

        /// <summary>来访者每天必到（直到等待决定的组数达到上限），全部是移民。</summary>
        public static void VisitorsEveryDay(ExternalParams p)
        {
            Set(p, "visitor.arrival_chance_10k", 10000);
            Set(p, "visitor.weight_migrant", 1000);
            Set(p, "visitor.weight_refugee", 0);
        }

        public static S9Chain Controlled(ulong seed, Action<ExternalParams> extra)
        {
            return MakeChain(seed, 4, S7Fixture.Lively, delegate { return HealthFixture.Harsh(); }, delegate (ExternalParams p)
            {
                GuaranteedMissions(p);
                SitesWithSeedsAndPractices(p);
                VisitorsEveryDay(p);
                if (extra != null) extra(p);
            });
        }

        /// <summary>推进到第一位商人到场（到场日由几何确定，与随机无关）。</summary>
        public static bool RunToTrader(Simulation sim, out int trader)
        {
            ExternalModel m = Model(sim);
            int found = 0;
            bool ok = RunUntil(sim, 4, 400, delegate
            {
                for (int t = 1; t <= m.TraderCount; t++) { if (m.TraderPresent(t)) { found = t; return true; } }
                return false;
            });
            trader = found;
            return ok;
        }

        /// <summary>常用：活跃的生命周期加恶劣环境，让来访、迁出与疾病有机会发生。</summary>
        public static Simulation Lively(ulong seed, int tpd)
        {
            return Make(seed, tpd, S7Fixture.Lively, delegate { return HealthFixture.Harsh(); }, null);
        }

        public static S9Chain LivelyChain(ulong seed, int tpd)
        {
            return MakeChain(seed, tpd, S7Fixture.Lively, delegate { return HealthFixture.Harsh(); }, null);
        }

        public static ExternalOracleView Oracle(Simulation sim) { return sim.Oracle.Get<ExternalOracleView>(); }
        public static ExternalPlayerView Player(Simulation sim) { return sim.Player.Get<ExternalPlayerView>(); }
        public static ExternalModel Model(Simulation sim) { return Oracle(sim).Model; }

        /// <summary>一个玩家可以用的远征出发方案：已知站点加两名成年且健康的居民。找不到返回 false。</summary>
        public static bool FindLaunch(Simulation sim, out int site, out int leader, out int crew)
        {
            site = 0; leader = 0; crew = 0;
            ExternalPlayerView player = Player(sim);
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            ExternalModel model = Model(sim);
            for (int s = 1; s <= model.SiteCount; s++)
            {
                if (player.MissionAvailability(s) == 0) { site = s; break; }
            }
            if (site == 0) return false;
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                if (!pop.IsAlive(id) || model.IsAway(id)) continue;
                if (pop.AgeDays(id) < 18 * 360 || pop.AgeDays(id) > 55 * 360 || pop.Health(id) < 700) continue;
                if (leader == 0) leader = id;
                else { crew = id; return true; }
            }
            return false;
        }

        /// <summary>S8 的全部可观察状态，加上外部世界的计数与摘要。</summary>
        public static long[] Flatten(Simulation sim)
        {
            List<long> v = new List<long>(S8Fixture.Flatten(sim));
            ExternalOracleView o = Oracle(sim);
            ExternalModel m = o.Model;
            v.Add(o.ProcessedDays);
            v.Add(o.Rejected);
            v.Add(o.DroppedRecords);
            v.Add(m.MissionCount);
            v.Add(m.EvidenceCount);
            v.Add(m.TradeCount);
            v.Add(m.LotCount);
            v.Add(m.PracticeCount);
            v.Add(m.DepartedCount);
            v.Add(m.ExternalCount);
            v.Add(m.PolicyLevel);
            v.Add((long)o.Digest());
            return v.ToArray();
        }

        public static string Diff(Simulation a, Simulation b) { return NeedsFixture.Diff(Flatten(a), Flatten(b)); }

        /// <summary>推进整天直到条件成立，返回是否成立。</summary>
        public static bool RunUntil(Simulation sim, int ticksPerDay, int maxDays, Func<bool> condition)
        {
            return S7Fixture.RunUntil(sim, ticksPerDay, maxDays, condition);
        }

        /// <summary>找一个有商人在场、能成交的 (商人, 购入资源, 支付资源)；找不到返回 false。</summary>
        public static bool FindBuy(S9Chain chain, out int trader, out int kind, out int pay)
        {
            trader = 0; kind = 0; pay = 0;
            ExternalModel m = Model(chain.Sim);
            ResourceModel res = chain.Storage.Resources;
            for (int t = 1; t <= m.TraderCount; t++)
            {
                if (!m.TraderPresent(t)) continue;
                for (int k = 0; k < 13; k++)
                {
                    if (!m.TraderOffers(t, k) || m.TraderInventory(t, k) < 1) continue;
                    for (int p = 0; p < 13; p++)
                    {
                        if (p == k) continue;
                        long sell = m.SellPriceMilli(t, p);
                        if (sell < 1) continue;
                        long need = (m.BuyPriceMilli(t, k) + sell - 1) / sell;
                        if (res.Stock(p) >= need + 1 && res.FreeSpaceFor(k) >= 1) { trader = t; kind = k; pay = p; return true; }
                    }
                }
            }
            return false;
        }
    }
}
