using System;
using System.Collections.Generic;
using Colony.Core.Construction;
using Colony.Core.External;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Spatial;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// K4 动态家户（DD-014，ADR-0054）：PopulationSystem.CreateHousehold 是唯一的新建家户入口；
    /// 家户 ID 单调递增、永不复用、不重排、不删除；所有按家户索引的系统一起扩容（不丢数据）；新家户为空、没有住宅；
    /// MoveMemberToHousehold 带校验；存读档保留家户；不建家户时与 K3 相同。
    /// </summary>
    public class K4HouseholdTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static T Sys<T>(GameSession s) where T : class, ISystem
        {
            foreach (ISystem sys in s.Simulation.Systems) { T t = sys as T; if (t != null) return t; }
            throw new InvalidOperationException(typeof(T).Name);
        }

        private static PopulationSystem Pop(GameSession s) { return Sys<PopulationSystem>(s); }

        /// <summary>所有按家户索引的系统的家户数都等于人口的家户数；每个已出生的人恰好在一个家户的成员表里。</summary>
        private static void Invariants(GameSession s)
        {
            PopulationModel pop = Pop(s).Model;
            int n = pop.HouseholdCount;
            Assert.Equal(n + 1, pop.NextHouseholdId);
            Assert.Equal(n, Sys<SpatialSystem>(s).Model.HouseholdCount);
            Assert.Equal(n, Sys<NeedsSystem>(s).Model.HouseholdCount);
            LifecycleModel life = Sys<LifecycleSystem>(s).Model;
            RecordsModel rec = Sys<RecordsSystem>(s).Model;
            ExternalModel ext = Sys<ExternalSystem>(s).Model;
            life.Hardship(n); rec.Stories.Count(n); ext.LastLeaveDay(n); ext.HouseholdPreference(n); // 最后一个家户可访问
            Assert.Throws<ArgumentOutOfRangeException>(() => life.Hardship(n + 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => rec.Stories.Count(n + 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => ext.LastLeaveDay(n + 1));
            int[] seen = new int[pop.PersonCount + 1];
            for (int h = 1; h <= n; h++)
            {
                for (int m = 0; m < pop.HouseholdMemberCount(h); m++)
                {
                    int id = pop.HouseholdMemberAt(h, m);
                    seen[id]++;
                    Assert.Equal(h, pop.HouseholdOf(id));
                }
            }
            for (int id = 1; id <= pop.PersonCount; id++) Assert.Equal(id <= pop.BornCount ? 1 : 0, seen[id]); // 居民不重复、不丢失
        }

        /// <summary>每个家户的全部按家户保存的数据（用于"扩容不改动已有家户"的比较）。</summary>
        private static long[] HouseholdData(GameSession s, int households)
        {
            List<long> v = new List<long>();
            SpatialModel sp = Sys<SpatialSystem>(s).Model;
            NeedsModel nd = Sys<NeedsSystem>(s).Model;
            LifecycleModel life = Sys<LifecycleSystem>(s).Model;
            RecordsModel rec = Sys<RecordsSystem>(s).Model;
            ExternalModel ext = Sys<ExternalSystem>(s).Model;
            PopulationModel pop = Pop(s).Model;
            for (int h = 1; h <= households; h++)
            {
                v.Add(sp.HomeCell(h));
                v.Add(nd.Children(h)); v.Add(nd.Workers(h)); v.Add(nd.Elderly(h)); v.Add(nd.LoadPermille(h)); v.Add(nd.Food(h)); v.Add(nd.Water(h)); v.Add(nd.Fuel(h));
                v.Add(life.Hardship(h)); v.Add(life.BirthsOf(h)); v.Add(life.BereavedOf(h)); v.Add(life.LastEventOf(h)); v.Add(life.FloodHitsOf(h));
                v.Add(rec.Stories.Count(h));
                v.Add(ext.LastLeaveDay(h)); v.Add(ext.HouseholdPreference(h)); v.Add(ext.ScarceBuysOf(h));
                v.Add(pop.HouseholdMemberCount(h));
                for (int m = 0; m < pop.HouseholdMemberCount(h); m++) v.Add(pop.HouseholdMemberAt(h, m));
            }
            return v.ToArray();
        }

        // 1–3 ID 分配

        [Fact]
        public void CreateHousehold_ReturnsTheNextId_Monotonic_AndUnique()
        {
            GameSession s = new GameSession(Content, 3, "normal");
            PopulationModel pop = Pop(s).Model;
            int initial = pop.HouseholdCount;
            Assert.Equal(initial, pop.InitialHouseholdCount);
            HashSet<int> ids = new HashSet<int>();
            for (int i = 1; i <= 5; i++)
            {
                int expected = pop.NextHouseholdId;
                int id = Pop(s).CreateHousehold();
                Assert.Equal(expected, id);
                Assert.Equal(initial + i, id);
                Assert.True(ids.Add(id));
                Assert.Equal(id, pop.HouseholdCount);
                Assert.Equal(id + 1, pop.NextHouseholdId);
            }
            Invariants(s);
        }

        [Fact]
        public void EmptiedHouseholds_AreNeverDeleted_AndIdsAreNeverReused()
        {
            GameSession s = new GameSession(Content, 3, "normal");
            PopulationModel pop = Pop(s).Model;
            int initial = pop.HouseholdCount;
            int fresh = Pop(s).CreateHousehold();
            int[] members = new int[pop.HouseholdMemberCount(1)];
            for (int m = 0; m < members.Length; m++) members[m] = pop.HouseholdMemberAt(1, m);
            foreach (int id in members) if (pop.IsAlive(id)) Assert.Equal(HouseholdMoveResult.Ok, Pop(s).MoveMemberToHousehold(id, fresh));
            Assert.Equal(0, pop.HouseholdMemberCount(1));                 // 开局家户 1 变空
            Assert.Equal(initial + 1, pop.HouseholdCount);                // 不删除、不重排
            s.StepDays(30);
            Assert.Equal(initial + 1, pop.HouseholdCount);
            Assert.Equal(initial + 2, Pop(s).CreateHousehold());          // 不复用 1，也不复用任何已用过的 ID
            Invariants(s);
        }

        [Fact]
        public void CanGrowFarBeyondTheInitialCount_AndThePersonSlots()
        {
            GameSession s = new GameSession(Content, 3, "easy");
            PopulationModel pop = Pop(s).Model;
            int initial = pop.HouseholdCount;
            int target = pop.PersonCount + 20;                            // 比人员位还多
            while (pop.HouseholdCount < target) Pop(s).CreateHousehold();
            Assert.True(pop.HouseholdCount > initial * 10);
            Invariants(s);
            s.StepDays(60);
            Invariants(s);
            GameSession b = new GameSession(Content, 3, "easy");
            b.Load(s.Save());
            Assert.Equal(target, Pop(b).Model.HouseholdCount);
            Assert.Equal(s.StateHash(), b.StateHash());
        }

        // 4–6 扩容与初值

        [Fact]
        public void Expansion_KeepsEveryExistingHouseholdsData_Unchanged()
        {
            GameSession s = new GameSession(Content, 12345, "normal");
            s.StepDays(400);                                              // 让各系统有家户历史（困境、出生、故事）
            int before = Pop(s).Model.HouseholdCount;
            long[] a = HouseholdData(s, before);
            for (int i = 0; i < 50; i++) Pop(s).CreateHousehold();
            Assert.Equal(a, HouseholdData(s, before));
            Invariants(s);
        }

        [Fact]
        public void NewHousehold_IsEmpty_Homeless_AndStartsFromDefaults()
        {
            GameSession s = new GameSession(Content, 12345, "normal");
            s.StepDays(200);
            int h = Pop(s).CreateHousehold();
            SpatialModel sp = Sys<SpatialSystem>(s).Model;
            Assert.Equal(0, Pop(s).Model.HouseholdMemberCount(h));
            Assert.Equal(SpatialModel.NoHome, sp.HomeCell(h));
            Assert.False(sp.HasHome(h));
            Assert.Equal(sp.CenterCell, sp.LocationCell(h));
            for (int old = 1; old <= sp.InitialHouseholdCount; old++) Assert.Equal(sp.HomeCell(old), sp.LocationCell(old));
            NeedsModel nd = Sys<NeedsSystem>(s).Model;
            Assert.Equal(0, nd.Children(h) + nd.Workers(h) + nd.Elderly(h) + nd.Food(h) + nd.Water(h) + nd.Fuel(h) + nd.LoadPermille(h));
            LifecycleModel life = Sys<LifecycleSystem>(s).Model;
            Assert.Equal(0, life.Hardship(h) + life.BirthsOf(h) + life.BereavedOf(h) + life.LastEventOf(h) + life.FloodHitsOf(h));
            Assert.Equal(0, Sys<RecordsSystem>(s).Model.Stories.Count(h));
            ExternalModel ext = Sys<ExternalSystem>(s).Model;
            Assert.Equal(-1, ext.LastLeaveDay(h));
            Assert.Equal(-1, ext.HouseholdPreference(h));
            Assert.Equal(0, ext.ScarceBuysOf(h));
            HousingPlayerView housing = s.Simulation.Player.Get<HousingPlayerView>();
            housing.Refresh();
            Assert.Equal(-1, housing.HomeOf(h));                          // 不分配住宅
            Assert.Equal(sp.InitialHouseholdCount, housing.HouseCount - housing.BuiltHouses); // 开局住宅数不变
        }

        [Fact]
        public void TheSimulationKeepsRunning_WithManyEmptyHouseholds()
        {
            GameSession s = new GameSession(Content, 7, "hard");
            for (int i = 0; i < 100; i++) Pop(s).CreateHousehold();
            s.StepDays(2 * 360);
            Invariants(s);
            for (int h = Pop(s).Model.InitialHouseholdCount + 1; h <= Pop(s).Model.HouseholdCount; h++)
                Assert.Equal(SpatialModel.NoHome, Sys<SpatialSystem>(s).Model.HomeCell(h)); // 运行中不会自动分配住宅
        }

        // 7–10 存读档

        [Fact]
        public void SaveLoad_KeepsEmptyHouseholds_TheirIds_AndContinuesIdentically()
        {
            GameSession a = new GameSession(Content, 12345, "normal");
            a.StepDays(90);
            for (int i = 0; i < 10; i++) Pop(a).CreateHousehold();
            int count = Pop(a).Model.HouseholdCount;
            GameSession b = new GameSession(Content, 12345, "normal");   // 新会话只有开局家户
            b.Load(a.Save());
            Assert.Equal(count, Pop(b).Model.HouseholdCount);
            Assert.Equal(count + 1, Pop(b).Model.NextHouseholdId);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(HouseholdData(a, count), HouseholdData(b, count));
            Invariants(b);
            Assert.Equal(Pop(a).CreateHousehold(), Pop(b).CreateHousehold()); // 读档后下一个 ID 相同
            a.StepDays(360); b.StepDays(360);
            Assert.Equal(a.StateHash(), b.StateHash());
        }

        [Fact]
        public void Loading_ASaveWithFewerHouseholds_ShrinksBackToTheSavedState()
        {
            GameSession a = new GameSession(Content, 5, "normal");
            a.StepDays(60);
            byte[] save = a.Save();
            int count = Pop(a).Model.HouseholdCount;
            GameSession b = new GameSession(Content, 5, "normal");
            for (int i = 0; i < 7; i++) Pop(b).CreateHousehold();
            b.StepDays(10);
            b.Load(save);
            Assert.Equal(count, Pop(b).Model.HouseholdCount);
            Assert.Equal(a.StateHash(), b.StateHash());
            Invariants(b);
            a.StepDays(200); b.StepDays(200);
            Assert.Equal(a.StateHash(), b.StateHash());
        }

        [Fact]
        public void SaveLoad_RightAfterAMove_IsConsistent()
        {
            GameSession a = new GameSession(Content, 12345, "normal");
            a.StepDays(45);
            int h = Pop(a).CreateHousehold();
            int person = Pop(a).Model.HouseholdMemberAt(2, 0);
            Assert.Equal(HouseholdMoveResult.Ok, Pop(a).MoveMemberToHousehold(person, h));
            GameSession b = new GameSession(Content, 12345, "normal");
            b.Load(a.Save());                                             // 需求已立即重算：读档校验通过
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(h, Pop(b).Model.HouseholdOf(person));
            a.StepDays(180); b.StepDays(180);
            Assert.Equal(a.StateHash(), b.StateHash());
        }

        [Fact]
        public void SaveBytes_WithoutNewHouseholds_DoNotDependOnK4()
        {
            // 不建家户时，读档再存档的字节完全相同（家户数仍等于开局家户数，格式没有新增字段）
            GameSession a = new GameSession(Content, 31, "normal");
            a.StepDays(120);
            byte[] save = a.Save();
            GameSession b = new GameSession(Content, 31, "normal");
            b.Load(save);
            Assert.Equal(save, b.Save());
            Assert.Equal(Pop(a).Model.InitialHouseholdCount, Pop(b).Model.HouseholdCount);
        }

        // 11–13 成员移动

        [Fact]
        public void MoveMember_IsValidated_AndInvalidMovesChangeNothing()
        {
            GameSession s = new GameSession(Content, 3, "normal");
            PopulationSystem ps = Pop(s);
            int h = ps.CreateHousehold();
            ulong hash = s.StateHash();
            int person = ps.Model.HouseholdMemberAt(1, 0);
            Assert.Equal(HouseholdMoveResult.InvalidPerson, ps.MoveMemberToHousehold(0, h));
            Assert.Equal(HouseholdMoveResult.InvalidPerson, ps.MoveMemberToHousehold(ps.Model.BornCount + 1, h)); // 未出生的预留位
            Assert.Equal(HouseholdMoveResult.InvalidHousehold, ps.MoveMemberToHousehold(person, 0));
            Assert.Equal(HouseholdMoveResult.InvalidHousehold, ps.MoveMemberToHousehold(person, h + 1)); // 还没建立的家户
            Assert.Equal(HouseholdMoveResult.SameHousehold, ps.MoveMemberToHousehold(person, 1));
            Assert.Equal(hash, s.StateHash());
            // 已死亡的人
            int dead = 0;
            for (int d = 0; d < 10 * 360 && dead == 0; d += 30)
            {
                s.StepDays(30);
                for (int id = 1; id <= ps.Model.BornCount && dead == 0; id++) if (!ps.Model.IsAlive(id)) dead = id;
            }
            Assert.True(dead > 0);
            int was = ps.Model.HouseholdOf(dead);
            Assert.Equal(HouseholdMoveResult.NotAlive, ps.MoveMemberToHousehold(dead, h));
            Assert.Equal(was, ps.Model.HouseholdOf(dead));
        }

        [Fact]
        public void MoveMember_ChangesOnlyTheHousehold_NotKinship_Age_Skills_OrJob()
        {
            GameSession s = new GameSession(Content, 12345, "normal");
            s.StepDays(30);
            PopulationSystem ps = Pop(s);
            PopulationModel pop = ps.Model;
            int h = ps.CreateHousehold();
            int person = pop.HouseholdMemberAt(3, 0);
            int from = pop.HouseholdOf(person);
            ulong kin = ps.Kinship.Digest();
            int age = pop.AgeDays(person), job = pop.JobOf(person), skill = pop.Skill(person, 0), partner = ps.Kinship.ActivePartner(person);
            int fromCount = pop.HouseholdMemberCount(from);
            Assert.Equal(HouseholdMoveResult.Ok, ps.MoveMemberToHousehold(person, h));
            Assert.Equal(h, pop.HouseholdOf(person));
            Assert.Equal(1, pop.HouseholdMemberCount(h));
            Assert.Equal(fromCount - 1, pop.HouseholdMemberCount(from));
            Assert.Equal(kin, ps.Kinship.Digest());                       // 亲属关系不变
            Assert.Equal(partner, ps.Kinship.ActivePartner(person));
            Assert.Equal(age, pop.AgeDays(person));
            Assert.Equal(job, pop.JobOf(person));
            Assert.Equal(skill, pop.Skill(person, 0));
            NeedsModel nd = Sys<NeedsSystem>(s).Model;
            Assert.Equal(1, nd.Children(h) + nd.Workers(h) + nd.Elderly(h)); // 需求立即重算
            HousingPlayerView housing = s.Simulation.Player.Get<HousingPlayerView>();
            housing.Refresh();
            Assert.Equal(1, housing.UnhousedResidents);                   // 新家户没有住宅
            Invariants(s);
        }

        [Fact]
        public void PeopleInAHomelessHousehold_StillLiveFromTheCenter()
        {
            GameSession s = new GameSession(Content, 12345, "normal");
            PopulationSystem ps = Pop(s);
            int h = ps.CreateHousehold();
            int person = ps.Model.HouseholdMemberAt(1, 0);
            ps.MoveMemberToHousehold(person, h);
            WorkforceModelProbe(s, person);
            s.StepDays(360);
            Invariants(s);
        }

        private static void WorkforceModelProbe(GameSession s, int person)
        {
            SpatialModel sp = Sys<SpatialSystem>(s).Model;
            Colony.Core.Workforce.WorkforceModel wf = Sys<Colony.Core.Workforce.WorkforceSystem>(s).Model;
            int job = 1;
            Assert.Equal(sp.Distance(sp.CenterCell, sp.WorkplaceCell(job)), wf.DistanceTo(person, job)); // 上工距离从中心算
        }

        // 14–15 K3 与确定性

        [Fact]
        public void K3Newborns_StayInTheirParentsHousehold_WhenOtherHouseholdsExist()
        {
            GameSession s = new GameSession(Content, 12345, "normal");
            PopulationSystem ps = Pop(s);
            int initialBorn = ps.Model.BornCount;
            for (int i = 0; i < 10; i++) ps.CreateHousehold();
            LifecycleOracleView life = s.Simulation.Oracle.Get<LifecycleOracleView>();
            for (int d = 0; d < 5 * 360 && life.BirthsTotal < 2; d += 30) s.StepDays(30);
            Assert.True(life.BirthsTotal >= 1);
            int checkedBabies = 0;
            for (int baby = initialBorn + 1; baby <= ps.Model.BornCount; baby++)
            {
                int[] parents = ps.Kinship.BiologicalParents(baby);
                if (parents.Length != 2) continue;                        // 外来落户的人没有生父母
                int mother = ps.Kinship.SexOf(parents[0]) == BiologicalSex.Female ? parents[0] : parents[1];
                if (!ps.Model.IsAlive(baby) || !ps.Model.IsAlive(mother)) continue;
                Assert.Equal(ps.Model.HouseholdOf(mother), ps.Model.HouseholdOf(baby));
                Assert.True(ps.Model.HouseholdOf(baby) <= ps.Model.InitialHouseholdCount); // 新生儿不会进入新建的空家户
                checkedBabies++;
            }
            Assert.True(checkedBabies > 0);
            Invariants(s);
        }

        [Fact]
        public void SameSeed_SameCreationSchedule_SameState()
        {
            GameSession a = new GameSession(Content, 9, "hard"), b = new GameSession(Content, 9, "hard");
            for (int step = 0; step < 6; step++)
            {
                for (int i = 0; i <= step; i++) { Assert.Equal(Pop(a).CreateHousehold(), Pop(b).CreateHousehold()); }
                a.StepDays(60); b.StepDays(60);
                Assert.Equal(a.StateHash(), b.StateHash());
            }
            Invariants(a);
        }

        [Fact]
        public void Residents_AreNeitherDuplicatedNorLost_ThroughCreationMovesAndYears()
        {
            GameSession s = new GameSession(Content, 21, "normal");
            PopulationSystem ps = Pop(s);
            for (int round = 0; round < 8; round++)
            {
                int h = ps.CreateHousehold();
                for (int id = 1 + round; id <= ps.Model.BornCount; id += 9)
                    if (ps.Model.IsAlive(id) && ps.Model.HouseholdOf(id) != h) Assert.Equal(HouseholdMoveResult.Ok, ps.MoveMemberToHousehold(id, h));
                s.StepDays(90);
                Invariants(s);
            }
        }

        // 16–18 统一权威、编排、与 K3 一致

        [Fact]
        public void EveryHouseholdIndexedSystem_IsRegistered_AndFollowsThePopulationCount()
        {
            GameSession s = new GameSession(Content, 3, "normal");
            for (int i = 0; i < 3; i++)
            {
                Pop(s).CreateHousehold();
                Invariants(s);                                            // 空间、需求、生命周期、记录、外部世界同步扩容
            }
            ObservableFactsPlayerViewCheck(s);
        }

        private static void ObservableFactsPlayerViewCheck(GameSession s)
        {
            Colony.Core.Observable.ObservableFactsPlayerView facts = s.Simulation.Player.Get<Colony.Core.Observable.ObservableFactsPlayerView>();
            if (facts == null) return;
            Assert.Equal(Pop(s).Model.HouseholdCount, facts.HouseholdCount);
        }

        [Fact]
        public void EventsAndStories_CanReferenceANewHousehold()
        {
            GameSession s = new GameSession(Content, 3, "normal");
            int h = Pop(s).CreateHousehold();
            RecordsModel rec = Sys<RecordsSystem>(s).Model;
            int before = rec.Log.Count;
            rec.Log.Append(0, EventType.Flood, h, new int[0], 0, 0); // 地点 = 新家户 ID：上限已扩大
            Assert.Equal(before + 1, rec.Log.Count);
            Assert.Throws<ArgumentException>(() => rec.Log.Append(0, EventType.Flood, h + 1, new int[0], 0, 0));
            GameSession b = new GameSession(Content, 3, "normal");
            b.Load(s.Save());
            Assert.Equal(s.StateHash(), b.StateHash());
        }

        [Fact]
        public void WithoutCreatingHouseholds_TheRegistrationChangesNothing()
        {
            // 只注册、不建家户：两局完全相同；家户数始终等于开局家户数（K3 的回归见 ADR-0054 的 100 种子对比）
            GameSession a = new GameSession(Content, 44, "normal"), b = new GameSession(Content, 44, "normal");
            a.StepDays(2 * 360); b.StepDays(2 * 360);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(Pop(a).Model.InitialHouseholdCount, Pop(a).Model.HouseholdCount);
            Assert.Equal(Pop(a).Model.InitialHouseholdCount, Sys<SpatialSystem>(a).Model.InitialHouseholdCount);
            Invariants(a);
        }
    }
}
