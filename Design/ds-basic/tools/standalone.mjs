// Writes captures/samples-standalone.html: the sample page with its CSS and font inside, for a reader with no repository.
// Run: node standalone.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const font = readFileSync(join(root, '..', 'button-spike', 'fonts', 'Inter-SemiBold.ttf')).toString('base64');
const page = readFileSync(join(root, 'pages', 'samples.html'), 'utf8').replace(/<link rel="stylesheet" href="\.\.\/([^"]+)">/g, (m, f) =>
  `<style>/* ${f} */\n${readFileSync(join(root, f), 'utf8').replace(/url\("[^"]*Inter-SemiBold\.ttf"\)/, `url(data:font/ttf;base64,${font})`)}</style>`);
writeFileSync(join(root, 'captures', 'samples-standalone.html'), page);
console.log(`captures/samples-standalone.html, ${Math.round(page.length / 1024)} KB`);
