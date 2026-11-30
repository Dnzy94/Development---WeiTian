using System.Collections.Generic;
using System.IO;
using Colony.Core.Needs;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>需求参数：登记、解析、校验与冻结夹具。数值是暂定的游戏设计参数，这里只测机制。</summary>
    public class NeedsParamTests
    {
        private static JObject FixtureJson()
        {
            return JObject.Parse(File.ReadAllText(NeedsFixture.Path));
        }

        [Fact]
        public void EveryLeafInTheFrozenFileIsRegistered_AndViceVersa()
        {
            List<string> leaves = NeedsParamFile.LeafPaths(FixtureJson());
            List<string> registered = new List<string>(NeedsParamFile.RegisteredPaths());
            Assert.Equal(11, registered.Count);
            leaves.Sort(System.StringComparer.Ordinal);
            registered.Sort(System.StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
        }

        [Fact]
        public void ContentFile_HasTheSameShapeAsTheFrozenFile_AndParses()
        {
            JObject content = JObject.Parse(File.ReadAllText(RepoPaths.Combine("content", "needs.json")));
            List<string> a = NeedsParamFile.LeafPaths(content);
            List<string> b = NeedsParamFile.LeafPaths(FixtureJson());
            a.Sort(System.StringComparer.Ordinal);
            b.Sort(System.StringComparer.Ordinal);
            Assert.Equal(b, a);
            Assert.NotNull(NeedsParamFile.Parse(content));
        }

        [Fact]
        public void Parse_ReadsEveryField()
        {
            JObject root = FixtureJson();
            NeedsParams p = NeedsParamFile.Parse(root);
            Assert.Equal((int)root["bands"]["child_max_years"], p.ChildMaxYears);
            Assert.Equal((int)root["bands"]["elderly_min_years"], p.ElderlyMinYears);
            Assert.Equal((int)root["food"]["child"], p.FoodChild);
            Assert.Equal((int)root["food"]["worker"], p.FoodWorker);
            Assert.Equal((int)root["food"]["elderly"], p.FoodElderly);
            Assert.Equal((int)root["water"]["child"], p.WaterChild);
            Assert.Equal((int)root["water"]["worker"], p.WaterWorker);
            Assert.Equal((int)root["water"]["elderly"], p.WaterElderly);
            Assert.Equal((int)root["warmth"]["cold_threshold_01c"], p.ColdThreshold01C);
            Assert.Equal((int)root["warmth"]["fuel_milli_per_person_per_01c"], p.FuelMilliPerPersonPer01C);
            Assert.Equal((int)root["warmth"]["fuel_max_milli_per_person"], p.FuelMaxMilliPerPerson);
        }

        [Fact]
        public void Parse_RejectsUnregisteredMissingAndNonIntegerParameters()
        {
            JObject root = FixtureJson();
            ((JObject)root["food"])["surprise"] = 1;
            Assert.Throws<InvalidDataException>(() => NeedsParamFile.Parse(root));

            root = FixtureJson();
            ((JObject)root["water"]).Remove("child");
            Assert.Throws<InvalidDataException>(() => NeedsParamFile.Parse(root));

            root = FixtureJson();
            root["food"]["worker"] = 1000.5;
            Assert.Throws<InvalidDataException>(() => NeedsParamFile.Parse(root));
        }

        [Fact]
        public void Validate_RejectsValuesThatBreakTheModel()
        {
            NeedsParams p;
            p = NeedsFixture.Params(); p.ChildMaxYears = 0; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = NeedsFixture.Params(); p.ElderlyMinYears = p.ChildMaxYears; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = NeedsFixture.Params(); p.ElderlyMinYears = 201; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = NeedsFixture.Params(); p.FoodChild = -1; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = NeedsFixture.Params(); p.WaterElderly = NeedsParams.MaxDemandPerPerson + 1; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = NeedsFixture.Params(); p.ColdThreshold01C = NeedsParams.MaxTemperature01C + 1; Assert.Throws<System.ArgumentException>(() => p.Validate());
            p = NeedsFixture.Params(); p.FuelMaxMilliPerPerson = -1; Assert.Throws<System.ArgumentException>(() => p.Validate());
        }

        [Fact]
        public void Fingerprint_ChangesWhenAnyFieldChanges()
        {
            ulong baseline = NeedsFixture.Params().Fingerprint();
            Assert.Equal(baseline, NeedsFixture.Params().Fingerprint());
            System.Action<NeedsParams>[] edits = new System.Action<NeedsParams>[]
            {
                p => p.ChildMaxYears++, p => p.ElderlyMinYears++, p => p.FoodChild++, p => p.FoodWorker++, p => p.FoodElderly++,
                p => p.WaterChild++, p => p.WaterWorker++, p => p.WaterElderly++, p => p.ColdThreshold01C++,
                p => p.FuelMilliPerPersonPer01C++, p => p.FuelMaxMilliPerPerson++
            };
            for (int i = 0; i < edits.Length; i++)
            {
                NeedsParams p = NeedsFixture.Params();
                edits[i](p);
                Assert.True(p.Fingerprint() != baseline, "第 " + i + " 项修改没有改变指纹");
            }
        }

        [Fact]
        public void AgeBand_BoundariesAreExact()
        {
            int child = 15, elderly = 55;
            Assert.Equal(AgeBand.Child, AgeBand.Of(0, child, elderly));
            Assert.Equal(AgeBand.Child, AgeBand.Of(child * 360 - 1, child, elderly));
            Assert.Equal(AgeBand.Worker, AgeBand.Of(child * 360, child, elderly));
            Assert.Equal(AgeBand.Worker, AgeBand.Of(elderly * 360 - 1, child, elderly));
            Assert.Equal(AgeBand.Elderly, AgeBand.Of(elderly * 360, child, elderly));
            Assert.Equal(AgeBand.Elderly, AgeBand.Of(100 * 360, child, elderly));
        }

        [Fact]
        public void FrozenPopulationParametersAreUntouched()
        {
            // S3a 冻结：人口参数文件与 S3a 交付时相同（逐字段值）
            Colony.Core.Population.PopulationParams p = PopulationFixture.Params();
            Assert.Equal(20, p.CountMin);
            Assert.Equal(30, p.CountMax);
            Assert.Equal(0, p.AgeMinYears);
            Assert.Equal(60, p.AgeMaxYears);
            Assert.Equal(6, p.SkillCount);
        }
    }
}
