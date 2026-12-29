import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { runInNewContext } from 'node:vm';

const script = readFileSync(new URL('../src/assets/unsubscribe.js', import.meta.url), 'utf8')
	.replace(/^import .*;$/gm, '')
	.replace(/^warmUp\(.*\);$/m, '');

for (const lang of ['en', 'fr']) {
	test(`${lang} confirmation preserves the location ID from the URL`, () => {
		const template = readFileSync(new URL(`../src/content/${lang}/unsubscribe.njk`, import.meta.url), 'utf8');
		const inputs = [...template.matchAll(/<input\b[^>]*>/g)].map(([tag]) => ({
			id: /\bid="([^"]+)"/.exec(tag)?.[1],
			name: /\bname="([^"]+)"/.exec(tag)?.[1],
			value: /\bvalue="([^"]*)"/.exec(tag)?.[1] ?? '',
			parentElement: { style: {} },
		}));
		const document = {
			getElementById: id => inputs.find(input => input.id === id),
			getElementsByTagName: () => inputs,
		};

		runInNewContext(script, {
			document,
			window: { location: { search: '?email=test%40example.com&locid=location-123', hash: '' }, history: { replaceState() {} } },
			URLSearchParams,
		});

		const submitted = new URLSearchParams(inputs.filter(input => input.name).map(input => [input.name, input.value]));
		assert.equal(submitted.get('locid'), 'location-123');
		assert.equal(submitted.get('email'), 'test@example.com');
	});

	test(`${lang} confirmation reads the fragment, then clears the address bar`, () => {
		const elements = { email: {}, locid: {}, user: {} };
		const replaced = [];

		runInNewContext(script, {
			document: {
				getElementById: id => elements[id],
				getElementsByTagName: () => [{}, { parentElement: { style: {} } }],
			},
			window: {
				location: { search: '', hash: '#user=token&email=test%40example.com&locid=location-123', pathname: '/unsubscribe.html' },
				history: { replaceState: (state, title, url) => replaced.push(url) },
			},
			URLSearchParams,
		});

		assert.equal(elements.email.value, 'test@example.com');
		assert.equal(elements.locid.value, 'location-123');
		assert.equal(elements.user.value, 'token');
		assert.deepEqual(replaced, ['/unsubscribe.html']);
	});

	for (const [search, hidden, checked] of [
		['?locid=location-123', false, false],
		['?locid=location-123&all=1', false, true],
		['?email=test%40example.com', true, false],
	]) {
		test(`${lang} all cities checkbox with ${search}`, () => {
			const elements = { 'all-cities': { hidden: true }, all: { checked: false } };

			runInNewContext(script, {
				document: {
					getElementById: id => elements[id],
					getElementsByTagName: () => [{}, { parentElement: { style: {} } }],
				},
				window: { location: { search, hash: '' }, history: { replaceState() {} } },
				URLSearchParams,
			});

			assert.equal(elements['all-cities'].hidden, hidden);
			assert.equal(elements.all.checked, checked);
		});
	}
}
