// Builds the websites into dist/fr/ and dist/en/:
//   1. Eleventy  src/                  -> .11ty/build/<site>/
//   2. Vite      .11ty/build/<site>/   -> dist/<site>/   (bundles JS and Bootstrap CSS, hashes file names)
//   3. PurgeCSS  dist/<site>/assets/*.css                (unused CSS removed)
//   4. Rename  dist/<site>/assets/*.css                (hash of the purged content, see lib/rehash-css.mjs)
//   5. Check     no plain email address in dist/<site>/ (see lib/email-guard.mjs)
//
// .11ty/build/ is not the .11ty/<site>/ of npm run dev: a build can run while the dev server is up.
//
//   node scripts/build.mjs                       both sites
//   node scripts/build.mjs --site fr             one site

import { spawnSync } from 'node:child_process';
import { rmSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { PROJECT_ROOT, currentSite, distDir, eleventyOutDir, parseSiteArgs } from './lib/sites.mjs';

const argv = process.argv.slice(2);

if (!process.env.SITE) {
	// Each site is built in its own process: the Eleventy and Vite configs read SITE (and SITE_BUILD,
	// see lib/sites.mjs) when they load.
	for (const site of parseSiteArgs(argv)) {
		const env = { ...process.env, SITE: site, SITE_BUILD: '1' };
		const result = spawnSync(process.execPath, [fileURLToPath(import.meta.url)], { stdio: 'inherit', env, cwd: PROJECT_ROOT });
		if (result.status !== 0) process.exit(result.status ?? 1);
	}
	process.exit(0);
}

const site = currentSite();
process.chdir(PROJECT_ROOT);
const started = Date.now();

// 1. Eleventy
rmSync(eleventyOutDir(site), { recursive: true, force: true });
const { default: Eleventy } = await import('@11ty/eleventy');
const eleventy = new Eleventy(undefined, undefined, { configPath: 'eleventy.config.js', quietMode: true });
await eleventy.write();

// 2. Vite
const { build } = await import('vite');
await build({ configFile: path.join(PROJECT_ROOT, 'vite.config.js'), logLevel: 'warn' });

// 3. PurgeCSS: keeps the CSS selectors used in the pages and scripts
const { PurgeCSS } = await import('purgecss');
const dist = path.relative(PROJECT_ROOT, distDir(site)).split(path.sep).join('/');
const purged = await new PurgeCSS().purge({
	content: [`${dist}/*.html`, `${dist}/assets/*.js`],
	css: [`${dist}/assets/*.css`],
	// Bootstrap builds this class name at run time (bs-tooltip-auto): no file contains it.
	safelist: { greedy: [/bs-tooltip/] },
});
for (const { file, css } of purged) writeFileSync(file, css);

// 4. The file name must follow the purged content (see lib/rehash-css.mjs).
const { rehashCss } = await import('./lib/rehash-css.mjs');
rehashCss(distDir(site));

// 5. The contact address must stay obfuscated (see lib/email-guard.mjs).
const { findPlainEmails } = await import('./lib/email-guard.mjs');
const emails = findPlainEmails(distDir(site));
if (emails.length) {
	console.error(`✗ ${site}: plain email address in the output, obfuscation lost:\n  ${emails.join('\n  ')}`);
	process.exit(1);
}

console.log(`✓ ${site}: built dist/${site}/ in ${((Date.now() - started) / 1000).toFixed(1)}s`);
