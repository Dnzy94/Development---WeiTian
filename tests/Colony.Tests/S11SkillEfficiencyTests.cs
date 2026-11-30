using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// S11.2 技能 → 工作速度：曲线（单调、边际递减、端点）、只用对应专业的技能、缩短工时而不改变每批投入与产量、
    /// 不足一天的工作余额（确定、存档）、未接入或中性曲线时逐字节不变。数值是暂定的，这里测机制与不变量。
    /// </summary>
    public class S11SkillEfficiencyTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }
        private static string FixturePath { get { return RepoPaths.Combine("tests", "Fixtures", "skill_efficiency_v0", "skill_efficiency.json"); } }

        private static SkillEfficiencyParams Curve() { return SkillEfficiencyParamFile.Read(FixturePath); }

        /// <summary>受控曲线：技能 0 = 1.0×，技能 100 及以上都是 speed。</summary>
        private static SkillEfficiencyParams Flat(int speed)
        {
            SkillEfficiencyParams p = SkillEfficiencyParams.Neutral();
            for (int i = 1; i < SkillEfficiencyParams.Points; i++) p.SpeedAt[i] = speed;
            return p;
        }

        // ---------- 1–5 曲线 ----------

        [Fact]
        public void Curve_EndpointsAndTableValues_MatchTheS112Design()
        {
            SkillEfficiencyParams c = Curve();
            int[] expected = { 1000, 1178, 1299, 1405, 1503, 1595, 1682, 1765, 1846, 1924, 2000 };
            for (int i = 0; i < expected.Length; i++) Assert.Equal(expected[i], c.SpeedPermille(i * 100));
            Assert.Equal(1000, c.SpeedPermille(0));
            Assert.Equal(1924, c.SpeedPermille(900));
            Assert.Equal(2000, c.SpeedPermille(1000));
            Assert.Equal(1089, c.SpeedPermille(50));   // 1000 + 178 × 50 / 100
            Assert.Equal(1962, c.SpeedPermille(950));  // 1924 + 76 × 50 / 100
        }

        [Fact]
        public void Curve_IsMonotonic_AndMarginalGainsDiminish()
        {
            SkillEfficiencyParams c = Curve();
            for (int s = 1; s <= 1000; s++) Assert.True(c.SpeedPermille(s) >= c.SpeedPermille(s - 1), "技能越高速度不能更低: " + s);
            for (int i = 2; i < SkillEfficiencyParams.Points; i++)
            {
                int before = c.SpeedAt[i - 1] - c.SpeedAt[i - 2];
                int now = c.SpeedAt[i] - c.SpeedAt[i - 1];
                Assert.True(now <= before, "边际收益应递减: 区间 " + i);
            }
            // 技能越高，完成同一批（d 天工作量）所需的工作日数不会更多
            for (int s = 1; s <= 1000; s++)
            {
                long daysPrev = (2000L + c.SpeedPermille(s - 1) - 1) / c.SpeedPermille(s - 1);
                long daysNow = (2000L + c.SpeedPermille(s) - 1) / c.SpeedPermille(s);
                Assert.True(daysNow <= daysPrev);
            }
        }

        [Fact]
        public void NormalPeopleTopOutAt900_TalentedReach1000()
        {
            Assert.Equal(900, EducationParamFile.Read(Path.Combine(Content, "education.json")).SkillCap);
            Assert.Equal(1000, TalentParamFile.Read(Path.Combine(Content, "talent.json")).SkillCap);
            SkillEfficiencyParams c = SkillEfficiencyParamFile.Read(Path.Combine(Content, "skill_efficiency.json"));
            Assert.Equal(1924, c.SpeedPermille(900));
            Assert.Equal(2000, c.SpeedPermille(1000));
        }

        // ---------- 参数文件 ----------

        [Fact]
        public void ParamFile_IsRegisteredExactly_ContentEqualsFrozenFixture_AndRejectsBadValues()
        {
            JObject root = JObject.Parse(File.ReadAllText(FixturePath));
            List<string> leaves = SkillEfficiencyParamFile.LeafPaths(root);
            List<string> registered = new List<string>(SkillEfficiencyParamFile.RegisteredPaths());
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
            Assert.Equal(File.ReadAllText(FixturePath), File.ReadAllText(Path.Combine(Content, "skill_efficiency.json")));

            JObject bad = (JObject)root.DeepClone();
            bad["curve"]["s0"] = 1100;
            Assert.Throws<ArgumentException>(() => SkillEfficiencyParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            bad["curve"]["s500"] = 1000; // 下降
            Assert.Throws<ArgumentException>(() => SkillEfficiencyParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            bad["curve"]["s1000"] = 5001;
            Assert.Throws<ArgumentException>(() => SkillEfficiencyParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            ((JObject)bad["curve"]).Remove("s300");
            Assert.Throws<InvalidDataException>(() => SkillEfficiencyParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            bad["curve"]["s1100"] = 2000;
            Assert.Throws<InvalidDataException>(() => SkillEfficiencyParamFile.Parse(bad));
            Assert.True(SkillEfficiencyParams.Neutral().IsNeutral);
        }

        // ---------- 工坊：受控模型 ----------

        private sealed class Bench
        {
            public WorkshopModel Model;
            public ResourceModel Resources;
            public PopulationModel Pop;
            public int[][] Workers;
            public WorkshopParams Params;
        }

        /// <summary>只有一张燃料订单（自动排单全部关闭），一个伐木工，原料充足。夹具燃料配方：1 人、2 天、3 木材 → 4 燃料。</summary>
        private static Bench NewBench(SkillEfficiencyParams efficiency, int person, int batches)
        {
            Bench b = new Bench();
            b.Params = S5Fixture.Workshop();
            for (int r = 0; r < Craft.Count; r++) b.Params.Target[r] = 0;
            b.Model = new WorkshopModel(b.Params);
            if (efficiency != null) b.Model.SetSkillEfficiency(efficiency);
            b.Resources = S5Fixture.NewResources();
            b.Resources.Produce(ResourceKind.Timber, 600000);
            b.Pop = new PopulationModel(21UL, PopulationFixture.Params());
            b.Workers = new int[Job.Count + 1][];
            for (int j = 0; j <= Job.Count; j++) b.Workers[j] = new int[0];
            b.Workers[Job.Forestry] = new int[] { person };
            Assert.True(b.Model.Enqueue(Craft.BurnFuel, batches));
            return b;
        }

        private static void Run(Bench b, int days)
        {
            for (int d = 0; d < days; d++) b.Model.StepDay(b.Resources, b.Pop, b.Workers);
        }

        private static int PersonWithForestrySkillAtLeast(PopulationModel pop, int min)
        {
            for (int id = 1; id <= pop.PersonCount; id++) { if (pop.Skill(id, Job.Forestry - 1) >= min) return id; }
            throw new InvalidOperationException("夹具里没有足够技能的人");
        }

        private static int PersonWithForestrySkillBelow(PopulationModel pop, int max)
        {
            for (int id = 1; id <= pop.PersonCount; id++) { if (pop.Skill(id, Job.Forestry - 1) < max) return id; }
            throw new InvalidOperationException("夹具里没有低技能的人");
        }

        [Fact]
        public void NeutralCurve_IsIdenticalToNoEfficiency()
        {
            PopulationModel probe = new PopulationModel(21UL, PopulationFixture.Params());
            int person = PersonWithForestrySkillAtLeast(probe, 100);
            Bench none = NewBench(null, person, 30);
            Bench neutral = NewBench(SkillEfficiencyParams.Neutral(), person, 30);
            for (int d = 0; d < 40; d++)
            {
                Run(none, 1);
                Run(neutral, 1);
                Assert.Equal(none.Resources.Digest(), neutral.Resources.Digest());
                Assert.Equal(none.Model.BatchesDone(Craft.BurnFuel), neutral.Model.BatchesDone(Craft.BurnFuel));
                if (none.Model.QueueLength > 0) Assert.Equal(none.Model.OrderProgress(0), neutral.Model.OrderProgress(0));
                if (neutral.Model.QueueLength > 0) Assert.Equal(0, neutral.Model.OrderCredit(0));
            }
        }

        [Fact]
        public void HigherSkill_ShortensWorkTime_InputsAndOutputPerBatchUnchanged()
        {
            PopulationModel probe = new PopulationModel(21UL, PopulationFixture.Params());
            int skilled = PersonWithForestrySkillAtLeast(probe, 100);
            Bench slow = NewBench(null, skilled, 50);
            Bench fast = NewBench(Flat(2000), skilled, 50);
            Run(slow, 20);
            Run(fast, 20);
            Assert.Equal(10, slow.Model.BatchesDone(Craft.BurnFuel));   // 2 天一批
            Assert.Equal(20, fast.Model.BatchesDone(Craft.BurnFuel));   // 2.0× → 1 天一批
            WorkshopParams p = fast.Params;
            foreach (Bench b in new[] { slow, fast })
            {
                int done = b.Model.BatchesDone(Craft.BurnFuel);
                Assert.Equal((long)done * p.OutQty[Craft.BurnFuel], b.Resources.Produced(ResourceKind.Fuel) - S5Fixture.NewResources().Produced(ResourceKind.Fuel));
            }
            // 每批原料不变：消耗的木材 = 开工批数 × 每批原料（完成或正在做的批）
            long slowTimber = 600000 + S5Fixture.NewResources().Stock(ResourceKind.Timber) - slow.Resources.Stock(ResourceKind.Timber);
            long fastTimber = 600000 + S5Fixture.NewResources().Stock(ResourceKind.Timber) - fast.Resources.Stock(ResourceKind.Timber);
            Assert.Equal(0, slowTimber % p.In1Qty[Craft.BurnFuel]);
            Assert.Equal(0, fastTimber % p.In1Qty[Craft.BurnFuel]);
            Assert.True(fastTimber / p.In1Qty[Craft.BurnFuel] - fast.Model.BatchesDone(Craft.BurnFuel) <= 1);
        }

        [Fact]
        public void FractionalSpeed_IsNotTruncated_AndCarriesAcrossDays()
        {
            PopulationModel probe = new PopulationModel(21UL, PopulationFixture.Params());
            int skilled = PersonWithForestrySkillAtLeast(probe, 100);
            Bench b = NewBench(Flat(1500), skilled, 50);
            // 1.5 天工作/日，一批 2 天：第 1 天 1.5；第 2 天 3.0 → 完成 1 批、余 1.0 当天开下一批；第 3 天 2.5 → 完成、余 0.5；第 4 天 2.0 → 完成
            Run(b, 1);
            Assert.Equal(0, b.Model.BatchesDone(Craft.BurnFuel));
            Assert.Equal(1, b.Model.OrderProgress(0));
            Assert.Equal(500, b.Model.OrderCredit(0));
            Run(b, 1);
            Assert.Equal(1, b.Model.BatchesDone(Craft.BurnFuel));
            Assert.Equal(1, b.Model.OrderProgress(0));
            Assert.Equal(0, b.Model.OrderCredit(0));
            Run(b, 2);
            Assert.Equal(3, b.Model.BatchesDone(Craft.BurnFuel));
            Run(b, 36);
            Assert.Equal(30, b.Model.BatchesDone(Craft.BurnFuel)); // 40 天 × 1.5 / 2
        }

        [Fact]
        public void CrewSpeed_UsesOnlyTheRecipesOwnSkill()
        {
            PopulationModel pop = new PopulationModel(21UL, PopulationFixture.Params());
            WorkshopModel m = new WorkshopModel(S5Fixture.Workshop());
            SkillEfficiencyParams c = Curve();
            m.SetSkillEfficiency(c);
            bool foundDifferent = false;
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                int forestry = pop.Skill(id, Job.Forestry - 1);
                int textile = pop.Skill(id, Job.Textile - 1);
                Assert.Equal(c.SpeedPermille(forestry), m.CrewSpeed(Craft.BurnFuel, new[] { id }, pop));
                Assert.Equal(c.SpeedPermille(textile), m.CrewSpeed(Craft.SpinCloth, new[] { id }, pop));
                if (c.SpeedPermille(forestry) != c.SpeedPermille(textile)) foundDifferent = true;
            }
            Assert.True(foundDifferent);
        }

        [Fact]
        public void LowSkill_CloseToBaseSpeed_HighSkill_Faster()
        {
            PopulationModel probe = new PopulationModel(21UL, PopulationFixture.Params());
            int low = PersonWithForestrySkillBelow(probe, 30);
            int high = PersonWithForestrySkillAtLeast(probe, 200);
            Bench a = NewBench(Curve(), low, 50);
            Bench b = NewBench(Curve(), high, 50);
            Run(a, 60);
            Run(b, 60);
            Assert.True(b.Model.BatchesDone(Craft.BurnFuel) > a.Model.BatchesDone(Craft.BurnFuel));
        }

        [Fact]
        public void SameDayRestart_NeedsInputs_OtherwiseLeftoverIsDropped()
        {
            PopulationModel probe = new PopulationModel(21UL, PopulationFixture.Params());
            int skilled = PersonWithForestrySkillAtLeast(probe, 100);
            Bench b = NewBench(Flat(2000), skilled, 50);
            // 把木材取到只够一批
            long extra = b.Resources.Stock(ResourceKind.Timber) - b.Params.In1Qty[Craft.BurnFuel];
            b.Resources.TakeUpTo(ResourceKind.Timber, extra, FlowCause.OutOther, false);
            Run(b, 3);
            Assert.Equal(1, b.Model.BatchesDone(Craft.BurnFuel));
            Assert.True(b.Resources.Stock(ResourceKind.Timber) >= 0);
            Assert.Equal(0, b.Model.OrderCredit(0));
            Assert.Equal(0, b.Model.OrderProgress(0));
        }

        [Fact]
        public void ModelSaveLoad_WithCredit_ContinuesIdentically()
        {
            PopulationModel probe = new PopulationModel(21UL, PopulationFixture.Params());
            int skilled = PersonWithForestrySkillAtLeast(probe, 100);
            Bench a = NewBench(Flat(1300), skilled, 50);
            Bench d = NewBench(Flat(1300), skilled, 50);
            Run(a, 3);
            Run(d, 3);
            Assert.True(a.Model.OrderCredit(0) > 0, "第 3 天应当有不足一天的工作余额");
            Assert.Equal(a.Model.Digest(), d.Model.Digest());
            byte[] bytes;
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms)) a.Model.Serialize(new BinarySerializer(w));
                bytes = ms.ToArray();
            }
            WorkshopModel loaded = new WorkshopModel(d.Params);
            loaded.SetSkillEfficiency(Flat(1300));
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms)) loaded.Serialize(new BinarySerializer(r));
            Assert.Equal(a.Model.Digest(), loaded.Digest());
            Assert.Equal(a.Model.OrderCredit(0), loaded.OrderCredit(0));
            d.Model = loaded;
            Run(a, 10);
            Run(d, 10);
            Assert.Equal(a.Model.Digest(), d.Model.Digest());
            Assert.Equal(a.Resources.Digest(), d.Resources.Digest());
        }

        // ---------- 链路：农事、中性、存档 ----------

        private static S9Chain Chain(ulong seed, SkillEfficiencyParams efficiency)
        {
            return S9Fixture.BuildChain(seed, 4, S7Fixture.Lifecycle(), HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 0, null, efficiency);
        }

        [Fact]
        public void NeutralCurve_LeavesTheFrozenS9ChainOutcomeUnchanged()
        {
            S9Chain plain = Chain(17UL, null);
            S9Chain neutral = Chain(17UL, SkillEfficiencyParams.Neutral());
            plain.Sim.Step(4 * 400);
            neutral.Sim.Step(4 * 400);
            Assert.Equal(plain.Sim.Oracle.Get<PopulationOracleView>().Digest(), neutral.Sim.Oracle.Get<PopulationOracleView>().Digest());
            Assert.Equal(plain.Storage.Resources.Digest(), neutral.Storage.Resources.Digest());
            Assert.Equal(plain.Sim.Oracle.Get<EducationOracleView>().Digest(), neutral.Sim.Oracle.Get<EducationOracleView>().Digest());
        }

        [Fact]
        public void FarmLabor_ScalesWithFarmingSkillOnly()
        {
            S9Chain plain = Chain(19UL, null);
            S9Chain fast = Chain(19UL, Flat(2000));
            plain.Sim.Step(4 * 5);
            fast.Sim.Step(4 * 5);
            int actions = 2;
            int[] a = plain.Workforce.Model.FarmLabor(plain.Agriculture.Model, actions);
            int[] b = fast.Workforce.Model.FarmLabor(fast.Agriculture.Model, actions);
            long sa = 0, sb = 0;
            for (int i = 0; i < a.Length; i++) { sa += a[i]; sb += b[i]; }
            Assert.True(sa > 0);
            Assert.True(sb > sa, "农业技能 ≥ 100 的农民在 2.0× 曲线下劳动点应更多");
            Assert.True(sb <= 2 * sa + a.Length);
        }

        [Fact]
        public void ChainSaveLoadContinue_WithEfficiency_MatchesUninterrupted_AndOtherCurvesAreRejected()
        {
            S9Chain uninterrupted = Chain(23UL, Curve());
            S9Chain first = Chain(23UL, Curve());
            uninterrupted.Sim.Step(4 * 150);
            first.Sim.Step(4 * 150);
            byte[] bytes = SaveBytes.Save(first.Sim);
            S9Chain loaded = Chain(23UL, Curve());
            SaveBytes.Load(loaded.Sim, bytes);
            Assert.Equal(first.Sim.StateHash(), loaded.Sim.StateHash());
            uninterrupted.Sim.Step(4 * 150);
            loaded.Sim.Step(4 * 150);
            Assert.Equal(uninterrupted.Sim.StateHash(), loaded.Sim.StateHash());

            S9Chain other = Chain(23UL, Flat(1500));
            Assert.ThrowsAny<Exception>(() => SaveBytes.Load(other.Sim, bytes));
            S9Chain none = Chain(23UL, null);
            Assert.ThrowsAny<Exception>(() => SaveBytes.Load(none.Sim, bytes));
        }

        [Fact]
        public void ProductionChain_IsDeterministic_AndReplayMatches()
        {
            Simulation a = SettlementFactory.Create(Content, 41UL, 4);
            Simulation b = SettlementFactory.Create(Content, 41UL, 4);
            a.Enqueue(new WorkshopOrderCommand(Craft.BurnFuel, 20));
            b.Enqueue(new WorkshopOrderCommand(Craft.BurnFuel, 20));
            a.Step(4 * 200);
            b.Step(4 * 200);
            Assert.Equal(a.StateHash(), b.StateHash());
            Simulation replayed = ReplayRunner.Replay(() => SettlementFactory.Create(Content, 41UL, 4), a.CommandLog, a.Tick, null);
            Assert.Equal(a.StateHash(), replayed.StateHash());
        }
    }
}
