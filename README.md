# 圩田（工作名）· Phase 1A

> **产品设计基线**：《圩田》最终想成为什么游戏、玩家应该体验什么、各系统的实现状态与缺口，见 [`docs/DESIGN_MASTER.md`](docs/DESIGN_MASTER.md)（最高层设计；技术细节仍以 ADR 与 `docs/PROJECT_FACTS.md` 为准）。

当前状态：

> **2026-11-28 状态更正**：
> - 下面各里程碑里写着"等待在 .NET 10 上运行"、"尚未在 Windows 上编译或运行"、"Unity 烟雾测试尚未回报"的，是当时的历史状态，已经过时。
> - 这些测试现在都包含在 `dotnet test tests\Colony.Tests` 里，Windows 实测 **1215/1215 PASS**，`verify` PASS。
> - Unity U0–U5.1 已在 Unity 6000.6.11f1 中构建并通过 Standalone 自检与真实点击测试。
> - 最新进展见本列表末尾的 U5 / U5.1 条目。

- **M0**：在 Windows 本机通过（dotnet test 55/55，Harness verify PASS）。Unity 烟雾测试尚未回报。
- **M1 / S1**：Python 参考模型已完成（地形、气候、水文、水面、土地）。
- **M1 / S2-0**：参考规格收口、对照夹具与 ADR 已完成并获确认。
- **M1 / S2a**：参数加载（typed）、参数类别强制、地形 C# 实现与夹具对照测试已编写，**等待在 .NET 10 上运行 `dotnet test`**。已在 Windows 上验证：85/85，Harness verify PASS，S2a 已冻结。
- **M1 / S2b**：气候（年度倾向、逐日气温与降水、气候系统）的 C# 实现与夹具对照测试已编写，**等待在 .NET 10 上运行 `dotnet test`**。预期 142/142（之前 85 + 新增 57）。
- **M1 / S2c**：水（水文、水位、漫溢淹没、退水、水系统与存档）的 C# 实现与夹具对照测试已编写，**等待在 .NET 10 上运行 `dotnet test`**。S2d 之后尚未开始。
- **M1 / S2d**：土地（肥力、湿度、植被、洪水后果标签、土地系统与存档）的 C# 实现与夹具对照测试已编写，**等待在 .NET 10 上运行 `dotnet test`**。S2e 之后尚未开始。
- **M1 / S2e**：气候 → 水 → 土地的集成关卡测试已编写（只有测试与测试辅助，没有改动生产代码），**等待在 .NET 10 上运行 `dotnet test`**。预期 315/315（之前 266 + 新增 49）。
- **M1 / S3a**：人口基础（Person / Household、确定性初始人口、逐日年龄推进、存档与视图）已编写，**等待在 .NET 10 上运行 `dotnet test`**。预期 362/362（之前 315 + 新增 47）。不含食物、疾病、出生、死亡、婚姻等任何后续系统。
- **M1 / S3b**：年龄段、家户构成、抚养负担与每日需求（食物、水、燃料；只有需求，没有供给）已编写，S3a 已在 Windows 上验证为 362/362 并冻结。**等待在 .NET 10 上运行 `dotnet test`**。
- **M1 / S3c**：健康与疾病基础（五类疾病，没有死亡与治疗）已在 Windows 上验证为 454/454 并冻结。
- **M1 / S3d**：关系、事件记录、个人记忆、家户故事与编年史基础已在 Windows 上验证为 541/541 并冻结。
- **M1 / S4**：农业、食物基础、基础生产与资源账本（在 Windows 上通过：632/632，Harness verify PASS）。
- **M1 / S5**：资源经济、仓储（容器、容量、腐败机制）、劳动力（岗位、配额、优先级、效用匹配）、工坊（11 个配方、订单队列）、食物 ↔ 需求 ↔ 健康接入、原因流水；十系统链路 climate → … → agriculture → storage → workshop → workforce。已在 Windows 上验证：760 项测试，Harness verify PASS（首次运行 1 项为测试预期写错，已修）。没有贸易、价格、迁徙、出生死亡婚姻、人格、规约、后果沉降、探索、运输。
- **M1 / S5.1**：空间化的仓储与劳动力：家户/容器/岗位的格子位置（落盘、入 StateHash）、就近入库与出库（距离相同按容器编号）、岗位匹配计入住所到工作点的格子距离（距离计算隔离在 `GridMetric`）、现役工人稳定、决策诊断；十一系统链路在人口后加入 `spatial`。S5 十系统链路与 760 项测试未改动。**尚未在 Windows 上编译或运行**：静态检查共 814 项测试（760 + 54 新增），请执行 `dotnet test tests\Colony.Tests` 与 `dotnet run --project src\Colony.Harness -- verify`。见 ADR-0024。
- **M1 / S6**：教育、学徒、技能成长：做工/授课/学徒三种技能成长来源，教育政策（开关、强度、优先级、占用上限，玩家命令），教师不是固定岗位（临时授课、轮换、授课与带徒有真实产能损失），学生按目标技能与距离就近听课，学徒跟师傅干活有低效率产出；诊断说明谁被选、谁没被选、为什么。十二系统链路在劳动力后加入 `education`；S5.1 链路及其 814 项测试不变。已在 Windows 上验证为 857/857，Harness verify PASS。见 ADR-0025。
- **M1 / S7**：人口生命周期与后果沉淀基础：确定性出生（预留出生位）、年龄段变化、死亡（结构化死因链：高龄/疾病/营养不良/寒冷/伤病/洪水环境，可解释、落盘）、家户变化（出生、死亡、孤儿收养）、事件记录扩展（生命周期事件类型、通道位掩码、父事件、种子键）、后果日志（土地/人/家户三通道，每事件最多 4 条）、洪水/疾病暴发/死亡/技能里程碑四条后果链、记忆只引用事件编号、三条玩家命令（调查事件、查看后果、查看死因链）与 Player/Oracle 视图。十四系统链路在教育后加 `records` 与 `lifecycle`；S6 链路及其 857 项测试不变。**尚未在 Windows 上编译或运行**：静态检查共 897 项测试（857 + 40 新增）。见 ADR-0026。
- **M1 / S8**：规范、代际记忆与调查基础：从家户故事确定性推出五类有界规范（地点回避/季节/资源储存/安全/工作教育；候选→生效→减弱→过时，可复活，历史与来源事件不删除）、家户与社区范围、成年时按家户处境定向传承（亲历 > 听说 > 传统，保留事件编号，无随机）、感知差距三层（Oracle 真相 / 玩家已知 / 居民版本）、四种调查方法（事件/记忆/地形/环境）、五条玩家命令（接受/修订/暂停/拒绝/调查，带显式家户代价）、岗位效用钩子（`WorkforceModel.SetNormAdjust`，null 时行为不变）与 Player/Oracle 视图。十五系统链路在生命周期后加 `norms`；S7 链路及其 897 项测试不变。**尚未在 Windows 上编译或运行**：静态检查共 953 项测试（897 + 56 新增）。见 ADR-0027。
- **M1 / S9**：外部世界、探索、迁徙、贸易与外部行动者：8–12 个确定性站点（废弃农场/聚落/水利设施）、有界路线图、通用远征框架（目的×策略×撤退阈值，键控 RNG 结算，五档结果与事件记录）、感知差距证据（真相/玩家已知/居民版本）、种子与外来做法（候选规范，不永久加成）、来访者与有界迁出、有限库存的季节商人、命令 43–51、Player/Oracle 视图与完整存档。十六系统链路在规范后加 `external`。Windows 实测 986/986 通过且 Harness 通过（已冻结）。其后 S9 的依赖种子/自然出现的测试改为确定性受控夹具（未在 Windows 复测）。见 ADR-0028。
- **S10（最小骨架，未编译未运行）**：`Scenario`、`SettlementOutcome`/`OutcomeObserver`（只读派生自权威账本）、`SettlementFactory`、`ScenarioRunner`、`BatchReport` 与 `colony batch`（场景 × 种子范围 × 年数）。见 ADR-0029。
- **S10 Calibration v1**（Windows 实测：1012/1012，verify PASS）：呼吸道病程改为"取暖充足就好转、严寒或缺燃料才加重"（`content/calibration.json`，阈值 0 = 旧行为），并修正燃料产能上限、木材双人死锁、燃料默认优先级与第一年口粮缺口。5 年 100 种子：存活 89% → 99%，终局中位 3 → 24，死亡 22.0 → 4.6。见 ADR-0030（含 Before/After 与已知问题）。生产链路空家户读档 Bug 已修复（附录 B，1018/1018，verify PASS）。
- **S10 命令驱动配对实验（S10 已关闭）**：`colony batch --strategy default|good-winter|good-labor|poor --csv` 在指定日期经正常命令路径执行现有玩家命令（31–34）；Default 与 Calibration v1 基线逐字节一致。1025/1025，verify PASS。结果见 `docs/audit/2026-11-27-s10-command-driven-experiment.md`。
- **S11.1 人才基础**（本机实测 1038/1038，verify PASS）：先天聪明（概率 + 8% 在世占比上限，初始幸存者同规则，玩家可见，永久保留）与 Speed / Ceiling / Teaching 三个教育钩子；`content/talent.json` 为暂定值。生产链路追加第 17 个系统 `talent`；先天概率为 0 时 5 年 batch 与 Calibration v1 基线逐字节相同。见 ADR-0031 与 `docs/design/S11_DESIGN_BASELINE.md`。
- **S11.2 技能 → 工作速度**（本机实测 1053/1053，verify PASS）：技能缩短工坊每批工时（不足一天的余额跨日累计、原料与空间满足时同日续做）与农事劳动，只用对应专业技能，每批原料与产量不变；`content/skill_efficiency.json` 为暂定曲线（0 → 1.0×，900 → 1.924×，1000 → 2.0×）；中性曲线与 S11.1 逐字节相同。见 ADR-0032。
- **S11.3 专业资格、双专业与技能遗忘**（本机实测 1074/1074，verify PASS）：正式专业资格（普通人 1 个、双专业者 2 个，授予入口留给 S11.5）、双专业资格（聪明人才在技能成长里程碑上判定，floor(在世人数/100) 上限，只在授予时检查、既有资格永久保留——已确认的设计决定）、只按真实工作判定的实践与渐进遗忘（余额存档）、低于历史最高时恢复更快；`content/skill_retention.json` 全部暂定。生产链路追加第 18 个系统 `skills`；中性参数与 S11.2 逐字节相同。见 ADR-0033。
- **S11.4 师徒与知识传承**（本机实测 1088/1088，verify PASS）：复用 S6 学徒制度；学徒只在师傅当天真的干活时学习；一师多徒递减；工坊学徒随师傅班组计入工作量；师徒制不授予资格；没有真实的师徒间距离数据，距离修正未启用。`content/apprenticeship.json` 暂定；没有新系统、没有新 RNG 域、存档格式不变；中性参数与 S11.3 逐字节相同。见 ADR-0034。
- **S11.5 正式教育与专业资格**（本机实测 1100/1100，verify PASS）：在 S6 课堂之上加入"真实上课"事件、每岗位一门课程、学校座位（最小接口）与毕业授予正式资格（复用 S11.3 规则，不改变技能）；`content/formal_education.json` 暂定；没有新系统、没有新 RNG 域、系统顺序不变；无学校时与 S11.4 逐字节相同。见 ADR-0035。
- **S11.6 书籍与知识保存**（本机实测 1111/1111，verify PASS）：书是绑定一个行业的知识记录（作者 = 高技能或持证、真实写作、新书必须更好、作者死后仍在）；每人每天最多读一本、有限的技能进度、不算实践、不授予资格；书辅助正式课程但不能单独完成。`content/books.json` 暂定；没有新系统、没有新 RNG 域、系统顺序不变；不写书时与 S11.5 逐字节相同。见 ADR-0036。
- **S11.7 创新与工艺改进**（本机实测 1122/1122，verify PASS）：聚落级工艺改进记录，只来自真实实践的高技能者（聪明、资格、书加快进度），攒满后一次键控判定；每行业最多 3 层；唯一效果是缩短工时（每层 +5%）；创造者死后仍在。`content/innovation.json` 暂定；新增 RNG 域 Innovation = 19；没有新系统、系统顺序不变；关闭时与 S11.6 逐字节相同。见 ADR-0037。
- **U0 Unity Runtime Foundation**（`dotnet test` 1132/1132，verify PASS；Unity 6000.6.11f1 编译、构建 Windows Standalone 并实机自检 PASS，Unity 与 .NET 的 StateHash 逐位相同）：新增引擎无关的 `src/Colony.Runtime`（整数游戏时钟 Paused/×1/×2/×5/×10、会话、Core 存读档、调试摘要），Core 未改；×1/×2/×5/×10、不同帧率、暂停/恢复、存读档的 StateHash 与直接推进逐位相同。最小 Unity 6 项目在 `unity/`（自动搭建 Runtime、调试 HUD、占位世界、俯视相机）。见 ADR-0038 与 `unity/README.md`。
- **U1 World Map & Spatial Foundation**（`dotnet test` 1139/1139，verify PASS；Unity 6000.6.11f1 Windows Standalone 实机自检 PASS）：按 Core 的真实 32×32（每格 50 米）世界渲染——地形、河流、森林、丘陵、植被、水深、家户住所、仓库、岗位工作点、农田都来自 Core；道路与树木摆放是表现层夹具；左键点选、HUD 显示选中对象；Core 未改。见 ADR-0039。
- **U2 Residents & Workforce Visualization**（`dotnet test` 1144/1144，verify PASS；Unity Windows Standalone 实机自检 PASS）：每个 Core 在世居民一个约 1.75 米的低多边形小人；家户、住所、岗位、工作点、状态（Working/Idle/Teacher/Apprentice/Student/Child）全部来自 Core；一天内往返工作点是表现层插值（暂停时冻结，路线避水且确定）；出生出现、死亡消失；左键点选显示 Core 信息；Core 未改。见 ADR-0040。
- **U3 Player Information & UI Foundation**（`dotnet test` 1152/1152，verify PASS；Unity Windows Standalone 实机自检 44 项 PASS）：正式玩家 HUD——日期与季节（Core 日历）、人口、主资源（`content/ui.json` 指定，名称来自 Core）及 Core 账本的上一日真实变化、速度按钮（与键盘共用 `TimeControls`）、Info/Warning/Critical 警告（阈值在 `content/ui.json`，只看 Core 数据）、资源/人口/岗位与生产点面板、Idle 名单、统一的选中面板（居民、房屋、仓库、工坊、农田）；调试信息移到 F3。全部只读，Core 未改。见 ADR-0041。
- **U4 Player Control & Workforce Management**（`dotnet test` 1183/1183，verify PASS；Unity Editor Play Mode 与 Standalone 自检各 55/55 PASS；真实点击测试在 1280×720、1600×900、1920×1080 下各 16/16 PASS）：
  - **玩家管理**：
    - 行业目标人数（`SetQuota` 31）；
    - 四档优先级 Critical/High/Normal/Low（映射到 `SetPriority` 32，教育优先级同步平移）；
    - 工作点暂停/恢复（新增命令 52；暂停不改目标，有效配额为 0；不开工、不扣原料、不产生实践）。
  - **生效与存档**：所有设置经 Core 待处理队列在下一个模拟日生效，存读档完整保存（含待执行命令）。
  - **分配规则**：居民仍由 Core 自主分配；优先级只决定空缺的补人次序，不从其他行业抢人。
  - **政策实验**：100 种子 × 5 年见 `docs/audit/u4-policy-100x5-summary.md`。
  - 见 ADR-0042。
