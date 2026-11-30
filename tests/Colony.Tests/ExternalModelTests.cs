using System;
using System.IO;
using Colony.Core.External;
using Colony.Core.Kernel;
using Colony.Core.Records;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>S9 参数、站点、路线、证据与视图的测试。</summary>
    public class ExternalModelTests
    {
        [Fact]
        public void Params_FixtureEqualsContent_ValidateRejectsOutOfRange_AndFingerprintTracksValues()
        {
            string content = File.ReadAllText(RepoPaths.Combine("content", "external.json"));
            string fixture = File.ReadAllText(S9Fixture.ExternalPath);
            Assert.Equal(content, fixture);
            ExternalParams ok = S9Fixture.External();
            ok.Validate();
            Assert.Equal(ExternalParams.Count, ExternalParams.Names.Length);
            Assert.Equal(ExternalParams.Count, ExternalParamFile.RegisteredPaths().Length);
            ulong baseline = ok.Fingerprint();
            for (int i = 0; i < ExternalParams.Count; i++)
            {
                ExternalParams p = S9Fixture.External();
                p.V[i] = int.MaxValue;
                Assert.Throws<ArgumentException>(() => p.Validate());
                p.V[i] = -1;
                if (ExternalParams.Names[i] != "mission.cold_below_01c") Assert.Throws<ArgumentException>(() => p.Validate());
                ExternalParams q = S9Fixture.External();
                q.V[i] = q.V[i] == 0 ? 1 : q.V[i] - 1;
                Assert.NotEqual(baseline, q.Fingerprint());
            }
        }

        [Fact]
        public void ParamFile_RejectsUnregisteredAndMissingKeys()
        {
            Newtonsoft.Json.Linq.JObject root = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(S9Fixture.ExternalPath));
            ExternalParamFile.Parse(root);
            Newtonsoft.Json.Linq.JObject extra = (Newtonsoft.Json.Linq.JObject)root.DeepClone();
            ((Newtonsoft.Json.Linq.JObject)extra["site"])["surprise"] = 1;
            Assert.ThrowsAny<Exception>(() => ExternalParamFile.Parse(extra));
            Newtonsoft.Json.Linq.JObject missing = (Newtonsoft.Json.Linq.JObject)root.DeepClone();
            ((Newtonsoft.Json.Linq.JObject)missing["site"]).Remove("count_min");
            Assert.ThrowsAny<Exception>(() => ExternalParamFile.Parse(missing));
        }

        [Fact]
        public void Types_AreClosedSets_WithValidators()
        {
            Assert.Equal(3, SiteType.Count);
            Assert.Equal(4, SiteClaim.Count);
            Assert.Equal(5, MissionPurpose.Count);
            Assert.Equal(3, Strategy.Count);
            Assert.True(SiteType.IsValid(2));
            Assert.False(SiteType.IsValid(3));
            Assert.False(SiteType.IsValid(-1));
            Assert.False(SiteClaim.IsValid(4));
            Assert.False(MissionPurpose.IsValid(5));
            Assert.False(Strategy.IsValid(-1));
        }

        [Fact]
        public void Sites_AreBounded_Valid_AndDeterministic()
        {
            ExternalParams p = S9Fixture.External();
            int min = S9Fixture.Get(p, "site.count_min");
            int max = S9Fixture.Get(p, "site.count_max");
            Assert.InRange(max, min, 12);
            for (ulong seed = 1; seed <= 6; seed++)
            {
                ExternalModel a = S9Fixture.Model(S9Fixture.Lively(seed, 4));
                ExternalModel b = S9Fixture.Model(S9Fixture.Lively(seed, 4));
                Assert.InRange(a.SiteCount, min, max);
                Assert.True(a.RouteCount <= 96);
                Assert.Equal(a.GeometryDigest, b.GeometryDigest);
                bool[] types = new bool[SiteType.Count];
                for (int s = 1; s <= a.SiteCount; s++)
                {
                    Assert.True(SiteType.IsValid(a.SiteTypeOf(s)));
                    types[a.SiteTypeOf(s)] = true;
                    Assert.True(AbandonReason.IsValid(a.SiteReason(s)));
                    Assert.InRange(a.SiteCondition(s), 0, 1000);
                    Assert.True(a.SiteDistance(s) > 0);
                    for (int t = s + 1; t <= a.SiteCount; t++) Assert.NotEqual(a.SiteCellOf(s), a.SiteCellOf(t));
                    for (int k = 0; k < 3; k++)
                    {
                        Assert.InRange(a.PoolRemaining(s, k), 0, a.PoolInitial(s, k));
                    }
                }
                for (int r = 1; r <= a.RouteCount; r++)
                {
                    Assert.True(a.RouteDistance(r) > 0);
                    Assert.True(a.RouteDays(r) >= 1);
                    Assert.InRange(a.RouteFamiliarity(r), 0, 1000);
                }
            }
            Assert.NotEqual(S9Fixture.Model(S9Fixture.Lively(1UL, 4)).GeometryDigest, S9Fixture.Model(S9Fixture.Lively(2UL, 4)).GeometryDigest);
        }

        [Fact]
        public void InitiallyKnownSites_MatchTheParameter_AndOthersAreInvisibleToThePlayer()
        {
            Simulation sim = S9Fixture.Lively(13UL, 4);
            ExternalModel m = S9Fixture.Model(sim);
            ExternalPlayerView player = S9Fixture.Player(sim);
            int expected = Math.Min(S9Fixture.Get(S9Fixture.External(), "site.initially_known"), m.SiteCount);
            Assert.Equal(expected, player.KnownSiteCount);
            for (int s = 1; s <= m.SiteCount; s++)
            {
                if (player.IsKnown(s)) continue;
                Assert.Equal(-1, player.TypeOf(s));
                Assert.Equal(-1, player.X(s));
                Assert.Equal(-1, player.Distance(s));
                Assert.Equal(-1, player.EvidenceCount(s));
                for (int c = 0; c < SiteClaim.Count; c++)
                {
                    Assert.Equal(-1, player.Fact(s, c));
                    Assert.Equal(-1, player.ResidentVersion(s, c));
                }
                Assert.Equal(1, player.MissionAvailability(s));
            }
            Assert.Equal(-1, player.TypeOf(0));
            Assert.Equal(-1, player.TypeOf(9999));
        }

        [Fact]
        public void PlayerFacts_AreOnlyWhatWasObserved_NeverTheOracleTruth()
        {
            Simulation sim = S9Fixture.Lively(13UL, 4);
            ExternalModel m = S9Fixture.Model(sim);
            ExternalPlayerView player = S9Fixture.Player(sim);
            int site = player.KnownSiteAt(0);
            Assert.True(site > 0, "测试前提：至少有一个初始已知站点");
            for (int c = 0; c < SiteClaim.Count; c++) Assert.Equal(-1, player.Fact(site, c));
            Assert.False(player.Inspected(site));
            sim.Enqueue(new InspectSiteCommand(site));
            sim.Step(4);
            Assert.True(player.Inspected(site), "查阅命令应生效");
            int known = 0;
            for (int c = 0; c < SiteClaim.Count; c++) { if (player.Fact(site, c) >= 0) known++; }
            Assert.True(known > 0 || player.EvidenceCount(site) > 0 || player.ResidentVersion(site, 0) >= 0, "查阅之后应得到传闻或证据");
            Assert.Equal(m.PoolRemaining(site, 0), S9Fixture.Oracle(sim).Model.PoolRemaining(site, 0));
        }

        [Fact]
        public void InvalidCommands_AreIgnoredAndCounted_WithoutChangingTheWorld()
        {
            Simulation sim = S9Fixture.Lively(13UL, 4);
            ExternalModel m = S9Fixture.Model(sim);
            int before = m.Rejected;
            sim.Enqueue(new InspectSiteCommand(9999));
            sim.Enqueue(new LaunchExpeditionCommand(1, 0, 0, -1, 0, 0, 0, 0));
            sim.Enqueue(new LaunchExpeditionCommand(9999, 0, 0, -1, 1, 0, 0, 0));
            sim.Enqueue(new CancelExpeditionCommand(77));
            sim.Enqueue(new DecideVisitorCommand(77, VisitAction.Accept));
            sim.Enqueue(new BuyCommand(9, 0, 1, 1));
            sim.Enqueue(new SellCommand(9, 0, 1, 1));
            sim.Enqueue(new TradeDecisionCommand(9, TradeAction.Defer));
            sim.Enqueue(new SetPolicyCommand(9));
            sim.Enqueue(new PlantTrialCommand(77));
            sim.Step(4);
            Assert.True(m.Rejected >= before + 10, "无效命令应被计数：" + (m.Rejected - before));
            Assert.Equal(0, m.MissionCount);
            Assert.Equal(0, m.TradeCount);
            Assert.Equal(0, m.PolicyLevel);
        }

        [Fact]
        public void Chain_HasSixteenSystemsWithExternalLast_AndGuardsRejectBadAssembly()
        {
            Simulation sim = S9Fixture.Lively(13UL, 4);
            string signature = sim.SystemSignature();
            Assert.EndsWith("records|lifecycle|norms|external", signature);
            Assert.Equal(16, signature.Split('|').Length);
            Assert.Throws<InvalidOperationException>(() => S9Fixture.BuildChain(13UL, 4, S7Fixture.Lifecycle(), HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 1));
            Assert.Throws<ArgumentNullException>(() => new ExternalSystem(null, null, null, null, null, null, null, null, null, null, null, null));
            Assert.Throws<ArgumentNullException>(() => new ExternalSystem(S9Fixture.External(), null, null, null, null, null, null, null, null, null, null, null));
        }
    }
}
