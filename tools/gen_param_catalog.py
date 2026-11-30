#!/usr/bin/env python3
"""由 tools/m1_ref.py 的 PARAM_KINDS 生成 src/Colony.IO/ParamCatalog.cs。仅在参数登记发生变化（需要新的 ADR）时运行。"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import m1_ref as m  # noqa: E402

TEMPLATE_PATH = os.path.join(os.path.dirname(HERE), "src", "Colony.IO", "ParamCatalog.cs")
text = open(TEMPLATE_PATH, encoding="utf-8").read()
kinds = {"tech": "Tech", "calib": "Calib", "design": "Design"}
start = text.index("            Dictionary<string, ParamKind> d = new Dictionary<string, ParamKind>();\n") + len(
    "            Dictionary<string, ParamKind> d = new Dictionary<string, ParamKind>();\n")
end = text.index("            return d;")
body = "".join('            d.Add("%s", ParamKind.%s);\n' % (p, kinds[k]) for p, k in m.PARAM_KINDS.items())
open(TEMPLATE_PATH, "w", encoding="utf-8").write(text[:start] + body + text[end:])
print("已更新 %s（%d 条）" % (TEMPLATE_PATH, len(m.PARAM_KINDS)))
