using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Spatial;
using Colony.Core.Talent;
using Colony.Core.Workforce;
using Colony.IO;

namespace Colony.Runtime
{
    /// <summary>居民的展示状态。全部由 Core 数据推出（见 <see cref="ResidentView"/>）。</summary>
    public enum ResidentStatus
    {
        /// <summary>有岗位，上一个结算日真的在这一行实践了（工坊班组开工 / 农事劳动被消耗 / 授课，S11.3 的最后实践日）。</summary>
        Working = 0,
        /// <summary>有岗位，但上一个结算日没有真实实践（没订单、缺原料、农闲、不适合劳动……）。表现上仍去自己的工作点（岗位分配是真实的），但不显示为 Working。</summary>
        Idle = 1,
        /// <summary>今天被安排授课（S6 教育安排）。</summary>
        Teacher = 2,
        /// <summary>今天跟着师傅（S6 学徒安排）。</summary>
        Apprentice = 3,
        /// <summary>今天去听课（S6 授课安排）。</summary>
        Student = 4,
        /// <summary>儿童年龄段，没有学习安排。</summary>
        Child = 5,
        /// <summary>成年人，没有岗位、没有学习安排。</summary>
        NoJob = 6
    }

    /// <summary>
    /// 一个居民的展示数据（U2）。不是 Core 的 Person 副本，只含表现层需要的字段；每个模拟 tick 由 <see cref="ResidentView"/> 从 Core 重读。
    /// </summary>
    public sealed class ResidentViewModel
    {
        public int ResidentId;
        public int AgeYears;
        public int AgeBand;
        public int HouseholdId;
        public int HomeCell;
        /// <summary>K4：家户没有住宅（HomeCell 是聚落中心的暂住位置）。</summary>
        public bool Homeless;
        public int Job;
        /// <summary>今天要去的地方（工作点 / 农田 / 上课或带徒的工作点）；待在家时 = HomeCell。</summary>
        public int DestinationCell;
        /// <summary>岗位对应的工作点（Core WorkplaceCell，没有岗位时 -1）。</summary>
        public int WorkCell;
        public int JobSkill;
        public int PrimarySpecialty;
        public int SecondSpecialty;
        public bool DualEligible;
        public bool Talented;
        public ResidentStatus Status;
        /// <summary>学习、授课、带徒涉及的技能下标 + 1（0 = 无）。</summary>
        public int LessonSkill;
        public int MentorId;
        public int Health;
    }

    /// <summary>
    /// U2 居民视图模型：每个 Core tick 从 Core 重读在世居民（不改变模拟，不进入存档或 StateHash）。
    /// - 谁活着、年龄、家户、住所、岗位、工作点、技能、专业、资格、聪明、学习与带徒安排——全部来自 Core 视图；
    /// - 状态由 Core 数据推出（见 <see cref="ResidentStatus"/>），没有 Core 依据的状态不显示；
    /// - 目的地：有岗位的人（Working 与 Idle）去岗位的地方——农民去自己家户的农田（Core 的农田归属；没有就去农场院落），其他岗位去 Core 的工作点；
    ///   上课 / 授课去这门技能所在行业的工作点（S6 的授课地点就是那里）；学徒去师傅的工作点；其余待在家。
    /// 居民在一天里的位置（住所 → 目的地 → 住所）与格内站位是表现层夹具：确定性（种子 + 居民 + 格子），不进入 Core。
    /// </summary>
    public sealed class ResidentView
    {
        public const uint PresentationDomain = 0x55325256; // "U2RV"，表现层专用，不在 Core 的 RngDomain 登记

        private readonly GameSession _session;
        private readonly Dictionary<int, ResidentViewModel> _byId = new Dictionary<int, ResidentViewModel>();
        private readonly List<ResidentViewModel> _list = new List<ResidentViewModel>();
        private long _refreshedTick = -1;
        private object _simSeen;

