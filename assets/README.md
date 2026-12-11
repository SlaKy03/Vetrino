# Icon

The Vetrino icon is a microscope on a Mauve tile (a *vetrino* is a microscope slide). It was drawn by
hand for this project; no third-party artwork is used.

| File | What it is |
| --- | --- |
| `vetrino.svg` | The full drawing, with a soft shadow and the glass slide on the stage. Source of the 48 px and larger images. |
| `vetrino-small.svg` | The same microscope with bolder parts and no small details, so it stays readable at 16, 24 and 32 px. |
| `vetrino.ico` | Made from the two drawings above: 16, 24, 32, 48, 64, 128 and 256 px. Used as the icon of `Vetrino.exe` and `vetrino-cli.exe`, and for the window (taskbar and Alt+Tab). |
| `tools/build-icon.mjs` | Builds `vetrino.ico` from the two SVG files. |

Inside the window (title bar, next to the name) the logo is drawn as a vector image, `AppLogo`, in `src/App/Themes/Logo.xaml`. It repeats the
drawing of `vetrino-small.svg`, so change both together.

## Rebuilding the .ico

After changing an SVG file, from the root of the repository:

```
npm install --no-save playwright
npx playwright install chromium
node assets/tools/build-icon.mjs
```

Playwright (with Chromium) is used only to draw the SVG files at each size; the `.ico` file is written by the
script itself. Sizes up to 48 px are stored as classic 32-bit bitmaps, the larger ones as PNG.
