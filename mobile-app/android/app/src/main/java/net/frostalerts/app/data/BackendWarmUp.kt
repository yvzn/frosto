package net.frostalerts.app.data

import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch

/**
 * Starts mobile-api early: it stops when idle, and the first call then waits for it to start.
 * Best effort: a failure is ignored, the next real call reports the error.
 *
 * @param ping calls the health check, returns false when it fails
 * @param now monotonic clock, in milliseconds
 */
class BackendWarmUp(
    private val scope: CoroutineScope,
    private val ping: suspend () -> Boolean,
    private val now: () -> Long,
) {
    @Volatile
    private var lastPing: Long? = null

    /** Does nothing when a ping is running or has succeeded within [MIN_INTERVAL_MS]. */
    fun wakeUp() {
        val time = now()
        if (lastPing?.let { time - it < MIN_INTERVAL_MS } == true) return
        lastPing = time
        scope.launch {
            if (!ping()) lastPing = null
        }
    }

    companion object {
        const val MIN_INTERVAL_MS = 60_000L
    }
}
