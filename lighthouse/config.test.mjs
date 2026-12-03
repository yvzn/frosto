import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import test from 'node:test'

const readConfig = async () =>
	JSON.parse(await readFile(new URL('./lighthouserc.json', import.meta.url))).ci

test('collects all four categories, three runs, without a fixed URL', async () => {
	const { collect } = await readConfig()

	assert.equal(collect.url, undefined, 'the URL is passed per site by the pipeline')
	assert.equal(collect.numberOfRuns, 3)
	assert.deepEqual(collect.settings.onlyCategories, [
		'performance',
		'accessibility',
		'best-practices',
		'seo',
	])
	assert.match(collect.settings.chromeFlags, /(?:^|\s)--no-sandbox(?:\s|$)/)
})

test('asserts median scores: performance warns, other categories fail the job', async () => {
	const { assert: assertConfig } = await readConfig()

	assert.equal(assertConfig.aggregationMethod, 'median')
	assert.deepEqual(assertConfig.assertions, {
		'categories:performance': ['warn', { minScore: 0.9 }],
		'categories:accessibility': ['error', { minScore: 0.9 }],
		'categories:best-practices': ['error', { minScore: 0.9 }],
		'categories:seo': ['error', { minScore: 0.9 }],
	})
})

test('writes reports to the folder the pipeline publishes', async () => {
	const { upload } = await readConfig()
	const pipeline = await readFile(new URL('./azure-pipelines.yml', import.meta.url), 'utf8')

	assert.deepEqual(upload, { target: 'filesystem', outputDir: 'lhci_reports' })
	assert.match(pipeline, /targetPath: 'lighthouse\/lhci_reports'/)
})

test('pipeline audits both production sites', async () => {
	const pipeline = await readFile(new URL('./azure-pipelines.yml', import.meta.url), 'utf8')

	assert.match(pipeline, /url: 'https:\/\/www\.alertegelee\.fr\/'/)
	assert.match(pipeline, /url: 'https:\/\/www\.frostalert\.net\/'/)
})
