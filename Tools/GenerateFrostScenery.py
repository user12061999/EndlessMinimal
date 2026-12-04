"""Generate the frozen expedition palette from the original scenery. Requires Pillow."""

from pathlib import Path
import re
import uuid

from PIL import Image, ImageChops, ImageDraw


ROOT = Path(__file__).resolve().parents[1] / "Assets" / "Resources" / "SideScroll"
OUTPUT = ROOT / "Frost"
NAMESPACE = uuid.UUID("10c092d0-3797-4d8c-9a7f-b83077fa05f7")


def asset_guid(name):
    return uuid.uuid5(NAMESPACE, name).hex


def pixels(image):
    return getattr(image, "get_flattened_data", image.getdata)()


def save(image, layer):
    image.save(OUTPUT / f"{layer}.png")
    metadata = (ROOT / f"{layer}.png.meta").read_text(encoding="utf-8")
    metadata = re.sub(r"^guid: .+$", f"guid: {asset_guid(layer)}", metadata, flags=re.MULTILINE)
    metadata = re.sub(r"^  spriteID: .+$", f"  spriteID: {asset_guid(layer + '-sprite')}", metadata, flags=re.MULTILINE)
    (OUTPUT / f"{layer}.png.meta").write_text(metadata, encoding="utf-8")


def recolor(layer, palette):
    source = Image.open(ROOT / f"{layer}.png").convert("RGBA")
    source.putdata([(*palette.get(pixel[:3], pixel[:3]), pixel[3]) for pixel in pixels(source)])
    return source


def snow_edges(image, depth):
    alpha = image.getchannel("A")
    below = Image.new("L", image.size)
    below.paste(alpha.crop((0, 0, image.width, image.height - depth)), (0, depth))
    edge = ImageChops.subtract(alpha, below)
    image.paste((220, 236, 244, 255), (0, 0), edge)


def generate():
    OUTPUT.mkdir(exist_ok=True)
    folder_meta = ROOT / "Frost.meta"
    if not folder_meta.exists():
        folder_meta.write_text(
            f"fileFormatVersion: 2\nguid: {asset_guid('folder')}\nfolderAsset: yes\nDefaultImporter:\n"
            "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n", encoding="utf-8")

    sky = Image.open(ROOT / "Sky.png").convert("RGBA")
    sky_pixels = []
    for y in range(sky.height):
        t = y / (sky.height - 1)
        winter = tuple(round(a + (b - a) * t) for a, b in zip((97, 153, 201), (218, 235, 245)))
        for x in range(sky.width):
            pixel = sky.getpixel((x, y))
            sky_pixels.append((*winter, pixel[3]) if pixel[0] < 237 else (241, 248, 252, pixel[3]))
    sky.putdata(sky_pixels)
    save(sky, "Sky")

    mountains = recolor("Mountains", {
        (130, 175, 173): (146, 180, 207), (110, 160, 154): (119, 157, 187),
        (109, 151, 151): (99, 138, 171), (140, 179, 175): (176, 205, 222),
    })
    snow_edges(mountains, 13)
    save(mountains, "Mountains")

    forest = recolor("Forest", {
        (80, 132, 108): (118, 158, 181), (99, 149, 118): (163, 192, 209),
        (49, 104, 83): (67, 108, 139), (65, 124, 91): (112, 155, 179),
        (83, 105, 79): (95, 110, 128), (71, 121, 83): (198, 220, 232),
    })
    snow_edges(forest, 6)
    save(forest, "Forest")

    ground = Image.open(ROOT / "Ground.png").convert("RGBA")
    ground.putdata([(round(58 + pixel[0] * 0.43), round(86 + pixel[1] * 0.49),
                     round(113 + pixel[2] * 0.6), pixel[3]) for pixel in pixels(ground)])
    draw = ImageDraw.Draw(ground)
    draw.rectangle((0, 0, ground.width, 13), fill=(236, 246, 250, 255))
    draw.rectangle((0, 14, ground.width, 31), fill=(203, 226, 239, 255))
    draw.rectangle((0, 32, ground.width, 44), fill=(156, 193, 216, 255))
    draw.rectangle((0, 45, ground.width, 59), fill=(184, 213, 230, 255))
    draw.line((0, 64, ground.width, 64), fill=(91, 134, 168, 255), width=6)
    save(ground, "Ground")
    print(f"Generated four frozen scenery layers in {OUTPUT}")


if __name__ == "__main__":
    generate()
