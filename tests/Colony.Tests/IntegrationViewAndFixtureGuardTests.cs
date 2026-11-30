using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>S2e 集成关卡：整条链不向玩家视图泄露只属于 Oracle 的信息；冻结的参考夹具与参数夹具没有被改动。</summary>
    public class IntegrationViewAndFixtureGuardTests
    {
        private static readonly Type[] PlayerViews = new Type[] { typeof(ClimatePlayerView), typeof(WaterPlayerView), typeof(LandPlayerView) };

        [Fact]
        public void PlayerViews_ExposeOnlyPlainIntegerObservations_NeverOracleStructuresOrLongStores()
        {
            List<string> exposed = new List<string>();
            for (int t = 0; t < PlayerViews.Length; t++)
            {
                Type type = PlayerViews[t];
                foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    Assert.True(property.PropertyType == typeof(int), type.Name + "." + property.Name + " 的类型 " + property.PropertyType.Name + " 不是 int");
                    exposed.Add(type.Name + "." + property.Name);
                }
                foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (method.IsSpecialName) continue;
                    Assert.True(method.ReturnType == typeof(int), type.Name + "." + method.Name + " 的返回类型 " + method.ReturnType.Name + " 不是 int");
                    foreach (ParameterInfo parameter in method.GetParameters())
                    {
                        Assert.True(parameter.ParameterType == typeof(int), type.Name + "." + method.Name + " 的参数类型不是 int");
                    }
                    exposed.Add(type.Name + "." + method.Name);
                }
            }
            exposed.Sort(StringComparer.Ordinal);
            Assert.Equal(new string[]
            {
                "ClimatePlayerView.Precipitation01mm",
                "ClimatePlayerView.Temperature01C",
                "LandPlayerView.VegetationAt",
                "WaterPlayerView.DepthMm",
                "WaterPlayerView.FloodedCells",
                "WaterPlayerView.RiverStageMm",
                "WaterPlayerView.WetCells"
            }, exposed.ToArray());
        }

        [Fact]
        public void PlayerAndOracleRegistries_AreDisjoint_ForEveryChainView()
        {
            Chain chain = Chain.Create(13UL);
            Assert.NotNull(chain.Sim.Player.Get<ClimatePlayerView>());
            Assert.NotNull(chain.Sim.Player.Get<WaterPlayerView>());
            Assert.NotNull(chain.Sim.Player.Get<LandPlayerView>());
            Assert.Null(chain.Sim.Player.Get<ClimateOracleView>());
            Assert.Null(chain.Sim.Player.Get<WaterOracleView>());
            Assert.Null(chain.Sim.Player.Get<LandOracleView>());
            Assert.NotNull(chain.Sim.Oracle.Get<ClimateOracleView>());
            Assert.NotNull(chain.Sim.Oracle.Get<WaterOracleView>());
            Assert.NotNull(chain.Sim.Oracle.Get<LandOracleView>());
            Assert.Null(chain.Sim.Oracle.Get<ClimatePlayerView>());
            Assert.Null(chain.Sim.Oracle.Get<WaterPlayerView>());
            Assert.Null(chain.Sim.Oracle.Get<LandPlayerView>());
        }

        private static void AssertSamePlayerObservations(Chain a, Chain b, string tag)
        {
            ClimatePlayerView ca = a.Sim.Player.Get<ClimatePlayerView>();
            ClimatePlayerView cb = b.Sim.Player.Get<ClimatePlayerView>();
            WaterPlayerView wa = a.Sim.Player.Get<WaterPlayerView>();
            WaterPlayerView wb = b.Sim.Player.Get<WaterPlayerView>();
            LandPlayerView la = a.Sim.Player.Get<LandPlayerView>();
            LandPlayerView lb = b.Sim.Player.Get<LandPlayerView>();
            Assert.True(ca.Temperature01C == cb.Temperature01C && ca.Precipitation01mm == cb.Precipitation01mm, tag + " 玩家看到的天气不同");
            Assert.True(wa.RiverStageMm == wb.RiverStageMm && wa.FloodedCells == wb.FloodedCells && wa.WetCells == wb.WetCells, tag + " 玩家看到的水情不同");
            for (int c = 0; c < Chain.Cells; c++)
            {
                Assert.True(wa.DepthMm(c) == wb.DepthMm(c), tag + " 格 " + c + " 玩家看到的水深不同");
                Assert.True(la.VegetationAt(c) == lb.VegetationAt(c), tag + " 格 " + c + " 玩家看到的植被不同");
            }
        }

        [Fact]
        public void HiddenLandInformation_DoesNotChangeWhatThePlayerObserves()
        {
            // 两个世界只在「肥力的基础值」上不同：肥力在这一版模型里不影响天气、水与植被，
            // 所以玩家看到的一切必须完全相同，而 Oracle 视图里的肥力与土地摘要必须不同（隐藏的真相确实存在，且没有泄露）。
            ParamFiles changed = FixtureData.Params();
            changed.SetOverride("land.fertility.base_by_soil", new JArray(701, 601, 301));
            Chain a = Chain.Create(13UL);
            Chain b = Chain.Create(13UL, 4, changed);
            AssertSamePlayerObservations(a, b, "tick 0");
            int[] samples = new int[] { 500, 4000, 9000, 26064, 26114, 26130, 26400 };
            long done = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                int ticks = samples[i] - (int)done;
                a.Sim.Step(ticks);
                b.Sim.Step(ticks);
                done = samples[i];
                AssertSamePlayerObservations(a, b, "tick " + samples[i]);
            }
            bool fertilityDiffers = false;
            for (int c = 0; c < Chain.Cells; c++)
            {
                if (a.L.FertilityAt(c) != b.L.FertilityAt(c)) fertilityDiffers = true;
            }
            Assert.True(fertilityDiffers, "Oracle 视图里的肥力应该不同");
            Assert.NotEqual(a.L.Digest(), b.L.Digest());
            Assert.NotEqual(a.Sim.StateHash(), b.Sim.StateHash());
        }

        // ------------------------------------------------------------------ 冻结夹具保护

        private static string Sha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(File.ReadAllBytes(path));
                return SaveBytes.Hex(hash);
            }
        }

        [Fact]
        public void FrozenFixturesAndParameterFixtures_MatchTheirManifestHashes_AndNoFileWasAddedOrRemoved()
        {
            JObject manifest = FixtureData.Expected("manifest.json");

            JObject paramHashes = (JObject)manifest["params_sha256"];
            Assert.Equal(4, paramHashes.Count);
            foreach (JProperty property in paramHashes.Properties())
            {
                string actual = Sha256(Path.Combine(FixtureData.ParamsDir, property.Name));
                Assert.True(actual == (string)property.Value, "冻结参数 " + property.Name + " 的哈希与 manifest 不一致（被改动过？）");
            }

            JObject fileHashes = (JObject)manifest["files"];
            Assert.Equal(42, fileHashes.Count);
            HashSet<string> listed = new HashSet<string>();
            foreach (JProperty property in fileHashes.Properties())
            {
                listed.Add(property.Name);
                string actual = Sha256(Path.Combine(FixtureData.ExpectedDir, property.Name));
                Assert.True(actual == (string)property.Value, "参考夹具 " + property.Name + " 的哈希与 manifest 不一致（被重新生成或改动过？）");
            }

            // 没有多出或缺少的夹具文件（manifest.json 自己不在清单里）
            string[] onDisk = Directory.GetFiles(FixtureData.ExpectedDir);
            Assert.Equal(listed.Count + 1, onDisk.Length);
            for (int i = 0; i < onDisk.Length; i++)
            {
                string name = Path.GetFileName(onDisk[i]);
                Assert.True(name == "manifest.json" || listed.Contains(name), "夹具目录里有清单之外的文件 " + name);
            }
            string[] paramFilesOnDisk = Directory.GetFiles(FixtureData.ParamsDir);
            Assert.Equal(4, paramFilesOnDisk.Length);

            // 参数类别登记没有变化
            Assert.Equal(87, ParamCatalog.Count);
        }
    }
}
