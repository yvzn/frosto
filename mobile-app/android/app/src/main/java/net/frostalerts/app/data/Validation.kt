package net.frostalerts.app.data

import java.util.Locale

/** Same normalization as mobile-api, batch and admin: trimmed, lowercased (spec 4.3). */
fun normalizeEmail(value: String): String = value.trim().lowercase(Locale.ROOT)

private val emailPattern = Regex("^[^\\s@]+@[^\\s@]+\\.[^\\s@]+$")

/** Light check before calling the server, which does the real validation. */
fun isPlausibleEmail(value: String): Boolean {
    val email = normalizeEmail(value)
    return email.length <= 254 && emailPattern.matches(email)
}

fun isWellFormedCode(value: String): Boolean = value.length == 6 && value.all { it in '0'..'9' }

/** Keeps the digits typed or pasted in the code field, at most 6. */
fun sanitizeCode(value: String): String = value.filter { it in '0'..'9' }.take(6)

/**
 * Digit of a numeric keypad key, whatever the NumLock state. Hardware keyboards (and the emulator
 * forwarding a PC keypad) send keypad keys without NumLock, which text fields then ignore.
 */
fun numpadDigit(keyCode: Int): Char? =
    if (keyCode in android.view.KeyEvent.KEYCODE_NUMPAD_0..android.view.KeyEvent.KEYCODE_NUMPAD_9) {
        '0' + (keyCode - android.view.KeyEvent.KEYCODE_NUMPAD_0)
    } else {
        null
    }

/**
 * Language sent to mobile-api (spec 4.1, 6.5). The server treats anything but "en" as "fr",
 * so only French locales map to "fr".
 */
fun langOf(locale: Locale?): String = if (locale?.language == "fr") "fr" else "en"
