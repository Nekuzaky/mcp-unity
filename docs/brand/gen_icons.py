import re
import subprocess
import sys
import time
import uuid
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SPRITE = Path(r"D:\P\nekuzaky.com\frontend\node_modules\bootstrap-icons\bootstrap-icons.svg")
OUT = ROOT / "Packages" / "com.ravenlink.core" / "Editor" / "Icons" / "Glyphs"
EDGE = Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe")
SIZE = 64
COLUMNS = 8

ICONS = [
    "house-door-fill", "plug-fill", "tools", "activity", "play-fill", "stop-fill", "circle-fill", "link-45deg",
    "clipboard", "check2", "x-circle-fill", "lightning-charge-fill", "arrow-left-right", "wrench", "bar-chart-fill", "rocket-takeoff-fill",
    "lock-fill", "ethernet", "controller", "folder2", "gear-fill", "exclamation-triangle-fill", "search", "eye-fill",
    "eye-slash-fill", "arrow-repeat", "eraser-fill", "book", "file-earmark-text", "bug-fill", "heart-fill", "robot",
    "display", "cursor-fill", "code-square", "chat-dots-fill", "file-earmark-code", "chevron-right", "chevron-down", "film",
    "puzzle-fill", "box-seam-fill", "wrench-adjustable", "stars", "check-circle-fill", "shield-lock-fill", "cpu", "emoji-neutral",
    "eye", "dash-circle", "pause-fill", "info-circle-fill", "unlock-fill", "terminal-fill", "hammer", "journal-text",
    "boxes", "check2-circle", "box-arrow-up-right", "speedometer2", "memory", "gpu-card", "bounding-box",
    "layers-fill", "hdd-fill", "camera-video-fill", "palette-fill", "crosshair",
]

META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  isReadable: 0
  streamingMipmaps: 0
  vTOnly: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 256
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  ignoreMipmapLimit: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def symbols():
    text = SPRITE.read_text(encoding="utf-8")
    found = {}
    for match in re.finditer(r'<symbol[^>]*id="([^"]+)"[^>]*>(.*?)</symbol>', text, re.S):
        found[match.group(1)] = match.group(2)
    return found


def main():
    sprite = symbols()
    missing = [name for name in ICONS if name not in sprite]
    if missing:
        print("missing in Bootstrap Icons:", missing)
        return 1

    rows = (len(ICONS) + COLUMNS - 1) // COLUMNS
    cells = []
    for index, name in enumerate(ICONS):
        x = (index % COLUMNS) * SIZE
        y = (index // COLUMNS) * SIZE
        cells.append(
            f'<svg style="position:absolute;left:{x}px;top:{y}px" width="{SIZE}" height="{SIZE}" viewBox="0 0 16 16" fill="#fff">{sprite[name]}</svg>'
        )
    width, height = COLUMNS * SIZE, rows * SIZE
    html = f'<!doctype html><html><body style="margin:0;background:transparent;width:{width}px;height:{height}px;position:relative;overflow:hidden">{"".join(cells)}</body></html>'

    work = ROOT / "docs" / "brand" / ".icons"
    work.mkdir(exist_ok=True)
    page = work / "sheet.html"
    page.write_text(html, encoding="utf-8")
    sheet = work / "sheet.png"
    sheet.unlink(missing_ok=True)
    subprocess.run(
        [str(EDGE), "--headless", "--disable-gpu", "--hide-scrollbars", "--default-background-color=00000000",
         f"--user-data-dir={work / 'profile'}", f"--window-size={width},{height}", f"--screenshot={sheet}", page.as_uri()],
        check=False, timeout=90,
    )
    deadline = time.time() + 40
    while not sheet.exists() and time.time() < deadline:
        time.sleep(0.5)
    time.sleep(0.5)

    image = Image.open(sheet).convert("RGBA")
    OUT.mkdir(parents=True, exist_ok=True)
    for index, name in enumerate(ICONS):
        x = (index % COLUMNS) * SIZE
        y = (index // COLUMNS) * SIZE
        cell = image.crop((x, y, x + SIZE, y + SIZE))
        target = OUT / ("bs_" + name.replace("-", "_") + ".png")
        cell.save(target)
        meta = target.with_name(target.name + ".meta")
        if not meta.exists():
            meta.write_text(META.format(guid=uuid.uuid4().hex), encoding="utf-8", newline="\n")
    print("wrote", len(ICONS), "icons to", OUT)
    return 0


if __name__ == "__main__":
    sys.exit(main())
