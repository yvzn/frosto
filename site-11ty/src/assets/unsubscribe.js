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
// The fragment is not sent to the web server. The query string is still read, for links that carry it
var queryParams = new URLSearchParams(window.location.search);
for (const [name, value] of new URLSearchParams(window.location.hash.slice(1))) {
	queryParams.set(name, value);
}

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

// The form holds the values now: keep the address out of the address bar and the history
if (queryParams.has('email') || queryParams.has('user')) {
	window.history.replaceState(null, '', window.location.pathname);
}

(function() {
	var fixAccessibility = document.getElementsByTagName('input')[1].parentElement.style;
	fixAccessibility.position = 'absolute';
	fixAccessibility.width = '1px';
	fixAccessibility.height = '1px';
	fixAccessibility.overflow = 'hidden';
})();
