export default {
	lang: 'fr',
	name: 'Alerte gelées',
	domain: 'https://www.alertegelee.fr',
	// The other site: hreflang links and the language switch in the header.
	alternateLang: 'en',
	alternateDomain: 'https://www.frostalert.net',
	alternateLabel: 'English version',
	shareDescription: 'Recevez gratuitement une alerte lorsque la météo prévoit des températures négatives dans votre ville.',
	// hreflang="x-default" (home page only) points to the English site, on both sites.
	xDefaultDomain: 'https://www.frostalert.net',
	// Consent checkbox of the forms (src/_includes/partials/consent.njk).
	consentLabel: "J'accepte que mes coordonnées personnelles soient utilisées dans le cadre de ce service.",
	// Close button of the restricted-domains banner (src/_includes/partials/restricted-domains-banner.njk).
	bannerCloseLabel: 'Fermer ce message',
};
