using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Outcome;
using Colony.Core.Population;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// S10 Calibration v1（ADR-0030）：校准钩子的机制、零值不变性、确定性与存档。
    /// 数值本身是暂定的游戏设计参数，这里只测机制与不变量。
    /// </summary>
    public class S10CalibrationTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static Simulation BuildHealth(ulong seed, HealthParams health, int aggravate, out HealthSystem healthSystem)
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            healthSystem = new HealthSystem(health, climate, water, pop, needs);
            healthSystem.ConfigureRespiratoryAggravateCold01C(aggravate);
            SimConfig config = new SimConfig();
            config.TicksPerDay = 4;
            List<ISystem> systems = new List<ISystem> { climate, water, land, pop, needs, healthSystem };
            return new Simulation(config, seed, systems, new CommandRegistry());
        }

        // ---- 参数文件 ----

        [Fact]
        public void CalibrationFile_IsRegisteredExactly_AndParses()
        {
            JObject root = JObject.Parse(File.ReadAllText(RepoPaths.Combine("content", "calibration.json")));
            List<string> leaves = CalibrationParamFile.LeafPaths(root);
            List<string> registered = new List<string>(CalibrationParamFile.RegisteredPaths());
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
            CalibrationParams p = CalibrationParamFile.Parse(root);
            Assert.InRange(p.RespiratoryAggravateCold01C, 0, 1000);
        }

        [Fact]
        public void CalibrationFile_RejectsUnregisteredMissingNonIntegerAndOutOfRange()
        {
            JObject ok = JObject.Parse("{\"respiratory\":{\"aggravate_cold_01c\":20}}");
            Assert.Equal(20, CalibrationParamFile.Parse(ok).RespiratoryAggravateCold01C);
            Assert.Throws<InvalidDataException>(() => CalibrationParamFile.Parse(JObject.Parse("{\"respiratory\":{\"aggravate_cold_01c\":20,\"x\":1}}")));
            Assert.Throws<InvalidDataException>(() => CalibrationParamFile.Parse(JObject.Parse("{\"respiratory\":{}}")));
            Assert.Throws<InvalidDataException>(() => CalibrationParamFile.Parse(JObject.Parse("{\"respiratory\":{\"aggravate_cold_01c\":2.5}}")));
            Assert.Throws<ArgumentException>(() => CalibrationParamFile.Parse(JObject.Parse("{\"respiratory\":{\"aggravate_cold_01c\":-1}}")));
        }

        [Fact]
        public void Configure_IsOnlyAllowedBeforeAttach_AndRangeChecked()
        {
            HealthSystem attached;
            Simulation sim = BuildHealth(3UL, HealthFixture.Params(), 0, out attached);
            Assert.Throws<InvalidOperationException>(() => attached.ConfigureRespiratoryAggravateCold01C(20));
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(3UL, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem fresh = new HealthSystem(HealthFixture.Params(), climate, water, pop, needs);
            Assert.Throws<ArgumentOutOfRangeException>(() => fresh.ConfigureRespiratoryAggravateCold01C(1001));
            Assert.Throws<ArgumentOutOfRangeException>(() => fresh.ConfigureRespiratoryAggravateCold01C(-1));
            fresh.ConfigureRespiratoryAggravateCold01C(20);
            GC.KeepAlive(sim);
        }

        // ---- 零值不变性：M0–S9 行为与哈希不变 ----

        [Fact]
        public void ZeroCalibration_IsByteIdenticalToTheUncalibratedHealthSystem()
        {
            HealthSystem a;
            Simulation calibrated = BuildHealth(17UL, HealthFixture.Harsh(), 0, out a);
            Simulation plain = HealthFixture.Build(17UL, 4, HealthFixture.Harsh());
            for (int day = 0; day < 400; day++)
            {
                calibrated.Step(4);
                plain.Step(4);
            }
            Assert.Equal(plain.StateHash(), calibrated.StateHash());
            Assert.Equal(HealthFixture.Flatten(plain), HealthFixture.Flatten(calibrated));
        }

        // ---- 机制：取暖决定病程方向 ----

        [Fact]
        public void Aggravation_FollowsEffectiveCold_NotRawCold()
        {
            HealthParams p = HealthFixture.Params();
            p.FuelSupplyPermille = 1000;
            HealthSystem h;
            Simulation sim = BuildHealth(5UL, p, 20, out h);
            HealthModel m = h.Model;
            int threshold = 100; // needs 夹具的寒冷阈值 10°C；下面的气温都远低于它（原始寒冷 > 0）
            HealthDayEnv mild = new HealthDayEnv(threshold - 50, 0, 0, 0);   // 5°C：满燃料有效寒冷 = 10
            HealthDayEnv freezing = new HealthDayEnv(-100, 0, 0, 0);          // −10°C：满燃料有效寒冷 = 40
            Assert.True(m.EffectiveColdToday01C(mild) > 0);
            Assert.False(m.RespiratoryAggravatedToday(mild));                  // 取暖充足：病人好转
            Assert.True(m.RespiratoryAggravatedToday(freezing));               // 严寒：即使取暖充足也会加重
            m.SetFuelSupplyPermille(0);
            Assert.True(m.RespiratoryAggravatedToday(mild));                   // 没有燃料：5°C 也加重
            GC.KeepAlive(sim);
        }

        [Fact]
        public void WithCalibration_WarmHomesRecoverWhereTheOldRuleKeptAggravating()
        {
            HealthParams p = HealthFixture.Params();
            p.FuelSupplyPermille = 1000;
            HealthSystem old, cal;
            Simulation a = BuildHealth(9UL, p, 0, out old);
            Simulation b = BuildHealth(9UL, p, 20, out cal);
            HealthDayEnv mild = new HealthDayEnv(50, 0, 0, 0);
            Assert.True(old.Model.RespiratoryAggravatedToday(mild));
            Assert.False(cal.Model.RespiratoryAggravatedToday(mild));
            GC.KeepAlive(a);
            GC.KeepAlive(b);
        }

        // ---- 确定性与存档 ----

        [Fact]
        public void CalibratedSettlement_IsDeterministic()
        {
            Simulation a = SettlementFactory.Create(Content, 31UL, 4);
            Simulation b = SettlementFactory.Create(Content, 31UL, 4);
            a.Step(4 * 400);
            b.Step(4 * 400);
            Assert.Equal(a.StateHash(), b.StateHash());
        }

        [Fact]
        public void CalibratedHealth_SaveLoadContinuesIdentically()
        {
            // 健康链路上的校准存档不变量：校准值进入健康参数指纹，读档后继续推进必须逐字节一致。
            // 十六系统生产链路的存档/读档/继续见 S10HouseholdSaveLoadTests（ADR-0030 附录 B 修复了空家户读档问题）。
            HealthSystem h1, h2;
            Simulation a = BuildHealth(21UL, HealthFixture.Harsh(), 20, out h1);
            a.Step(4 * 300);
            Simulation loaded = BuildHealth(21UL, HealthFixture.Harsh(), 20, out h2);
            SaveBytes.Load(loaded, SaveBytes.Save(a));
            Assert.Equal(a.StateHash(), loaded.StateHash());
            a.Step(4 * 200);
            loaded.Step(4 * 200);
            Assert.Equal(a.StateHash(), loaded.StateHash());
            Assert.Equal(HealthFixture.Flatten(a), HealthFixture.Flatten(loaded));
        }

        [Fact]
        public void SaveFromAnotherCalibration_IsRejected()
        {
            HealthSystem h0, h20, other;
            Simulation zero = BuildHealth(12UL, HealthFixture.Params(), 0, out h0);
            Simulation twenty = BuildHealth(12UL, HealthFixture.Params(), 20, out h20);
            zero.Step(40);
            twenty.Step(40);
            Simulation target = BuildHealth(12UL, HealthFixture.Params(), 20, out other);
            using (MemoryStream ms = new MemoryStream())
            {
                SaveFile.Write(zero, ms);
                ms.Position = 0;
                Assert.ThrowsAny<Exception>(() => SaveFile.Read(target, ms));
            }
            Simulation same = BuildHealth(12UL, HealthFixture.Params(), 20, out other);
            using (MemoryStream ms = new MemoryStream())
            {
                SaveFile.Write(twenty, ms);
                ms.Position = 0;
                SaveFile.Read(same, ms);
            }
            Assert.Equal(twenty.StateHash(), same.StateHash());
        }

        // ---- 设计不变量：校准不能变成"无限资源" ----

        [Fact]
        public void Calibration_KeepsWinterRespiratoryRiskAndFuelCostInPlace()
        {
            HealthParams health = HealthParamFile.Read(RepoPaths.Combine("content", "health.json"));
            HealthParams frozen = HealthFixture.Params();
            // 发病风险、燃料保护、病程速度、健康消耗：S10 v1 全部不动（冬季患病仍然常见）
            Assert.Equal(frozen.Fingerprint(), health.Fingerprint());
            CalibrationParams c = CalibrationParamFile.Read(RepoPaths.Combine("content", "calibration.json"));
            // 满燃料时，0°C 以下仍会加重：严寒是真实威胁，不是只靠燃料就能完全消除
            int fullFuelEffectiveColdAtMinus5C = (100 - (-50)) * (1000 - 1000 * health.FuelProtectionPermille / 1000) / 1000;
            Assert.True(fullFuelEffectiveColdAtMinus5C > c.RespiratoryAggravateCold01C);
        }
    }
}
