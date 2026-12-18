package net.frostalerts.app.push

import android.content.Context
import androidx.work.BackoffPolicy
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import java.util.concurrent.TimeUnit
import net.frostalerts.app.FrostAlertApplication
import net.frostalerts.app.data.DeviceRepository

/**
 * Keeps the Firebase installation id and the language of this phone up to date on the server (`PUT /me/device`).
 * With WorkManager: retried until there is a connection, even when the app is closed.
 */
class PushRegistration(private val context: Context) {
    private val network = Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build()

    fun enqueue() {
        WorkManager.getInstance(context).enqueueUniqueWork(
            NOW,
            // The last one has the latest id and language
            ExistingWorkPolicy.REPLACE,
            OneTimeWorkRequestBuilder<PushRegistrationWorker>()
                .setConstraints(network)
                .setBackoffCriteria(BackoffPolicy.EXPONENTIAL, 1, TimeUnit.MINUTES)
                .build(),
        )
    }

    /** batch ignores the phones it has no news of for 60 days (spec 5.4). */
    fun schedulePeriodicRefresh() {
        WorkManager.getInstance(context).enqueueUniquePeriodicWork(
            PERIODIC,
            ExistingPeriodicWorkPolicy.KEEP,
            PeriodicWorkRequestBuilder<PushRegistrationWorker>(30, TimeUnit.DAYS)
                .setConstraints(network)
                .setBackoffCriteria(BackoffPolicy.EXPONENTIAL, 1, TimeUnit.MINUTES)
                .build(),
        )
    }

    fun cancel() {
        WorkManager.getInstance(context).run {
            cancelUniqueWork(NOW)
            cancelUniqueWork(PERIODIC)
        }
    }

    private companion object {
        const val NOW = "push-registration"
        const val PERIODIC = "push-registration-periodic"
    }
}

class PushRegistrationWorker(context: Context, parameters: WorkerParameters) : CoroutineWorker(context, parameters) {
    override suspend fun doWork(): Result =
        when ((applicationContext as FrostAlertApplication).container.device.register()) {
            DeviceRepository.Outcome.Done -> Result.success()
            DeviceRepository.Outcome.Retry -> if (runAttemptCount < MAX_ATTEMPTS) Result.retry() else Result.failure()
        }

    private companion object {
        /** After that, the next launch of the app or the periodic refresh tries again. */
        const val MAX_ATTEMPTS = 10
    }
}
