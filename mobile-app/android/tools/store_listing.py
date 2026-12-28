"""Builds the Play Store graphics from the raw app captures, and checks the listing against the limits of Google Play.

    python tools/store_listing.py [folder with Roboto-Regular.ttf]

Input:  store/raw/<locale>/*.png (1080 x 1920 emulator captures), store/feature-graphic.svg,
        store/listing/<locale>/*.txt
Output: store/listing/<locale>/images/ (feature graphic and phone screenshots)

Needs Pillow and Microsoft Edge or Chrome (headless, to render HTML). Without the font folder, Roboto must be installed.
"""

import html
import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from PIL import Image

STORE = Path(__file__).resolve().parent.parent / "store"
BROWSERS = [
    "msedge", "google-chrome", "chromium",
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
    "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
]
TEXT_LIMITS = {"title": 30, "short_description": 80, "full_description": 4000}
ALT_TEXT_LIMIT = 140

# Order matters: search results show only the first ones. The main benefit comes first.
SCREENS = ["push", "home", "detail", "signup", "detail-dark", "home-dark"]
CAPTIONS = {
    "en-US": [
        "An alert before the frost",
        "Spot frost days at a glance",
        "Seven days to plan ahead",
        "Your town, in °C or °F",
        "Easy on the eyes at night",
        "Dark theme, like your phone",
    ],
    "fr-FR": [
        "Une alerte avant le gel",
        "Le gel, repéré d'un coup d'œil",
        "Sept jours pour s'organiser",
        "Votre ville, en °C ou en °F",
        "Agréable à lire la nuit",
        "En sombre, comme votre téléphone",
    ],
}
FEATURE = {
    "en-US": ("Anticipate frost", "Time to protect what matters", 68),
    "fr-FR": ("Anticipez les gelées", "Le temps de protéger l'essentiel", 58),
}

# Rows cut from the top of a capture: the status bar (icons of the emulator). The gesture bar falls below the image.
TOP = 84

PAGE = """<!DOCTYPE html><meta charset="utf-8"><style>
@font-face {{ font-family: Roboto; src: {font}; font-weight: 100 900; }}
* {{ margin: 0; }}
body {{ width: {width}px; height: {height}px; overflow: hidden; background: {background}; font-family: Roboto; }}
svg {{ display: block; }}
h1 {{ height: 330px; padding: 0 56px; display: flex; align-items: center; justify-content: center; text-align: center;
      font-size: 84px; line-height: 1.12; font-weight: 500; letter-spacing: -.01em; text-wrap: balance; color: {ink}; }}
.screen {{ width: 968px; height: 1660px; margin: 0 auto; border-radius: 44px 44px 0 0; overflow: hidden;
           box-shadow: 0 12px 60px rgba(3, 22, 51, .35); }}
.screen img {{ display: block; width: 100%; margin-top: -{crop}px; }}
</style>{body}"""


def render(browser, font, target, width, height, body, background="#fff", ink="#212529"):
    crop = round(TOP * 968 / 1080)
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as folder:
        page = Path(folder) / "page.html"
        page.write_text(PAGE.format(width=width, height=height, body=body, background=background, ink=ink, font=font, crop=crop),
                        encoding="utf-8")
        shot = Path(folder) / "shot.png"
        # Taller window: some versions of headless count the window borders in the height
        subprocess.run([browser, "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
                        "--allow-file-access-from-files", f"--user-data-dir={folder}/profile",
                        f"--window-size={width},{height + 200}", f"--screenshot={shot}", page.as_uri()],
                       check=True, capture_output=True, timeout=60)
        target.parent.mkdir(parents=True, exist_ok=True)
        # RGB: Play refuses transparency in these images
        Image.open(shot).convert("RGB").crop((0, 0, width, height)).save(target, optimize=True)


def check_texts(locale):
    for name, limit in TEXT_LIMITS.items():
        text = (STORE / "listing" / locale / f"{name}.txt").read_text(encoding="utf-8").strip()
        if not 0 < len(text) <= limit:
            sys.exit(f"{locale}/{name}.txt: {len(text)} characters, limit {limit}")
        print(f"{locale}/{name}: {len(text)}/{limit}")
    for line in (STORE / "listing" / locale / "alt_text.txt").read_text(encoding="utf-8").splitlines():
        image, text = line.split(": ", 1)
        if len(text) > ALT_TEXT_LIMIT:
            sys.exit(f"{locale}/alt_text.txt, {image}: {len(text)} characters, limit {ALT_TEXT_LIMIT}")


def main():
    browser = next(filter(None, map(shutil.which, BROWSERS)), None) or sys.exit("Edge or Chrome not found")
    font = "local('Roboto')"
    if len(sys.argv) > 1:
        font = f"url('{(Path(sys.argv[1]).resolve() / 'Roboto-Regular.ttf').as_uri()}')"

    jobs = []
    for locale, captions in CAPTIONS.items():
        check_texts(locale)
        images = STORE / "listing" / locale / "images"

        title, subtitle, size = FEATURE[locale]
        svg = (STORE / "feature-graphic.svg").read_text(encoding="utf-8")
        svg = (svg.replace("__TITLE_SIZE__", str(size)).replace("__SUBTITLE__", html.escape(subtitle))
               .replace("__TITLE__", html.escape(title)))
        jobs.append((images / "featureGraphic.png", 1024, 500, svg))

        for number, (screen, caption) in enumerate(zip(SCREENS, captions, strict=True), start=1):
            capture = STORE / "raw" / locale / f"{screen}.png"
            if Image.open(capture).size != (1080, 1920):
                sys.exit(f"{capture}: must be 1080 x 1920")
            dark = screen.endswith("-dark")
            body = f'<h1>{html.escape(caption)}</h1><div class="screen"><img src="{capture.as_uri()}"></div>'
            jobs.append((images / "phoneScreenshots" / f"{number}_{screen}.png", 1080, 1920, body,
                         "#052c65" if dark else "#8bb7f9", "#fff" if dark else "#212529"))

    with ThreadPoolExecutor(4) as pool:
        list(pool.map(lambda job: render(browser, font, *job), jobs))
    print(f"{len(jobs)} images")


if __name__ == "__main__":
    main()
