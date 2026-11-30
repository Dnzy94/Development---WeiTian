#!/usr/bin/env python3
"""
校验对照夹具：
  1. 冻结参数（tests/Fixtures/params_v0）的 SHA-256 与 manifest 记录一致（防止被手工改动）。
  2. 用冻结参数重新生成全部夹具到临时目录，与已提交的夹具逐字节比较（防止参考模型悄悄变化）。
  3. 夹具不依赖 content/：拒绝用 content/ 生成；content/ 里的设计参数可以自由调整而不影响夹具。
  4. param_kinds.json 与冻结参数的叶子参数一一对应。
退出码 0 = 全部通过。
"""
import hashlib
import json
import os
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import m1_ref as m  # noqa: E402

PARAMS = os.path.join(ROOT, "tests", "Fixtures", "params_v0")
EXPECTED = os.path.join(ROOT, "tests", "Fixtures", "expected_v0")
failures = []


def check(cond, msg):
    print(("PASS  " if cond else "FAIL  ") + msg)
    if not cond:
        failures.append(msg)


def sha(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


mf = json.load(open(os.path.join(EXPECTED, "manifest.json"), encoding="utf-8"))
for fn, h in mf["params_sha256"].items():
    check(sha(os.path.join(PARAMS, fn)) == h, "冻结参数未被改动：" + fn)

with tempfile.TemporaryDirectory() as tmp:
    r = subprocess.run([sys.executable, os.path.join(ROOT, "tools", "export_fixtures.py"), "--params", PARAMS, "--out", tmp],
                       capture_output=True, text=True)
    check(r.returncode == 0, "用冻结参数重新生成夹具成功")
    names = sorted(os.listdir(EXPECTED))
    check(names == sorted(os.listdir(tmp)), "重新生成的文件集合与已提交一致（%d 个）" % len(names))
    diff = [n for n in names if os.path.exists(os.path.join(tmp, n)) and sha(os.path.join(EXPECTED, n)) != sha(os.path.join(tmp, n))]
    check(not diff, "重新生成的夹具与已提交的逐字节一致" + ("" if not diff else "；不一致：" + ", ".join(diff[:5])))
    for n in names:
        if n == "manifest.json":
            continue
        check(sha(os.path.join(EXPECTED, n)) == mf["files"].get(n), "manifest 记录的哈希正确：" + n) if n in mf["files"] else check(False, "manifest 缺少 " + n)

r = subprocess.run([sys.executable, os.path.join(ROOT, "tools", "export_fixtures.py"), "--params", os.path.join(ROOT, "content"), "--out", tempfile.mkdtemp()],
                   capture_output=True, text=True)
check(r.returncode != 0 and "content" in (r.stderr + r.stdout), "拒绝用 content/ 生成技术夹具")

m.CONTENT = PARAMS
P = m.load_params()
paths = []
for name in P:
    m._leaf_paths(name, P[name], paths)
kinds = json.load(open(os.path.join(EXPECTED, "param_kinds.json"), encoding="utf-8"))
check(sorted(paths) == sorted(kinds), "param_kinds.json 与冻结参数的叶子参数一一对应（%d 个）" % len(paths))
check(sorted(set(kinds.values())) == ["calib", "design", "tech"], "参数类别只有 tech / calib / design")

print("\n结果：" + ("全部通过" if not failures else "%d 项失败" % len(failures)))
sys.exit(1 if failures else 0)
