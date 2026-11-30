using System.Collections.Generic;
using System.IO;
using Colony.Core.Health;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>健康参数：登记、解析、校验与冻结夹具。数值是暂定的游戏设计参数，这里只测机制。</summary>
    public class HealthParamTests
    {
        private static JObject FixtureJson()
        {
            return JObject.Parse(File.ReadAllText(HealthFixture.Path));
        }

        [Fact]
        public void EveryLeafInTheFrozenFileIsRegistered_AndViceVersa()
        {
            List<string> leaves = HealthParamFile.LeafPaths(FixtureJson());
            List<string> registered = new List<string>(HealthParamFile.RegisteredPaths());
            Assert.Equal(46, registered.Count);
            leaves.Sort(System.StringComparer.Ordinal);
            registered.Sort(System.StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
        }

        [Fact]
        public void ContentFile_HasTheSameShapeAsTheFrozenFile_AndParses()
        {
            JObject content = JObject.Parse(File.ReadAllText(RepoPaths.Combine("content", "health.json")));
            List<string> a = HealthParamFile.LeafPaths(content);
            List<string> b = HealthParamFile.LeafPaths(FixtureJson());
            a.Sort(System.StringComparer.Ordinal);
            b.Sort(System.StringComparer.Ordinal);
            Assert.Equal(b, a);
            Assert.NotNull(HealthParamFile.Parse(content));
        }

        [Fact]
        public void Parse_ReadsScalarAndPerDiseaseFields()
        {
            JObject root = FixtureJson();
            HealthParams p = HealthParamFile.Parse(root);
            Assert.Equal((int)root["general"]["regen_per_day"], p.RegenPerDay);
            Assert.Equal((int)root["supply"]["safe_water_permille"], p.SafeWaterPermille);
            Assert.Equal((int)root["intestinal"]["crowd_threshold"], p.CrowdThreshold);
            Assert.Equal((int)root["respiratory"]["fuel_protection_permille"], p.FuelProtectionPermille);
            Assert.Equal((int)root["wetland"]["wet_risk10k_cap"], p.WetRisk10kCap);
            Assert.Equal((int)root["nutrition"]["high_load_permille"], p.HighLoadPermille);
            Assert.Equal((int)root["wound"]["infected_drain_permille"], p.InfectedDrainPermille);
            string[] names = new string[] { "intestinal", "respiratory", "wetland", "nutrition", "wound" };
            for (int d = 0; d < names.Length; d++)
            {
                Assert.Equal((int)root[names[d]]["onset_severity"], p.OnsetSeverity[d]);
                Assert.Equal((int)root[names[d]]["progress_per_day"], p.ProgressPerDay[d]);
                Assert.Equal((int)root[names[d]]["recovery_per_day"], p.RecoveryPerDay[d]);
                Assert.Equal((int)root[names[d]]["drain_permille"], p.DrainPermille[d]);
            }
        }

        [Fact]
        public void Parse_RejectsUnregisteredMissingAndNonIntegerParameters()
        {
            JObject root = FixtureJson();
            ((JObject)root["wound"])["surprise"] = 1;
            Assert.Throws<InvalidDataException>(() => HealthParamFile.Parse(root));

            root = FixtureJson();
            ((JObject)root["supply"]).Remove("fuel_permille");
            Assert.Throws<InvalidDataException>(() => HealthParamFile.Parse(root));

            root = FixtureJson();
            root["general"]["regen_per_day"] = 3.5;
            Assert.Throws<InvalidDataException>(() => HealthParamFile.Parse(root));
        }

        [Fact]
        public void Validate_RejectsOutOfRangeValues()
        {
            System.Action<HealthParams>[] breakers = new System.Action<HealthParams>[]
            {
                p => p.FoodSupplyPermille = 1001, p => p.SafeWaterPermille = -1, p => p.FuelSupplyPermille = 1001,
                p => p.IntestinalBaseRisk10k = 10001, p => p.CrowdThreshold = 0, p => p.FuelProtectionPermille = 1001,
                p => p.IncapacitatedSeverity = 0, p => p.InfectedSeverity = 1001, p => p.InfectedSeverity = 0,
                p => p.OnsetSeverity[2] = 0, p => p.OnsetSeverity[0] = 1001, p => p.ProgressPerDay[4] = -1,
                p => p.RecoveryPerDay[3] = 1001, p => p.DrainPermille[1] = 1001, p => p.RegenPerDay = -1
            };
            for (int i = 0; i < breakers.Length; i++)
            {
                HealthParams p = HealthFixture.Params();
                breakers[i](p);
                Assert.Throws<System.ArgumentException>(() => p.Validate());
            }
        }

        [Fact]
        public void Fingerprint_ChangesWhenAnyFieldChanges()
        {
            ulong baseline = HealthFixture.Params().Fingerprint();
            Assert.Equal(baseline, HealthFixture.Params().Fingerprint());
            System.Action<HealthParams>[] edits = new System.Action<HealthParams>[]
            {
                p => p.RegenPerDay++, p => p.VulnerableMultiplierPermille++, p => p.IncapacitatedSeverity++, p => p.SickPressurePermillePerSick++,
                p => p.FoodSupplyPermille--, p => p.SafeWaterPermille--, p => p.FuelSupplyPermille--,
                p => p.IntestinalBaseRisk10k++, p => p.IntestinalUnsafeWaterRisk10k++, p => p.IntestinalFloodRisk10k++, p => p.CrowdThreshold++, p => p.CrowdRisk10kPerExtra++,
                p => p.RespiratoryBaseRisk10k++, p => p.ColdRisk10kPer01C++, p => p.FuelProtectionPermille--,
                p => p.WetlandWarmThreshold01C++, p => p.WetRisk10kPerCell++, p => p.WetRisk10kCap++,
                p => p.NutritionRisk10kAtFullDeficit++, p => p.HighLoadPermille++, p => p.HighLoadMultiplierPermille++,
                p => p.WoundRisk10kWorker++, p => p.WoundRisk10kOther++, p => p.InfectionRain01mm++, p => p.InfectedSeverity--, p => p.InfectedDrainPermille++,
                p => p.OnsetSeverity[0]++, p => p.OnsetSeverity[4]++, p => p.ProgressPerDay[2]++, p => p.RecoveryPerDay[1]++, p => p.DrainPermille[3]++
            };
            for (int i = 0; i < edits.Length; i++)
            {
                HealthParams p = HealthFixture.Params();
                edits[i](p);
                Assert.True(p.Fingerprint() != baseline, "第 " + i + " 项修改没有改变指纹");
            }
        }

        [Fact]
        public void ParamCatalog_AndFrozenS3aS3bParametersAreUntouched()
        {
            Assert.Equal(87, ParamCatalog.Count);
            Assert.Equal(13, PopulationParamFile.RegisteredPaths().Length);
            Assert.Equal(11, NeedsParamFile.RegisteredPaths().Length);
        }
    }
}
