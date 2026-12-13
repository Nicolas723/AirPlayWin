package io.github.jqssun.airplay.ui.theme

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color

private val AirPlayColorScheme = darkColorScheme(
    primary = Color(0xFFE5484D),
    onPrimary = Color(0xFFFFFFFF),
    background = Color(0xFF0A0A0A),
    onBackground = Color(0xFFFAFAFA),
    surface = Color(0xFF141414),
    onSurface = Color(0xFFFAFAFA),
    surfaceVariant = Color(0xFF1C1C1C),
    onSurfaceVariant = Color(0xFFA3A3A3),
    surfaceContainerLowest = Color(0xFF0A0A0A),
    surfaceContainerLow = Color(0xFF141414),
    surfaceContainer = Color(0xFF1C1C1C),
    surfaceContainerHigh = Color(0xFF262626),
    surfaceContainerHighest = Color(0xFF262626),
    outline = Color(0xFF2A2A2A),
    outlineVariant = Color(0xFF2A2A2A),
    primaryContainer = Color(0xFF2A2A2A),
    onPrimaryContainer = Color(0xFFFAFAFA),
    secondary = Color(0xFFA3A3A3),
    onSecondary = Color(0xFF0A0A0A),
    secondaryContainer = Color(0xFF262626),
    onSecondaryContainer = Color(0xFFFAFAFA),
    tertiary = Color(0xFFA3A3A3),
    onTertiary = Color(0xFF0A0A0A),
    tertiaryContainer = Color(0xFF262626),
    onTertiaryContainer = Color(0xFFFAFAFA),
    inverseSurface = Color(0xFFFAFAFA),
    inverseOnSurface = Color(0xFF0A0A0A),
    inversePrimary = Color(0xFFE5484D),
    error = Color(0xFFE5484D),
    onError = Color(0xFFFFFFFF),
)

@Immutable
data class StatusColors(val ok: Color, val warn: Color, val alert: Color)

val LocalStatusColors = staticCompositionLocalOf {
    StatusColors(
        ok = Color(0xFF22C55E),
        warn = Color(0xFFF59E0B),
        alert = Color(0xFFE5484D),
    )
}

@Composable
fun AirPlayTheme(
    @Suppress("UNUSED_PARAMETER") darkTheme: Boolean = true,
    content: @Composable () -> Unit
) {
    MaterialTheme(
        colorScheme = AirPlayColorScheme,
        content = content,
    )
}
