import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import test from 'node:test'

const expectedSites = {
	fr: 'https://www.alertegelee.fr/',
	en: 'https://www.frostalert.net/',
}

for (const [site, url] of Object.entries(expectedSites)) {
	test(`${site} Lighthouse configuration audits all categories`, async () => {
		const config = JSON.parse(await readFile(new URL(`../lighthouserc.${site}.json`, import.meta.url)))
		const { collect, assert: assertions, upload } = config.ci

		assert.equal(collect.url, url)
		assert.equal(collect.numberOfRuns, 3)
		assert.deepEqual(collect.settings.onlyCategories, [
			'performance',
			'accessibility',
			'best-practices',
			'seo',
		])
		assert.match(collect.settings.chromeFlags, /(?:^|\s)--no-sandbox(?:\s|$)/)
		assert.equal(assertions.aggregationMethod, 'median')
		assert.deepEqual(
			Object.keys(assertions.assertions).sort(),
			[
				'categories:accessibility',
				'categories:best-practices',
				'categories:performance',
				'categories:seo',
			],
		)
		assert.ok(Object.values(assertions.assertions).every(([level]) => level === 'warn'))
		assert.deepEqual(upload, {
			target: 'filesystem',
			outputDir: '.lighthouseci',
		})
	})
}
