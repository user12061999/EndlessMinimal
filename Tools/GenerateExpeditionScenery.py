"""Build repeatable Ash/Sunken landscape layers with the original dimensions and import settings.

Requires Pillow. The generated art is local to this project; no external images are downloaded.
"""

from pathlib import Path
import random
import re
import uuid

from PIL import Image, ImageDraw


ROOT = Path(__file__).resolve().parents[1] / "Assets" / "Resources" / "SideScroll"
NAMESPACE = uuid.UUID("052d9828-4dfb-4bec-85b0-82efef56c26f")
WIDTH = 2048


def guid(name):
    return uuid.uuid5(NAMESPACE, name).hex


def save(image, region, name):
    folder = ROOT / region
    folder.mkdir(exist_ok=True)
    metadata = ROOT / f"{region}.meta"
    if not metadata.exists():
        metadata.write_text(
            f"fileFormatVersion: 2\nguid: {guid(region)}\nfolderAsset: yes\n"
            "DefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
            encoding="utf-8",
        )
    expected = Image.open(ROOT / f"{name}.png").size
    if image.size != expected:
        raise ValueError(f"{region}/{name} changed the source dimensions")
    image.save(folder / f"{name}.png")
    meta_path = folder / f"{name}.png.meta"
    if not meta_path.exists():
        contents = (ROOT / f"{name}.png.meta").read_text(encoding="utf-8")
        contents = re.sub(r"^guid: .+$", f"guid: {guid(region + name)}", contents, flags=re.MULTILINE)
        contents = re.sub(r"^  spriteID: .+$", f"  spriteID: {guid(region + name + '-sprite')}", contents, flags=re.MULTILINE)
        meta_path.write_text(contents, encoding="utf-8")


def sky(region, top, bottom):
    image = Image.new("RGBA", (WIDTH, 1024))
    draw = ImageDraw.Draw(image)
    for y in range(image.height):
        t = y / (image.height - 1)
        color = tuple(round(a + (b - a) * t) for a, b in zip(top, bottom))
        draw.line((0, y, WIDTH, y), fill=(*color, 255))
    if region == "Ash":
        draw.ellipse((1190, 105, 1465, 380), fill=(244, 180, 106, 255))
        for x, y, length in [(115, 180, 360), (610, 315, 295), (1420, 250, 420)]:
            draw.rounded_rectangle((x, y, x + length, y + 36), radius=18, fill=(139, 105, 113, 255))
    else:
        draw.ellipse((1270, 100, 1510, 340), fill=(197, 226, 209, 255))
        draw.ellipse((1315, 80, 1535, 310), fill=(*top, 255))
        for x in (175, 490, 960, 1730):
            draw.ellipse((x, 185 + x % 137, x + 7, 192 + x % 137), fill=(178, 215, 207, 255))
    save(image, region, "Sky")


def mountains(region, base, light):
    image = Image.new("RGBA", (WIDTH, 1024))
    draw = ImageDraw.Draw(image)
    profile = [(0, 625), (125, 590), (270, 380), (410, 570), (575, 460), (730, 605),
               (890, 310), (1055, 560), (1225, 430), (1395, 620), (1585, 375), (1775, 565), (1920, 545), (2048, 625)]
    draw.polygon(profile + [(WIDTH, 1024), (0, 1024)], fill=base)
    for i in range(2, len(profile) - 1, 2):
        x, y = profile[i]
        draw.polygon([(x, y), (x - 70, y + 255), (x + 150, y + 405)], fill=light)
    if region == "Ash":
        for x, y in [(270, 380), (890, 310), (1585, 375)]:
            draw.polygon([(x - 35, y + 63), (x, y), (x + 30, y + 68), (x + 6, y + 48), (x - 10, y + 67)], fill=(218, 137, 88, 255))
    else:
        for x, y in [(575, 460), (1225, 430), (1920, 545)]:
            draw.rectangle((x - 28, y - 135, x + 31, y + 50), fill=(76, 125, 134, 255))
            draw.rectangle((x - 41, y - 149, x + 43, y - 125), fill=(100, 156, 155, 255))
    save(image, region, "Mountains")


