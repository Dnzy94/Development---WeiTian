"""S10 命令驱动配对实验：读 `colony batch --csv` 的逐种子结果，输出汇总与逐种子配对比较（Markdown）。

用法：python tools/s10_paired_compare.py default.csv good-winter.csv good-labor.csv poor.csv
第一份文件是对照组（Default）。只做汇总统计，不读、不改任何模拟。
"""
import csv
import sys

METRICS = [
    ("final", "终局人口"), ("peak", "峰值人口"), ("births", "出生"), ("deaths", "死亡"),
    ("deaths_resp", "呼吸道死亡"), ("deaths_age", "年龄死亡"), ("deaths_malnut", "营养不良死亡"),
    ("deaths_collapse", "死亡时健康崩溃"), ("fuel_def_days", "燃料不足天数"), ("food_def_days", "食物不足天数"),
    ("max_fuel_streak", "最长燃料不足"), ("teacher_days", "教师日"), ("skill_gain", "技能获得"),
    ("fuel_produced", "燃料产量"), ("fuel_final", "期末燃料"), ("food_produced", "食物产量"),
    ("food_final", "期末食物"), ("timber_produced", "木材产量"),
]


def load(path):
    with open(path, encoding="utf-8") as f:
        rows = list(csv.DictReader(f))
    for r in rows:
        for k in r:
            if k != "strategy":
                r[k] = int(r[k])
    return rows


def pct(sorted_values, p):
    return sorted_values[min(len(sorted_values) - 1, (len(sorted_values) * p) // 100)]


def stats(values):
    v = sorted(values)
    return sum(v) / len(v), pct(v, 50), pct(v, 10), pct(v, 90)


def main(paths):
    groups = [load(p) for p in paths]
    names = [g[0]["strategy"] for g in groups]
    base = {r["seed"]: r for r in groups[0]}
    for g in groups[1:]:
        if sorted(r["seed"] for r in g) != sorted(base):
            raise SystemExit("各组种子不一致，不能配对")

    print("## 汇总（平均 / 中位 / P10 / P90）\n")
    print("| 指标 | " + " | ".join(names) + " |")
    print("|---|" + "---|" * len(names))
    for key, label in METRICS:
        cells = []
        for g in groups:
            m, med, p10, p90 = stats([r[key] for r in g])
            cells.append("%.1f / %d / %d / %d" % (m, med, p10, p90))
        print("| %s | %s |" % (label, " | ".join(cells)))
    print("| 灭绝 | " + " | ".join(str(sum(r["extinct"] for r in g)) for g in groups) + " |")
    print("| 命令 接受/拒绝/未执行 | " + " | ".join("%d/%d/%d" % (sum(r["cmd_accepted"] for r in g), sum(r["cmd_rejected"] for r in g), sum(r["cmd_not_executed"] for r in g)) for g in groups) + " |")

    print("\n## 相对 %s 的逐种子配对比较\n" % names[0])
    print("| 策略 | 终局人口 更多/相同/更少 | 平均差 | 死亡 更少/相同/更多 | 平均差 | 燃料不足天数 平均差 | 最大单种子终局差 (+/-) |")
    print("|---|---|---|---|---|---|---|")
    for g, name in zip(groups[1:], names[1:]):
        fd = [r["final"] - base[r["seed"]]["final"] for r in g]
        dd = [r["deaths"] - base[r["seed"]]["deaths"] for r in g]
        ud = [r["fuel_def_days"] - base[r["seed"]]["fuel_def_days"] for r in g]
        print("| %s | %d / %d / %d | %+.2f | %d / %d / %d | %+.2f | %+.1f | %+d / %+d |" % (
            name, sum(1 for x in fd if x > 0), sum(1 for x in fd if x == 0), sum(1 for x in fd if x < 0), sum(fd) / len(fd),
            sum(1 for x in dd if x < 0), sum(1 for x in dd if x == 0), sum(1 for x in dd if x > 0), sum(dd) / len(dd),
            sum(ud) / len(ud), max(fd), min(fd)))


if __name__ == "__main__":
    if len(sys.argv) < 3:
        raise SystemExit(__doc__)
    main(sys.argv[1:])
