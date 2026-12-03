// Prints the median run's category scores from lhci_reports/manifest.json.
// In Azure Pipelines (TF_BUILD set), also attaches them as a markdown summary to the run.
import { readFile, writeFile } from 'node:fs/promises'
import { resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

export function formatScores(manifest) {
	const run = manifest.find(entry => entry.isRepresentativeRun) ?? manifest[0]
	if (!run) throw new Error('lhci_reports/manifest.json has no runs')

	const rows = Object.entries(run.summary).map(([category, score]) => [category, Math.round(score * 100)])
	const text = [run.url, ...rows.map(([category, score]) => `${category.padEnd(16)} ${score}`)].join('\n')
	const markdown = [
		`### Lighthouse ${run.url}`,
		'',
		'| Category | Score |',
		'|---|---|',
		...rows.map(([category, score]) => `| ${category} | ${score} |`),
		'',
	].join('\n')

	return { text, markdown }
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
	const manifest = JSON.parse(await readFile(new URL('./lhci_reports/manifest.json', import.meta.url)))
	const { text, markdown } = formatScores(manifest)
	console.log(text)

	if (process.env.TF_BUILD) {
		const summaryPath = resolve('lhci_reports', 'scores.md')
		await writeFile(summaryPath, markdown)
		console.log(`##vso[task.uploadsummary]${summaryPath}`)
	}
}
