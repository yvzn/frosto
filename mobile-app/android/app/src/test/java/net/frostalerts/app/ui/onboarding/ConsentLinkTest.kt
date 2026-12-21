package net.frostalerts.app.ui.onboarding

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class ConsentLinkTest {
    @Test
    fun `the link covers its words in the sentence`() {
        val text = "I accept the terms of use."
        val range = linkRange(text, "terms of use")!!
        assertEquals("terms of use", text.substring(range.first, range.last + 1))
    }

    @Test
    fun `the French sentence with its apostrophes`() {
        val text = "J'accepte la charte d'utilisation."
        val range = linkRange(text, "charte d'utilisation")!!
        assertEquals("charte d'utilisation", text.substring(range.first, range.last + 1))
    }

    @Test
    fun `the last match when the words come twice`() {
        val text = "Terms: I accept the terms."
        assertEquals(20..24, linkRange(text, "terms"))
    }

    @Test
    fun `no link when a translation left the words out`() {
        assertNull(linkRange("I accept.", "terms of use"))
        assertNull(linkRange("I accept.", ""))
    }
}
