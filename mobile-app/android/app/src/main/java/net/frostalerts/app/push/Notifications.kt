package net.frostalerts.app.push

import android.Manifest
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.core.app.NotificationChannelCompat
import androidx.core.app.NotificationCompat
import androidx.core.app.NotificationManagerCompat
import androidx.core.content.ContextCompat
import net.frostalerts.app.MainActivity
import net.frostalerts.app.R

/**
 * Key of the location in the data of a push, and in the intent that opens the app: when the app is in the
 * background, Firebase shows the notification itself and copies the data of the push to the intent.
 */
const val EXTRA_LOCATION_ID = "locationId"

/** Set to `"true"` by admin when a signup is validated (`PushData.Activated`): opening it shows the locations list. */
const val EXTRA_ACTIVATED = "activated"

/** What the user opened from a notification, until it is on screen. */
sealed interface NotificationTarget {
    data class Location(val id: String) : NotificationTarget

    data object Locations : NotificationTarget

    companion object {
        fun of(locationId: String?, activated: String?): NotificationTarget? = when {
            locationId != null -> Location(locationId)
            activated == "true" -> Locations
            else -> null
        }
    }
}

/** Whether this phone shows the frost alerts, and if not, what the user turned off. */
enum class FrostAlertsState {
    Enabled,

    /** All the notifications of the app: permission refused, or blocked in the system settings. */
    AppBlocked,

    /** Only the "Frost alerts" channel. */
    ChannelOff,
}

/**
 * The Home banner stays hidden once dismissed, until what the user turned off changes:
 * they may have turned the alerts off on purpose, but must not miss it when something else goes off.
 *
 * @param dismissedFor the state the banner was dismissed in, if any
 */
fun showNotificationsBanner(current: FrostAlertsState, dismissedFor: FrostAlertsState?): Boolean =
    current != FrostAlertsState.Enabled && current != dismissedFor

/** Channels and display of the notifications (spec 6.3). */
object Notifications {
    /** Same id as in batch (`PushChannels`) and in the manifest. Never change the ids: users configure each channel. */
    const val CHANNEL_FROST_ALERTS = "frost_alerts"

    /** Same id as in admin (`PushChannels`): activation of a signup. */
    const val CHANNEL_ACCOUNT = "account"

    /** At each start: also updates the names when the language has changed. */
    fun createChannels(context: Context) {
        NotificationManagerCompat.from(context).createNotificationChannelsCompat(
            listOf(
                channel(context, CHANNEL_FROST_ALERTS, NotificationManagerCompat.IMPORTANCE_HIGH, R.string.channel_frost_alerts),
                channel(context, CHANNEL_ACCOUNT, NotificationManagerCompat.IMPORTANCE_DEFAULT, R.string.channel_account),
            ),
        )
    }

    private fun channel(context: Context, id: String, importance: Int, name: Int) =
        NotificationChannelCompat.Builder(id, importance).setName(context.getString(name)).build()

    /** False when the user blocked the app or only the frost alerts. */
    fun areFrostAlertsEnabled(context: Context): Boolean = frostAlertsState(context) == FrostAlertsState.Enabled

    fun frostAlertsState(context: Context): FrostAlertsState {
        val manager = NotificationManagerCompat.from(context)
        return when {
            !manager.areNotificationsEnabled() -> FrostAlertsState.AppBlocked
            manager.getNotificationChannelCompat(CHANNEL_FROST_ALERTS)?.importance == NotificationManagerCompat.IMPORTANCE_NONE ->
                FrostAlertsState.ChannelOff
            else -> FrostAlertsState.Enabled
        }
    }

    /** Before Android 13, notifications are allowed by default. */
    fun hasPermission(context: Context): Boolean =
        Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU ||
            ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) == PackageManager.PERMISSION_GRANTED

    /** For a push received while the app is open: Firebase only shows the others. */
    fun show(context: Context, channelId: String, title: String?, body: String?, locationId: String?, activated: Boolean = false) {
        if (!NotificationManagerCompat.from(context).areNotificationsEnabled()) return

        val open = Intent(context, MainActivity::class.java)
            .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP)
            .putExtra(EXTRA_LOCATION_ID, locationId)
        if (activated) open.putExtra(EXTRA_ACTIVATED, "true")
        // Same tag as the push (batch: the location, admin: "activated"): a notification replaces the previous one
        val tag = locationId ?: if (activated) EXTRA_ACTIVATED else null
        val notification = NotificationCompat.Builder(context, channelId)
            .setSmallIcon(R.drawable.ic_snowflake)
            .setColor(ContextCompat.getColor(context, R.color.brand_blue))
            .setContentTitle(title)
            .setContentText(body)
            .setStyle(NotificationCompat.BigTextStyle().bigText(body))
            .setPriority(NotificationCompat.PRIORITY_HIGH)
            .setAutoCancel(true)
            .setContentIntent(
                PendingIntent.getActivity(
                    context,
                    // One per location: extras alone do not make pending intents different
                    tag.hashCode(),
                    open,
                    PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE,
                ),
            )
            .build()

        try {
            // Same tag and id as Firebase uses
            NotificationManagerCompat.from(context).notify(tag, 0, notification)
        } catch (_: SecurityException) {
            // Permission removed meanwhile
        }
    }

    /** Removes the notifications already shown: they belong to the user who is signed out. */
    fun cancelAll(context: Context) {
        NotificationManagerCompat.from(context).cancelAll()
    }

    /** System settings of the notifications of the app. */
    fun settingsIntent(context: Context): Intent =
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE, context.packageName)
        } else {
            Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", context.packageName, null))
        }
}
