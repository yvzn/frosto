package net.frostalerts.app.data

import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import org.junit.Assert.assertEquals
import org.junit.Test

class BackendWarmUpTest {
    private var pings = 0
    private var succeeds = true
    private var time = 0L

    private val warmUp = BackendWarmUp(
        scope = CoroutineScope(Dispatchers.Unconfined),
        ping = { pings++; succeeds },
        now = { time },
    )

    @Test
    fun `pings again only after the interval`() {
        warmUp.wakeUp()
        time = BackendWarmUp.MIN_INTERVAL_MS - 1
        warmUp.wakeUp()
        assertEquals(1, pings)

        time = BackendWarmUp.MIN_INTERVAL_MS
        warmUp.wakeUp()
        assertEquals(2, pings)
    }

    @Test
    fun `pings again at once after a failure`() {
        succeeds = false
        warmUp.wakeUp()
        warmUp.wakeUp()
        assertEquals(2, pings)
    }
}
