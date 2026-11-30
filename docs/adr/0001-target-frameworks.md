# ADR-0001：目标框架与依赖方向

状态：已采纳（M0）

- `Colony.Core`、`Colony.IO`：`netstandard2.1`。
- `Colony.Harness`、`Colony.Tests`：`net10.0`。
- 依赖方向：Harness、Tests → IO → Core。Core 不引用任何上层，也不引用任何第三方包。

理由：Unity 6 只接受以 .NET Standard 或 .NET Framework 为目标的托管库，**不支持以现代 .NET 为目标的库**。
Core 与 IO 因此必须是 netstandard2.1，命令行工具才可以用现代运行时。
.NET 8 与 .NET 9 将于 2026-11-10 结束支持，所以工具链用 .NET 10（LTS）。
本地没有 .NET 10 SDK 时，先安装它，不要把工具项目降级到 net8.0。
