# -*- coding: utf-8 -*-
"""生成 SMB 服务器应用图标（多密度 PNG）。"""
import os, math
from PIL import Image, ImageDraw, ImageFilter

OUT = r"C:\app\fanbianyi\smb\src\SmbServerAndroid\Resources"
S = 1024  # 超采样绘制尺寸


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def rounded_mask(size, radius):
    m = Image.new("L", (size, size), 0)
    d = ImageDraw.Draw(m)
    d.rounded_rectangle([0, 0, size - 1, size - 1], radius=radius, fill=255)
    return m


def draw_icon():
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))

    # ── 背景渐变（上浅蓝 → 下深蓝）──
    top = (30, 136, 229)      # #1E88E5
    bot = (13, 71, 161)       # #0D47A1
    grad = Image.new("RGB", (1, S))
    gp = grad.load()
    for y in range(S):
        gp[0, y] = lerp(top, bot, y / (S - 1))
    grad = grad.resize((S, S))
    img.paste(grad, (0, 0))

    # 顶部柔和高光
    hl = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    hd = ImageDraw.Draw(hl)
    hd.ellipse([-S * 0.35, -S * 0.75, S * 1.35, S * 0.35], fill=(255, 255, 255, 26))
    img = Image.alpha_composite(img, hl)

    d = ImageDraw.Draw(img)

    # ── 白色文件夹 ──
    fx0, fy0, fx1, fy1 = 196, 372, 828, 792
    tab_h = 96
    # 文件夹主体（圆角）
    d.rounded_rectangle([fx0, fy0 + tab_h, fx1, fy1], radius=44, fill=(255, 255, 255, 255))
    # 标签页（左上）
    d.rounded_rectangle([fx0, fy0, fx0 + 300, fy0 + tab_h + 52], radius=40, fill=(255, 255, 255, 255))
    # 文件夹内部质感：一条浅蓝横线表达文件
    d.rounded_rectangle([fx0 + 56, fy0 + tab_h + 108, fx1 - 180, fy0 + tab_h + 148], radius=20,
                        fill=(187, 222, 251, 255))
    d.rounded_rectangle([fx0 + 56, fy0 + tab_h + 196, fx1 - 300, fy0 + tab_h + 236], radius=20,
                        fill=(187, 222, 251, 255))

    # ── 分享徽章（青绿圆 + 白色向上箭头）──
    cx, cy, r = 700, 700, 150
    # 阴影
    sh = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse([cx - r - 8, cy - r + 10, cx + r + 8, cy + r + 30], fill=(0, 0, 0, 70))
    sh = sh.filter(ImageFilter.GaussianBlur(18))
    img = Image.alpha_composite(img, sh)
    d = ImageDraw.Draw(img)

    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(38, 198, 218, 255))   # #26C6DA
    d.ellipse([cx - r + 18, cy - r + 18, cx + r - 18, cy + r - 18], fill=(0, 172, 193, 255))

    # 向上箭头
    shaft_w = 34
    d.rounded_rectangle([cx - shaft_w // 2, cy - 20, cx + shaft_w // 2, cy + r - 54],
                        radius=16, fill=(255, 255, 255, 255))
    d.polygon([(cx - 74, cy + 6), (cx + 74, cy + 6), (cx, cy - 96)], fill=(255, 255, 255, 255))

    # ── 圆角裁切 ──
    mask = rounded_mask(S, int(S * 0.225))
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    out.paste(img, (0, 0), mask)
    return out


def save_density(icon, folder, px):
    os.makedirs(folder, exist_ok=True)
    resized = icon.resize((px, px), Image.LANCZOS)
    path = os.path.join(folder, "appicon.png")
    resized.save(path, "PNG", optimize=True)
    print(f"  {path}  {px}x{px}")


def main():
    icon = draw_icon()
    # 主图：drawable（512）
    save_density(icon, os.path.join(OUT, "drawable"), 512)
    # 多密度 mipmap
    densities = {
        "mipmap-mdpi": 48,
        "mipmap-hdpi": 72,
        "mipmap-xhdpi": 96,
        "mipmap-xxhdpi": 144,
        "mipmap-xxxhdpi": 192,
    }
    for folder, px in densities.items():
        save_density(icon, os.path.join(OUT, folder), px)
    # 预览大图
    preview = r"C:\app\fanbianyi\smb\output\icon-preview.png"
    os.makedirs(os.path.dirname(preview), exist_ok=True)
    icon.resize((512, 512), Image.LANCZOS).save(preview, "PNG")
    print("preview:", preview)


if __name__ == "__main__":
    main()
