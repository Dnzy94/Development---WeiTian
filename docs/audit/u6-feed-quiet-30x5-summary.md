## 事件流安静期实测（EventFeedView，种子 1–30，每个 5 年，不操作）

| 预设 | 指标 | 中位数 | P10–P90 | 最小–最大 |
|---|---|---:|---:|---:|
| normal | 前 90 天的可见条目 | 17 | 13–21 | 12–26 |
| normal | 每年的可见条目（每个聚落-年） | 51 | 40–61 | 31–72 |
| normal | 最长连续无条目的天数 | 51 | 39–78 | 34–80 |
| hard | 前 90 天的可见条目 | 20 | 16–24 | 15–25 |
| hard | 每年的可见条目（每个聚落-年） | 59 | 49–70 | 35–77 |
| hard | 最长连续无条目的天数 | 41 | 34–65 | 27–78 |

| 预设 | 条目类型 | 每个聚落每年（均值） |
|---|---|---:|
| normal | FuelLow | 0.9 |
| normal | VisitorOutcome | 5.4 |
| normal | IllnessWeek | 27.5 |
| normal | VisitorArrived | 5.5 |
| normal | TraderLeft | 3.0 |
| normal | TraderArrived | 3.0 |
| normal | Birth | 0.8 |
| normal | CustomNoticed | 3.8 |
| normal | Flood | 0.1 |
| normal | Death | 0.8 |
| normal | Outbreak | 0.1 |
| hard | VisitorOutcome | 5.4 |
| hard | IllnessWeek | 32.5 |
| hard | VisitorArrived | 5.5 |
| hard | FuelLow | 1.5 |
| hard | TraderLeft | 3.0 |
| hard | TraderArrived | 3.0 |
| hard | CustomNoticed | 5.1 |
| hard | Birth | 1.1 |
| hard | Death | 1.4 |
| hard | Flood | 0.1 |
| hard | Outbreak | 0.2 |
