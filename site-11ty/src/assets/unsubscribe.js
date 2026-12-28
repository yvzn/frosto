import 'bootstrap/dist/css/bootstrap.min.css';
import './main.css';
import { warmUp } from './warm-up.js';

warmUp(import.meta.env.VITE_SUPPORT_URL, document.querySelector('form'));

var unsubscribeParams = [
	'user',
	'email',
	'locid',
	'reason',
	'origin',
];
var queryParams = new URLSearchParams(window.location.search);

for (const parameter of unsubscribeParams) {
	if (queryParams.has(parameter)) {
		var input = document.getElementById(parameter);
		if (input) {
			input.value = queryParams.get(parameter);
		}
	}
}

// Offered only to who comes from an alert link: without a city in the URL, the request already covers them all
var allCities = document.getElementById('all-cities');
if (allCities && queryParams.get('locid')) {
	allCities.hidden = false;
	document.getElementById('all').checked = queryParams.get('all') === '1';
}

(function() {
	var fixAccessibility = document.getElementsByTagName('input')[1].parentElement.style;
	fixAccessibility.position = 'absolute';
	fixAccessibility.width = '1px';
	fixAccessibility.height = '1px';
	fixAccessibility.overflow = 'hidden';
})();
