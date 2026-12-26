// Renders every AirSend icon size from one drawing. Needs Playwright with Chromium:
//   node tools/icon/render.js
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

const root = path.resolve(__dirname, '../..');
const assets = path.join(root, 'native/Assets');
const store = path.join(assets, 'Store');

// A paper plane with sound waves. Small sizes use one thicker wave so it stays readable.
function icon(size) {
  const small = size <= 32;
  const waves = small
    ? '<path d="M22 47 A31 31 0 0 0 53 78"/>'
    : '<path d="M30.5 52 A20 20 0 0 0 48 69.5"/><path d="M18.5 50 A32 32 0 0 0 50 81.5"/>';
  const plane = 'M82 18 L26 38.5 a1.6 1.6 0 0 0 -.1 3 L46 50 L54.5 73.5 a1.6 1.6 0 0 0 3 0 Z';
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" width="${size}" height="${size}">
<defs><linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#0A84FF"/><stop offset="1" stop-color="#5E00FF"/></linearGradient>
<clipPath id="p"><path d="${plane}"/></clipPath></defs>
<rect width="100" height="100" rx="${small ? 20 : 22}" fill="url(#g)"/>
<g fill="none" stroke="#fff" stroke-width="${small ? 7.5 : 5.2}" stroke-linecap="round">${waves}</g>
<path fill="#fff" d="${plane}"/>
<path clip-path="url(#p)" d="M44 56 L74 26" stroke="#3E46FF" stroke-width="${small ? 4.4 : 3}" fill="none"/></svg>`;
}

const icoSizes = [16, 20, 24, 32, 40, 48, 64, 256];

function ico(images) {
  const header = Buffer.alloc(6 + 16 * images.length);
  header.writeUInt16LE(1, 2);
  header.writeUInt16LE(images.length, 4);
  let offset = header.length;
  images.forEach(({ size, png }, index) => {
    const entry = 6 + 16 * index;
    header.writeUInt8(size % 256, entry);
    header.writeUInt8(size % 256, entry + 1);
    header.writeUInt16LE(1, entry + 4);
    header.writeUInt16LE(32, entry + 6);
    header.writeUInt32LE(png.length, entry + 8);
    header.writeUInt32LE(offset, entry + 12);
    offset += png.length;
  });
  return Buffer.concat([header, ...images.map(image => image.png)]);
}

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage();
  // Centers the icon on a transparent canvas, as Windows tiles expect.
  const render = async (width, height, size) => {
    await page.setViewportSize({ width, height });
    await page.setContent(`<body style="margin:0;display:grid;place-items:center;height:${height}px">${icon(size)}</body>`);
    return page.screenshot({ omitBackground: true });
  };
  const write = async (file, width, height = width, size = Math.min(width, height)) =>
    fs.writeFileSync(file, await render(width, height, size));

  fs.mkdirSync(store, { recursive: true });
  const images = [];
  for (const size of icoSizes) images.push({ size, png: await render(size, size, size) });
  fs.writeFileSync(path.join(assets, 'AirSend.ico'), ico(images));
  await write(path.join(assets, 'AirSend-title.png'), 64);
  await write(path.join(root, 'docs/store/icon-300.png'), 300);

  for (const scale of [100, 125, 150, 200, 400]) {
    const at = value => Math.round(value * scale / 100);
    const name = base => path.join(store, `${base}.scale-${scale}.png`);
    await write(name('StoreLogo'), at(50));
    await write(name('Square44x44Logo'), at(44));
    await write(name('SmallTile'), at(71), at(71), at(48));
    await write(name('Square150x150Logo'), at(150), at(150), at(88));
    await write(name('Wide310x150Logo'), at(310), at(150), at(88));
    await write(name('LargeTile'), at(310), at(310), at(150));
    await write(name('SplashScreen'), at(620), at(300), at(150));
  }
  for (const size of [16, 24, 32, 48, 256])
    for (const form of ['', '_altform-unplated', '_altform-lightunplated'])
      await write(path.join(store, `Square44x44Logo.targetsize-${size}${form}.png`), size);
  await browser.close();
})();
