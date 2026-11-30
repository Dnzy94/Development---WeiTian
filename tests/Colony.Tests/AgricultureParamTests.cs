using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Production;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>农业与生产参数：登记、解析、校验、指纹与冻结夹具。数值是暂定的游戏设计参数，这里只测机制。</summary>
    public class AgricultureParamTests
    {
        private static JObject AgriJson() { return JObject.Parse(File.ReadAllText(AgriFixture.AgriPath)); }
        private static JObject ProdJson() { return JObject.Parse(File.ReadAllText(AgriFixture.ProdPath)); }

        [Fact]
        public void EveryLeafInTheFrozenFilesIsRegistered_AndViceVersa()
        {
            List<string> leaves = AgricultureParamFile.LeafPaths(AgriJson());
            List<string> registered = new List<string>(AgricultureParamFile.RegisteredPaths());
            Assert.Equal(41, registered.Count);
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);

            leaves = ProductionParamFile.LeafPaths(ProdJson());
            registered = new List<string>(ProductionParamFile.RegisteredPaths());
            Assert.Equal(38, registered.Count);
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
        }

        [Fact]
        public void ContentFiles_HaveTheSameShapeAsTheFrozenFiles_AndParse()
        {
            JObject a = JObject.Parse(File.ReadAllText(RepoPaths.Combine("content", "agriculture.json")));
            List<string> x = AgricultureParamFile.LeafPaths(a);
            List<string> y = AgricultureParamFile.LeafPaths(AgriJson());
            x.Sort(StringComparer.Ordinal);
            y.Sort(StringComparer.Ordinal);
            Assert.Equal(y, x);
            Assert.NotNull(AgricultureParamFile.Parse(a));

            JObject b = JObject.Parse(File.ReadAllText(RepoPaths.Combine("content", "production.json")));
            x = ProductionParamFile.LeafPaths(b);
            y = ProductionParamFile.LeafPaths(ProdJson());
            x.Sort(StringComparer.Ordinal);
            y.Sort(StringComparer.Ordinal);
            Assert.Equal(y, x);
            Assert.NotNull(ProductionParamFile.Parse(b));
        }

        [Fact]
        public void Parse_ReadsScalarPerCropAndStockFields()
        {
            JObject root = AgriJson();
            AgricultureParams p = AgricultureParamFile.Parse(root);
            Assert.Equal((int)root["fields"]["count"], p.FieldCount);
            Assert.Equal((int)root["labor"]["actions_per_worker"], p.ActionsPerWorker);
            Assert.Equal((int)root["yield"]["late_penalty_per_day"], p.LatePenaltyPerDay);
            for (int c = 0; c < AgricultureParams.CropCount; c++)
            {
                JToken crop = root["crop" + c];
                Assert.Equal((int)crop["sow_start_doy"], p.SowStartDoy[c]);
                Assert.Equal((int)crop["growth_days"], p.GrowthDays[c]);
                Assert.Equal((long)crop["base_yield"], p.BaseYield[c]);
                Assert.Equal((int)crop["depletion_permille"], p.DepletionPermille[c]);
            }
            Assert.Equal((long)root["stock"]["food"], p.InitialStock[ResourceKind.Food]);
            Assert.Equal((long)root["stock"]["clothing"], p.InitialStock[ResourceKind.Clothing]);

            JObject prodRoot = ProdJson();
            ProductionParams q = ProductionParamFile.Parse(prodRoot);
            Assert.Equal((int)prodRoot["queue"]["cap"], q.QueueCap);
            for (int r = 0; r < Recipe.Count; r++)
            {
                Assert.Equal((int)prodRoot["recipe" + r]["labor"], q.Labor[r]);
                Assert.Equal((int)prodRoot["recipe" + r]["out_qty"], q.OutQty[r]);
                Assert.Equal((long)prodRoot["recipe" + r]["target"], q.Target[r]);
            }
        }

        [Fact]
        public void Parse_RejectsUnregisteredMissingAndNonIntegerParameters()
        {
            JObject root = AgriJson();
            ((JObject)root["yield"])["surprise"] = 1;
            Assert.Throws<InvalidDataException>(() => AgricultureParamFile.Parse(root));
            root = AgriJson();
            ((JObject)root["stock"]).Remove("seed");
            Assert.Throws<InvalidDataException>(() => AgricultureParamFile.Parse(root));
            root = AgriJson();
            root["fields"]["count"] = 3.5;
            Assert.Throws<InvalidDataException>(() => AgricultureParamFile.Parse(root));

            root = ProdJson();
            ((JObject)root["queue"])["surprise"] = 1;
            Assert.Throws<InvalidDataException>(() => ProductionParamFile.Parse(root));
            root = ProdJson();
            ((JObject)root["recipe3"]).Remove("target");
            Assert.Throws<InvalidDataException>(() => ProductionParamFile.Parse(root));
            root = ProdJson();
            root["recipe1"]["labor"] = "x";
            Assert.Throws<InvalidDataException>(() => ProductionParamFile.Parse(root));
        }

        [Fact]
        public void Validate_RejectsOutOfRangeAgricultureValues()
        {
            Action<AgricultureParams>[] breakers = new Action<AgricultureParams>[]
            {
                p => p.FieldCount = 0, p => p.FieldCount = AgricultureParams.MaxFields + 1, p => p.ActionsPerWorker = 0,
                p => p.InitialRest = 1001, p => p.MinSowRest = -1, p => p.IdleRecoveryPerDay = 1001, p => p.FertFloor = 1001,
                p => p.DryMoisture = -1, p => p.DroughtPenaltyPerDay = 1001, p => p.FloodPenaltyPerDay = -1, p => p.LatePenaltyPerDay = 1001,
                p => p.RepeatPenalty = 1001, p => p.MaxRipeWaitDays = 361,
                p => p.SowStartDoy[0] = 360, p => p.SowEndDoy[1] = p.SowStartDoy[1] - 1, p => p.SowEndDoy[0] = 360,
                p => p.GrowthDays[0] = 0, p => p.GrowthDays[1] = 361, p => p.MinGrowTemp01C[0] = 1001, p => p.FrostKill01C[1] = -1001,
                p => p.FloodKillDepthMm[0] = 0, p => p.BaseYield[1] = -1, p => p.SeedPerField[0] = AgricultureParams.MaxUnits + 1,
                p => p.SeedSharePermille[0] = 1001, p => p.DepletionPermille[1] = 1001, p => p.DepletionPermille[0] = -1001,
                p => p.InitialStock[ResourceKind.Food] = -1, p => p.InitialStock[ResourceKind.Tools] = ResourceModel.MaxStock + 1
            };
            for (int i = 0; i < breakers.Length; i++)
            {
                AgricultureParams p = AgriFixture.Agri();
                breakers[i](p);
                Assert.Throws<ArgumentException>(() => p.Validate());
            }
        }

        [Fact]
        public void Validate_RejectsOutOfRangeProductionValues_AndRecipeStructureMismatch()
        {
            Action<ProductionParams>[] breakers = new Action<ProductionParams>[]
            {
                p => p.QueueCap = 0, p => p.QueueCap = ProductionParams.MaxQueue + 1, p => p.MaxBatchesPerOrder = 0,
                p => p.OrderTimeoutDays = 0, p => p.Labor[0] = -1, p => p.OutQty[2] = 0, p => p.Target[3] = -1,
                p => p.In1Qty[Recipe.GatherTimber] = 5,
                p => p.In1Qty[Recipe.SawLumber] = 0,
                p => p.In2Qty[Recipe.SawLumber] = 5,
                p => p.In2Qty[Recipe.MakeTool] = 0
            };
            for (int i = 0; i < breakers.Length; i++)
            {
                ProductionParams p = AgriFixture.Prod();
                breakers[i](p);
                Assert.Throws<ArgumentException>(() => p.Validate());
            }
        }

        [Fact]
        public void Fingerprints_AreStable_AndChangeWithEveryParameter()
        {
            Assert.Equal(AgriFixture.Agri().Fingerprint(), AgriFixture.Agri().Fingerprint());
            Assert.Equal(AgriFixture.Prod().Fingerprint(), AgriFixture.Prod().Fingerprint());
            ulong baseline = AgriFixture.Agri().Fingerprint();
            Action<AgricultureParams>[] changers = new Action<AgricultureParams>[]
            {
                p => p.FieldCount++, p => p.ActionsPerWorker++, p => p.InitialRest++, p => p.MinSowRest++, p => p.IdleRecoveryPerDay++,
                p => p.FertFloor++, p => p.DryMoisture++, p => p.DroughtPenaltyPerDay++, p => p.FloodPenaltyPerDay++, p => p.LatePenaltyPerDay++,
                p => p.RepeatPenalty++, p => p.MaxRipeWaitDays++, p => p.SowStartDoy[1]++, p => p.SowEndDoy[0]++, p => p.GrowthDays[0]++,
                p => p.MinGrowTemp01C[1]++, p => p.FrostKill01C[0]++, p => p.FloodKillDepthMm[1]++, p => p.BaseYield[0]++, p => p.SeedPerField[1]++,
                p => p.SeedSharePermille[0]++, p => p.DepletionPermille[1]++, p => p.InitialStock[ResourceKind.Clothing]++, p => p.InitialStock[ResourceKind.Food]++
            };
            for (int i = 0; i < changers.Length; i++)
            {
                AgricultureParams p = AgriFixture.Agri();
                changers[i](p);
                Assert.True(p.Fingerprint() != baseline, "农业第 " + i + " 项参数改动没有改变指纹");
            }
            ulong prodBaseline = AgriFixture.Prod().Fingerprint();
            Action<ProductionParams>[] prodChangers = new Action<ProductionParams>[]
            {
                p => p.QueueCap++, p => p.MaxBatchesPerOrder++, p => p.OrderTimeoutDays++, p => p.Labor[6]++, p => p.In1Qty[2]++,
                p => p.In2Qty[5]++, p => p.OutQty[0]++, p => p.Target[4]++
            };
            for (int i = 0; i < prodChangers.Length; i++)
            {
                ProductionParams p = AgriFixture.Prod();
                prodChangers[i](p);
                Assert.True(p.Fingerprint() != prodBaseline, "生产第 " + i + " 项参数改动没有改变指纹");
            }
        }
    }
}