- **U5 Alpha Playability / Balance & Failure Audit**（`dotnet test` 1190/1190，verify PASS；Editor Play Mode 与 Standalone 自检各 55/55，真实点击 PASS）：
  - **审计工具**：新增 `colony alpha-audit`（`baseline / workforce / failure / micro / pacing / all`，100 种子 × 5 年，确定性 CSV 加摘要）。
  - **种子 55 灭绝**：查清是连续两年大旱把产量扣到 0；`drought_penalty_per_day` 8 → 6（Provisional）。
  - **学徒增益为 0**：查清是"师傅当天真干活"的日子只有 3.6%（设计交互），另修正 U4 实验的统计错误。
  - **新增界面信息**：关键生产停止的即时警告、死因、资源流水分项、"没有订单"状态。
  - **点选修复**：修复点选移动中居民的 Bug。
  - **结论**：达到内部技术 Alpha，节奏与内容还不够支撑连续几小时的游玩。
  - **开局规模预设**（`content/start_presets.json`）：Easy 15 / Normal 25（默认）/ Hard 35，各档独立校准开局人口、库存、岗位目标；存档会带上预设名；legacy 与旧存档保持不变。300 × 5 实验确认难度 Easy < Normal < Hard（`docs/audit/u5-start-presets-300x5-summary.md`）。
  - 最终：`dotnet test` 1199/1199，verify PASS，Editor 与 Standalone 自检各 61/61，真实点击 PASS。
  - 见 `docs/U5_PROGRESS.md`。
