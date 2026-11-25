import { mkdir } from 'node:fs/promises';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { build } from 'esbuild';

const projectDirectory = dirname(fileURLToPath(import.meta.url));
const outputFile = resolve(projectDirectory, '../wwwroot/js/react-store/catalog.js');

await mkdir(dirname(outputFile), { recursive: true });

await build({
  entryPoints: [resolve(projectDirectory, 'src/catalog.jsx')],
  outfile: outputFile,
  bundle: true,
  minify: true,
  format: 'iife',
  platform: 'browser',
  target: ['es2018'],
  jsx: 'automatic',
  define: {
    'process.env.NODE_ENV': '"production"'
  }
});
