# 《圩田》015 比例对照：把游戏截图（左）和参考图（右）并排放进同一个文件。只用于测试与汇报，不进游戏。
# 用法：python -I tools/u11_side_by_side.py <游戏截图.png> <参考图(.webp/.png)> <输出.png> [左标题] [右标题]
# 两张图缩放到同一高度（以游戏截图的高度为准，最高 1080），中间留 16 px 分隔，顶部各加一行标题。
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
    game_path, ref_path, out_path = sys.argv[1], sys.argv[2], sys.argv[3]
    left_title = sys.argv[4] if len(sys.argv) > 4 else "game"
    right_title = sys.argv[5] if len(sys.argv) > 5 else "reference"
    game = Image.open(game_path).convert("RGB")
    ref = Image.open(ref_path).convert("RGB")
    h = min(game.height, 1080)
    game = game.resize((round(game.width * h / game.height), h), Image.LANCZOS)
    ref = ref.resize((round(ref.width * h / ref.height), h), Image.LANCZOS)
    bar, gap = 44, 16
    out = Image.new("RGB", (game.width + gap + ref.width, h + bar), (24, 20, 16))
    out.paste(game, (0, bar))
    out.paste(ref, (game.width + gap, bar))
    d = ImageDraw.Draw(out)
    f = font(26)
    d.text((12, 8), left_title, fill=(240, 230, 210), font=f)
    d.text((game.width + gap + 12, 8), right_title, fill=(240, 230, 210), font=f)
    out.save(out_path)
    print(out_path, out.size)


if __name__ == "__main__":
    main()
