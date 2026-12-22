import subprocess
import sys
import time
import uuid
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
EDGE = Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe")
WORK = ROOT / "docs" / "brand" / ".icons"
PACKAGE = ROOT / "Packages" / "com.ravenlink.core"

META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  serializedVersion: 13
  mipmaps:
    enableMipMap: 0
    sRGBTexture: 1
  textureSettings:
    filterMode: 1
    wrapU: 1
    wrapV: 1
  maxTextureSize: 256
  alphaIsTransparency: 1
  textureType: 8
  textureShape: 1
"""


def shot(page, size, target, transparent):
    target.unlink(missing_ok=True)
    args = [str(EDGE), "--headless", "--disable-gpu", "--hide-scrollbars", f"--user-data-dir={WORK / 'profile4'}",
            f"--window-size={size[0]},{size[1]}", f"--screenshot={target}", page.as_uri()]
    if transparent:
        args.insert(4, "--default-background-color=00000000")
    subprocess.run(args, check=False, timeout=90)
    deadline = time.time() + 40
    while not target.exists() and time.time() < deadline:
        time.sleep(0.5)
    time.sleep(0.5)
    if not target.exists():
        sys.exit("render failed: " + str(target))


def main():
    WORK.mkdir(exist_ok=True)
    brand = ROOT / "docs" / "brand"
    shot(brand / "banner.html", (1280, 400), ROOT / "docs" / "images" / "banner.png", False)
    big = WORK / "logo256.png"
    shot(brand / "logo.html", (256, 256), big, True)
    image = Image.open(big).convert("RGBA")
    docs_logo = PACKAGE / "Documentation~" / "images" / "logo.png"
    image.save(docs_logo)
    editor_dir = PACKAGE / "Editor" / "Icons"
    editor_dir.mkdir(parents=True, exist_ok=True)
    editor_logo = editor_dir / "ravenlink_logo.png"
    image.resize((128, 128), Image.LANCZOS).save(editor_logo)
    meta = editor_logo.with_name(editor_logo.name + ".meta")
    if not meta.exists():
        meta.write_text(META.format(guid=uuid.uuid4().hex), encoding="utf-8", newline="\n")
    print("logo done")


if __name__ == "__main__":
    main()
