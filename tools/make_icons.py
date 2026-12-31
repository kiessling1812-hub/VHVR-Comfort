# Draws icon candidates for the Thunderstore page (256x256 PNG) into icons/, plus a preview sheet.
# Drawn at 4x and scaled down for smooth edges. Run: python tools/make_icons.py  (needs Pillow)
import math
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

S = 1024                      # drawing size; saved at 256
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "icons")
GOLD = (226, 178, 84)
GOLD_DIM = (150, 112, 48)
CYAN = (90, 220, 235)
IVORY = (236, 228, 210)


def background(top, bottom, vignette=True):
    img = Image.new("RGB", (S, S), top)
    d = ImageDraw.Draw(img)
    for y in range(S):
        t = y / (S - 1)
        d.line([(0, y), (S, y)], fill=tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)))
    if vignette:
        mask = Image.new("L", (S, S), 0)
        ImageDraw.Draw(mask).ellipse([-S * 0.25, -S * 0.25, S * 1.25, S * 1.25], fill=255)
        mask = mask.filter(ImageFilter.GaussianBlur(S // 8))
        dark = Image.new("RGB", (S, S), (6, 8, 12))
        img = Image.composite(img, dark, mask)
    return img


def glow(img, draw_fn, color, blur=18, strength=1.0):
    layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(layer), color)
    g = layer.filter(ImageFilter.GaussianBlur(blur))
    if strength != 1.0:
        a = g.getchannel("A").point(lambda v: min(255, int(v * strength)))
        g.putalpha(a)
    img.paste(g, (0, 0), g)
    img.paste(layer, (0, 0), layer)


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    img = img.convert("RGB").resize((256, 256), Image.LANCZOS)
    img.save(os.path.join(OUT, name))
    return img


def icon_reticle():
    """A: shaky ghost rings settling into one sharp, steady reticle."""
    img = background((28, 36, 48), (10, 14, 20)).convert("RGBA")
    c = S // 2
    ghosts = [(-46, 22, 60), (38, -30, 70), (-20, -44, 80), (30, 36, 90)]
    for dx, dy, a in ghosts:
        layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        ImageDraw.Draw(layer).ellipse([c - 300 + dx, c - 300 + dy, c + 300 + dx, c + 300 + dy],
                                      outline=GOLD_DIM + (a,), width=14)
        img.paste(layer, (0, 0), layer)

    def ring(d, col):
        d.ellipse([c - 300, c - 300, c + 300, c + 300], outline=col, width=34)
        for ang in range(0, 360, 90):
            r = math.radians(ang)
            d.line([(c + math.cos(r) * 190, c + math.sin(r) * 190), (c + math.cos(r) * 400, c + math.sin(r) * 400)],
                   fill=col, width=34)
        d.ellipse([c - 46, c - 46, c + 46, c + 46], fill=col)
    glow(img, ring, GOLD, blur=22)
    return save(img, "icon_A_reticle.png")


def icon_helmet():
    """B: a plain Norse-style helmet with a glowing VR visor band."""
    img = background((44, 34, 28), (14, 10, 9)).convert("RGBA")
    d = ImageDraw.Draw(img)
    c = S // 2
    # dome
    d.chord([c - 330, c - 380, c + 330, c + 280], 180, 360, fill=(120, 124, 130))
    d.rectangle([c - 330, c - 50, c + 330, c + 150], fill=(120, 124, 130))
    # shading on the dome
    dome = Image.new("L", (S, S), 0)
    ImageDraw.Draw(dome).chord([c - 330, c - 380, c + 330, c + 280], 180, 360, fill=255)
    right = Image.new("L", (S, S), 0)
    ImageDraw.Draw(right).rectangle([c + 40, 0, S, S], fill=70)
    from PIL import ImageChops
    shade_mask = ImageChops.multiply(dome, right)
    img.paste((0, 0, 0, 255), (0, 0), shade_mask)
    # rivet band and crest
    d.rectangle([c - 22, c - 380, c + 22, c - 60], fill=(150, 154, 160))
    for x in range(c - 290, c + 300, 96):
        d.ellipse([x - 14, c - 36, x + 14, c - 8], fill=(170, 174, 180))
    # cheek guards
    d.polygon([(c - 330, c + 150), (c - 200, c + 150), (c - 230, c + 360), (c - 320, c + 320)], fill=(104, 108, 114))
    d.polygon([(c + 330, c + 150), (c + 200, c + 150), (c + 230, c + 360), (c + 320, c + 320)], fill=(104, 108, 114))

    # VR headset over the eye opening: a strap around the helmet, a dark front plate with cameras
    d.rectangle([c - 335, c + 50, c + 335, c + 110], fill=(38, 40, 44))
    def rim(dd, col):
        dd.rounded_rectangle([c - 290, c - 20, c + 290, c + 200], radius=70, outline=col, width=12)
    glow(img, rim, CYAN, blur=26, strength=1.2)
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([c - 280, c - 10, c + 280, c + 190], radius=64, fill=(26, 28, 32))
    d.rounded_rectangle([c - 250, c + 10, c + 250, c + 80], radius=40, fill=(48, 52, 58))   # top highlight
    for x, y in ((c - 190, c + 120), (c + 190, c + 120), (c - 190, c + 40), (c + 190, c + 40)):
        d.ellipse([x - 26, y - 26, x + 26, y + 26], fill=(10, 10, 12))
        d.ellipse([x - 12, y - 12, x + 12, y + 12], fill=(60, 120, 140))
        d.ellipse([x - 9, y - 13, x - 1, y - 5], fill=(170, 230, 240))
    d.ellipse([c - 12, c + 140, c + 12, c + 164], fill=CYAN)   # status light
    return save(img, "icon_B_helmet.png")


def icon_bow():
    """C: a drawn bow with a straight, steady aim line to a target dot."""
    img = background((24, 40, 36), (8, 14, 12)).convert("RGBA")
    d = ImageDraw.Draw(img)
    # bow limb (arc) on the left, string, arrow pointing up-right
    box = [80, 120, 620, 900]
    d.arc(box, 290, 70, fill=(140, 92, 52), width=48)
    d.arc(box, 290, 70, fill=(176, 120, 70), width=22)
    top = (350 + 270 * math.cos(math.radians(290)), 510 + 390 * math.sin(math.radians(290)))
    bot = (350 + 270 * math.cos(math.radians(70)), 510 + 390 * math.sin(math.radians(70)))
    nock = (300, 560)
    d.line([top, nock, bot], fill=IVORY, width=8)
    tip = (900, 230)

    def beam(dd, col):
        dd.line([nock, tip], fill=col, width=14)
        dd.ellipse([tip[0] - 54, tip[1] - 54, tip[0] + 54, tip[1] + 54], outline=col, width=16)
        dd.ellipse([tip[0] - 18, tip[1] - 18, tip[0] + 18, tip[1] + 18], fill=col)
    glow(img, beam, GOLD, blur=20, strength=1.3)
    d = ImageDraw.Draw(img)
    # arrow shaft and head along the first part of the beam
    ax, ay = nock
    ux, uy = (tip[0] - ax), (tip[1] - ay)
    n = math.hypot(ux, uy)
    ux, uy = ux / n, uy / n
    head = (ax + ux * 430, ay + uy * 430)
    d.line([nock, head], fill=(210, 200, 180), width=16)
    px, py = -uy, ux
    d.polygon([(head[0] + ux * 70, head[1] + uy * 70), (head[0] + px * 34, head[1] + py * 34),
               (head[0] - px * 34, head[1] - py * 34)], fill=(200, 206, 214))
    return save(img, "icon_C_bow.png")


def icon_wave():
    """D: a trembling line from the hand that becomes straight, ending in a steady dot; 'VR' mark."""
    img = background((34, 30, 52), (10, 9, 18)).convert("RGBA")
    pts = []
    x0, x1, y = 120, 760, 600
    for i in range(240):
        t = i / 239
        x = x0 + (x1 - x0) * t
        amp = 70 * (1 - t) ** 1.6
        pts.append((x, y - 160 * t + amp * math.sin(t * 34)))
    end = pts[-1]

    def line(dd, col):
        dd.line(pts, fill=col, width=26, joint="curve")
        dd.ellipse([end[0] + 40, end[1] - 70, end[0] + 180, end[1] + 70], outline=col, width=22)
        dd.ellipse([end[0] + 86, end[1] - 24, end[0] + 134, end[1] + 24], fill=col)
    glow(img, line, CYAN, blur=22, strength=1.3)
    d = ImageDraw.Draw(img)
    font = ImageFont.truetype("C:/Windows/Fonts/impact.ttf", 230)
    d.text((140, 700), "VR", font=font, fill=GOLD)
    return save(img, "icon_D_line.png")


def sheet(icons, labels):
    pad, size = 30, 256
    w = pad + len(icons) * (size + pad)
    out = Image.new("RGB", (w, size + 2 * pad + 40), (30, 30, 30))
    d = ImageDraw.Draw(out)
    font = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 26)
    for i, (ic, lab) in enumerate(zip(icons, labels)):
        x = pad + i * (size + pad)
        out.paste(ic, (x, pad))
        d.text((x + size // 2 - 10, pad + size + 8), lab, font=font, fill=(230, 230, 230))
    out.save(os.path.join(OUT, "preview.png"))


if __name__ == "__main__":
    icons = [icon_reticle(), icon_helmet(), icon_bow(), icon_wave()]
    sheet(icons, ["A", "B", "C", "D"])
    print("icons written to", OUT)