def ash_forest():
    image = Image.new("RGBA", (WIDTH, 768))
    draw = ImageDraw.Draw(image)
    rng = random.Random(7301)
    draw.rectangle((0, 724, WIDTH, 768), fill=(82, 63, 67, 255))
    for x in range(-160, WIDTH + 160, 155):
        height = rng.randrange(235, 540)
        top = 744 - height
        width = rng.randrange(60, 125)
        color = rng.choice([(83, 68, 72, 255), (100, 76, 77, 255), (112, 81, 78, 255)])
        draw.polygon([(x - width, 752), (x - width // 2, top + 105), (x + 10, top),
                      (x + width // 2, top + 125), (x + width, 752)], fill=color)
        draw.polygon([(x + 10, top), (x + width // 2, top + 125), (x + width, 752), (x + 15, 700)], fill=(66, 55, 65, 255))
        draw.line((x + 9, top + 145, x - 5, top + 235, x + 12, top + 315), fill=(199, 97, 57, 255), width=6)
    for x, top in [(165, 150), (710, 305), (1610, 175)]:
        draw.polygon([(x - 15, 751), (x - 6, top), (x + 16, top + 5), (x + 26, 751)], fill=(45, 43, 53, 255))
        draw.line((x + 5, top + 170, x - 80, top + 95, x - 112, top + 30), fill=(45, 43, 53, 255), width=16)
        draw.line((x + 8, top + 275, x + 81, top + 195, x + 94, top + 105), fill=(45, 43, 53, 255), width=18)
    save(image, "Ash", "Forest")


def sunken_forest():
    image = Image.new("RGBA", (WIDTH, 768))
    draw = ImageDraw.Draw(image)
    draw.rectangle((0, 732, WIDTH, 768), fill=(43, 91, 97, 255))
    for x, top in [(-60, 460), (310, 250), (1030, 375), (1600, 230), (2010, 460)]:
        draw.rectangle((x, top, x + 70, 750), fill=(76, 129, 128, 255))
        draw.rectangle((x + 48, top, x + 70, 750), fill=(49, 98, 110, 255))
        draw.rectangle((x - 15, top, x + 85, top + 30), fill=(124, 169, 149, 255))
        draw.rectangle((x - 10, 700, x + 80, 733), fill=(65, 119, 121, 255))
        draw.polygon([(x + 11, top + 65), (x + 30, top + 102), (x + 5, top + 150), (x + 33, top + 192)], fill=(37, 77, 88, 255))
    draw.arc((875, 80, 1245, 530), 180, 360, fill=(76, 129, 128, 255), width=38)
    draw.rectangle((875, 300, 912, 748), fill=(76, 129, 128, 255))
    draw.rectangle((1208, 300, 1245, 748), fill=(55, 106, 115, 255))
    draw.arc((895, 98, 1225, 511), 180, 310, fill=(119, 165, 144, 255), width=10)
    for x in range(35, WIDTH, 155):
        height = 60 + x % 135
        draw.line((x, 754, x - 12, 730 - height, x + 10, 710 - height), fill=(48, 115, 99, 255), width=12)
        draw.ellipse((x - 45, 715 - height, x + 8, 733 - height), fill=(62, 138, 113, 255))
        draw.ellipse((x - 4, 690 - height, x + 43, 710 - height), fill=(76, 151, 123, 255))
    save(image, "Sunken", "Forest")


def ground(region, upper, lower):
    image = Image.new("RGBA", (WIDTH, 512))
    draw = ImageDraw.Draw(image)
    for y in range(image.height):
        t = min(1, y / 360)
        color = tuple(round(a + (b - a) * t) for a, b in zip(upper, lower))
        draw.line((0, y, WIDTH, y), fill=(*color, 255))
    rng = random.Random(130 if region == "Ash" else 140)
    if region == "Ash":
        draw.rectangle((0, 0, WIDTH, 14), fill=(126, 100, 90, 255))
        draw.rectangle((0, 15, WIDTH, 39), fill=(92, 76, 77, 255))
        for x in range(25, WIDTH, 110):
            y = rng.randrange(55, 255)
            draw.line((x, y, x + 22, y + 12, x + 17, y + 36, x + 39, y + 56), fill=(192, 90, 53, 255), width=4)
    else:
        draw.rectangle((0, 0, WIDTH, 12), fill=(90, 157, 139, 255))
        draw.rectangle((0, 13, WIDTH, 28), fill=(46, 109, 109, 255))
        for x in range(0, WIDTH, 128):
            draw.line((x, 29, x + 20, 84, x - 5, 138), fill=(32, 71, 83, 255), width=4)
        for x in range(40, WIDTH, 190):
            y = rng.randrange(50, 125)
            draw.ellipse((x, y, x + 64, y + 12), fill=(55, 119, 119, 255))
    save(image, region, "Ground")


def main():
    sky("Ash", (87, 75, 105), (230, 160, 107))
    mountains("Ash", (131, 94, 97, 255), (155, 112, 104, 255))
    ash_forest()
    ground("Ash", (121, 89, 79), (51, 44, 55))
    sky("Sunken", (34, 82, 109), (134, 191, 170))
    mountains("Sunken", (56, 111, 126, 255), (73, 135, 138, 255))
    sunken_forest()
    ground("Sunken", (60, 111, 111), (30, 54, 71))
    print("Generated eight Ashen Badlands / Sunken Ruins layers with stable metadata.")


if __name__ == "__main__":
    main()
