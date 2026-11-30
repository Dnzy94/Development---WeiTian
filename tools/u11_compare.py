# 《圩田》015 阶段 5 对照图：把几张图（例如 014 同视角 | 015 | 参考图）横向并排放进同一个文件，每张上方一行标题。
# 只用于测试与汇报，不进游戏。所有图缩放到同一高度（默认 720，最高不超过最矮那张的原高）。
# 用法：python -I tools/u11_compare.py <输出.png> <图1> <标题1> [<图2> <标题2> ...]
#       图路径写 "-" 表示这一格没有图（画一块灰底和标题，例如"014 没有这个视角"）。
import sys
from PIL import Image, ImageDraw, ImageFont


def font(size):
    for name in ("msyh.ttc", "simsun.ttc", "segoeui.ttf", "arial.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default()


def main():
    out_path = sys.argv[1]
    items = [(sys.argv[i], sys.argv[i + 1]) for i in range(2, len(sys.argv) - 1, 2)]
    imgs = [None if p == "-" else Image.open(p).convert("RGB") for p, _ in items]
    real = [im for im in imgs if im is not None]
    h = min([720] + [im.height for im in real])
    panels = []
    for im in imgs:
        if im is None:
            panels.append(Image.new("RGB", (round(h * 16 / 9), h), (60, 56, 50)))
        else:
            panels.append(im.resize((round(im.width * h / im.height), h), Image.LANCZOS))
    bar, gap = 40, 12
    width = sum(p.width for p in panels) + gap * (len(panels) - 1)
    out = Image.new("RGB", (width, h + bar), (24, 20, 16))
    d = ImageDraw.Draw(out)
    f = font(22)
    x = 0
    for p, (_, title) in zip(panels, items):
        out.paste(p, (x, bar))
        d.text((x + 10, 8), title, fill=(240, 230, 210), font=f)
        x += p.width + gap
    out.save(out_path)
    print(out_path, out.size)


if __name__ == "__main__":
    main()