- **U5.1 燃料公平性**（`dotnet test` 1215/1215，verify PASS；Standalone 自检 64/64，真实点击 1280×720 / 1920×1080 各 20/20；Editor Play Mode 最终代码未验证，原因是 Unity 登录令牌）：
  - 开放燃料订单（现有 Core 命令 33，伐木营地 `Order fuel`）；
  - 新增秋季冬前提示 `fuel_winter`（`ui.json` 中 `winter_fuel_per_person` = 13，Provisional）；
  - 燃料警告只写 Core 能证实的数字，并说明烧柴单是否在等木材；
  - 死因 "cold" 改为 "respiratory illness"（Core 语义是呼吸道疾病）；
  - Hard 有缺口的聚落：不操作 69；只按警告 14；秋季按 3 次按钮 24（`docs/audit/u5-1-fuel-fairness-100x5-summary.md`）。
  - 公平性结论待 PM 决定。见 `docs/U5_PROGRESS.md` 第三部分与 ADR-0043。
- **U6-B 第一批（事件流 + 家户小传 + 来访者面板，Accept 隐藏）**（`dotnet test` 1238/1238，verify PASS）：
  - Core 新增只读视图 `ObservableFactsPlayerView`（ADR-0044，Accepted 2026-11-28）；
  - Runtime 新增事件流、来访者、家户小传读模型（只读 Player 层）；来访者决定只开放拒绝 / 搁置 / 临时收留；死因可调查（命令 37）；
  - 显示修复：授课规则说明、冬前提示每季最多一次且可关闭、配方人数说明、仓库将满提示、速度倍率测试、Oracle 引用棘轮；
  - 见 `docs/U6_PROGRESS.md`。
