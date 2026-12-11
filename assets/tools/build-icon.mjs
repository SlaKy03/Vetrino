// Builds assets/vetrino.ico from the two SVG drawings in assets/:
//   vetrino-small.svg for 16, 24 and 32 px, vetrino.svg for the larger sizes.
// Run it from anywhere:  node assets/tools/build-icon.mjs
// The Node package "playwright" (with Chromium) is needed only to draw the SVG files;
// the .ico file itself is written by this script. Sizes up to 48 px are stored as classic
// 32-bit bitmaps (the most compatible form), the larger ones as PNG.
import { createRequire } from 'node:module';
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const { chromium } = createRequire(import.meta.url)('playwright');
const assets = join(dirname(fileURLToPath(import.meta.url)), '..');

const SIZES = [16, 24, 32, 48, 64, 128, 256];
const SMALL_UNTIL = 32;
const BITMAP_UNTIL = 48;

const fullSvg = readFileSync(join(assets, 'vetrino.svg'), 'utf8');
const smallSvg = readFileSync(join(assets, 'vetrino-small.svg'), 'utf8');

const browser = await chromium.launch();
const page = await browser.newPage();
await page.setContent('<html><body></body></html>');

const images = [];
for (const size of SIZES) {
  const svg = size <= SMALL_UNTIL ? smallSvg : fullSvg;
  const drawn = await page.evaluate(async ({ svg, size }) => {
    const img = new Image();
    img.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
    await img.decode();
    const canvas = document.createElement('canvas');
    canvas.width = size;
    canvas.height = size;
    const context = canvas.getContext('2d', { willReadFrequently: true });
    context.drawImage(img, 0, 0, size, size);
    return {
      rgba: Array.from(context.getImageData(0, 0, size, size).data),
      png: canvas.toDataURL('image/png').split(',')[1],
    };
  }, { svg, size });

  images.push({
    size,
    data: size <= BITMAP_UNTIL ? bitmap(size, Buffer.from(drawn.rgba)) : Buffer.from(drawn.png, 'base64'),
  });
}
await browser.close();

// A 32-bit bitmap as stored inside an .ico: header, pixels bottom-up as BGRA, then a 1-bit mask
// (set where the pixel is see-through).
function bitmap(size, rgba) {
  const header = Buffer.alloc(40);
  header.writeUInt32LE(40, 0);
  header.writeInt32LE(size, 4);
  header.writeInt32LE(size * 2, 8); // the height counts the pixels and the mask
  header.writeUInt16LE(1, 12);
  header.writeUInt16LE(32, 14);
  header.writeUInt32LE(size * size * 4, 20);

  const pixels = Buffer.alloc(size * size * 4);
  const maskStride = Math.ceil(size / 32) * 4;
  const mask = Buffer.alloc(maskStride * size);
  for (let y = 0; y < size; y++) {
    const row = size - 1 - y;
    for (let x = 0; x < size; x++) {
      const from = (y * size + x) * 4;
      const to = (row * size + x) * 4;
      const alpha = rgba[from + 3];
      if (alpha > 0) {
        pixels[to] = rgba[from + 2];
        pixels[to + 1] = rgba[from + 1];
        pixels[to + 2] = rgba[from];
      }
      pixels[to + 3] = alpha;
      if (alpha < 128) {
        mask[row * maskStride + (x >> 3)] |= 0x80 >> (x & 7);
      }
    }
  }
  return Buffer.concat([header, pixels, mask]);
}

const directory = Buffer.alloc(6 + 16 * images.length);
directory.writeUInt16LE(0, 0); // reserved
directory.writeUInt16LE(1, 2); // type: icon
directory.writeUInt16LE(images.length, 4);
let offset = directory.length;
images.forEach(({ size, data }, index) => {
  const entry = 6 + 16 * index;
  directory[entry] = size === 256 ? 0 : size;
  directory[entry + 1] = size === 256 ? 0 : size;
  directory.writeUInt16LE(1, entry + 4); // planes
  directory.writeUInt16LE(32, entry + 6); // bits per pixel
  directory.writeUInt32LE(data.length, entry + 8);
  directory.writeUInt32LE(offset, entry + 12);
  offset += data.length;
});

const target = join(assets, 'vetrino.ico');
writeFileSync(target, Buffer.concat([directory, ...images.map((image) => image.data)]));
console.log(`Wrote ${target} (${offset} bytes, sizes ${SIZES.join(', ')})`);
