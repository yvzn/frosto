package net.frostalerts.app.push

import android.content.Context
import com.google.android.gms.tasks.Task
import com.google.firebase.FirebaseApp
import com.google.firebase.installations.FirebaseInstallations
import com.google.firebase.messaging.FirebaseMessaging
import kotlin.coroutines.resume
import kotlinx.coroutines.suspendCancellableCoroutine

/**
 * Registration of this phone at Firebase. Pushes are sent to its Firebase installation id, which replaces
 * the former FCM registration token. Never log it.
 */
class PushInstallation(private val context: Context) {
    @Volatile
    private var lastId: String? = null

    /** False when the app was built without `google-services.json`: it then works without push. */
    fun isAvailable(): Boolean = FirebaseApp.getApps(context).isNotEmpty()

    /** Registers if needed. Null when Firebase cannot be reached, or without Google Play services. */
    suspend fun register(): String? {
        if (!isAvailable()) return null
        val id = FirebaseInstallations.getInstance().id.await().getOrNull() ?: return null
        lastId = id
        return id.takeIf { FirebaseMessaging.getInstance().register().await().isSuccess }
    }

    /** False when [id] comes from our own call to [register]: there is then nothing more to do. */
    fun isNew(id: String): Boolean = id != lastId

    /** The phone stops receiving pushes, and the next user gets another id. */
    suspend fun unregister() {
        if (!isAvailable()) return
        FirebaseMessaging.getInstance().unregister().await()
        FirebaseInstallations.getInstance().delete().await()
        lastId = null
    }
}

private suspend fun <T> Task<T>.await(): Result<T> = suspendCancellableCoroutine { continuation ->
    addOnCompleteListener { task -> continuation.resume(runCatching { task.getResult(Exception::class.java) }) }
}
