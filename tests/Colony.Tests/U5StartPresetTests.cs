using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.World;
using Colony.IO;
using Colony.Runtime;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>U5 开局预设（Easy 15 / Normal 25 / Hard 35）：实际 Core 状态、legacy 不变、存读档、回放、确定性、解析严格。</summary>
    public class U5StartPresetTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        [Theory]
        [InlineData("easy", 15)]
        [InlineData("normal", 25)]
        [InlineData("hard", 35)]
        public void Preset_SetsTheActualStartingPopulation_Stocks_AndTargets(string name, int population)
        {
            StartPreset p = StartPresetFile.Load(Content, name);
            for (ulong seed = 1; seed <= 5; seed++)
            {
                GameSession s = new GameSession(Content, seed, name);
                Assert.Equal(name, s.PresetName);
                PopulationOracleView pop = s.Simulation.Oracle.Get<PopulationOracleView>();
                StorageOracleView st = s.Simulation.Oracle.Get<StorageOracleView>();
                WorkforceOracleView wf = s.Simulation.Oracle.Get<WorkforceOracleView>();
                Assert.Equal(population, pop.AliveCount);                    // 实际 Core 状态，不是界面文字
                foreach (var kv in p.Stock) Assert.Equal(kv.Value, st.Stock(kv.Key));
                for (int j = 1; j <= Job.Count; j++) Assert.Equal(p.Quota[j], wf.Quota(j));
                if (p.AgeMinYears >= 0)
                    for (int id = 1; id <= pop.PersonCount; id++)
                        if (pop.IsAlive(id)) Assert.InRange(pop.AgeDays(id) / 360, p.AgeMinYears, p.AgeMaxYears);
            }
        }

        [Fact]
        public void DefaultPreset_IsNormal25()
        {
            StartPresetSet set = StartPresetFile.Read(Content);
            Assert.Equal("normal", set.Default);
            Assert.Equal(25, set.Get(set.Default).Population);
            Assert.Equal(new[] { "easy", "normal", "hard" }, new[] { set.Presets[0].Name, set.Presets[1].Name, set.Presets[2].Name });
            Assert.True(set.Get("easy").Population < set.Get("normal").Population && set.Get("normal").Population < set.Get("hard").Population);
        }

        [Fact]
        public void LegacyPreset_IsExactlyThePreviousGame()
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                TerrainData t1, t2;
                Simulation a = SettlementFactory.Create(Content, seed, 4, out t1);
                Simulation b = SettlementFactory.Create(Content, seed, 4, true, StartPreset.LegacyPreset(), out t2);
                GameSession c = new GameSession(Content, seed);
                Assert.Equal(StartPreset.Legacy, c.PresetName);
                a.Step(360 * 4); b.Step(360 * 4); c.StepDays(360);
                Assert.Equal(a.StateHash(), b.StateHash());
                Assert.Equal(a.StateHash(), c.StateHash());
                // legacy 存档没有封套，与 U4 的 Core 存档字节相同
                byte[] save = c.Save();
                using (MemoryStream ms = new MemoryStream()) { SaveFile.Write(c.Simulation, ms); Assert.Equal(ms.ToArray(), save); }
            }
        }

        [Fact]
        public void PresetSave_CarriesThePreset_LoadsIntoAnySession_AndContinuesIdentically()
        {
            GameSession hard = new GameSession(Content, 7, "hard");
            hard.StepDays(40);
            byte[] save = hard.Save();
            int offset;
            Assert.Equal("hard", GameSession.PresetOfSave(save, out offset));
            Assert.True(offset > 0);
            ulong hash = hard.StateHash();

            GameSession other = new GameSession(Content, 7);              // legacy 会话读入 Hard 存档
            other.Load(save);
            Assert.Equal("hard", other.PresetName);
            Assert.Equal(hash, other.StateHash());
            Assert.Equal(hard.Simulation.Oracle.Get<PopulationOracleView>().AliveCount, other.Simulation.Oracle.Get<PopulationOracleView>().AliveCount);
            hard.StepDays(60); other.StepDays(60);
            Assert.Equal(hard.StateHash(), other.StateHash());

            // 存档后改动再读档：人口、库存、目标都回到存档时（来自存档本身，不按预设重算）
            GameSession n = new GameSession(Content, 9, "normal");
            ManagementController m = new ManagementController(n);
            m.SetTarget(Job.Farming, 2);
            n.StepDays(20);
            byte[] s2 = n.Save();
            ulong h2 = n.StateHash();
            m.SetTarget(Job.Farming, 7);
            n.StepDays(30);
            n.Load(s2);
            Assert.Equal(h2, n.StateHash());
            Assert.Equal(2, n.Simulation.Oracle.Get<WorkforceOracleView>().Quota(Job.Farming));
        }

        [Fact]
        public void PresetSave_RejectedIfThePresetParametersChanged()
        {
            GameSession normal = new GameSession(Content, 3, "normal");
            normal.StepDays(5);
            byte[] save = normal.Save();
            // 把封套里的预设名换成 easy：参数指纹（人口 / 库存 / 目标）与存档不一致，Core 明确拒绝，而不是静默重算
            int offset;
            GameSession.PresetOfSave(save, out offset);
            byte[] name = System.Text.Encoding.UTF8.GetBytes("easy");
            byte[] forged = new byte[6 + name.Length + (save.Length - offset)];
            Array.Copy(save, 0, forged, 0, 5);
            forged[5] = (byte)name.Length;
            Array.Copy(name, 0, forged, 6, name.Length);
            Array.Copy(save, offset, forged, 6 + name.Length, save.Length - offset);
            GameSession target = new GameSession(Content, 3);
            Assert.ThrowsAny<Exception>(() => target.Load(forged));
        }

        [Fact]
        public void PresetGames_AreDeterministic_AndReplayable()
        {
            foreach (string p in new[] { "easy", "normal", "hard" })
            {
                GameSession a = new GameSession(Content, 11, p), b = new GameSession(Content, 11, p);
                ManagementController ma = new ManagementController(a), mb = new ManagementController(b);
                foreach (ManagementController m in new[] { ma, mb }) { m.SetTier(Job.Forestry, PriorityTier.Critical); m.SetPaused(Job.Mining, true); }
                a.StepDays(120); b.StepDays(120);
                Assert.Equal(a.StateHash(), b.StateHash());
                StartPreset preset = StartPresetFile.Load(Content, p);
                Simulation replay = ReplayRunner.Replay(delegate { TerrainData t; return SettlementFactory.Create(Content, 11UL, 4, true, preset, out t); }, a.Simulation.CommandLog, a.Simulation.Tick, null);
                Assert.Equal(a.StateHash(), replay.StateHash());
            }
            Assert.NotEqual(new GameSession(Content, 11, "easy").StateHash(), new GameSession(Content, 11, "hard").StateHash());
        }

        [Fact]
        public void PresetFile_IsStrict()
        {
            string ok = "{\"default\":\"x\",\"presets\":{\"x\":{\"label\":\"X\",\"population\":10,\"stock\":{\"food\":1000},\"quota\":{\"farming\":1,\"forestry\":1,\"mining\":0,\"crafting\":0,\"textile\":0,\"cooking\":0}}}}";
            Assert.Equal(10, StartPresetFile.Parse(JObject.Parse(ok)).Get("x").Population);
            Assert.ThrowsAny<Exception>(() => StartPresetFile.Parse(JObject.Parse(ok.Replace("\"label\"", "\"lable\""))));      // 未知字段
            Assert.ThrowsAny<Exception>(() => StartPresetFile.Parse(JObject.Parse(ok.Replace("\"food\"", "\"coal\""))));        // 不存在的资源
            Assert.ThrowsAny<Exception>(() => StartPresetFile.Parse(JObject.Parse(ok.Replace(",\"cooking\":0", ""))));          // 缺岗位
            Assert.ThrowsAny<Exception>(() => StartPresetFile.Parse(JObject.Parse(ok.Replace("\"default\":\"x\"", "\"default\":\"y\""))));
            Assert.ThrowsAny<Exception>(() => StartPresetFile.Load(Content, "insane"));
        }
    }
}
