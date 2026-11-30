using System.Collections.Generic;
using System.IO;
using Colony.Core.Population;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>人口参数：登记、解析、校验与冻结夹具。人口参数是暂定的游戏设计参数，这里只测机制，不测数值是否「合理」。</summary>
    public class PopulationParamTests
    {
        private static JObject FixtureJson()
        {
            return JObject.Parse(File.ReadAllText(PopulationFixture.Path));
        }

        private static PopulationParams Valid()
        {
            return PopulationFixture.Params();
        }

        [Fact]
        public void EveryLeafInTheFrozenFileIsRegistered_AndEveryRegisteredParameterIsInTheFile()
        {
            List<string> leaves = PopulationParamFile.LeafPaths(FixtureJson());
            string[] registered = PopulationParamFile.RegisteredPaths();
            Assert.Equal(13, registered.Length);
            leaves.Sort(System.StringComparer.Ordinal);
            List<string> sorted = new List<string>(registered);
            sorted.Sort(System.StringComparer.Ordinal);
            Assert.Equal(sorted, leaves);
        }

        [Fact]
        public void ContentFile_HasTheSameShapeAsTheFrozenFile()
        {
            // 只比较参数路径集合（形状），不比较数值：content/ 可以随游戏设计调整，冻结夹具不能
            JObject content = JObject.Parse(File.ReadAllText(RepoPaths.Combine("content", "population.json")));
            List<string> a = PopulationParamFile.LeafPaths(content);
            List<string> b = PopulationParamFile.LeafPaths(FixtureJson());
            a.Sort(System.StringComparer.Ordinal);
            b.Sort(System.StringComparer.Ordinal);
            Assert.Equal(b, a);
            Assert.NotNull(PopulationParamFile.Parse(content));
        }

        [Fact]
        public void Parse_RejectsAnUnregisteredParameter()
        {
            JObject root = FixtureJson();
            ((JObject)root["initial"])["surprise"] = 1;
            Assert.Throws<InvalidDataException>(() => PopulationParamFile.Parse(root));
        }

        [Fact]
        public void Parse_RejectsAMissingParameter()
        {
            JObject root = FixtureJson();
            ((JObject)root["initial"]).Remove("count_max");
            Assert.Throws<InvalidDataException>(() => PopulationParamFile.Parse(root));
        }

        [Fact]
        public void Parse_RejectsANonIntegerParameter()
        {
            JObject root = FixtureJson();
            root["initial"]["count_min"] = 20.5;
            Assert.Throws<InvalidDataException>(() => PopulationParamFile.Parse(root));
        }

        [Fact]
        public void Parse_ReadsEveryFieldFromTheFile()
        {
            JObject root = FixtureJson();
            PopulationParams p = PopulationParamFile.Parse(root);
            Assert.Equal((int)root["initial"]["count_min"], p.CountMin);
            Assert.Equal((int)root["initial"]["count_max"], p.CountMax);
            Assert.Equal((int)root["initial"]["age_min_years"], p.AgeMinYears);
            Assert.Equal((int)root["initial"]["age_max_years"], p.AgeMaxYears);
            Assert.Equal((int)root["initial"]["health_min"], p.HealthMin);
            Assert.Equal((int)root["initial"]["health_max"], p.HealthMax);
            Assert.Equal((int)root["initial"]["stamina_min"], p.StaminaMin);
            Assert.Equal((int)root["initial"]["stamina_max"], p.StaminaMax);
            Assert.Equal((int)root["household"]["size_min"], p.HouseholdSizeMin);
            Assert.Equal((int)root["household"]["size_max"], p.HouseholdSizeMax);
            Assert.Equal((int)root["skills"]["count"], p.SkillCount);
            Assert.Equal((int)root["skills"]["initial_min"], p.SkillMin);
            Assert.Equal((int)root["skills"]["initial_max"], p.SkillMax);
        }

        [Fact]
        public void Validate_RejectsValuesThatBreakTheModel()
        {
            PopulationParams p;
            p = Valid(); p.CountMin = 0; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = Valid(); p.CountMax = p.CountMin - 1; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = Valid(); p.CountMax = PopulationParams.MaxSupportedPopulation + 1; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = Valid(); p.AgeMinYears = -1; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = Valid(); p.AgeMaxYears = PopulationParams.MaxAgeYears + 1; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = Valid(); p.HealthMax = PopulationModel.MaxVital + 1; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = Valid(); p.StaminaMin = -1; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = Valid(); p.HouseholdSizeMin = 0; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = Valid(); p.HouseholdSizeMax = p.HouseholdSizeMin - 1; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = Valid(); p.SkillCount = 0; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = Valid(); p.SkillCount = PopulationParams.MaxSkillCount + 1; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = Valid(); p.SkillMax = PopulationModel.MaxVital + 1; Assert.Throws<System.ArgumentException>(() => p.Validate());
        }

        [Fact]
        public void Fingerprint_ChangesWhenAnyFieldChanges()
        {
            ulong baseline = Valid().Fingerprint();
            Assert.Equal(baseline, Valid().Fingerprint());
            System.Action<PopulationParams>[] edits = new System.Action<PopulationParams>[]
            {
                p => p.CountMin++, p => p.CountMax++, p => p.AgeMinYears++, p => p.AgeMaxYears++,
                p => p.HealthMin++, p => p.HealthMax--, p => p.StaminaMin++, p => p.StaminaMax--,
                p => p.HouseholdSizeMin++, p => p.HouseholdSizeMax++, p => p.SkillCount++, p => p.SkillMin++, p => p.SkillMax--
            };
            for (int i = 0; i < edits.Length; i++)
            {
                PopulationParams p = Valid();
                edits[i](p);
                Assert.True(p.Fingerprint() != baseline, "第 " + i + " 项修改没有改变指纹");
            }
        }

        [Fact]
        public void ParamCatalog_IsUntouchedByPopulation()
        {
            // S3a 不改动冻结的 87 项参数登记表
            Assert.Equal(87, ParamCatalog.Count);
        }
    }
}