        public ResidentView(GameSession session)
        {
            if (session == null) throw new ArgumentNullException("session");
            _session = session;
            Refresh();
        }

        private int _version;
        /// <summary>每次真正重读加一（U3：多个读者共享同一个视图时，用它判断是否有新数据，而不依赖 Refresh 的返回值）。</summary>
        public int Version { get { return _version; } }

        public IList<ResidentViewModel> Residents { get { return _list.AsReadOnly(); } }
        public int Count { get { return _list.Count; } }

        public ResidentViewModel Get(int residentId)
        {
            ResidentViewModel r;
            return _byId.TryGetValue(residentId, out r) ? r : null;
        }

        /// <summary>重读 Core（每个 tick 最多一次；读档换了模拟对象时强制重读）。返回是否真的重读。</summary>
        public bool Refresh()
        {
            Simulation sim = _session.Simulation;
            if (_refreshedTick == sim.Tick && ReferenceEquals(_simSeen, sim)) return false;
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            NeedsOracleView needs = sim.Oracle.Get<NeedsOracleView>();
            SpatialPlayerView spatial = sim.Player.Get<SpatialPlayerView>();
            EducationOracleView edu = sim.Oracle.Get<EducationOracleView>();
            SkillsOracleView skills = sim.Oracle.Get<SkillsOracleView>();
            TalentOracleView talent = sim.Oracle.Get<TalentOracleView>();
            AgricultureOracleView agri = sim.Oracle.Get<AgricultureOracleView>();

            // ADR-0045：田归聚落所有，农民不再只去"自家的田"；显示层按住所就近挑田（见 WorkDestination）
            List<int> fieldCells = new List<int>();
            if (agri != null) for (int f = 0; f < agri.FieldCount; f++) fieldCells.Add(agri.FieldCell(f));
            int gridWidth = spatial.Width;
            // C2：施工者去最早一个今天有人干活的工地（没有就留在家）
            int buildCell = -1;
            Colony.Core.Construction.ConstructionPlayerView build = sim.Player.Get<Colony.Core.Construction.ConstructionPlayerView>();
            if (build != null) for (int s = 1; s <= build.SiteCount && buildCell < 0; s++) if (build.SiteCrew(s) > 0) buildCell = build.SiteCell(s);

            _list.Clear();
            _byId.Clear();
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                if (pop.HouseholdOf(id) == 0 || !pop.IsAlive(id)) continue;
                ResidentViewModel r = new ResidentViewModel();
                r.ResidentId = id;
                r.AgeYears = pop.AgeDays(id) / 360;
                r.AgeBand = needs == null ? AgeBand.Worker : needs.BandOf(id);
                r.HouseholdId = pop.HouseholdOf(id);
                r.Homeless = !spatial.HasHome(r.HouseholdId);
                r.HomeCell = spatial.LocationCell(r.HouseholdId); // K4：没有住宅的家户暂住在聚落中心
                r.Job = pop.JobOf(id);
                r.WorkCell = Job.IsValid(r.Job) ? spatial.WorkplaceCell(r.Job) : -1;
                r.JobSkill = Job.IsValid(r.Job) ? pop.Skill(id, r.Job - 1) : 0;
                r.Health = pop.Health(id);
                if (skills != null)
                {
                    r.PrimarySpecialty = skills.Model.PrimarySpecialty(id);
                    r.SecondSpecialty = skills.Model.SecondSpecialty(id);
                    r.DualEligible = skills.Model.IsDualEligible(id);
                }
                r.Talented = talent != null && talent.IsTalented(id);
                int teach = edu == null ? 0 : edu.TeachingSkill(id);
                int attend = edu == null ? 0 : edu.AttendingSkill(id);
                int mentor = edu == null ? 0 : edu.MentorOf(id);
                bool practiced = skills != null && Job.IsValid(r.Job) && skills.Model.LastPracticeDay(id, r.Job - 1) == skills.Model.Day - 1 && skills.Model.Day > 0;

                r.DestinationCell = r.HomeCell;
                if (teach != 0) { r.Status = ResidentStatus.Teacher; r.LessonSkill = teach; r.DestinationCell = spatial.WorkplaceCell(teach); }
                else if (r.Job == Job.Construction) { r.Status = buildCell >= 0 ? ResidentStatus.Working : ResidentStatus.Idle; r.DestinationCell = buildCell >= 0 ? buildCell : r.HomeCell; } // C2：施工岗位没有技能
                else if (Job.IsValid(r.Job) && practiced) { r.Status = ResidentStatus.Working; r.DestinationCell = WorkDestination(id, r, fieldCells, gridWidth); }
                else if (mentor != 0) { r.Status = ResidentStatus.Apprentice; r.MentorId = mentor; r.LessonSkill = edu.ApprenticeSkill(id); r.DestinationCell = Job.IsValid(pop.JobOf(mentor)) ? spatial.WorkplaceCell(pop.JobOf(mentor)) : r.HomeCell; }
                else if (attend != 0) { r.Status = ResidentStatus.Student; r.LessonSkill = attend; r.DestinationCell = spatial.WorkplaceCell(attend); }
                else if (Job.IsValid(r.Job)) { r.Status = ResidentStatus.Idle; r.DestinationCell = WorkDestination(id, r, fieldCells, gridWidth); } // 岗位是真实分配：去工作点，但显示为 Idle
                else if (r.AgeBand == AgeBand.Child) r.Status = ResidentStatus.Child;
                else r.Status = ResidentStatus.NoJob;

                _list.Add(r);
                _byId[id] = r;
            }
            _refreshedTick = sim.Tick;
            _simSeen = sim;
            _version++;
            return true;
        }

