import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';

const base = readFileSync(new URL('../src/_includes/layouts/base.njk', import.meta.url), 'utf8');
const script = readFileSync(new URL('../src/assets/main.js', import.meta.url), 'utf8');
const englishHome = readFileSync(new URL('../src/content/en/index.njk', import.meta.url), 'utf8');
const frenchHome = readFileSync(new URL('../src/content/fr/index.njk', import.meta.url), 'utf8');

test('home-page restriction banner is placed between navigation and main content', () => {
	assert.doesNotMatch(base, /restricted-domains-banner/, 'base layout does not own home content');
	for (const [site, source] of Object.entries({ en: englishHome, fr: frenchHome })) {
		assert.ok(
			source.indexOf('restricted-domains-banner') < source.indexOf('<h1'),
			`${site} banner precedes the hero heading`,
		);
		assert.match(source, /restricted-domains-banner-slot/, `${site} reserved banner slot`);
	}
});

test('restriction status is fetched live and localized without trusting HTML', () => {
	assert.match(script, /new URL\('\/api\/restricted-email-domains', supportUrl\)/);
	assert.match(script, /document\.documentElement\.lang/);
	assert.match(script, /textContent = language === 'fr'/);
	assert.match(script, /element\.textContent = domain/);
});
