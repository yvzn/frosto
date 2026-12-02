import 'bootstrap/dist/css/bootstrap.min.css';
import './main.css';

const banner = document.querySelector('#restricted-domains-banner');
const supportUrl = import.meta.env.VITE_SUPPORT_URL;

if (banner && supportUrl) {
	const endpoint = new URL('/api/restricted-email-domains', supportUrl);
	endpoint.searchParams.set('_', Date.now());
	fetch(endpoint, {
		headers: { Accept: 'application/json' },
		signal: AbortSignal.timeout(5_000),
	})
		.then(response => response.ok ? response.json() : null)
		.then(data => {
			const domains = Array.isArray(data?.domains)
				? data.domains.filter(domain => typeof domain === 'string' && domain.length > 0)
				: [];

			if (domains.length > 0) {
				const language = document.documentElement.lang;
				const title = banner.querySelector('[data-restricted-title]');
				const description = banner.querySelector('[data-restricted-description]');
				const domainList = banner.querySelector('[data-restricted-domains]');

				title.textContent = language === 'fr'
					? 'Alertes temporairement indisponibles pour certains domaines. '
					: 'Alerts temporarily unavailable for some email domains. ';
				description.textContent = language === 'fr'
					? 'Nous traitons actuellement ce problème de délivrabilité. Domaines concernés : '
					: 'We are addressing the delivery issue. Affected domains: ';
				domains.forEach((domain, index) => {
					if (index > 0) domainList.append(', ');
					const element = document.createElement('strong');
					element.className = 'restricted-domain';
					element.textContent = domain;
					domainList.append(element);
				});
				banner.hidden = false;
			}
		})
		.catch(() => {
			// The static home page remains available when the status endpoint is temporarily unavailable.
		});
}
