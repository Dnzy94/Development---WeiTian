using System.Collections.Generic;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.External;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Norms;
using Colony.Core.Outcome;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Skills;
using Colony.Core.Spatial;
using Colony.Core.Storage;
using Colony.Core.Talent;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.Core.World;

namespace Colony.IO
{
    /// <summary>
    /// 生产用的系统链路装配（S11.1 起在冻结的十六系统之后追加 talent，S11.3 再追加 skills，共十八个）：从内容目录（content/）读全部参数，按冻结的链路顺序
    /// 「…records | lifecycle | norms | external」装配。顺序与测试夹具里的 S9 链路一致。
    /// Harness 的批量模拟与 Unity 以后都从这里取模拟；它不含任何场景逻辑。
    /// S10 校准（content/calibration.json，ADR-0030）与 S11.2 技能效率（content/skill_efficiency.json，ADR-0032）只在这里通过装配期钩子接入；测试夹具链路不读它们。
    /// </summary>
    public static class SettlementFactory
    {
        public static Simulation Create(string contentDirectory, ulong seed, int ticksPerDay)
        {
            TerrainData terrain;
            return Create(contentDirectory, seed, ticksPerDay, out terrain);
        }

        /// <summary>U1：同时返回这个模拟使用的地形（只读给表现层；地形是种子的纯函数，不是可变状态）。构造结果与上面完全相同。</summary>
        public static Simulation Create(string contentDirectory, ulong seed, int ticksPerDay, out TerrainData terrain)
        {
            return Create(contentDirectory, seed, ticksPerDay, true, out terrain);
        }

        /// <summary>
        /// U4 对照用：worksiteControl = false 时不接入工作点暂停，与 U3 的生产链完全相同（测试用它证明：接入暂停但不使用时，模拟行为逐日不变）。
        /// 游戏与实验一律用接入暂停的版本。
        /// </summary>
        public static Simulation Create(string contentDirectory, ulong seed, int ticksPerDay, bool worksiteControl, out TerrainData terrain)
        {
            return Create(contentDirectory, seed, ticksPerDay, worksiteControl, StartPreset.LegacyPreset(), out terrain);
        }

