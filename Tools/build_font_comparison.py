"""
EmberDown 四大字体方案实景同屏对比板生成器
在真实 poster_ash.png 画面上，以 1920x1080 (2x2 每格 960x540) 真实模拟：
  ① 当前纯像素体 (Fusion Pixel 10/12px)
  ② 方案 A-1 · 汇文明朝体 (复古铅印雕版感) + Cinzel
  ③ 方案 A-2 · 思源宋体 SemiBold (魂系古典衬线) + Cinzel
  ④ 方案 B   · 霞鹜文楷 Medium (手绘书卷墨韵) + Cinzel
"""

from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
POSTER = ROOT / "Assets" / "Sprites" / "UI" / "Posters" / "poster_ash.png"
FONT_DIR = ROOT / "Tools" / "raw_cache" / "font_test"
OUT_WS = ROOT / "Tools" / "raw_cache" / "font_comparison_board.png"
ARTIFACT_DIR = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\92986ad6-528b-44f2-b086-800f46d6dbfa")
OUT_ART = ARTIFACT_DIR / "font_comparison_board.png"

CINZEL_PATH = str(FONT_DIR / "Cinzel-Bold.ttf")
PIXEL12_PATH = str(ROOT / "Assets" / "Fonts" / "fusion-pixel-12px-proportional-zh_hans.ttf")
HUIWEN_PATH = str(FONT_DIR / "HuiwenMincho.ttf")
NOTO_SERIF_PATH = r"C:\Windows\Fonts\NotoSerifSC-VF.ttf"
WENKAI_PATH = str(FONT_DIR / "LXGWWenKai-Medium.ttf")


def load_font(path: str, size: int, weight_axis: int | None = None) -> ImageFont.FreeTypeFont:
    f = ImageFont.truetype(path, size)
    if weight_axis is not None:
        try:
            f.set_variation_by_axes([weight_axis])
        except Exception:
            pass
    return f


def draw_outlined(draw: ImageDraw.ImageDraw, pos: tuple[int, int], text: str, font, fill, outline=(10, 8, 16, 255), stroke=2):
    draw.text(pos, text, font=font, fill=fill, stroke_width=stroke, stroke_fill=outline)


def render_quadrant(
    bg_960: Image.Image,
    badge: str,
    title_font_en,
    zh_title_font,
    zh_body_font,
    zh_small_font,
    dmg_font,
    is_pixel: bool = False,
) -> Image.Image:
    q = bg_960.copy().convert("RGBA")
    overlay = Image.new("RGBA", q.size, (0, 0, 0, 0))
    od = ImageDraw.Draw(overlay)

    # 左侧暗幕柔光渐变底（模拟咱选人界面/主菜单的通透暗卡）
    od.rounded_rectangle([24, 58, 520, 488], radius=8, fill=(10, 8, 16, 178), outline=(120, 96, 148, 70), width=1)
    # 顶部标签条
    od.rectangle([0, 0, 960, 42], fill=(8, 6, 14, 225))
    od.line([(0, 42), (960, 42)], fill=(255, 126, 41, 140), width=2)
    # 右下战斗跳字暗垫
    od.rounded_rectangle([558, 392, 932, 488], radius=6, fill=(10, 8, 16, 165), outline=(255, 126, 41, 70), width=1)

    q = Image.alpha_composite(q, overlay)
    d = ImageDraw.Draw(q)

    # 顶栏方案名（固定用思源宋体标清，避免看不清说明）
    label_f = load_font(NOTO_SERIF_PATH, 21, 600)
    draw_outlined(d, (20, 8), badge, label_f, (255, 206, 98, 255), stroke=2)

    # 1. 主菜单大标题 + 纵排菜单预览
    draw_outlined(d, (46, 74), "EMBER DOWN", title_font_en, (242, 230, 212, 255), stroke=3)
    draw_outlined(d, (48, 130), "▸ 开始征途      设置      退出", zh_body_font, (255, 152, 76, 255), stroke=2)

    # 分隔微线
    d.line([(46, 170), (492, 170)], fill=(180, 155, 195, 65), width=1)

    # 2. 选人界面角色浮卡
    draw_outlined(d, (46, 182), "灰烬", zh_title_font, (255, 126, 41, 255), stroke=3)
    draw_outlined(d, (168, 198), "♥ 100   ·   战术翻滚   ·   均衡", zh_small_font, (216, 206, 228, 255), stroke=2)
    draw_outlined(d, (46, 240), "进退有度的武装行者。", zh_body_font, (239, 230, 216, 255), stroke=2)
    draw_outlined(d, (46, 276), "M4A1 步枪   ·   USP-S 手枪   ·   M9 匕首", zh_small_font, (192, 184, 210, 255), stroke=2)
    draw_outlined(d, (46, 308), "✦ 快刀断换：特殊近战可瞬间打断换弹并击退贴脸目标。", zh_small_font, (252, 206, 78, 255), stroke=2)

    # 3. 暗黑碎片化奇遇事件文案样本
    d.line([(46, 348), (492, 348)], fill=(180, 155, 195, 65), width=1)
    draw_outlined(d, (46, 360), "【奇遇 · 熄灭的熔炉】", zh_small_font, (224, 96, 124, 255), stroke=2)
    draw_outlined(d, (46, 392), "血月悬空，残破的铁炉里仍有一簇余烬未熄。", zh_body_font, (239, 230, 216, 255), stroke=2)
    draw_outlined(d, (46, 428), "「伸手汲取余温」 — 恢复 30% 生命，获得诅咒。", zh_small_font, (176, 166, 196, 255), stroke=2)

    # 4. 战斗跳字 & 弹药数字样本
    draw_outlined(d, (578, 404), "斩 58!", dmg_font, (255, 245, 200, 255), stroke=3)
    draw_outlined(d, (728, 412), "爆头 42", zh_body_font, (255, 196, 66, 255), stroke=2)
    draw_outlined(d, (580, 452), "30 / 150     HP 100 / 100     185 G", zh_small_font, (239, 230, 216, 255), stroke=2)

    # 外细框
    d.rectangle([0, 0, 959, 539], outline=(56, 44, 72, 255), width=2)
    return q