        /// <summary>
        /// 农民今天去哪块田（只用于显示路线）：离自家住所最近的 4 块田里按人员编号轮流挑一块（距离相同按田编号）；确定性。
        /// 其他岗位去工作点。
        /// </summary>
        private static int WorkDestination(int id, ResidentViewModel r, List<int> fieldCells, int gridWidth)
        {
            if (r.Job == Job.Farming && fieldCells.Count > 0 && r.HomeCell >= 0)
            {
                const int Nearest = 4;
                int take = fieldCells.Count < Nearest ? fieldCells.Count : Nearest;
                int[] best = new int[take];
                int[] bestD = new int[take];
                int found = 0;
                for (int f = 0; f < fieldCells.Count; f++)
                {
                    int c = fieldCells[f];
                    int d = System.Math.Abs(c % gridWidth - r.HomeCell % gridWidth) + System.Math.Abs(c / gridWidth - r.HomeCell / gridWidth);
                    int k = found < take ? found++ : take;
                    if (k == take) { if (d >= bestD[take - 1]) continue; k = take - 1; }
                    while (k > 0 && bestD[k - 1] > d) { best[k] = best[k - 1]; bestD[k] = bestD[k - 1]; k--; }
                    best[k] = c;
                    bestD[k] = d;
                }
                return best[id % found];
            }
            return r.WorkCell;
        }

        // ---------- 表现层：站位与日常位置 ----------

        /// <summary>居民在某格内的确定性站位（千分比偏移，相对格子中心，−400 到 399）。同种子 + 居民 + 格子 永远相同。</summary>
        public void StandOffset(int residentId, int cell, out int dxPermille, out int dyPermille)
        {
            dxPermille = Rng.Roll(_session.Seed, PresentationDomain, residentId, (long)cell * 2, 800) - 400;
            dyPermille = Rng.Roll(_session.Seed, PresentationDomain, residentId, (long)cell * 2 + 1, 800) - 400;
        }

