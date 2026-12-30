import assert from 'node:assert/strict';
import { mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { test } from 'node:test';
import { rehashCss } from './lib/rehash-css.mjs';

/** A built site with one page and one stylesheet named as Vite would, removed after the test. */
function site(t, css, script = '') {
	const dir = mkdtempSync(path.join(tmpdir(), 'rehash-'));
	t.after(() => rmSync(dir, { recursive: true, force: true }));
	mkdirSync(path.join(dir, 'assets'));
	writeFileSync(path.join(dir, 'assets', 'main-ab-_1234.css'), css);
	writeFileSync(path.join(dir, 'assets', 'main-zzzzzzzz.js'), script);
	writeFileSync(path.join(dir, 'index.html'), '<link href="./assets/main-ab-_1234.css">');
	return dir;
}

const cssName = (dir) => readdirSync(path.join(dir, 'assets')).find((file) => file.endsWith('.css'));

test('names the stylesheet after its content and updates the pages', (t) => {
	const first = site(t, '.px-4{}');
	const second = site(t, '.px-4{}.px-md-5{}');
	rehashCss(first);
	rehashCss(second);

	assert.match(cssName(first), /^main-[\w-]{8}\.css$/);
	assert.notEqual(cssName(first), cssName(second));
	assert.equal(readFileSync(path.join(first, 'index.html'), 'utf8'), `<link href="./assets/${cssName(first)}">`);
});

test('refuses a script that names the stylesheet', (t) => {
	const dir = site(t, '.px-4{}', 'load("assets/main-ab-_1234.css")');
	assert.throws(() => rehashCss(dir), /main-ab-_1234\.css/);
});