- **009 教育政策接入**（`dotnet test` 1244/1244，verify PASS；Standalone 与 Editor 自检各 70/70，真实点击两种分辨率各 34/34）：
  - 人口抽屉可调"哪些岗位受保护、不被选为教师"（命令 34，只改教育优先级）；
  - 显示资格获得人数与书数；
  - 见 `docs/U6_PROGRESS.md` 末节。
- **U8 画面与界面第一版**（指令 011；只改显示层；`dotnet test` 1244/1244，verify PASS；Standalone 与 Editor 自检各 71/71，真实点击两种分辨率各 34/34；StateHash 与改动前相同）：
  - 四季光色、雾、积雪，冬季按聚落燃料档位亮窗；确定的装饰森林（不进存档）、平滑道路、地面噪声、坡屋顶；
  - 界面：深木色面板、金边、横幅、可配置的系统字体（能显示中文），事件不再截断；
  - 所有数值在 `unity/Assets/Resources/WeitianVisual.json`（Provisional）；
  - 见 `docs/U8_VISUAL_DIRECTION.md`、`docs/U8_PROGRESS.md`。
- **指令 010：居民名字、承载力提示、中文界面第一步**（`dotnet test` 1257/1257，verify PASS；Standalone 与 Editor 自检各 74/74；真实点击中英文、两种分辨率各 34/34；StateHash 与 011 相同）：
  - ADR-0044 改为 Accepted；
  - 名字是显示标签（种子 + 编号），不进 Core；
  - 资源抽屉显示粮食流入 / 流出（新只读 Player 视图，不新增状态）；
  - 字符串表，新面板有中文，构建默认中文、测试用英文；
  - 春季筹划实验：现在不适合做成抉择；
  - 见 `docs/U6_PROGRESS.md` 末节与 `docs/audit/u6-spring-planning-diff.md`。
