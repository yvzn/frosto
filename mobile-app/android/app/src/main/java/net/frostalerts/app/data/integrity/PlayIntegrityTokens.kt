package net.frostalerts.app.data.integrity

import android.content.Context
import com.google.android.gms.tasks.Task
import com.google.android.gms.tasks.Tasks
import com.google.android.play.core.integrity.IntegrityManagerFactory
import com.google.android.play.core.integrity.StandardIntegrityException
import com.google.android.play.core.integrity.StandardIntegrityManager.PrepareIntegrityTokenRequest
import com.google.android.play.core.integrity.StandardIntegrityManager.StandardIntegrityTokenProvider
import com.google.android.play.core.integrity.StandardIntegrityManager.StandardIntegrityTokenRequest
import com.google.android.play.core.integrity.model.StandardIntegrityErrorCode
import java.io.IOException
import java.io.InterruptedIOException
import java.util.concurrent.ExecutionException
import java.util.concurrent.TimeUnit
import java.util.concurrent.TimeoutException

/** Play Integrity tokens for the calls mobile-api checks (spec 4.5). */
fun interface IntegrityTokenSource {
    /**
     * Blocks until the token is ready: never call it from the main thread.
     * Null when no token can be had on this phone (Google Play missing or out of date): the call goes on without it.
     *
     * @throws IOException when trying again later may work (no network, Google busy, timeout): the call fails as a
     * network error, not as a `403` that would tell the user to update Google Play
     */
    fun token(requestHash: String): String?
}

/**
 * Standard requests of the Play Integrity API. The token provider takes a few seconds to prepare, so [prepare] starts
 * it early (at launch); each token then takes a fraction of a second. Release builds only: Play does not know the
 * debug package, and the local mobile-api does not check tokens by default.
 */
class PlayIntegrityTokens(context: Context, private val cloudProjectNumber: Long) : IntegrityTokenSource {
    private val manager = IntegrityManagerFactory.createStandard(context.applicationContext)
    private val lock = Any()
    private var provider: Task<StandardIntegrityTokenProvider>? = null

    /** Starts preparing the provider, without waiting for it. From any thread. */
    fun prepare() {
        providerTask()
    }

    override fun token(requestHash: String): String? =
        try {
            request(providerTask(), requestHash)
        } catch (e: Exception) {
            // The provider expires after a while: prepare a new one, once
            if (e.errorCode() == StandardIntegrityErrorCode.INTEGRITY_TOKEN_PROVIDER_INVALID) {
                try {
                    request(providerTask(renew = true), requestHash)
                } catch (retry: Exception) {
                    failure(retry)
                }
            } else {
                failure(e)
            }
        }

    /** Throws for failures that may go away by trying again later, returns null for the others. */
    private fun failure(e: Exception): String? {
        if (e is InterruptedException) {
            Thread.currentThread().interrupt()
            throw InterruptedIOException("Play Integrity token request interrupted")
        }
        if (e is TimeoutException || e.errorCode() in TRANSIENT_ERRORS) {
            throw IOException("Play Integrity token not available for now", e)
        }
        return null
    }

    /** The provider being prepared or ready. A failed one is prepared again. */
    private fun providerTask(renew: Boolean = false): Task<StandardIntegrityTokenProvider> = synchronized(lock) {
        val current = provider
        if (!renew && current != null && !(current.isComplete && !current.isSuccessful)) {
            return current
        }
        manager.prepareIntegrityToken(
            PrepareIntegrityTokenRequest.builder().setCloudProjectNumber(cloudProjectNumber).build()
        ).also { provider = it }
    }

    private fun request(providerTask: Task<StandardIntegrityTokenProvider>, requestHash: String): String {
        val provider = Tasks.await(providerTask, PREPARE_TIMEOUT_SECONDS, TimeUnit.SECONDS)
        val token = provider.request(StandardIntegrityTokenRequest.builder().setRequestHash(requestHash).build())
        return Tasks.await(token, REQUEST_TIMEOUT_SECONDS, TimeUnit.SECONDS).token()
    }

    private fun Exception.errorCode(): Int? =
        ((this as? ExecutionException)?.cause as? StandardIntegrityException ?: this as? StandardIntegrityException)?.errorCode

    private companion object {
        const val PREPARE_TIMEOUT_SECONDS = 15L
        const val REQUEST_TIMEOUT_SECONDS = 10L

        /** Errors Google documents as worth retrying. The others (Play missing or too old...) will not go away. */
        val TRANSIENT_ERRORS = setOf(
            StandardIntegrityErrorCode.NETWORK_ERROR,
            StandardIntegrityErrorCode.TOO_MANY_REQUESTS,
            StandardIntegrityErrorCode.GOOGLE_SERVER_UNAVAILABLE,
            StandardIntegrityErrorCode.CLIENT_TRANSIENT_ERROR,
            StandardIntegrityErrorCode.INTERNAL_ERROR,
        )
    }
}
