package net.frostalerts.app.ui.common

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import net.frostalerts.app.R
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.retryAfterMinutes

/** Scrollable, centered column that stays clear of system bars and the keyboard. */
@Composable
fun ScreenColumn(content: @Composable ColumnScope.() -> Unit) {
    Column(
        modifier = Modifier
            .fillMaxSize()
            .safeDrawingPadding()
            .imePadding()
            .verticalScroll(rememberScrollState())
            .padding(horizontal = 24.dp, vertical = 32.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(16.dp),
    ) {
        Column(
            modifier = Modifier.widthIn(max = 480.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp),
            content = content,
        )
    }
}

/** Message for errors that are not specific to a screen. */
@Composable
fun errorMessage(error: ApiError): String = when (error) {
    ApiError.Network -> stringResource(R.string.error_network)
    is ApiError.TooManyRequests -> {
        val minutes = retryAfterMinutes(error.retryAfterSeconds)
        pluralStringResource(R.plurals.error_too_many_requests, minutes, minutes)
    }
    ApiError.Outdated -> stringResource(R.string.error_outdated)
    else -> stringResource(R.string.error_generic)
}