def main():
    poster = Image.open(POSTER).convert("RGBA")
    bg_960 = poster.resize((960, 540), Image.Resampling.LANCZOS)

    board = Image.new("RGBA", (1920, 1080), (8, 6, 14, 255))

    # ① 当前纯像素体（整数倍 24 / 36 / 18 模拟现行纯像素）
    q1 = render_quadrant(
        bg_960,
        "① 现行基准 · 纯像素字体 (Fusion Pixel 12px)",
        title_font_en=load_font(PIXEL12_PATH, 36),
        zh_title_font=load_font(PIXEL12_PATH, 36),
        zh_body_font=load_font(PIXEL12_PATH, 24),
        zh_small_font=load_font(PIXEL12_PATH, 16),
        dmg_font=load_font(PIXEL12_PATH, 36),
        is_pixel=True,
    )

    # ② 方案 A-1 · 汇文明朝体（复古活字微粗糙铅印雕版）+ Cinzel
    q2 = render_quadrant(
        bg_960,
        "② 方案 A-1 · 汇文明朝体 (复古铅印雕版感) + Cinzel",
        title_font_en=load_font(CINZEL_PATH, 42, 700),
        zh_title_font=load_font(HUIWEN_PATH, 42),
        zh_body_font=load_font(HUIWEN_PATH, 22),
        zh_small_font=load_font(HUIWEN_PATH, 17),
        dmg_font=load_font(HUIWEN_PATH, 36),
    )

    # ③ 方案 A-2 · 思源宋体 SemiBold（魂系冷峻清晰衬线）+ Cinzel
    q3 = render_quadrant(
        bg_960,
        "③ 方案 A-2 · 思源宋体 SemiBold (黑魂/亵渎魂味) + Cinzel",
        title_font_en=load_font(CINZEL_PATH, 42, 700),
        zh_title_font=load_font(NOTO_SERIF_PATH, 42, 700),
        zh_body_font=load_font(NOTO_SERIF_PATH, 21, 600),
        zh_small_font=load_font(NOTO_SERIF_PATH, 16, 500),
        dmg_font=load_font(NOTO_SERIF_PATH, 36, 700),
    )

    # ④ 方案 B · 霞鹜文楷 Medium（诗意手绘书卷墨韵）+ Cinzel
    q4 = render_quadrant(
        bg_960,
        "④ 方案 B · 霞鹜文楷 Medium (手绘书卷墨韵) + Cinzel",
        title_font_en=load_font(CINZEL_PATH, 42, 700),
        zh_title_font=load_font(WENKAI_PATH, 42),
        zh_body_font=load_font(WENKAI_PATH, 22),
        zh_small_font=load_font(WENKAI_PATH, 17),
        dmg_font=load_font(WENKAI_PATH, 36),
    )

    board.paste(q1, (0, 0))
    board.paste(q2, (960, 0))
    board.paste(q3, (0, 540))
    board.paste(q4, (960, 540))

    board.save(OUT_WS)
    board.save(OUT_ART)
    print("Saved font comparison board:", OUT_WS, OUT_ART)


if __name__ == "__main__":
    main()
