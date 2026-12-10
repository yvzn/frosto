package net.frostalerts.app.data

import java.util.Locale
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class ValidationTest {

    @Test
    fun `normalizeEmail trims and lowercases`() {
        assertEquals("jane@example.com", normalizeEmail("  Jane@Example.COM "))
    }

    @Test
    fun `isPlausibleEmail accepts common addresses`() {
        assertTrue(isPlausibleEmail("jane@example.com"))
        assertTrue(isPlausibleEmail(" Jane.Doe+frost@sub.example.fr "))
    }

    @Test
    fun `isPlausibleEmail rejects malformed addresses`() {
        assertFalse(isPlausibleEmail(""))
        assertFalse(isPlausibleEmail("jane"))
        assertFalse(isPlausibleEmail("jane@example"))
        assertFalse(isPlausibleEmail("ja ne@example.com"))
        assertFalse(isPlausibleEmail("jane@@example.com"))
        assertFalse(isPlausibleEmail("a".repeat(250) + "@example.com"))
    }

    @Test
    fun `isWellFormedCode needs exactly six digits`() {
        assertTrue(isWellFormedCode("012345"))
        assertFalse(isWellFormedCode("12345"))
        assertFalse(isWellFormedCode("1234567"))
        assertFalse(isWellFormedCode("12a456"))
    }

    @Test
    fun `sanitizeCode keeps at most six digits`() {
        assertEquals("123456", sanitizeCode("123 456"))
        assertEquals("123456", sanitizeCode("Code: 1234567"))
        assertEquals("", sanitizeCode("abc"))
    }

    @Test
    fun `numpadDigit maps keypad keys and ignores others`() {
        assertEquals('0', numpadDigit(android.view.KeyEvent.KEYCODE_NUMPAD_0))
        assertEquals('7', numpadDigit(android.view.KeyEvent.KEYCODE_NUMPAD_7))
        assertEquals('9', numpadDigit(android.view.KeyEvent.KEYCODE_NUMPAD_9))
        assertEquals(null, numpadDigit(android.view.KeyEvent.KEYCODE_7))
        assertEquals(null, numpadDigit(android.view.KeyEvent.KEYCODE_NUMPAD_ENTER))
    }

    @Test
    fun `langOf maps French locales to fr and everything else to en`() {
        assertEquals("fr", langOf(Locale.FRANCE))
        assertEquals("fr", langOf(Locale.CANADA_FRENCH))
        assertEquals("en", langOf(Locale.US))
        assertEquals("en", langOf(Locale.GERMANY))
        assertEquals("en", langOf(null))
    }
}
