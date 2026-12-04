// Restricted-domains banner (src/_includes/partials/restricted-domains-banner.njk): fetched from the support API
// and revealed only when some email domains can't receive alerts. Imported by the pages that render the partial.

const banner = document.querySelector('#restricted-domains-banner');
const supportUrl = import.meta.env.VITE_SUPPORT_URL;

const MAX_ATTEMPTS = 3;
const ATTEMPT_TIMEOUT_MS = 10_000;
const RETRY_DELAY_MS = 2_000;

// The support API is an Azure Function that may need a few seconds to boot from a cold start:
// allow each attempt a generous timeout and retry (with a delay) before giving up.
async function fetchRestrictedDomains(endpoint) {
	for (let attempt = 1; attempt <= MAX_ATTEMPTS; attempt++) {
		// AbortController + setTimeout rather than AbortSignal.timeout(), which needs iOS 16 / Safari 16.
		const controller = new AbortController();
		const timer = setTimeout(() => controller.abort(), ATTEMPT_TIMEOUT_MS);
		try {
			const response = await fetch(endpoint, {
				headers: { Accept: 'application/json' },
				signal: controller.signal,
			});
			if (response.ok) return await response.json();
		} catch {
			// Network error or timeout: try again below.
		} finally {
			clearTimeout(timer);
		}

		if (attempt < MAX_ATTEMPTS) {
			await new Promise(resolve => setTimeout(resolve, RETRY_DELAY_MS));
		}
	}

	return null;
}

// The banner is overlaid at the bottom of the viewport (see main.css). Pad the end of the page by its height,
// so the footer can still be scrolled into view: padding added at the very end moves no visible content.
function showBanner() {
	const reserveSpace = () => {
		document.body.style.paddingBottom = banner.hidden ? '' : `${banner.offsetHeight}px`;
	};
	const observer = new ResizeObserver(reserveSpace);

	banner.querySelector('[data-restricted-close]').addEventListener('click', () => {
		banner.hidden = true;
		observer.disconnect();
		reserveSpace();
	});

	banner.hidden = false;
	reserveSpace();
	// Keep the padding in step with the banner height (viewport rotation, text zoom).
	observer.observe(banner);
}

if (banner && supportUrl) {
	const endpoint = new URL('/api/restricted-email-domains', supportUrl);
	endpoint.searchParams.set('_', Date.now());
	fetchRestrictedDomains(endpoint)
		.then(data => {
			const domains = Array.isArray(data?.domains)
				? data.domains.filter(domain => typeof domain === 'string' && domain.length > 0)
				: [];

			if (domains.length > 0) {
				const language = document.documentElement.lang;
				const title = banner.querySelector('[data-restricted-title]');
				const description = banner.querySelector('[data-restricted-description]');
				const domainList = banner.querySelector('[data-restricted-domains]');
				const help = banner.querySelector('[data-restricted-help]');

				title.textContent = language === 'fr'
					? 'Certaines adresses e-mail ne peuvent pas recevoir nos alertes pour le moment. '
					: 'Some email addresses can’t receive our alerts right now. ';
				description.textContent = language === 'fr'
					? 'Si la vôtre se trouve dans la liste suivante, votre inscription est conservée et les alertes reprendront dès que le problème sera réglé : '
					: 'If yours ends with one of the following, you stay subscribed and alerts will resume as soon as it’s fixed: ';
				help.textContent = language === 'fr'
					? 'Comment nous aider à régler le problème'
					: 'How you can help fix this';
				domains.forEach((domain, index) => {
					if (index > 0) domainList.append(', ');
					const element = document.createElement('strong');
					element.className = 'restricted-domain';
					element.textContent = `@${domain}`;
					domainList.append(element);
				});
				showBanner();
			}
		})
		.catch(() => {
			// The static page remains available when the status endpoint is temporarily unavailable.
		});
}
