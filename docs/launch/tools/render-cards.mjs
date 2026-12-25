// Renders cards.html to docs/launch/images/*.png with headless Edge. No dependencies.
//   node docs/launch/tools/render-cards.mjs [name ...]     e.g. cover-zh square-en
// EDGE overrides the browser path, CARDS_TMP the folder for throwaway browser profiles.
import { spawn } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const outDir = resolve(here, '../images');
const edge = process.env.EDGE || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const tmpRoot = process.env.CARDS_TMP || tmpdir();
const sizes = { cover: [1280, 720], social: [1280, 640], square: [1080, 1080] };

const all = Object.keys(sizes).flatMap(f => ['zh', 'en'].map(l => `${f}-${l}`));
const names = process.argv.length > 2 ? process.argv.slice(2) : all;
const unknown = names.filter(n => !all.includes(n));
if (unknown.length) {
  console.error(`Unknown image: ${unknown.join(', ')}. Choose from: ${all.join(', ')}`);
  process.exit(1);
}
mkdirSync(outDir, { recursive: true });
mkdirSync(tmpRoot, { recursive: true });

async function render(name) {
  const [format, lang] = name.split('-');
  const [w, h] = sizes[format];
  const out = join(outDir, `${name}.png`);
  const profile = mkdtempSync(join(tmpRoot, `ezmcp-card-${name}-`));
  const url = `${pathToFileURL(join(here, 'cards.html'))}?format=${format}&lang=${lang}`;
  rmSync(out, { force: true }); // so a failed run cannot pass off the old image
  try {
    await new Promise((ok, fail) => {
      const p = spawn(edge, [
        '--headless=new', '--disable-gpu', '--hide-scrollbars', '--no-first-run',
        '--force-device-scale-factor=1', '--allow-file-access-from-files',
        `--user-data-dir=${profile}`, `--window-size=${w},${h}`,
        '--virtual-time-budget=3000', `--screenshot=${out}`, url
      ], { stdio: 'ignore', timeout: 60000 });
      p.on('error', fail);
      p.on('exit', code => (code === 0 ? ok() : fail(new Error(`Edge exited with ${code}`))));
    });
    const png = readFileSync(out);
    const got = [png.readUInt32BE(16), png.readUInt32BE(20)];
    if (got[0] !== w || got[1] !== h) throw new Error(`expected ${w}x${h}, got ${got.join('x')}`);
    console.log(`${name}.png  ${w}x${h}  ${Math.round(png.length / 1024)} KB`);
  } finally {
    try { rmSync(profile, { recursive: true, force: true, maxRetries: 10, retryDelay: 300 }); } catch {}
  }
}

const results = await Promise.allSettled(names.map(render));
results.forEach((r, i) => {
  if (r.status === 'rejected') {
    console.error(`${names[i]}: ${r.reason.message}`);
    process.exitCode = 1;
  }
});
