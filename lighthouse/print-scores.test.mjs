import assert from 'node:assert/strict'
import test from 'node:test'
import { formatScores } from './print-scores.mjs'

const run = (isRepresentativeRun, performance) => ({
	url: 'https://www.alertegelee.fr/',
	isRepresentativeRun,
	summary: { performance, accessibility: 1, 'best-practices': 0.96, seo: 1 },
})

test('prints the median run scores as percentages', () => {
	const { text, markdown } = formatScores([run(false, 0.73), run(true, 0.89), run(false, 0.9)])

	assert.equal(text, [
		'https://www.alertegelee.fr/',
		'performance      89',
		'accessibility    100',
		'best-practices   96',
		'seo              100',
	].join('\n'))
	assert.match(markdown, /\| performance \| 89 \|/)
})

test('fails when the manifest has no runs', () => {
	assert.throws(() => formatScores([]), /no runs/)
})
