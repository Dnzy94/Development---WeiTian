using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Spatial;
using Colony.Core.Workforce;
using Colony.Core.World;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>U2 居民视图：与 Core 的人口、家户、住所、岗位、工作点、农田、教育安排、实践一致；出生死亡同步；确定性；只读。</summary>
    public class U2ResidentViewTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static void AssertMatchesCore(GameSession s, ResidentView v)
        {
            Simulation sim = s.Simulation;
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            SpatialPlayerView spatial = sim.Player.Get<SpatialPlayerView>();
            EducationOracleView edu = sim.Oracle.Get<EducationOracleView>();
            SkillsOracleView skills = sim.Oracle.Get<SkillsOracleView>();
            AgricultureOracleView agri = sim.Oracle.Get<AgricultureOracleView>();
            Assert.Equal(pop.AliveCount, v.Count);
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                ResidentViewModel r = v.Get(id);
                bool alive = pop.HouseholdOf(id) != 0 && pop.IsAlive(id);
                Assert.Equal(alive, r != null);                                  // 死者不显示，在世者都显示
                if (r == null) continue;
                Assert.Equal(pop.AgeDays(id) / 360, r.AgeYears);
                Assert.Equal(pop.HouseholdOf(id), r.HouseholdId);
                Assert.Equal(spatial.HomeCell(r.HouseholdId), r.HomeCell);       // 住所 = Core 家户住所
                Assert.Equal(pop.JobOf(id), r.Job);                              // 岗位 = Core
                Assert.Equal(Job.IsValid(r.Job) ? spatial.WorkplaceCell(r.Job) : -1, r.WorkCell);
                if (Job.IsValid(r.Job)) Assert.Equal(pop.Skill(id, r.Job - 1), r.JobSkill);
                Assert.Equal(skills.Model.PrimarySpecialty(id), r.PrimarySpecialty);
                switch (r.Status)
                {
                    case ResidentStatus.Teacher: Assert.NotEqual(0, edu.TeachingSkill(id)); Assert.Equal(spatial.WorkplaceCell(edu.TeachingSkill(id)), r.DestinationCell); break;
                    case ResidentStatus.Working:
                    case ResidentStatus.Idle:
                        Assert.True(Job.IsValid(r.Job));
                        bool practiced = skills.Model.Day > 0 && skills.Model.LastPracticeDay(id, r.Job - 1) == skills.Model.Day - 1;
                        Assert.Equal(r.Status == ResidentStatus.Working, practiced); // Working ⇔ 上一日真的实践过
                        if (r.Job == Job.Farming && r.DestinationCell != r.WorkCell)
                        {
                            bool own = false;
                            for (int f = 0; f < agri.FieldCount; f++) if (agri.FieldCell(f) == r.DestinationCell && agri.FieldOwner(f) == r.HouseholdId) own = true;
                            Assert.True(own, "农民去的是自己家户的农田");
                        }
                        else Assert.Equal(r.WorkCell, r.DestinationCell);
                        break;
                    case ResidentStatus.Apprentice: Assert.NotEqual(0, edu.MentorOf(id)); break;
                    case ResidentStatus.Student: Assert.NotEqual(0, edu.AttendingSkill(id)); Assert.Equal(spatial.WorkplaceCell(edu.AttendingSkill(id)), r.DestinationCell); break;
                    default: Assert.False(Job.IsValid(r.Job)); Assert.Equal(r.HomeCell, r.DestinationCell); break;
                }
            }
        }

        [Fact]
        public void Residents_MatchCore_EveryDay_IncludingBirthsDeathsAndJobChanges()
        {
            bool sawBirth = false, sawDeath = false, sawJobChange = false;
            for (ulong seed = 1; seed <= 4 && !(sawBirth && sawDeath && sawJobChange); seed++)
            {
                GameSession s = new GameSession(Content, seed);
                ResidentView v = new ResidentView(s);
                AssertMatchesCore(s, v);
                Dictionary<int, int> jobs = new Dictionary<int, int>();
                foreach (ResidentViewModel r in v.Residents) jobs[r.ResidentId] = r.Job;
                for (int day = 0; day < 360 * 3; day++)
                {
                    HashSet<int> before = new HashSet<int>();
                    foreach (ResidentViewModel r in v.Residents) before.Add(r.ResidentId);
                    s.StepDays(1);
                    Assert.True(v.Refresh());
                    if (day % 30 == 0) AssertMatchesCore(s, v);
                    Assert.Equal(s.Simulation.Oracle.Get<PopulationOracleView>().AliveCount, v.Count);
                    foreach (ResidentViewModel r in v.Residents)
                    {
                        if (!before.Contains(r.ResidentId)) sawBirth = true;
                        int old;
                        if (jobs.TryGetValue(r.ResidentId, out old) && old != r.Job && Job.IsValid(r.Job))
                        {
                            sawJobChange = true;
                            Assert.Equal(s.Simulation.Player.Get<SpatialPlayerView>().WorkplaceCell(r.Job), r.WorkCell); // 换岗后工作点更新
                        }
                        jobs[r.ResidentId] = r.Job;
                    }
                    foreach (int id in before) if (v.Get(id) == null) sawDeath = true;
                }
            }
            Assert.True(sawBirth, "前提：应出现出生");
            Assert.True(sawDeath, "前提：应出现死亡");
            Assert.True(sawJobChange, "前提：应出现换岗");
        }

        [Fact]
        public void ReadingResidents_DoesNotChangeTheSimulation_AndIsDeterministic()
        {
            GameSession a = new GameSession(Content, GameSession.DebugSeed);
            GameSession b = new GameSession(Content, GameSession.DebugSeed);
            ResidentView va = new ResidentView(a);
            a.StepDays(40);
            b.StepDays(40);
            va.Refresh();
            ResidentView vb = new ResidentView(b);
            Assert.Equal(b.StateHash(), a.StateHash());
            Assert.Equal(va.Digest(), vb.Digest());
            int x1, y1, x2, y2;
            va.StandOffset(5, 100, out x1, out y1);
            vb.StandOffset(5, 100, out x2, out y2);
            Assert.Equal(x1, x2);
            Assert.Equal(y1, y2);
            Assert.InRange(x1, -400, 399);
            Assert.False(va.Refresh()); // 同一 tick 不重读
        }

        [Fact]
        public void Statuses_ShowRealWork_StudentsAndChildren()
        {
            GameSession s = new GameSession(Content, GameSession.DebugSeed);
            ResidentView v = new ResidentView(s);
            HashSet<ResidentStatus> seen = new HashSet<ResidentStatus>();
            for (int day = 0; day < 120; day++) { s.StepDays(1); v.Refresh(); foreach (ResidentViewModel r in v.Residents) seen.Add(r.Status); }
            Assert.Contains(ResidentStatus.Working, seen);
            Assert.Contains(ResidentStatus.Idle, seen);
            Assert.Contains(ResidentStatus.Child, seen);
            Assert.True(seen.Contains(ResidentStatus.Student) || seen.Contains(ResidentStatus.Teacher) || seen.Contains(ResidentStatus.Apprentice), "应出现教育相关状态");
        }

        [Fact]
        public void DayFraction_IsPresentationOnly_AndFrozenWhilePaused()
        {
            GameSession s = new GameSession(Content, GameSession.DebugSeed);
            Assert.Equal(0, s.DayFractionPermille);
            s.SetSpeed(SimSpeed.X1);
            s.Update(300000); // 0.3 秒：不足一个 tick
            int f1 = s.DayFractionPermille;
            Assert.True(f1 > 0);
            ulong hash = s.StateHash();
            s.SetSpeed(SimSpeed.Paused);
            s.Update(5000000);
            Assert.Equal(f1, s.DayFractionPermille);
            Assert.Equal(hash, s.StateHash());
            int p;
            Assert.Equal(0, ResidentView.Phase(100, out p));
            Assert.Equal(1, ResidentView.Phase(275, out p)); Assert.Equal(500, p);
            Assert.Equal(2, ResidentView.Phase(500, out p));
            Assert.Equal(3, ResidentView.Phase(775, out p)); Assert.Equal(500, p);
            Assert.Equal(0, ResidentView.Phase(900, out p));
        }

        [Fact]
        public void Routes_AreContiguous_AndAvoidWaterWhenALandPathExists()
        {
            GameSession s = new GameSession(Content, GameSession.DebugSeed);
            WorldView w = new WorldView(s);
            ResidentView v = new ResidentView(s);
            foreach (ResidentViewModel r in v.Residents)
            {
                int[] route = w.Route(r.HomeCell, r.WorkCell >= 0 ? r.WorkCell : r.HomeCell);
                Assert.Equal(r.HomeCell, route[0]);
                for (int i = 1; i < route.Length; i++)
                    Assert.Equal(1, Math.Abs(w.CellX(route[i]) - w.CellX(route[i - 1])) + Math.Abs(w.CellY(route[i]) - w.CellY(route[i - 1])));
                bool crossesWater = false;
                foreach (int c in route) if (w.TerrainClassAt(c) == TerrainClass.River) crossesWater = true;
                if (crossesWater && w.TerrainClassAt(route[0]) != TerrainClass.River && w.TerrainClassAt(route[route.Length - 1]) != TerrainClass.River)
                    Assert.False(LandPathExists(w, route[0], route[route.Length - 1]), "有陆路时不应穿水");
            }
        }

        private static bool LandPathExists(WorldView w, int from, int to)
        {
            Queue<int> q = new Queue<int>();
            HashSet<int> seen = new HashSet<int> { from };
            q.Enqueue(from);
            while (q.Count > 0)
            {
                int u = q.Dequeue();
                if (u == to) return true;
                int ux = w.CellX(u), uy = w.CellY(u);
                int[][] d = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
                foreach (int[] k in d)
                {
                    int nx = ux + k[0], ny = uy + k[1];
                    if (!w.InBounds(nx, ny)) continue;
                    int c = w.CellOf(nx, ny);
                    if (w.TerrainClassAt(c) == TerrainClass.River || !seen.Add(c)) continue;
                    q.Enqueue(c);
                }
            }
            return false;
        }
    }
}
