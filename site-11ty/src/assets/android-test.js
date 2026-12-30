import 'bootstrap/dist/css/bootstrap.min.css';
import Tooltip from 'bootstrap/js/dist/tooltip';
import './main.css';
import { recordDuration } from './form-duration.js';
import { warmUp } from './warm-up.js';

var testerForm = document.querySelector('#tester-form');
if (testerForm) {
	recordDuration(testerForm);
	warmUp(import.meta.env.VITE_SUPPORT_URL, testerForm);
	testerForm.querySelectorAll('[data-bs-toggle="tooltip"]').forEach((trigger) => new Tooltip(trigger));
}
