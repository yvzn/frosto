package net.frostalerts.app.ui.common

import androidx.annotation.DrawableRes
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.consumeWindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedCard
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import net.frostalerts.app.R
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.retryAfterMinutes
import net.frostalerts.app.ui.theme.frostColors

/**
 * Dark band with white title and icons, like the website header. The status bar above it has
 * the same color: the activity asks for white status icons in both themes (MainActivity).
 *
 * @param titleIsHeading false when the title is the app name and the screen has its own heading
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun AppTopBar(
    title: String,
    onBack: (() -> Unit)? = null,
    titleIsHeading: Boolean = true,
    actions: @Composable RowScope.() -> Unit = {},
) {
    val colors = MaterialTheme.frostColors
    TopAppBar(
        title = {
            Text(
                text = title,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
                modifier = if (titleIsHeading) Modifier.semantics { heading() } else Modifier,
            )
        },
        navigationIcon = { if (onBack != null) BackButton(onBack) },
        actions = actions,
        colors = TopAppBarDefaults.topAppBarColors(
            containerColor = colors.topBar,
            scrolledContainerColor = colors.topBar,
            titleContentColor = colors.onTopBar,
            navigationIconContentColor = colors.onTopBar,
            actionIconContentColor = colors.onTopBar,
        ),
    )
}

/**
 * Screen with the dark top bar and a scrollable, centered column (the onboarding screens).
 *
 * @param actions the screen's main action, pinned at the bottom so it never needs a scroll, with the
 *   message about it (an error alert) right above it; the content scrolls on its own above
 * @param centered content in the middle of the space above [actions] when it is short (Welcome)
 */
@Composable
fun FramedScreen(
    title: String,
    onBack: (() -> Unit)? = null,
    titleIsHeading: Boolean = false,
    actions: (@Composable ColumnScope.() -> Unit)? = null,
    centered: Boolean = false,
    content: @Composable ColumnScope.() -> Unit,
) {
    Scaffold(topBar = { AppTopBar(title, onBack, titleIsHeading) }) { padding ->
        if (actions == null) ScreenColumn(padding, content)
        else PinnedActionsColumn(padding, actions, centered, content)
    }
}

/** Scrollable, centered column that stays clear of the bars around it and of the keyboard. */
@Composable
fun ScreenColumn(padding: PaddingValues, content: @Composable ColumnScope.() -> Unit) {
    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(padding)
            .consumeWindowInsets(padding)
            .imePadding()
            .verticalScroll(rememberScrollState())
            .padding(horizontal = 24.dp, vertical = 24.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Column(
            modifier = Modifier.widthIn(max = MAX_CONTENT_WIDTH),
            verticalArrangement = Arrangement.spacedBy(16.dp),
            content = content,
        )
    }
}

/**
 * Content that scrolls, above actions that stay at the bottom, clear of the navigation bar and
 * above the keyboard. A line separates them while some content is hidden under the actions.
 */
@Composable
private fun PinnedActionsColumn(
    padding: PaddingValues,
    actions: @Composable ColumnScope.() -> Unit,
    centered: Boolean,
    content: @Composable ColumnScope.() -> Unit,
) {
    val scroll = rememberScrollState()
    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(padding)
            .consumeWindowInsets(padding)
            .imePadding(),
    ) {
        BoxWithConstraints(
            modifier = Modifier
                .weight(1f)
                .fillMaxWidth(),
        ) {
            val minHeight = maxHeight
            Column(
                modifier = Modifier
                    .fillMaxWidth()
                    .verticalScroll(scroll)
                    .heightIn(min = minHeight)
                    .padding(start = 24.dp, end = 24.dp, top = 24.dp, bottom = 16.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = if (centered) Arrangement.Center else Arrangement.Top,
            ) {
                Column(
                    modifier = Modifier.widthIn(max = MAX_CONTENT_WIDTH),
                    verticalArrangement = Arrangement.spacedBy(16.dp),
                    content = content,
                )
            }
        }
        if (scroll.canScrollForward) HorizontalDivider()
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 24.dp, vertical = 16.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            Column(
                modifier = Modifier.widthIn(max = MAX_CONTENT_WIDTH),
                verticalArrangement = Arrangement.spacedBy(8.dp),
                content = actions,
            )
        }
    }
}

private val MAX_CONTENT_WIDTH = 480.dp

/**
 * Website illustration (unDraw), centered, at most 60 % of the screen width like `.hero-img-compact`,
 * and not so tall that the main button leaves a small screen.
 *
 * @param maxHeight lower when the screen has more to say
 */
@Composable
fun Illustration(@DrawableRes id: Int, modifier: Modifier = Modifier, maxHeight: Dp = 136.dp) {
    val painter = painterResource(id)
    val maxWidth = (LocalConfiguration.current.screenWidthDp * 0.6f).dp
    Box(modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
        Image(
            painter = painter,
            contentDescription = null,
            contentScale = ContentScale.Fit,
            modifier = Modifier
                .widthIn(max = maxWidth)
                .heightIn(max = maxHeight)
                .aspectRatio(painter.intrinsicSize.width / painter.intrinsicSize.height),
        )
    }
}

/** Bootstrap `.card`: white, thin border, no shadow. */
@Composable
fun AppCard(
    modifier: Modifier = Modifier,
    onClick: (() -> Unit)? = null,
    containerColor: Color = MaterialTheme.colorScheme.surface,
    contentColor: Color = MaterialTheme.colorScheme.onSurface,
    borderColor: Color = MaterialTheme.colorScheme.outlineVariant,
    content: @Composable ColumnScope.() -> Unit,
) {
    val colors = CardDefaults.outlinedCardColors(containerColor = containerColor, contentColor = contentColor)
    val border = BorderStroke(1.dp, borderColor)
    if (onClick != null) {
        OutlinedCard(onClick = onClick, modifier = modifier, colors = colors, border = border, content = content)
    } else {
        OutlinedCard(modifier = modifier, colors = colors, border = border, content = content)
    }
}

@Composable
fun BackButton(onClick: () -> Unit) {
    IconButton(onClick = onClick) {
        Icon(painterResource(R.drawable.ic_arrow_back), stringResource(R.string.back))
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
    ApiError.Forbidden -> stringResource(R.string.error_integrity)
    else -> stringResource(R.string.error_generic)
}
