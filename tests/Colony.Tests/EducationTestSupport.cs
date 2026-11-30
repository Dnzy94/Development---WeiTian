using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Education;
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
    /// <summary>S6（教育、学徒、技能成长）测试的数据来源：只读 tests/Fixtures/education_v0 及 S5/S5.1 的冻结夹具。</summary>
    internal static class S6Fixture
    {
        public static string EducationPath { get { return RepoPaths.Combine("tests", "Fixtures", "education_v0", "education.json"); } }

        public static EducationParams Education() { return EducationParamFile.Read(EducationPath); }

        /// <summary>让教学容易发生的宽松设定：谁都能当教师、没有技能差门槛、不保护任何岗位、同时授课上限全开。</summary>
        public static void Permissive(EducationParams p)
        {
            p.PolicyPriority = 1;
            p.PolicyCapPermille = 1000;
            p.TeacherMinSkill = 0;
            p.TeacherMinYears = 0;
            p.MinGap = 0;
            p.StudentMaxSkill = 900;
        }

        /// <summary>十二个系统：十一系统链路之后加教育。命令注册表里登记工坊、劳动力与教育的命令。</summary>
        public static Simulation Build(ulong seed, int ticksPerDay, EducationParams education, WorkforceParams workforce)
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            SpatialSystem spatial = new SpatialSystem(S51Fixture.Spatial(), terrain, pop);
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem health = new HealthSystem(HealthFixture.Params(), climate, water, pop, needs);
            AgricultureSystem agriculture = new AgricultureSystem(AgriFixture.Agri(), terrain, climate, water, land, pop, needs, health, spatial);
            StorageSystem storage = new StorageSystem(S5Fixture.Storage(), agriculture, spatial);
            WorkshopSystem workshop = new WorkshopSystem(S5Fixture.Workshop(), workforce, pop, needs, health, storage, spatial);
            WorkforceSystem work = new WorkforceSystem(workforce, pop, needs, health, agriculture, storage, workshop, spatial);
            EducationSystem edu = new EducationSystem(education, pop, needs, work, workshop, spatial);
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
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
            systems.Add(work);
            systems.Add(edu);
            CommandRegistry registry = new CommandRegistry();
            WorkshopSystem.RegisterCommands(registry);
            WorkforceSystem.RegisterCommands(registry);
            EducationSystem.RegisterCommands(registry);
            return new Simulation(config, seed, systems, registry);
        }

        public static Simulation Build(ulong seed, int ticksPerDay)
        {
            return Build(seed, ticksPerDay, Education(), S5Fixture.Workforce());
        }

        public static Simulation Make(ulong seed, int tpd, Action<EducationParams> education, Action<WorkforceParams> workforce)
        {
            EducationParams e = Education();
            WorkforceParams w = S5Fixture.Workforce();
            if (education != null) education(e);
            if (workforce != null) workforce(w);
            return Build(seed, tpd, e, w);
        }

        public static EducationOracleView Oracle(Simulation sim) { return sim.Oracle.Get<EducationOracleView>(); }
        public static EducationPlayerView Player(Simulation sim) { return sim.Player.Get<EducationPlayerView>(); }

        /// <summary>S5.1 的全部可观察状态加上教育：政策、计数、每个人的教师/学生/学徒状态与进度。</summary>
        public static long[] Flatten(Simulation sim)
        {
            List<long> v = new List<long>(S51Fixture.Flatten(sim));
            EducationOracleView e = Oracle(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            v.Add(e.Enabled ? 1 : 0);
            v.Add(e.Intensity);
            v.Add(e.Priority);
            v.Add(e.CapPermille);
            v.Add(e.Rejected);
            v.Add(e.ProcessedDays);
            for (int s = 1; s <= 3; s++) v.Add(e.GainedBy(s));
            v.Add(e.LostCapacityPermille);
            v.Add(e.TeacherDays);
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                v.Add(e.TeachingSkill(id));
                v.Add(e.TeachingShare(id));
                v.Add(e.Load(id));
                v.Add(e.MentorOf(id));
                v.Add(e.ApprenticeSkill(id));
                v.Add(e.AttendingSkill(id));
                v.Add(e.AttendingTeacher(id));
                for (int k = 0; k < Job.Count; k++) v.Add(e.Progress(id, k));
            }
            return v.ToArray();
        }

        public static long TotalSkill(PopulationOracleView pop)
        {
            long total = 0;
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                for (int k = 0; k < Job.Count; k++) total += pop.Skill(id, k);
            }
            return total;
        }

        public static byte[] Save(EducationModel m)
        {
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
            {
                using (System.IO.BinaryWriter w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, true)) { m.Serialize(new BinarySerializer(w)); }
                return ms.ToArray();
            }
        }

        public static void Load(EducationModel m, byte[] bytes)
        {
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream(bytes, false))
            using (System.IO.BinaryReader r = new System.IO.BinaryReader(ms)) { m.Serialize(new BinarySerializer(r)); }
        }
    }

    /// <summary>不经过 Simulation 的教育装配：人口、需求、健康、空间、劳动力、教育，逐日手动推进（劳动力先调岗，再教育结算）。</summary>
    internal sealed class EduRig
    {
        public HealthRig Base;
        public SpatialModel Space;
        public WorkforceModel Work;
        public EducationModel Edu;
        public EducationParams Params;

        public PopulationModel Pop { get { return Base.Pop; } }

        public static EduRig Create(ulong seed, Action<EducationParams> education, Action<WorkforceParams> workforce)
        {
            EduRig r = new EduRig();
            r.Base = HealthRig.Create(seed, HealthFixture.Params());
            r.Space = new SpatialModel(S51Fixture.Spatial(), S51Fixture.Terrain(seed), r.Base.Pop.HouseholdCount);
            WorkforceParams w = S5Fixture.Workforce();
            w.MaxMovesPerDay = 1000;
            if (workforce != null) workforce(w);
            r.Work = new WorkforceModel(w, r.Base.Pop, r.Base.Needs, r.Base.Health, r.Space, S51Fixture.Spatial().DistanceWeight);
            r.Params = S6Fixture.Education();
            if (education != null) education(r.Params);
            r.Edu = new EducationModel(r.Params, r.Base.Pop, r.Base.Needs, r.Work, r.Space);
            r.Work.SetEducation(r.Edu, r.Params.CapacityWeight);
            return r;
        }

        public static EduRig Create(ulong seed) { return Create(seed, null, null); }

        public void Day()
        {
            Base.Step(HealthRig.Calm);
            Work.AdjustDay();
            Edu.StepDay();
        }

        public void Days(int n) { for (int i = 0; i < n; i++) Day(); }

        public long TotalSkill()
        {
            long total = 0;
            for (int id = 1; id <= Pop.PersonCount; id++)
            {
                for (int k = 0; k < Job.Count; k++) total += Pop.Skill(id, k);
            }
            return total;
        }
    }
}
