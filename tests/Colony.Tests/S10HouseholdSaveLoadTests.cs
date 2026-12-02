using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Outcome;
using Colony.Core.Population;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// S10 读档回归（ADR-0030 附录 B）：孤儿收养把"只有儿童的初始家户"全部移走后，留下 0 成员家户；
    /// 运行时与写存档都允许它，读档却拒绝，导致十六系统生产链路无法读档。
    /// 原复现：seed 31，初始家户 5 = 两个儿童（8 岁、3 岁），第 1 天被收养后为空。
    /// K2.1（DD-012）起开局家户按家庭重组，未成年人都与父母同住，开局不再有"只有儿童的家户"（300 个种子前两年都没有自然出现空家户），
    /// 所以这里用与孤儿收养同一条路径（PopulationModel.MoveToHousehold）在开局把家户 5 的成员全部并入家户 1，构造同样的 0 成员家户。
    /// </summary>
    public class S10HouseholdSaveLoadTests
    {
        private const ulong Seed = 31UL;
        private const int EmptiedHousehold = 5;

        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static void StepDays(Simulation sim, int days)
        {
            sim.Step(days * sim.Config.TicksPerDay);
        }

        /// <summary>人员与家户的双向成员关系：每个已出生的人恰好出现在一个家户的成员表里，且与他的家户 ID 一致；空家户里没有在世者。</summary>
        private static void AssertMembershipInvariant(PopulationOracleView pop)
        {
            int listed = 0;
            for (int h = 1; h <= pop.HouseholdCount; h++)
            {
                int n = pop.HouseholdMemberCount(h);
                int previous = 0;
                for (int i = 0; i < n; i++)
                {
                    int id = pop.HouseholdMemberAt(h, i);
                    Assert.True(id > previous, "成员必须升序");
                    Assert.Equal(h, pop.HouseholdOf(id));
                    previous = id;
                }
                listed += n;
            }
            int born = 0;
            for (int id = 1; id <= pop.PersonCount; id++) { if (pop.HouseholdOf(id) != 0) born++; }
            Assert.Equal(born, listed);
        }

        /// <summary>与孤儿收养同一条路径：把一个家户的在世成员全部搬到另一个家户（只在开局调用）。</summary>
        private static void EmptyHousehold(Simulation sim, int household, int into)
        {
            PopulationSystem ps = null;
            foreach (ISystem s in sim.Systems) if (s is PopulationSystem) ps = (PopulationSystem)s;
            System.Reflection.MethodInfo move = typeof(PopulationModel).GetMethod("MoveToHousehold", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            int n = ps.Model.HouseholdMemberCount(household);
            int[] members = new int[n];
            for (int i = 0; i < n; i++) members[i] = ps.Model.HouseholdMemberAt(household, i);
            foreach (int id in members) move.Invoke(ps.Model, new object[] { id, into });
        }

        private static byte[] Save(Simulation sim)
        {
            return SaveBytes.Save(sim);
        }

        // ---- 1. 复现：根因状态确定性出现 ----

        [Fact]
        public void Seed31_EmptiedHousehold_StaysEmptyAndKeepsItsId()
        {
            Simulation sim = SettlementFactory.Create(Content, Seed, 4);
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            int households = pop.HouseholdCount;
            Assert.True(pop.HouseholdMemberCount(EmptiedHousehold) > 0);
            EmptyHousehold(sim, EmptiedHousehold, 1);
            StepDays(sim, 1);
            Assert.Equal(0, pop.HouseholdMemberCount(EmptiedHousehold));
            // 家户仍然存在（不删除、不重新编号），总数不变
            Assert.Equal(households, pop.HouseholdCount);
            AssertMembershipInvariant(pop);
        }

        // ---- 2–4. 完整十六系统存档 → 读档 → 继续 与 不中断 一致 ----

        private static void AssertSaveLoadContinue(string content)
        {
            Simulation uninterrupted = SettlementFactory.Create(content, Seed, 4);
            Simulation first = SettlementFactory.Create(content, Seed, 4);
            EmptyHousehold(uninterrupted, EmptiedHousehold, 1);
            EmptyHousehold(first, EmptiedHousehold, 1);
            StepDays(uninterrupted, 200);
            StepDays(first, 200);
            Assert.Equal(0, first.Oracle.Get<PopulationOracleView>().HouseholdMemberCount(EmptiedHousehold));

            byte[] bytes = Save(first);
            Simulation loaded = SettlementFactory.Create(content, Seed, 4);
            SaveBytes.Load(loaded, bytes);
            Assert.Equal(first.StateHash(), loaded.StateHash());
            Assert.Equal(bytes, Save(loaded));
            AssertMembershipInvariant(loaded.Oracle.Get<PopulationOracleView>());

            StepDays(uninterrupted, 160);
            StepDays(loaded, 160);
            Assert.Equal(uninterrupted.StateHash(), loaded.StateHash());
            Assert.Equal(Save(uninterrupted), Save(loaded));
        }

        [Fact]
        public void FullChain_SaveLoadContinue_MatchesUninterrupted_WithCalibrationV1()
        {
            AssertSaveLoadContinue(Content);
        }

        [Fact]
        public void FullChain_SaveLoadContinue_MatchesUninterrupted_WithCalibrationZero()
        {
            string dir = Path.Combine(Path.GetTempPath(), "colony-s10-cal0-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                foreach (string file in Directory.GetFiles(Content, "*.json")) File.Copy(file, Path.Combine(dir, Path.GetFileName(file)));
                File.WriteAllText(Path.Combine(dir, "calibration.json"), "{\n  \"respiratory\": {\n    \"aggravate_cold_01c\": 0\n  }\n}\n");
                AssertSaveLoadContinue(dir);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void FullChain_LoadsOnEveryDayOfTheFirstMonth()
        {
            Simulation sim = SettlementFactory.Create(Content, Seed, 4);
            for (int day = 1; day <= 30; day++)
            {
                StepDays(sim, 1);
                Simulation loaded = SettlementFactory.Create(Content, Seed, 4);
                SaveBytes.Load(loaded, Save(sim));
                Assert.Equal(sim.StateHash(), loaded.StateHash());
            }
        }

        // ---- 8. 人口账目残差 ----

        [Fact]
        public void Seed31_OneYear_PopulationResidualIsZero()
        {
            SettlementOutcome o = ScenarioRunner.Run(Content, Scenario.Standard().WithYears(1), Seed);
            Assert.Equal(0, o.BalanceResidual);
        }

        // ---- 7. 读档规则：只有有生命周期（预留位 > 0）的人口允许空家户 ----

        private static int[] Ints(byte[] bytes)
        {
            Assert.Equal(0, bytes.Length % 4);
            int[] v = new int[bytes.Length / 4];
            for (int i = 0; i < v.Length; i++) v[i] = BitConverter.ToInt32(bytes, i * 4);
            return v;
        }

        private static byte[] Bytes(List<int> v)
        {
            byte[] b = new byte[v.Count * 4];
            for (int i = 0; i < v.Count; i++) BitConverter.GetBytes(v[i]).CopyTo(b, i * 4);
            return b;
        }

        /// <summary>把家户 1 的成员全部并入家户 2（成员 ID 仍升序、双向一致），只留下"家户 1 为空"这一处差别。</summary>
        private static byte[] EmptyHouseholdOne(PopulationModel model, bool hasBorn)
        {
            byte[] raw;
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms))
                {
                    model.Serialize(new BinarySerializer(w));
                }
                raw = ms.ToArray();
            }
            int[] v = Ints(raw);
            int skills = v[0];
            int count = v[3];
            int header = hasBorn ? 5 : 4;
            int stride = 6 + skills;
            int h1 = model.HouseholdMemberCount(1);
            int h2 = model.HouseholdMemberCount(2);
            Assert.True(h1 > 0 && h2 > 0);
            // 家户 1 的成员是 1..h1，家户 2 是 h1+1..h1+h2（初始分户按 ID 切块）
            for (int i = 0; i < h1; i++) Assert.Equal(i + 1, model.HouseholdMemberAt(1, i));
            List<int> o = new List<int>();
            for (int i = 0; i < header; i++) o.Add(v[i]);
            for (int p = 0; p < count; p++)
            {
                for (int k = 0; k < stride; k++)
                {
                    int value = v[header + p * stride + k];
                    if (k == 4 && value == 1) value = 2;
                    o.Add(value);
                }
            }
            int at = header + count * stride;
            int households = v[at++];
            o.Add(households);
            at += 1 + h1 + 1 + h2; // 跳过原来的家户 1、2
            o.Add(0);
            o.Add(h1 + h2);
            for (int id = 1; id <= h1 + h2; id++) o.Add(id);
            for (; at < v.Length; at++) o.Add(v[at]);
            return Bytes(o);
        }

        private static void Load(PopulationModel model, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms))
            {
                model.Serialize(new BinarySerializer(r));
            }
        }

        [Fact]
        public void Reader_AcceptsEmptyHousehold_OnlyWhenTheModelHasLifecycleReserve()
        {
            PopulationParams p = PopulationFixture.Params();

            PopulationModel s3a = new PopulationModel(7UL, p);
            byte[] strict = EmptyHouseholdOne(s3a, false);
            InvalidDataException e = Assert.Throws<InvalidDataException>(() => Load(new PopulationModel(7UL, p), strict));
            Assert.Contains("家户成员数量非法", e.Message);

            PopulationModel withReserve = new PopulationModel(7UL, p, 8);
            byte[] relaxed = EmptyHouseholdOne(withReserve, true);
            PopulationModel target = new PopulationModel(7UL, p, 8);
            Load(target, relaxed);
            Assert.Equal(0, target.HouseholdMemberCount(1));
            Assert.Equal(withReserve.HouseholdMemberCount(1) + withReserve.HouseholdMemberCount(2), target.HouseholdMemberCount(2));
        }
    }
}
