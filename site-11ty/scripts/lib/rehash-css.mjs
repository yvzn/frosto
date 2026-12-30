// Vite names a CSS file after its content BEFORE PurgeCSS. A page using one more Bootstrap class changes
// the purged content but not the name, and browsers keep the old file: assets are served as immutable
// (see src/public/.htaccess). The files are renamed after the purge, from what is actually published.

import { createHash } from 'node:crypto';
import { readFileSync, readdirSync, renameSync, writeFileSync } from 'node:fs';
import path from 'node:path';

/**
 * Renames assets/<name>-<hash>.css of a built site after its content and updates the pages.
 * Throws if a script names a CSS file: rewriting it would change a file cached under its own hash.
 */
export function rehashCss(dir) {
	const assets = path.join(dir, 'assets');
	const files = readdirSync(assets);
	const renames = files
		.filter((file) => file.endsWith('.css'))
		.map((file) => {
			const hash = createHash('sha256').update(readFileSync(path.join(assets, file))).digest('base64url').slice(0, 8);
			// Vite ends the name with "-" and 8 characters, which may include "-"
			return [file, `${file.slice(0, -'-12345678.css'.length)}-${hash}.css`];
		});

	for (const script of files.filter((file) => file.endsWith('.js'))) {
		const code = readFileSync(path.join(assets, script), 'utf8');
		const named = renames.find(([from]) => code.includes(from));
		if (named) throw new Error(`${script} refers to ${named[0]}: rehashCss only updates the pages`);
	}

	for (const [from, to] of renames) renameSync(path.join(assets, from), path.join(assets, to));

	for (const page of readdirSync(dir).filter((file) => file.endsWith('.html'))) {
		const file = path.join(dir, page);
		const html = readFileSync(file, 'utf8');
		writeFileSync(file, renames.reduce((text, [from, to]) => text.replaceAll(from, to), html));
	}
}
