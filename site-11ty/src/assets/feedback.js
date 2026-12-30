import 'bootstrap/dist/css/bootstrap.min.css';
import './main.css';
import { recordDuration } from './form-duration.js';
import { warmUp } from './warm-up.js';

var feedbackForm = document.querySelector('#feedback-form');
if (feedbackForm) {
	recordDuration(feedbackForm);

	var parameters = new URLSearchParams(location.search);
	var sentiment = parameters.get('s');
	if (sentiment === 'positive' || sentiment === 'negative') {
		var radio = feedbackForm.querySelector('[name="sentiment"][value="' + sentiment + '"]');
		if (radio) radio.checked = true;
	}

	if (!parameters.has('p') || !parameters.has('r')) {
		feedbackForm.elements.namedItem('source').value = parameters.get('src') === 'android' ? 'android-app' : 'home';
	}
	else {
		feedbackForm.elements.namedItem('source').value = 'alert-email';
		feedbackForm.elements.namedItem('locationPartitionKey').value = parameters.get('p') || '';
		feedbackForm.elements.namedItem('locationRowKey').value = parameters.get('r') || '';
	}

	// The server rejects an email without consent, and consent without an email.
	var email = feedbackForm.elements.namedItem('email');
	var consent = feedbackForm.elements.namedItem('consent');
	var pairEmailAndConsent = function () {
		consent.required = email.value !== '';
		email.required = consent.checked;
	};
	feedbackForm.addEventListener('input', pairEmailAndConsent);
	feedbackForm.addEventListener('change', pairEmailAndConsent);
	// The browser may restore values when the user comes back to the page.
	window.addEventListener('pageshow', pairEmailAndConsent);

	warmUp(import.meta.env.VITE_SUPPORT_URL, feedbackForm);
}
