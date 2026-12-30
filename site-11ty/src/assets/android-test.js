import 'bootstrap/dist/css/bootstrap.min.css';
import './main.css';
import { recordDuration } from './form-duration.js';
import { warmUp } from './warm-up.js';

var testerForm = document.querySelector('#tester-form');
if (testerForm) {
	recordDuration(testerForm);
	warmUp(import.meta.env.VITE_SUPPORT_URL, testerForm);
}
