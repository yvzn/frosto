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
				const help = banner.querySelector('[data-restricted-help]');

				title.textContent = language === 'fr'
					? 'Certaines adresses e-mail ne peuvent pas recevoir nos alertes pour le moment. '
					: 'Some email addresses can’t receive our alerts right now. ';
				description.textContent = language === 'fr'
					? 'Si la vôtre se termine par l’une des suivantes, votre inscription est conservée et les alertes reprendront dès que le problème sera réglé : '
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
				banner.hidden = false;
			}
		})
		.catch(() => {
			// The static home page remains available when the status endpoint is temporarily unavailable.
		});
}
