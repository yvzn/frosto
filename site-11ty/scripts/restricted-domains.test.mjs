import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';

const base = readFileSync(new URL('../src/_includes/layouts/base.njk', import.meta.url), 'utf8');
const script = readFileSync(new URL('../src/assets/main.js', import.meta.url), 'utf8');
const englishHome = readFileSync(new URL('../src/content/en/index.njk', import.meta.url), 'utf8');
const frenchHome = readFileSync(new URL('../src/content/fr/index.njk', import.meta.url), 'utf8');

test('home-page restriction banner is placed between navigation and main content', () => {
	assert.ok(
		base.indexOf('restricted-domains-banner') > base.indexOf('include "partials/header.njk"'),
		'banner follows navigation',
	);
	assert.ok(
		base.indexOf('restricted-domains-banner') < base.indexOf('{%- block main %}'),
		'banner precedes page content',
	);
	assert.match(base, /pagePath == '\/'/);
	assert.match(base, /restricted-domains-banner-slot/);
	assert.match(englishHome, /<h1[^>]*>Anticipate frost<\/h1>/);
	assert.match(frenchHome, /<h1[^>]*>Anticipez les gelées<\/h1>/);
});

test('restriction status is fetched live and localized without trusting HTML', () => {
	assert.match(script, /new URL\('\/api\/restricted-email-domains', supportUrl\)/);
	assert.match(script, /document\.documentElement\.lang/);
	assert.match(script, /textContent = language === 'fr'/);
	assert.match(script, /element\.textContent = domain/);
});
