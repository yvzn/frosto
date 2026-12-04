import 'bootstrap/dist/css/bootstrap.min.css';
import './main.css';
import './restricted-domains-banner.js';
import { warmUp } from './warm-up.js';
import { recordDuration } from './form-duration.js';

var signupForm = document.querySelector('form');
var formStatus = 'IDLE';

if (import.meta.env.MODE === "development") {
	signupForm.action = import.meta.env.VITE_SIGNUP_URL;
}

recordDuration(signupForm);
signupForm.addEventListener('submit', showLoadingText);

function showLoadingText(event) {
	if (formStatus == 'IDLE') {
		var button = signupForm.querySelector('button[type="submit"]');
		button.innerHTML = '<span class="spinner-border spinner-border-sm fs-6" role="status" aria-hidden="true"></span> Veuillez patienter...';
		formStatus = 'PENDING';

		updateLoadingText.timeoutId = setTimeout(updateLoadingText, 10_000);

		// trick to allow setTimeout during form submission
		event.preventDefault();
		signupForm.submit();
	} else {
		event.preventDefault();
	}
}

function updateLoadingText() {
	var button = signupForm.querySelector('button[type="submit"]');
	button.innerHTML = '<span class="spinner-border spinner-border-sm fs-6" role="status" aria-hidden="true"></span> Cela prend plus de temps que prévu...';

	showFailureText.timeoutId = setTimeout(showFailureText, 50_000);
}

function showFailureText() {
	var button = signupForm.querySelector('button[type="submit"]');

	var failureMessage = document.createElement('div');
	failureMessage.className = 'alert alert-danger mt-3';
	failureMessage.role = 'alert';
	failureMessage.innerText = "Un problème est survenu lors de l'inscription.";

	button.insertAdjacentElement('beforebegin', failureMessage);

	button.innerHTML = 'Réessayer en actualisant la page';
	button.addEventListener('click', function (event) {
		event.preventDefault();
		location.reload();
	});
}

addEventListener('beforeunload', clearLoadingTimeouts);

function clearLoadingTimeouts() {
	if (updateLoadingText.timeoutId) {
		clearTimeout(updateLoadingText.timeoutId);
	}
	if (showFailureText.timeoutId) {
		clearTimeout(showFailureText.timeoutId);
	}
}

warmUp(import.meta.env.VITE_HEALTHCHECK_URL, signupForm);
