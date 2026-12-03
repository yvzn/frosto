# Lighthouse audits

[Lighthouse CI](https://github.com/GoogleChrome/lighthouse-ci) audits of the deployed home pages
(alertegelee.fr, frostalert.net): Performance, Accessibility, Best Practices and SEO.

Kept apart from `site-11ty/` on purpose: its dependencies never reach the sites' build, and changes here never
trigger a deployment.

## Setup

Requires Node.js 24 (same as the pipeline) and a local Chrome. From this folder:

```bash
npm install
npm test             # checks the configuration
npm run audit:fr     # audits https://www.alertegelee.fr/
npm run audit:en     # audits https://www.frostalert.net/
```

Reports are written to `lhci_reports/` (HTML and JSON per run, plus `manifest.json`), raw runs to `.lighthouseci/`.

## Thresholds

`lighthouserc.json` is shared by both sites; the URL is passed on the command line. Each category is audited three
times and the median score is compared with `0.9`:

| Category | Below 0.9 |
|---|---|
| Performance | warning (lab scores vary from run to run) |
| Accessibility | fails the job |
| Best Practices | fails the job |
| SEO | fails the job |

## Pipeline

`azure-pipelines.yml` runs on the first day of every month at 03:00 UTC (`main`) and can be triggered manually.
French and English run in independent jobs, so one site's failure does not cancel the other. Each job publishes its
`lhci_reports/` as the `lighthouse-<site>` pipeline artifact, even when assertions fail.
`print-scores.mjs` prints the median run's four scores in the job log and attaches them as a table to the run
summary (Extensions tab); `lhci` itself only prints the assertions that fail or warn.

The pipeline must be created once in Azure DevOps (New pipeline → existing YAML file →
`lighthouse/azure-pipelines.yml`); schedules only run for registered pipelines.

## Limits

Lighthouse lab data is simulated and automated accessibility checks cover only part of the WCAG requirements.
In particular, the results do not provide field data or INP, and a score of 100 does not guarantee accessibility.
