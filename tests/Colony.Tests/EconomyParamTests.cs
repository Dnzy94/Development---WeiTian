using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>仓储、劳动力、工坊参数：登记、解析、拒绝非法输入、冻结夹具与内容文件同形。数值是暂定的游戏设计参数，这里只测机制。</summary>
    public class EconomyParamTests
    {
        private static JObject Json(string path) { return JObject.Parse(File.ReadAllText(path)); }

        private static void SameLeaves(List<string> leaves, string[] registeredPaths)
        {
            List<string> registered = new List<string>(registeredPaths);
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
        }

        [Fact]
        public void EveryLeafInTheFrozenFilesIsRegistered_AndViceVersa()
        {
            Assert.Equal(42, StorageParamFile.RegisteredPaths().Length);
            Assert.Equal(27, WorkforceParamFile.RegisteredPaths().Length);
            Assert.Equal(124, WorkshopParamFile.RegisteredPaths().Length);
            SameLeaves(StorageParamFile.LeafPaths(Json(S5Fixture.StoragePath)), StorageParamFile.RegisteredPaths());
            SameLeaves(WorkforceParamFile.LeafPaths(Json(S5Fixture.WorkforcePath)), WorkforceParamFile.RegisteredPaths());
            SameLeaves(WorkshopParamFile.LeafPaths(Json(S5Fixture.WorkshopPath)), WorkshopParamFile.RegisteredPaths());
        }

        [Fact]
        public void ContentFiles_HaveTheSameShapeAsTheFrozenFiles_AndParse()
        {
            JObject s = Json(RepoPaths.Combine("content", "storage.json"));
            SameLeaves(StorageParamFile.LeafPaths(s), StorageParamFile.RegisteredPaths());
            Assert.NotNull(StorageParamFile.Parse(s));
            JObject w = Json(RepoPaths.Combine("content", "workforce.json"));
            SameLeaves(WorkforceParamFile.LeafPaths(w), WorkforceParamFile.RegisteredPaths());
            Assert.NotNull(WorkforceParamFile.Parse(w));
            JObject k = Json(RepoPaths.Combine("content", "workshop.json"));
            SameLeaves(WorkshopParamFile.LeafPaths(k), WorkshopParamFile.RegisteredPaths());
            Assert.NotNull(WorkshopParamFile.Parse(k));
        }

        [Fact]
        public void Parse_ReadsTheFields()
        {
            JObject s = Json(S5Fixture.StoragePath);
            StorageParams sp = StorageParamFile.Parse(s);
            Assert.Equal((int)s["containers"]["count"], sp.ContainerCount);
            for (int c = 0; c < StorageParams.MaxContainers; c++)
            {
                Assert.Equal((int)s["container" + c]["accept_mask"], sp.AcceptMask[c]);
                Assert.Equal((long)s["container" + c]["capacity"], sp.Capacity[c]);
                Assert.Equal((int)s["container" + c]["spoil_factor_permille"], sp.SpoilFactorPermille[c]);
            }
            Assert.Equal((int)s["spoil"]["food"], sp.SpoilBase10k[Colony.Core.Agriculture.ResourceKind.Food]);
            Assert.Equal((long)s["stock"]["brick"], sp.ExtraStock[3]);

            JObject w = Json(S5Fixture.WorkforcePath);
            WorkforceParams wp = WorkforceParamFile.Parse(w);
            for (int j = 0; j < Job.Count; j++)
            {
                Assert.Equal((int)w["job" + (j + 1)]["default_quota"], wp.DefaultQuota[j]);
                Assert.Equal((int)w["job" + (j + 1)]["default_priority"], wp.DefaultPriority[j]);
                Assert.Equal((int)w["job" + (j + 1)]["min_skill"], wp.MinSkill[j]);
            }
            Assert.Equal((int)w["fit"]["min_health"], wp.MinHealth);
            Assert.Equal((int)w["care"]["reserve"], wp.CareReserve);
            Assert.Equal((int)w["match"]["max_moves_per_day"], wp.MaxMovesPerDay);

            JObject k = Json(S5Fixture.WorkshopPath);
            WorkshopParams kp = WorkshopParamFile.Parse(k);
            Assert.Equal((int)k["queue"]["cap"], kp.QueueCap);
            for (int r = 0; r < Craft.Count; r++)
            {
                Assert.Equal((int)k["recipe" + r]["workers"], kp.Workers[r]);
                Assert.Equal((int)k["recipe" + r]["days"], kp.Days[r]);
                Assert.Equal((int)k["recipe" + r]["out_qty"], kp.OutQty[r]);
            }
        }

        [Fact]
        public void Parse_RejectsUnregisteredMissingAndNonIntegerParameters()
        {
            JObject root = Json(S5Fixture.StoragePath);
            ((JObject)root["spoil"])["surprise"] = 1;
            Assert.Throws<InvalidDataException>(() => StorageParamFile.Parse(root));
            root = Json(S5Fixture.StoragePath);
            ((JObject)root["stock"]).Remove("clay");
            Assert.Throws<InvalidDataException>(() => StorageParamFile.Parse(root));
            root = Json(S5Fixture.StoragePath);
            root["containers"]["count"] = 2.5;
            Assert.Throws<InvalidDataException>(() => StorageParamFile.Parse(root));

            root = Json(S5Fixture.WorkforcePath);
            ((JObject)root["fit"])["surprise"] = 1;
            Assert.Throws<InvalidDataException>(() => WorkforceParamFile.Parse(root));
            root = Json(S5Fixture.WorkforcePath);
            ((JObject)root["care"]).Remove("reserve");
            Assert.Throws<InvalidDataException>(() => WorkforceParamFile.Parse(root));
            root = Json(S5Fixture.WorkforcePath);
            root["match"]["skill_weight"] = "x";
            Assert.Throws<InvalidDataException>(() => WorkforceParamFile.Parse(root));

            root = Json(S5Fixture.WorkshopPath);
            ((JObject)root["queue"])["surprise"] = 1;
            Assert.Throws<InvalidDataException>(() => WorkshopParamFile.Parse(root));
            root = Json(S5Fixture.WorkshopPath);
            ((JObject)root["recipe3"]).Remove("target");
            Assert.Throws<InvalidDataException>(() => WorkshopParamFile.Parse(root));
            root = Json(S5Fixture.WorkshopPath);
            root["recipe1"]["days"] = 1.5;
            Assert.Throws<InvalidDataException>(() => WorkshopParamFile.Parse(root));
        }

        [Fact]
        public void Read_RejectsMissingFile()
        {
            Assert.ThrowsAny<Exception>(() => StorageParamFile.Read(RepoPaths.Combine("tests", "Fixtures", "storage_v0", "nope.json")));
            Assert.ThrowsAny<Exception>(() => WorkforceParamFile.Read(RepoPaths.Combine("tests", "Fixtures", "workforce_v0", "nope.json")));
            Assert.ThrowsAny<Exception>(() => WorkshopParamFile.Read(RepoPaths.Combine("tests", "Fixtures", "workshop_v0", "nope.json")));
        }

        [Fact]
        public void FixtureValues_PassValidate_AndFingerprintsAreStable()
        {
            S5Fixture.Storage().Validate();
            S5Fixture.Workforce().Validate();
            S5Fixture.Workshop().Validate();
            Assert.Equal(S5Fixture.Storage().Fingerprint(), S5Fixture.Storage().Fingerprint());
            Assert.Equal(S5Fixture.Workforce().Fingerprint(), S5Fixture.Workforce().Fingerprint());
            Assert.Equal(S5Fixture.Workshop().Fingerprint(), S5Fixture.Workshop().Fingerprint());
        }

        [Fact]
        public void Fixtures_AndContentAreIdenticalCopiesUntilTheDesignerChoosesOtherwise()
        {
            Assert.Equal(File.ReadAllText(S5Fixture.StoragePath), File.ReadAllText(RepoPaths.Combine("content", "storage.json")));
            // S10 Calibration v1（ADR-0030）：设计者有意让 workforce / workshop 的 content 偏离冻结夹具。
            // 守卫不删除：夹具 + 已登记的 S10 差异必须与 content 完全相等；任何未登记的改动仍然失败。
            JObject workforce = JObject.Parse(File.ReadAllText(S5Fixture.WorkforcePath));
            workforce["job2"]["default_priority"] = 2;
            workforce["job6"]["default_priority"] = 3;
            // C1 开局经济校准（ADR-0047）：采矿先于手工、纺织补缺（采石 / 挖黏土要 2 人才能开工，手工没有石头也做不了工具）
            workforce["job3"]["default_priority"] = 4;
            workforce["job4"]["default_priority"] = 5;
            workforce["job5"]["default_priority"] = 6;
            Assert.True(JToken.DeepEquals(workforce, JObject.Parse(File.ReadAllText(RepoPaths.Combine("content", "workforce.json")))),
                "workforce.json 与夹具的差异超出 ADR-0030（S10）与 ADR-0047（C1）登记的校准");
            JObject workshop = JObject.Parse(File.ReadAllText(S5Fixture.WorkshopPath));
            workshop["recipe0"]["workers"] = 1;
            workshop["recipe0"]["out_qty"] = 5000;
            workshop["recipe6"]["days"] = 1;
            Assert.True(JToken.DeepEquals(workshop, JObject.Parse(File.ReadAllText(RepoPaths.Combine("content", "workshop.json")))),
                "workshop.json 与夹具的差异超出 ADR-0030 登记的 S10 校准");
        }

        [Fact]
        public void FixtureStorage_CoversEveryResourceAndFitsTheInitialStock()
        {
            StorageParams s = S5Fixture.Storage();
            Colony.Core.Agriculture.ResourceModel m = S5Fixture.NewResources();
            for (int k = 0; k < Colony.Core.Agriculture.ResourceKind.ExtendedCount; k++)
            {
                Assert.True(m.CapacityFor(k) > 0, "没有容器接受资源 " + k);
            }
            Assert.Equal(s.ContainerCount, m.ContainerCount);
            Assert.Equal(m.Initial(Colony.Core.Agriculture.ResourceKind.Food), m.Stock(Colony.Core.Agriculture.ResourceKind.Food));
        }

        [Fact]
        public void FixtureWorkshop_OnlyContainsTheDesignedChains()
        {
            WorkshopParams p = S5Fixture.Workshop();
            Assert.Equal(11, Craft.Count);
            // 采集类（无原料）、加工类、粮食加工、燃料、工具、衣物：只用已有的资源种类，不含交易或价格。
            Assert.Equal(Colony.Core.Agriculture.ResourceKind.Preserved, p.OutKind[Craft.PreserveFood]);
            Assert.Equal(Colony.Core.Agriculture.ResourceKind.Food, p.In1Kind[Craft.PreserveFood]);
            Assert.Equal(Colony.Core.Agriculture.ResourceKind.Fuel, p.OutKind[Craft.BurnFuel]);
            Assert.Equal(Colony.Core.Agriculture.ResourceKind.Tools, p.OutKind[Craft.MakeTool]);
            Assert.Equal(Colony.Core.Agriculture.ResourceKind.Clothing, p.OutKind[Craft.SewClothing]);
        }
    }
}