- **U9 画面第二轮**（指令 012；只改显示层；`dotnet test` 1257/1257，verify PASS；Standalone 与 Editor 自检各 74/74；真实点击中英文、两种分辨率各 34/34；StateHash 与 010 相同）：
  - 树按区块合并、两级细节；
  - 相机较高时用烘进地面的阴影，较低时开实时阴影；
  - 地图外有远景林冠；
  - 田块分季节配色，加垄沟；
  - 不同建筑类型的屋顶色不同；
  - 炊烟与暖色光晕（聚落级燃料驱动）；
  - 四种树形；
  - 1920 overview 不锁帧帧率回到 011 之前的 90%–99%，wide 为 155%–166%；
  - 见 `docs/U9_PROGRESS.md`。
- **大地图可行性评估**（指令 013；只读，没有改代码；`dotnet test` 结果不变）：Core 到 16× 面积每日耗时只多约 60%；瓶颈是地形生成器（放大的面积几乎全是丘陵）和显示层的整张地面贴图；见 `docs/U7_LARGE_MAP_ASSESSMENT.md`。
- **U10 画面第三轮**（指令 014；只改显示层；`dotnet test` 1257/1257，verify PASS；Standalone 与 Editor 自检各 74/74；真实点击中英文、两种分辨率各 34/34；StateHash 与 012 相同）：
  - 建筑换成 Quaternius MegaKit（CC0）模型，选中建筑有白色描边；
  - 栅栏、木箱、板车、石块，踩出的泥土圈；
  - 图标化顶栏（Kenney Game Icons，CC0，加程序绘制的资源图标），中英文；
  - 构建 +16.4 MB；1920 不锁帧帧率为 012 的 87%–94%；
  - 素材授权见 `docs/ASSET_LICENSES.md`，映射见 `docs/U10_ASSET_MAPPING.md`，进度与"还差什么"见 `docs/U10_PROGRESS.md`。
