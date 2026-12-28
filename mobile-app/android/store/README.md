# Play Store listing

Texts and images of the Google Play listing, uploaded by hand in the Play Console (*Grow users > Store presence > Main
store listing*). English (`en-US`) is the default listing, French (`fr-FR`) is a translation (spec 6.6).

| Play Console field | File in `listing/<locale>/` | Limit |
|---|---|---|
| App name | `title.txt` | 30 characters |
| Short description | `short_description.txt` | 80 characters |
| Full description | `full_description.txt` | 4,000 characters |
| Feature graphic | `images/featureGraphic.png` | 1024 × 500, no transparency |
| Phone screenshots | `images/phoneScreenshots/`, in the order of the numbers | 2 to 8, 1080 × 1920 to be eligible for promotion |
| Alternative text of the images | `alt_text.txt`, one line per image | 140 characters |
| App icon (same for all languages) | [`play-icon.png`](play-icon.png) | 512 × 512 |

The folders follow the naming of fastlane `supply`, except `alt_text.txt`, so the upload can be automated later.

## What each screenshot says

One idea per image. The first ones matter most: search results may show only those.

| # | Screen | Idea |
|---|---|---|
| 1 | Notification | The app comes to you: no need to check the weather |
| 2 | Locations | The answer in one look, frost shown by color **and** a snowflake |
| 3 | Seven-day forecast | Time to get ready |
| 4 | Location form | Little to fill in |
| 5, 6 | Forecast and locations, dark | Comfortable at night, when frost comes |

## Writing rules

- Not in the title, short description or images: "free", "best", "new", prices, rankings, or calls to action such as
  "Download now". Google Play may refuse them. The store page already shows that the app costs nothing.
- Do not promise what the app does not do: new locations are checked by hand first, the app can request a location only
  when the account has none, and the threshold is shown but cannot be changed.
- Not only gardening: follow *Audience and Copy* in [`copilot-instructions.md`](../../../.github/copilot-instructions.md).
- A forecast is not a guarantee: keep the "Good to know" paragraph.
- Quote the app with the exact words of `strings.xml`.

## Changing the images

```bash
python tools/store_listing.py <folder with Roboto-Regular.ttf>   # from mobile-app/android
```

It checks the text lengths and builds `images/` from `raw/` and `feature-graphic.svg`. Captions are at the top of
the script. Captions must stay under 20 % of the image height.

To take the captures again: emulator at 1080 × 1920, 480 dpi (`adb shell wm size 1080x1920`, `adb shell wm density 480`),
in each language, with **synthetic data only** (`alex@example.com`, sample cities).
