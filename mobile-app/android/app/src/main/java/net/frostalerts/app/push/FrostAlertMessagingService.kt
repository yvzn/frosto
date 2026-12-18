package net.frostalerts.app.push

import com.google.firebase.messaging.FirebaseMessagingService
import com.google.firebase.messaging.RemoteMessage
import net.frostalerts.app.FrostAlertApplication

class FrostAlertMessagingService : FirebaseMessagingService() {
    /** Firebase can change the id by itself: tell the server. */
    override fun onRegistered(installationId: String) {
        val container = (application as FrostAlertApplication).container
        if (container.pushInstallation.isNew(installationId)) container.pushRegistration.enqueue()
    }

    /** Only called when the app is in the foreground: the pushes of batch and admin have a notification part. */
    override fun onMessageReceived(message: RemoteMessage) {
        val notification = message.notification ?: return
        Notifications.show(
            context = this,
            channelId = notification.channelId ?: Notifications.CHANNEL_FROST_ALERTS,
            title = notification.title,
            body = notification.body,
            locationId = message.data[EXTRA_LOCATION_ID],
            activated = message.data[EXTRA_ACTIVATED] == "true",
        )
    }
}