        /// <summary>
        /// U5：带开局预设（Easy / Normal / Hard）。预设只覆盖开局人口、开局库存、默认岗位目标三类开局配置参数，
        /// 覆盖后的参数照常计入各系统的存档指纹（读档必须用同一预设重建，状态全部来自存档）。legacy 预设与上面完全相同。
        /// </summary>
        public static Simulation Create(string contentDirectory, ulong seed, int ticksPerDay, bool worksiteControl, StartPreset preset, out TerrainData terrain)
        {
            if (preset == null) preset = StartPreset.LegacyPreset();
            ParamFiles files = ParamFiles.Read(contentDirectory);
            terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            LifecycleParams life = LifecycleParamFile.Read(P(contentDirectory, "lifecycle"));
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            Colony.Core.Population.PopulationParams popParams = PopulationParamFile.Read(P(contentDirectory, "population"));
            preset.ApplyTo(popParams);
            PopulationSystem pop = new PopulationSystem(popParams, life.ReserveSlots);
            // K2（DD-011）：开局家庭（成年年龄沿用 needs.json 的年龄段：儿童 ≤ child_max_years）
            Colony.Core.Needs.NeedsParams needsParams = NeedsParamFile.Read(P(contentDirectory, "needs"));
            Colony.Core.Construction.ConstructionParams constructionParams = ConstructionParamFile.Read(P(contentDirectory, "construction"));
            // K2.1（DD-012）：开局家户重组，每户不超过开局住宅容量
            pop.ConfigureFamily(FamilyParamFile.Read(P(contentDirectory, "family"), needsParams.ChildMaxYears + 1, constructionParams.InitialHomeCapacity));
            Colony.Core.Agriculture.AgricultureParams agriParams = AgricultureParamFile.Read(P(contentDirectory, "agriculture"));
            preset.ApplyTo(agriParams);
            Colony.Core.Storage.StorageParams storageParams = StorageParamFile.Read(P(contentDirectory, "storage"));
            SpatialSystem spatial = new SpatialSystem(SpatialParamFile.Read(P(contentDirectory, "spatial")), terrain, pop);
            // C0（ADR-0046）：建筑避开开局农田（与农业系统 Attach 时用同一个确定性选田函数，土地系统在空间系统之前挂接），只有真实存在的容器才是建筑
            TerrainData fieldTerrain = terrain;
            spatial.ConfigurePlacement(delegate { return Colony.Core.Agriculture.AgricultureModel.SelectFields(agriParams, fieldTerrain, land.Model); }, storageParams.ContainerCount);
            NeedsSystem needs = new NeedsSystem(needsParams, climate, pop);
            HealthSystem health = new HealthSystem(HealthParamFile.Read(P(contentDirectory, "health")), climate, water, pop, needs);
            CalibrationParams calibration = CalibrationParamFile.Read(P(contentDirectory, "calibration"));
            health.ConfigureRespiratoryAggravateCold01C(calibration.RespiratoryAggravateCold01C);
            AgricultureSystem agriculture = new AgricultureSystem(agriParams, terrain, climate, water, land, pop, needs, health, spatial);
            StorageSystem storage = new StorageSystem(storageParams, agriculture, spatial);
            WorkforceParams workforce = WorkforceParamFile.Read(P(contentDirectory, "workforce"));
            preset.ApplyTo(workforce);
            WorkshopSystem workshop = new WorkshopSystem(WorkshopParamFile.Read(P(contentDirectory, "workshop")), workforce, pop, needs, health, storage, spatial);
            WorkforceSystem work = new WorkforceSystem(workforce, pop, needs, health, agriculture, storage, workshop, spatial);
            SkillEfficiencyParams efficiency = SkillEfficiencyParamFile.Read(P(contentDirectory, "skill_efficiency"));
            workshop.ConfigureSkillEfficiency(efficiency);
            work.ConfigureSkillEfficiency(efficiency);
            if (worksiteControl) work.EnableWorksiteControl(); // U4：玩家可以暂停 / 恢复工作点（全部暂停关闭时模拟结果与 U3 相同，存档多一个暂停位图）
            // C2（ADR-0048）：建造系统（建造格、工地、施工岗位）。排在工坊之后、劳动力之前；施工者来自劳动力系统的施工岗位
            Colony.Core.Construction.ConstructionSystem construction = new Colony.Core.Construction.ConstructionSystem(
                constructionParams, terrain, spatial, agriculture, storage, pop);
            construction.ConnectWorkforce(work);
            EducationSystem education = new EducationSystem(EducationParamFile.Read(P(contentDirectory, "education")), pop, needs, work, workshop, spatial);
            RecordsSystem records = new RecordsSystem(RecordsParamFile.Read(P(contentDirectory, "records")), climate, water, pop, needs, health, true);
            LifecycleSystem lifecycle = new LifecycleSystem(life, pop, spatial, needs, health, agriculture, water, education, records);
            NormSystem norms = new NormSystem(NormParamFile.Read(P(contentDirectory, "norms")), pop, spatial, health, water, work, records, lifecycle);
            ExternalSystem external = new ExternalSystem(ExternalParamFile.Read(P(contentDirectory, "external")), water, climate, spatial, pop, needs, health, storage, work, records, lifecycle, norms);

            TalentSystem talent = new TalentSystem(TalentParamFile.Read(P(contentDirectory, "talent")), pop, education);
            SkillsSystem skills = new SkillsSystem(SkillRetentionParamFile.Read(P(contentDirectory, "skill_retention")), pop, talent, education, workshop, work, agriculture,
                ApprenticeshipParamFile.Read(P(contentDirectory, "apprenticeship")), FormalEducationParamFile.Read(P(contentDirectory, "formal_education")),
                BookParamFile.Read(P(contentDirectory, "books")), InnovationParamFile.Read(P(contentDirectory, "innovation")));

            SimConfig config = ContentLoader.LoadSimConfig(P(contentDirectory, "sim"));
            config.TicksPerDay = ticksPerDay;
            config.Validate();
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(land);
            systems.Add(pop);
            systems.Add(spatial);
            systems.Add(needs);
            systems.Add(health);
            systems.Add(agriculture);
            systems.Add(storage);
            systems.Add(workshop);
            systems.Add(construction);
            systems.Add(work);
            systems.Add(education);
            systems.Add(records);
            systems.Add(lifecycle);
            systems.Add(norms);
            systems.Add(external);
            systems.Add(talent);
            systems.Add(skills);
            CommandRegistry registry = new CommandRegistry();
            WorkshopSystem.RegisterCommands(registry);
            WorkforceSystem.RegisterCommands(registry);
            Colony.Core.Construction.ConstructionSystem.RegisterCommands(registry);
            EducationSystem.RegisterCommands(registry);
            RecordsSystem.RegisterCommands(registry);
            LifecycleSystem.RegisterCommands(registry);
            NormSystem.RegisterCommands(registry);
            ExternalSystem.RegisterCommands(registry);
            Simulation sim = new Simulation(config, seed, systems, registry);
            // U6-B（ADR-0044，Proposed）：玩家可观察事实的只读视图。只注册到 Player，不参与模拟、不进 StateHash、不存档
            sim.Player.Register(new Colony.Core.Observable.ObservableFactsPlayerView(pop, needs, lifecycle, skills, records));
            // 指令 010（ADR-0044 第七节）：累计流入 / 流出的只读视图。读的是已在存档与 StateHash 里的累计值，不新增状态
            sim.Player.Register(new Colony.Core.Observable.ResourceFlowPlayerView(storage));
            return sim;
        }

        private static string P(string directory, string name)
        {
            return Path.Combine(directory, name + ".json");
        }
    }
}
