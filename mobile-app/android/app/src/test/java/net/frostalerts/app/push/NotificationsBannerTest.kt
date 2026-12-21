package net.frostalerts.app.push

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class NotificationsBannerTest {
    @Test
    fun `hidden while the frost alerts are on`() {
        assertFalse(showNotificationsBanner(FrostAlertsState.Enabled, dismissedFor = null))
        assertFalse(showNotificationsBanner(FrostAlertsState.Enabled, dismissedFor = FrostAlertsState.AppBlocked))
    }

    @Test
    fun `shown when the alerts are off and the banner was never dismissed`() {
        assertTrue(showNotificationsBanner(FrostAlertsState.AppBlocked, dismissedFor = null))
        assertTrue(showNotificationsBanner(FrostAlertsState.ChannelOff, dismissedFor = null))
    }

    @Test
    fun `stays dismissed while the same thing is off`() {
        assertFalse(showNotificationsBanner(FrostAlertsState.AppBlocked, dismissedFor = FrostAlertsState.AppBlocked))
        assertFalse(showNotificationsBanner(FrostAlertsState.ChannelOff, dismissedFor = FrostAlertsState.ChannelOff))
    }

    @Test
    fun `comes back when something else is turned off`() {
        assertTrue(showNotificationsBanner(FrostAlertsState.AppBlocked, dismissedFor = FrostAlertsState.ChannelOff))
        assertTrue(showNotificationsBanner(FrostAlertsState.ChannelOff, dismissedFor = FrostAlertsState.AppBlocked))
    }
}
