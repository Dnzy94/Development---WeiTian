using System.Collections.Generic;
using System.IO;
using Colony.Core.Records;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>记录参数：登记、解析、校验、指纹与冻结夹具。数值是暂定的游戏设计参数，这里只测机制。</summary>
    public class RecordsParamTests
    {
        private static JObject FixtureJson()
        {
            return JObject.Parse(File.ReadAllText(RecordsFixture.Path));
        }

        [Fact]
        public void EveryLeafInTheFrozenFileIsRegistered_AndViceVersa()
        {
            List<string> leaves = RecordsParamFile.LeafPaths(FixtureJson());
            List<string> registered = new List<string>(RecordsParamFile.RegisteredPaths());
            Assert.Equal(25, registered.Count);
            leaves.Sort(System.StringComparer.Ordinal);
            registered.Sort(System.StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
        }

        [Fact]
        public void ContentFile_HasTheSameShapeAsTheFrozenFile_AndParses()
        {
            JObject content = JObject.Parse(File.ReadAllText(RepoPaths.Combine("content", "records.json")));
            List<string> a = RecordsParamFile.LeafPaths(content);
            List<string> b = RecordsParamFile.LeafPaths(FixtureJson());
            a.Sort(System.StringComparer.Ordinal);
            b.Sort(System.StringComparer.Ordinal);
            Assert.Equal(b, a);
            Assert.NotNull(RecordsParamFile.Parse(content));
        }

        [Fact]
        public void Parse_ReadsScalarAndPerEventTypeFields()
        {
            JObject root = FixtureJson();
            RecordsParams p = RecordsParamFile.Parse(root);
            Assert.Equal((int)root["relationships"]["kin_min"], p.KinMin);
            Assert.Equal((int)root["relationships"]["friend_chance_permille"], p.FriendChancePermille);
            Assert.Equal((int)root["events"]["flood_severity_cells"], p.FloodSeverityCells);
            Assert.Equal((int)root["memory"]["cap"], p.MemoryCap);
            Assert.Equal((int)root["memory"]["heard_conf_max"], p.HeardConfMax);
            Assert.Equal((int)root["memory"]["heard_emotion_permille"], p.HeardEmotionPermille);
            Assert.Equal((int)root["stories"]["cap"], p.StoryCap);
            string[] names = new string[] { "flood", "onset", "recovery", "grievance" };
            for (int t = 0; t < names.Length; t++)
            {
                Assert.Equal((int)root["memory"]["emotion_" + names[t]], p.EmotionPermille[t]);
                Assert.Equal((int)root["memory"]["loss_" + names[t]], p.LossPermille[t]);
            }
        }

        [Fact]
        public void Parse_RejectsUnregisteredMissingAndNonIntegerParameters()
        {
            JObject root = FixtureJson();
            ((JObject)root["memory"])["surprise"] = 1;
            Assert.Throws<InvalidDataException>(() => RecordsParamFile.Parse(root));

            root = FixtureJson();
            ((JObject)root["stories"]).Remove("cap");
            Assert.Throws<InvalidDataException>(() => RecordsParamFile.Parse(root));

            root = FixtureJson();
            root["memory"]["cap"] = 12.5;
            Assert.Throws<InvalidDataException>(() => RecordsParamFile.Parse(root));
        }

        [Fact]
        public void Validate_RejectsOutOfRangeValues()
        {
            System.Action<RecordsParams>[] breakers = new System.Action<RecordsParams>[]
            {
                p => p.KinMin = 0, p => p.KinMax = 1001, p => p.KinMin = p.KinMax + 1,
                p => p.NeighborMax = 1001, p => p.FriendMin = 0, p => p.FriendChancePermille = 1001, p => p.FriendChancePermille = -1,
                p => p.FloodSeverityCells = 0,
                p => p.MemoryCap = 0, p => p.MemoryCap = RecordsParams.MaxMemoryCap + 1,
                p => p.FirsthandConfMax = 1001, p => p.HeardConfMin = -1, p => p.TraditionConfMin = p.TraditionConfMax + 1,
                p => p.HeardEmotionPermille = 1001, p => p.EmotionPermille[0] = 1001, p => p.EmotionPermille[3] = -1,
                p => p.LossPermille[2] = 1001, p => p.StoryCap = 0, p => p.StoryCap = RecordsParams.MaxStoryCap + 1
            };
            for (int i = 0; i < breakers.Length; i++)
            {
                RecordsParams p = RecordsFixture.Params();
                breakers[i](p);
                Assert.Throws<System.ArgumentException>(() => p.Validate());
            }
        }

        [Fact]
        public void Fingerprint_IsStable_AndChangesWithEveryParameter()
        {
            Assert.Equal(RecordsFixture.Params().Fingerprint(), RecordsFixture.Params().Fingerprint());
            System.Action<RecordsParams>[] changers = new System.Action<RecordsParams>[]
            {
                p => p.KinMin++, p => p.KinMax--, p => p.NeighborMin++, p => p.NeighborMax--, p => p.FriendChancePermille++,
                p => p.FriendMin++, p => p.FriendMax--, p => p.FloodSeverityCells++, p => p.MemoryCap++,
                p => p.FirsthandConfMin++, p => p.FirsthandConfMax--, p => p.HeardConfMin++, p => p.HeardConfMax--,
                p => p.TraditionConfMin++, p => p.TraditionConfMax--, p => p.HeardEmotionPermille++, p => p.StoryCap++,
                p => p.EmotionPermille[0]++, p => p.EmotionPermille[3]++, p => p.LossPermille[0]++, p => p.LossPermille[3]++
            };
            ulong baseline = RecordsFixture.Params().Fingerprint();
            for (int i = 0; i < changers.Length; i++)
            {
                RecordsParams p = RecordsFixture.Params();
                changers[i](p);
                Assert.True(p.Fingerprint() != baseline, "第 " + i + " 项参数改动没有改变指纹");
            }
        }
    }
}