        /// <summary>
        /// 一天中的表现阶段（只用于画面）：0–199 在家，200–349 去目的地，350–699 在目的地，700–849 回家，850–999 在家。
        /// 返回 0 = 在家、1 = 去程、2 = 在目的地、3 = 回程；progressPermille 为路上的进度。
        /// </summary>
        public static int Phase(int dayFractionPermille, out int progressPermille)
        {
            int f = dayFractionPermille;
            progressPermille = 0;
            if (f < 200 || f >= 850) return 0;
            if (f < 350) { progressPermille = (f - 200) * 1000 / 150; return 1; }
            if (f < 700) return 2;
            progressPermille = (f - 700) * 1000 / 150;
            return 3;
        }

        public static string StatusLabel(ResidentStatus s)
        {
            switch (s)
            {
                case ResidentStatus.Working: return "Working";
                case ResidentStatus.Idle: return "Idle (assigned, no real work last day)";
                case ResidentStatus.Teacher: return "Teacher";
                case ResidentStatus.Apprentice: return "Apprentice";
                case ResidentStatus.Student: return "Student";
                case ResidentStatus.Child: return "Child";
                default: return "Resident (no job)";
            }
        }

        public static string BandLabel(int band)
        {
            return band == AgeBand.Child ? "child" : band == AgeBand.Elderly ? "elderly" : "adult";
        }

        /// <summary>选中居民时的说明（只显示 Core 的真实数据）。</summary>
        public string Describe(ResidentViewModel r, WorldView world)
        {
            string text = "Resident #" + r.ResidentId + " · " + DisplayNames.Name(_session.Seed, r.ResidentId) + "\nAge: " + r.AgeYears + " (" + BandLabel(r.AgeBand) + ")\nHousehold: " + r.HouseholdId
                + "\nJob: " + (Job.IsValid(r.Job) ? WorldView.JobLabel(r.Job) : "none");
            if (Job.IsValid(r.Job)) text += "\nSkill (" + WorldView.JobLabel(r.Job) + "): " + r.JobSkill;
            text += "\nQualification: " + (r.PrimarySpecialty == 0 ? "none" : WorldView.JobLabel(r.PrimarySpecialty))
                + (r.SecondSpecialty != 0 ? " + " + WorldView.JobLabel(r.SecondSpecialty) : "");
            if (r.DualEligible) text += "\nDual specialization: eligible";
            if (r.Talented) text += "\nTalent: gifted";
            text += "\nStatus: " + StatusLabel(r.Status);
            if (r.LessonSkill != 0) text += " (" + WorldView.JobLabel(r.LessonSkill) + (r.MentorId != 0 ? ", mentor #" + r.MentorId : "") + ")";
            text += r.Homeless ? "\nHome: none (staying at the center " + world.CellX(r.HomeCell) + "," + world.CellY(r.HomeCell) + ")"
                : "\nHome: " + world.CellX(r.HomeCell) + "," + world.CellY(r.HomeCell);
            if (r.WorkCell >= 0) text += "\nWork: " + world.CellX(r.WorkCell) + "," + world.CellY(r.WorkCell);
            if (r.DestinationCell != r.HomeCell) text += "\nGoing to: " + world.CellX(r.DestinationCell) + "," + world.CellY(r.DestinationCell);
            return text;
        }

        public ulong Digest()
        {
            HashSerializer h = new HashSerializer();
            for (int i = 0; i < _list.Count; i++)
            {
                ResidentViewModel r = _list[i];
                int[] v = { r.ResidentId, r.AgeYears, r.HouseholdId, r.HomeCell, r.Job, r.DestinationCell, r.WorkCell, r.JobSkill, (int)r.Status, r.PrimarySpecialty };
                for (int k = 0; k < v.Length; k++) { int x = v[k]; h.Serialize(ref x); }
                int dx, dy;
                StandOffset(r.ResidentId, r.DestinationCell, out dx, out dy);
                h.Serialize(ref dx); h.Serialize(ref dy);
            }
            return h.Hash;
        }
    }
}