- **U11 比例与密度**（指令 015；只改显示层；显示格距 `display.metersPerCell` = 14 m（Core 仍是 50 m / 格）；树冠 5–9 m 并加密、道路与泥土画进地面并绕开建筑、居民 1.8 m、地面近景细节；`dotnet test` 1257/1257，verify PASS；自检 76 项（74 + 2 新增）；StateHash 与 014 相同）：规格见 `docs/U11_SCALE_SPEC.md`，进度、截图对照与"还差什么"见 `docs/U11_PROGRESS.md`。
- **长期要求（不是已确认设计）**：人员表可增长与家户形成被列为"1500 规模可玩前必须解决"，见 `docs/audit/2026-11-27-scale-locality-education-audit.md` 第九节。
- M2 到 M5 尚未开始。

## 前置条件

- .NET 10 SDK（`dotnet --version` 应为 10.x）。
- 第一次构建需要联网还原 NuGet 包（Newtonsoft.Json、xunit 等）。
- Unity 6 仅用于烟雾测试，见 `unity-smoke/README.md`。

## 命令

```
dotnet test tests/Colony.Tests                       # 全部单元测试
dotnet run --project src/Colony.Harness -- verify    # 与 Unity 共用的烟雾检查，打印 PASS / FAIL
dotnet run --project src/Colony.Harness -- run --seed 20261031 --years 2 --script golden
dotnet run --project src/Colony.Harness -- run --seed 20261031 --years 2 --script golden --save a.sav --log a.cmdlog
dotnet run --project src/Colony.Harness -- replay --log a.cmdlog
```

预期：`run ... --script golden` 的两年末哈希为 `0x4F3C2C7494B8F967`，一年末为 `0xEF31C23682A6A451`；
`replay` 打印同样的最终哈希。这两个值来自独立的 Python 参考实现（`python3 tools/golden_ref.py`）。

## 结构

```
colony/
├─ Colony.slnx
├─ Directory.Build.props          bin/obj 集中到 artifacts/（避免污染 Unity 本地包的源码目录）
├─ src/
│  ├─ Colony.Core/                netstandard2.1，零依赖：Kernel（Simulation、Calendar、Rng、序列化、命令、视图、Signal、回放）
│  │  └─ Kernel/Diagnostics/      ProbeSystem：M0 诊断夹具，不是玩法
│  ├─ Colony.IO/                  netstandard2.1 + Newtonsoft.Json：存档、命令日志、内容加载、节奏、SmokeChecks
│  └─ Colony.Harness/             net10.0 命令行：run / verify / replay
├─ tests/Colony.Tests/            xUnit
├─ content/                       sim.json、pacing.json（调参入口）
├─ tools/golden_ref.py            独立参考实现，生成金色值
├─ unity-smoke/                   Unity 兼容烟雾测试素材与说明
└─ docs/adr/                      架构决策记录
```

## Phase 1A 硬规则

任何新增架构、框架、抽象、模块或基础设施，如果不能直接服务 G1 到 G7、S1 到 S3、Gate H，
或者解决已经实际出现的问题，则不得因为「未来可能需要」而加入。

## M1 参考模型与夹具（S2-0）

```
python3 tools/test_reference.py       # 参考模型自身的 25 个测试
python3 tools/verify_fixtures.py      # 夹具校验：冻结参数哈希、逐字节重新生成、manifest、参数类别
python3 tools/export_fixtures.py      # 重新生成夹具（只读 tests/Fixtures/params_v0，拒绝读 content/）
python3 tools/m1_s1_report.py floods  # 统计报告（读 content/，设计层）
```

- `tests/Fixtures/params_v0/`：冻结的参数夹具；技术测试只读它。
- `tests/Fixtures/expected_v0/`：参考模型的预期输出，可定位到某一天、某一格。
- `content/`：游戏设计与平衡调整的地方；修改它不会影响任何技术夹具。
- 决策记录：`docs/adr/0007` 到 `0012`。
