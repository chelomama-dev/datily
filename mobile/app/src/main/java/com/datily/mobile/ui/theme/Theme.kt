package com.datily.mobile.ui.theme

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

object DatilyColors {
    // Deep burgundy-plum (dark date fruit) palette matching the Datily emblem
    val Background = Color(0xFF140B0E)
    val Surface = Color(0xFF1E1116)
    val SurfaceElevated = Color(0xFF2A1720)
    val Border = Color(0xFF3D212D)
    val TextPrimary = Color(0xFFF6ECEF)
    val TextMuted = Color(0xFFB495A0)
    val BrandBurgundy = Color(0xFF8E2447)
    // Primary high-contrast highlight (warm rose-gold / champagne from the logo)
    val AccentBlue = Color(0xFFE5B887)
    val AccentGreen = Color(0xFF34D399)
    val AccentAmber = Color(0xFFFBBF24)
    val AccentOrange = Color(0xFFFB923C)
    val AccentRed = Color(0xFFFB7185)
    val GoodBg = Color(0xFF102920)
    val GoodFg = Color(0xFF34D399)
    val GoodBorder = Color(0xFF226A4F)
    val WarnBg = Color(0xFF2E1D12)
    val WarnFg = Color(0xFFF09A4E)
    val WarnBorder = Color(0xFF8A5016)
}

private val DatilyDarkScheme = darkColorScheme(
    primary = DatilyColors.BrandBurgundy,
    onPrimary = Color(0xFFFDF5F7),
    secondary = DatilyColors.AccentBlue,
    onSecondary = Color(0xFF1E1116),
    tertiary = DatilyColors.AccentGreen,
    background = DatilyColors.Background,
    onBackground = DatilyColors.TextPrimary,
    surface = DatilyColors.Surface,
    onSurface = DatilyColors.TextPrimary,
    surfaceVariant = DatilyColors.SurfaceElevated,
    onSurfaceVariant = DatilyColors.TextMuted,
    outline = DatilyColors.Border,
    error = DatilyColors.AccentRed,
    onError = Color(0xFF2B0A10)
)

@Composable
fun DatilyTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = DatilyDarkScheme,
        content = content
    )
}
