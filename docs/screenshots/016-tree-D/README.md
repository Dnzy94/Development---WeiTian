# 016 树木 D 方案 + 冬季修正（阶段 4 的对照基线） 

- 截图时间：2026-11-30 20:35 – 20:38（本机时间）
- 对应提交：`43ec56b`
- 分辨率 1920×1080，Standalone 构建，暂停状态；原图为 PNG，这里转成 JPG（质量 90）以减小体积
- 帧率数据：同目录 `*-perf-1920x1080.txt`

| 季节 | 视角 | 文件 | 截图时间 |
|---|---|---|---|
| 春（第 30 天） | far | [D-spring-far-1920x1080.jpg](D-spring-far-1920x1080.jpg) | 2026-11-30 20:35:19 |
| 春（第 30 天） | max | [D-spring-max-1920x1080.jpg](D-spring-max-1920x1080.jpg) | 2026-11-30 20:35:32 |
| 春（第 30 天） | near | [D-spring-near-1920x1080.jpg](D-spring-near-1920x1080.jpg) | 2026-11-30 20:35:26 |
| 春（第 30 天） | trees | [D-spring-trees-1920x1080.jpg](D-spring-trees-1920x1080.jpg) | 2026-11-30 20:35:39 |
| 春（第 30 天） | village-edge | [D-spring-village-edge-1920x1080.jpg](D-spring-village-edge-1920x1080.jpg) | 2026-11-30 20:35:45 |
| 春（第 30 天） | zoom030 | [D-spring-zoom030-1920x1080.jpg](D-spring-zoom030-1920x1080.jpg) | 2026-11-30 20:36:04 |
| 春（第 30 天） | zoom060 | [D-spring-zoom060-1920x1080.jpg](D-spring-zoom060-1920x1080.jpg) | 2026-11-30 20:35:58 |
| 春（第 30 天） | zoom120 | [D-spring-zoom120-1920x1080.jpg](D-spring-zoom120-1920x1080.jpg) | 2026-11-30 20:35:51 |
| 夏（第 120 天） | far | [D-summer-far-1920x1080.jpg](D-summer-far-1920x1080.jpg) | 2026-11-30 20:36:11 |
| 夏（第 120 天） | max | [D-summer-max-1920x1080.jpg](D-summer-max-1920x1080.jpg) | 2026-11-30 20:36:24 |
| 夏（第 120 天） | near | [D-summer-near-1920x1080.jpg](D-summer-near-1920x1080.jpg) | 2026-11-30 20:36:18 |
| 夏（第 120 天） | trees | [D-summer-trees-1920x1080.jpg](D-summer-trees-1920x1080.jpg) | 2026-11-30 20:36:30 |
| 夏（第 120 天） | village-edge | [D-summer-village-edge-1920x1080.jpg](D-summer-village-edge-1920x1080.jpg) | 2026-11-30 20:36:37 |
| 夏（第 120 天） | zoom030 | [D-summer-zoom030-1920x1080.jpg](D-summer-zoom030-1920x1080.jpg) | 2026-11-30 20:36:56 |
| 夏（第 120 天） | zoom060 | [D-summer-zoom060-1920x1080.jpg](D-summer-zoom060-1920x1080.jpg) | 2026-11-30 20:36:49 |
| 夏（第 120 天） | zoom120 | [D-summer-zoom120-1920x1080.jpg](D-summer-zoom120-1920x1080.jpg) | 2026-11-30 20:36:43 |
| 秋（第 210 天） | far | [D-autumn-far-1920x1080.jpg](D-autumn-far-1920x1080.jpg) | 2026-11-30 20:37:03 |
| 秋（第 210 天） | max | [D-autumn-max-1920x1080.jpg](D-autumn-max-1920x1080.jpg) | 2026-11-30 20:37:16 |
| 秋（第 210 天） | near | [D-autumn-near-1920x1080.jpg](D-autumn-near-1920x1080.jpg) | 2026-11-30 20:37:09 |
| 秋（第 210 天） | trees | [D-autumn-trees-1920x1080.jpg](D-autumn-trees-1920x1080.jpg) | 2026-11-30 20:37:22 |
| 秋（第 210 天） | village-edge | [D-autumn-village-edge-1920x1080.jpg](D-autumn-village-edge-1920x1080.jpg) | 2026-11-30 20:37:29 |
| 秋（第 210 天） | zoom030 | [D-autumn-zoom030-1920x1080.jpg](D-autumn-zoom030-1920x1080.jpg) | 2026-11-30 20:37:48 |
| 秋（第 210 天） | zoom060 | [D-autumn-zoom060-1920x1080.jpg](D-autumn-zoom060-1920x1080.jpg) | 2026-11-30 20:37:41 |
| 秋（第 210 天） | zoom120 | [D-autumn-zoom120-1920x1080.jpg](D-autumn-zoom120-1920x1080.jpg) | 2026-11-30 20:37:35 |
| 冬（第 300 天） | far | [D-winter-far-1920x1080.jpg](D-winter-far-1920x1080.jpg) | 2026-11-30 20:37:55 |
| 冬（第 300 天） | max | [D-winter-max-1920x1080.jpg](D-winter-max-1920x1080.jpg) | 2026-11-30 20:38:07 |
| 冬（第 300 天） | near | [D-winter-near-1920x1080.jpg](D-winter-near-1920x1080.jpg) | 2026-11-30 20:38:01 |
| 冬（第 300 天） | trees | [D-winter-trees-1920x1080.jpg](D-winter-trees-1920x1080.jpg) | 2026-11-30 20:38:14 |
| 冬（第 300 天） | village-edge | [D-winter-village-edge-1920x1080.jpg](D-winter-village-edge-1920x1080.jpg) | 2026-11-30 20:38:20 |
| 冬（第 300 天） | zoom030 | [D-winter-zoom030-1920x1080.jpg](D-winter-zoom030-1920x1080.jpg) | 2026-11-30 20:38:39 |
| 冬（第 300 天） | zoom060 | [D-winter-zoom060-1920x1080.jpg](D-winter-zoom060-1920x1080.jpg) | 2026-11-30 20:38:33 |
| 冬（第 300 天） | zoom120 | [D-winter-zoom120-1920x1080.jpg](D-winter-zoom120-1920x1080.jpg) | 2026-11-30 20:38:26 |
