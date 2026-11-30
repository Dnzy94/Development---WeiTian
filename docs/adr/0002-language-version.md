# ADR-0002：C# 语言版本不作为永久原则

状态：已采纳（M0），以 Unity 烟雾测试结果为准

- Core 与 IO **不显式设置 LangVersion**。SDK 对 netstandard2.1 的默认值是 C# 8，是 Unity 6 所支持版本的子集。
- 是否提升语言版本，只由 M0 的 Unity 兼容烟雾测试结果决定：用 Unity 实际目标版本的编译器编译通过的共同子集即可。
- `ArchitectureRulesTests` 禁止 C# 10 及以上的文件范围命名空间、global using、`init`、`record`、`required`、原始字符串。
  这些规则是**当前的保守默认**，不是教条：烟雾测试证明可以放宽后，应先修改规则再使用。
- 烟雾测试还需回报 Unity 编辑器完整版本号与 API Compatibility Level（预期 .NET Standard 2.1）。
