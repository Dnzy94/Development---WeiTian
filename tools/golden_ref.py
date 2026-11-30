#!/usr/bin/env python3
"""
M0 独立参考实现（Python）。

用途：为 Colony.Core 的确定性基础生成"金色值"（golden values），
并在不依赖 .NET 的情况下先验证规格本身自洽。
C# 实现必须逐位复现这里的输出，否则 SmokeChecks / xUnit 会失败。

这不是游戏代码，也不会被 Core 引用；只在需要重新生成金色值时运行：
    python3 tools/golden_ref.py
"""
M = (1 << 64) - 1
GAMMA = 0x9E3779B97F4A7C15
SALT = 0xD6E8FEB86659FD93
FNV_OFFSET = 0xCBF29CE484222325
FNV_PRIME = 0x100000001B3


# ---------- Rng ----------
def mix(z):
    z = (z + GAMMA) & M
    z = ((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9) & M
    z = ((z ^ (z >> 27)) * 0x94D049BB133111EB) & M
    return z ^ (z >> 31)


def rhash(seed, domain, a, b):
    h = mix(seed ^ (((domain + 1) * SALT) & M))
    h = mix(h ^ (a & M))
    h = mix(h ^ (b & M))
    return h


def rrange(h, bound):
    return (((h >> 32) & 0xFFFFFFFF) * bound) >> 32


def roll(seed, domain, a, b, bound):
    return rrange(rhash(seed, domain, a, b), bound)


# ---------- 序列化布局（与 C# 的 BinarySerializer / HashSerializer 一致） ----------
def i32(v):
    return (v & 0xFFFFFFFF).to_bytes(4, "little")


def u64(v):
    return (v & M).to_bytes(8, "little")


def string(s):
    if s is None:
        return b"\x00"
    raw = s.encode("utf-8")
    return b"\x01" + i32(len(raw)) + raw


def fnv1a(data):
    h = FNV_OFFSET
    for b in data:
        h ^= b
        h = (h * FNV_PRIME) & M
    return h


def to_i32(v):
    v &= 0xFFFFFFFF
    return v - (1 << 32) if v & 0x80000000 else v


# ---------- Probe 模拟（与 ProbeSystem / Simulation 一致） ----------
PROBE_DOMAIN = 1
CELLS = 16
THRESHOLD = 1000
STATE_MAGIC = 0x31434F4C
ADD_TYPE_ID = 9001


class Sim:
    def __init__(self, seed, ticks_per_day=4, days_per_month=30, months_per_year=12):
        self.seed = seed
        self.cfg = (ticks_per_day, days_per_month, months_per_year)
        self.tick = 0
        self.pending = []
        self.cells = [0] * CELLS
        self.updates = 0
        self.thr_signals = 0
        self.rej_signals = 0
        self.log = []

    def enqueue(self, cell, delta):
        self.pending.append((cell, delta))

    def step(self):
        for cell, delta in self.pending:
            self.log.append((self.tick, cell, delta))
            if cell < 0 or cell >= CELLS:
                self.rej_signals += 1
            else:
                self.cells[cell] = to_i32(self.cells[cell] + delta)
        self.pending = []
        cell = roll(self.seed, PROBE_DOMAIN, self.tick, 0, CELLS)
        delta = 1 + roll(self.seed, PROBE_DOMAIN, self.tick, 1, 100)
        self.cells[cell] = to_i32(self.cells[cell] + delta)
        if self.cells[cell] >= THRESHOLD:
            self.thr_signals += 1
            self.cells[cell] = 0
        self.updates += 1
        self.tick += 1

    def state_bytes(self):
        b = bytearray()
        b += i32(STATE_MAGIC)
        b += u64(self.seed)
        for v in self.cfg:
            b += i32(v)
        b += u64(self.tick)
        b += i32(len(self.pending))
        for cell, delta in self.pending:
            b += i32(ADD_TYPE_ID) + i32(cell) + i32(delta)
        b += i32(1)                      # system count
        b += string("probe")
        b += u64(self.updates)
        for c in self.cells:
            b += i32(c)
        return bytes(b)

    def state_hash(self):
        return fnv1a(self.state_bytes())


def apply_script(sim):
    t = sim.tick
    if t == 100:
        sim.enqueue(3, 250)
    if t == 700:
        sim.enqueue(7, 120)
    if t == 1500:
        sim.enqueue(3, 250)
        sim.enqueue(999, 1)


def run_until(sim, end):
    while sim.tick < end:
        apply_script(sim)
        sim.step()


def player_round(c):
    # C# 整数除法向零截断
    q = abs(c) // 10
    return q * 10 if c >= 0 else -q * 10


if __name__ == "__main__":
    # --- 规格自检 ---
    assert mix(0) == 0xE220A8397B1DCDAF, "SplitMix64 种子 0 的首个输出不匹配"
    assert fnv1a(b"") == 0xCBF29CE484222325
    assert fnv1a(b"a") == 0xAF63DC4C8601EC8C, "FNV-1a 64 标准向量不匹配"
    buckets = [0] * 10
    for i in range(10000):
        buckets[roll(1, 1, i, 0, 10)] += 1
    assert all(800 <= c <= 1200 for c in buckets), buckets
    print("规格自检通过：SplitMix64 向量、FNV-1a 向量、分布粗检")

    print("\n== Rng 金色值 ==")
    print("Hash(1, 1, 2, 3)                      = 0x%016X" % rhash(1, 1, 2, 3))
    print("Hash(0xFFFFFFFFFFFFFFFF, 7, 100, 200) = 0x%016X" % rhash(M, 7, 100, 200))
    print("Roll(20261031, 1, 5, 0, 16)           = %d" % roll(20261031, 1, 5, 0, 16))
    print("Roll(20261031, 1, 5, 1, 100)          = %d" % roll(20261031, 1, 5, 1, 100))
    print("buckets(seed=1,domain=1,n=10000,10)   =", buckets)

    print("\n== 序列化布局金色值 ==")
    layout = i32(1) + u64(2) + string("\u00e9") + string(None) + b"\x01"
    print("layout bytes =", layout.hex())
    print("layout fnv   = 0x%016X" % fnv1a(layout))

    print("\n== Probe 场景金色值 (seed=20261031) ==")
    SEED = 20261031
    a = Sim(SEED)
    run_until(a, 1440)
    h1 = a.state_hash()
    run_until(a, 2880)
    h2 = a.state_hash()
    print("hash@1440 = 0x%016X" % h1)
    print("hash@2880 = 0x%016X" % h2)
    print("threshold signals = %d, rejected signals = %d" % (a.thr_signals, a.rej_signals))
    print("cells@2880    =", a.cells)
    print("player-rounded =", [player_round(c) for c in a.cells])
    print("any cell differs from rounded:", any(c != player_round(c) for c in a.cells))
    print("command log =", a.log)

    # 存档/恢复语义：在 tick 1500 命令入队后（尚未 Step）保存，再继续
    b = Sim(SEED)
    run_until(b, 1500)
    apply_script(b)
    print("hash@1500(含2条待处理命令) = 0x%016X" % b.state_hash())

    # 重放日志得到同样结果
    r = Sim(SEED)
    log = list(a.log)
    idx = 0
    while r.tick < 2880:
        while idx < len(log) and log[idx][0] == r.tick:
            r.enqueue(log[idx][1], log[idx][2])
            idx += 1
        r.step()
    assert r.state_hash() == h2, "重放不一致"

    # 存档点继续：pending 已在状态中，继续 Step 一次后再按脚本运行
    c = Sim(SEED)
    run_until(c, 1500)
    apply_script(c)
    c.step()  # 消耗存档中的待处理命令
    run_until(c, 2880)
    assert c.state_hash() == h2, "存档点继续不一致"
    print("\n重放与存档点继续的自检通过")
