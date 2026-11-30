# Unity 兼容烟雾测试（M0）

目的：证明 `Colony.Core` 与 `Colony.IO` 能在你实际使用的 **Unity 6 版本**里编译并运行，并且
状态哈希与 .NET 命令行**逐位一致**。Unity 在 Phase 1A 只是表现层验证壳，不做最终 3D、美术、动画、Shader、VFX 或复杂 UI。

## 步骤

1. 用 Unity Hub 在仓库根目录 `colony/` 下新建一个 Unity 6 项目，项目名 `viewer`（任意 3D 模板即可）。
   **记下编辑器的完整版本号**（例如 `6000.x.y`），后面要报告。
2. 关闭 Unity，把 `manifest.snippet.json` 里的三行合并进 `viewer/Packages/manifest.json` 的 `dependencies`。
   路径 `file:../../src/Colony.Core` 是相对 `viewer/Packages/` 的。
3. 把本目录的 `Assets/ColonySmoke` 整个复制到 `viewer/Assets/`。
4. 打开项目，等待编译。**Console 里不应有红色错误。** 把所有警告也记下来。
5. 菜单 `Colony > Run Smoke Checks`，应弹出 `RESULT: PASS`。
6. 新建空场景，新建空 GameObject，挂上 `ColonySmokeBehaviour`，点 Play：
   - 左上角显示 `SMOKE CHECKS: PASS`；
   - 16 个格子在变化（Core -> PlayerView -> Unity）；
   - 点 `Command: cell 3 += 250`，格子 3 增加（玩家操作 -> Command -> Core）；
   - 点 `Command: invalid cell 999`，下方出现 `kind 1` 的 Signal（Core -> Signal -> Unity）。
7. 批处理（可选，用于以后自动化）：
   `Unity -batchmode -nographics -projectPath viewer -executeMethod ColonySmokeBatch.RunBatch -logFile smoke.log`
8. **IL2CPP 检查（建议）**：Project Settings > Player > Scripting Backend 分别设为 Mono 与 IL2CPP，各构建一个
   Windows Player，运行同一场景，确认两者都显示 PASS。IL2CPP 最容易暴露的是 Newtonsoft 的反射裁剪问题
   （`link.xml` 已处理，若仍失败请贴出日志）。

## 需要回报的内容

- Unity 编辑器完整版本号；Project Settings > Player > Api Compatibility Level 的值（预期 `.NET Standard 2.1`）。
- 编译错误与警告的完整文本（若有）。
- `RESULT: PASS` 或 `FAIL` 以及所有 `FAIL` 行。
- Mono 与 IL2CPP 两种后端各自的结果。
- Unity 是否在 `src/Colony.Core`、`src/Colony.IO` 下生成了 `.meta` 文件（`.gitignore` 已忽略，但请告知）。

## 若失败

- 语法错误：说明 Core 用了 Unity 当前编译器不支持的语言特性。**不要改 Unity 设置迁就它**，把报错贴给我，
  由我收窄 Core 的语言子集并写 ADR。
- 哈希不一致：说明有运行时差异进入了状态。这是最重要的发现，请贴出两边的值。
