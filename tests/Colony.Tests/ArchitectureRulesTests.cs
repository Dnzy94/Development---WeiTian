using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// 把「Core 的铁律」变成会失败的测试，而不是靠自觉。
    /// 这是 M0 对 Unity 兼容与确定性的静态把关；是否放宽任何一条，必须先写 ADR。
    /// </summary>
    public class ArchitectureRulesTests
    {
        private sealed class Rule
        {
            public readonly string Why;
            public readonly Regex Pattern;

            public Rule(string why, string pattern)
            {
                Why = why;
                Pattern = new Regex(pattern, RegexOptions.CultureInvariant);
            }
        }

        private static readonly Rule[] BannedInCore = new Rule[]
        {
            new Rule("System.Random 的实现随运行时变化且有隐藏状态，用 Rng（键控随机）", @"\bSystem\.Random\b|\bnew\s+Random\s*\("),
            new Rule("墙钟时间会破坏确定性", @"\bDateTime\.(Now|UtcNow|Today)\b|\bStopwatch\b|\bEnvironment\.TickCount\b"),
            new Rule("Guid.NewGuid 不可复现", @"\bGuid\.NewGuid\b"),
            new Rule("HashCode / GetHashCode 在现代 .NET 中被随机化", @"\bHashCode\b|\.GetHashCode\s*\("),
            new Rule("模拟内部不得使用线程与异步", @"\bThread\b|\bTask\b|\basync\b|\bawait\b|\bParallel\.|\bThreadPool\b"),
            new Rule("Core 状态不得使用浮点（用整数定点），避免跨运行时差异", @"\b(float|double|decimal)\b|\bMathF\b|\bMath\.(Sin|Cos|Tan|Atan|Atan2|Pow|Exp|Log|Log10|Sqrt|Round|Floor|Ceiling)\b"),
            new Rule("tick 内不得使用 LINQ（分配与迭代顺序风险）", @"\bSystem\.Linq\b"),
            new Rule("System.Text.Json 在 Unity 中不可用", @"\bSystem\.Text\.Json\b"),
            new Rule("BitOperations 不在 .NET Standard 2.1 中", @"\bBitOperations\b"),
            new Rule("Core 不得引用引擎", @"\bUnityEngine\b|\bUnityEditor\b|\bGodot\b"),
            new Rule("Core 不得依赖 JSON 库（参数解析在 IO 层，Core 只接收 typed 数据）", @"\bNewtonsoft\b|\bJObject\b|\bJToken\b|\bJsonConvert\b"),
            new Rule("不使用 C# 10 及以上的文件范围命名空间", @"^\s*namespace\s+[\w\.]+\s*;"),
            new Rule("不使用 global using（C# 10）", @"^\s*global\s+using\b"),
            new Rule("不使用 record 与 init（Unity 不支持 init 只读设置器）", @"\brecord\b\s+(class|struct)?\s*\w|\{\s*get\s*;\s*init\s*;|\binit\s*;"),
            new Rule("不使用 required / 原始字符串 / 集合表达式（C# 11 及以上）", @"\brequired\s+(public|internal)\b|\""\""\""")
        };

        private static IEnumerable<string> CoreSourceFiles()
        {
            string dir = RepoPaths.Combine("src", "Colony.Core");
            foreach (string path in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                if (path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)) continue;
                if (path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)) continue;
                yield return path;
            }
        }

        private static bool IsCommentLine(string line)
        {
            string t = line.TrimStart();
            return t.StartsWith("//", StringComparison.Ordinal) || t.StartsWith("*", StringComparison.Ordinal) || t.StartsWith("/*", StringComparison.Ordinal);
        }

        [Fact]
        public void CoreSources_ContainNoBannedConstructs()
        {
            List<string> violations = new List<string>();
            int files = 0;
            foreach (string path in CoreSourceFiles())
            {
                files++;
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (IsCommentLine(lines[i])) continue;
                    for (int r = 0; r < BannedInCore.Length; r++)
                    {
                        if (BannedInCore[r].Pattern.IsMatch(lines[i]))
                            violations.Add(Path.GetFileName(path) + ":" + (i + 1) + "  " + BannedInCore[r].Why + "  >>  " + lines[i].Trim());
                    }
                }
            }
            Assert.True(files > 0, "没有找到 Core 源文件，检查 RepoPaths");
            Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
        }

        [Fact]
        public void CoreProject_TargetsNetStandard21_WithZeroDependencies()
        {
            string csproj = File.ReadAllText(RepoPaths.Combine("src", "Colony.Core", "Colony.Core.csproj"));
            Assert.Contains("<TargetFramework>netstandard2.1</TargetFramework>", csproj);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.DoesNotContain("ProjectReference", csproj);
        }

        [Fact]
        public void IoProject_TargetsNetStandard21_AndOnlyDependsOnCoreAndNewtonsoft()
        {
            string csproj = File.ReadAllText(RepoPaths.Combine("src", "Colony.IO", "Colony.IO.csproj"));
            Assert.Contains("<TargetFramework>netstandard2.1</TargetFramework>", csproj);
            Assert.Contains("Newtonsoft.Json", csproj);
            Assert.DoesNotContain("Colony.Harness", csproj);
        }

        [Fact]
        public void CoreAsmdef_ForbidsEngineReferences()
        {
            string asmdef = File.ReadAllText(RepoPaths.Combine("src", "Colony.Core", "Colony.Core.asmdef"));
            Assert.Contains("\"noEngineReferences\": true", asmdef);
        }

        [Fact]
        public void CoreHasNoStaticMutableFields()
        {
            // 静态字段只允许 const / readonly（保证一个 Simulation 实例就是一局，批量模拟可以并行）
            Regex staticField = new Regex(@"^\s*(public|private|internal|protected)?\s*static\s+(?!readonly\b)(?!class\b)(?!extern\b)[\w<>\[\],\s]+\s+\w+\s*(=|;)", RegexOptions.CultureInvariant);
            List<string> violations = new List<string>();
            foreach (string path in CoreSourceFiles())
            {
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (IsCommentLine(lines[i])) continue;
                    string line = lines[i];
                    if (line.Contains("(")) continue; // 方法与构造函数不是字段
                    if (staticField.IsMatch(line) && !line.Contains(" const "))
                        violations.Add(Path.GetFileName(path) + ":" + (i + 1) + "  " + line.Trim());
                }
            }
            Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
        }
    }
}
