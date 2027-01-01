package com.datily.mobile.data

import androidx.compose.ui.graphics.Color
import java.time.Instant
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.util.Locale
import kotlin.math.abs
import kotlin.math.max
import kotlin.math.min
import kotlin.math.roundToInt

data class HrZoneMeta(
    val zone: Int,
    val shortLabel: String,
    val label: String,
    val color: Color
)

data class HrZoneTime(
    val zone: Int,
    val label: String,
    val floor: Int,
    val seconds: Double,
    val pct: Double,
    val color: Color
)

data class PrDistanceMeta(
    val key: String,
    val label: String,
    val subtitle: String,
    val meters: Double
)

object DatilyFormatters {
    private val localeEs = Locale.forLanguageTag("es-ES")

    val HR_ZONES_META = listOf(
        HrZoneMeta(1, "Z1", "Z1 Recuperación", Color(0xFF60A5FA)),
        HrZoneMeta(2, "Z2", "Z2 Aeróbico", Color(0xFF34D399)),
        HrZoneMeta(3, "Z3", "Z3 Tempo", Color(0xFFFBBF24)),
        HrZoneMeta(4, "Z4", "Z4 Umbral", Color(0xFFFB923C)),
        HrZoneMeta(5, "Z5", "Z5 Máximo", Color(0xFFF87171))
    )

    val PR_DISTANCES = listOf(
        PrDistanceMeta("5k", "5K", "5 km", 5000.0),
        PrDistanceMeta("10k", "10K", "10 km", 10000.0),
        PrDistanceMeta("21k", "21K", "Media Maratón", 21097.5),
        PrDistanceMeta("42k", "42K", "Maratón", 42195.0)
    )

    fun getHrZoneMeta(zone: Int?): HrZoneMeta? {
        if (zone == null || zone < 1 || zone > 5) return null
        return HR_ZONES_META[zone - 1]
    }

    fun computeHrZones(
        streams: ActivityStreams?,
        hrProfile: AthleteHeartRateProfile?
    ): List<HrZoneTime> {
        if (streams == null || streams.heartRate.isEmpty()) return emptyList()
        val floors = intArrayOf(
            hrProfile?.zone1Floor ?: 100,
            hrProfile?.zone2Floor ?: 125,
            hrProfile?.zone3Floor ?: 145,
            hrProfile?.zone4Floor ?: 165,
            hrProfile?.zone5Floor ?: 180
        )
        val counts = DoubleArray(5)
        var total = 0.0
        val n = min(streams.sampleCount, streams.heartRate.size)

        for (i in 1 until n) {
            val hr = streams.heartRate[i]
            val tCurr = streams.timestamps.getOrNull(i) ?: i.toDouble()
            val tPrev = streams.timestamps.getOrNull(i - 1) ?: (i - 1).toDouble()
            val dt = (tCurr - tPrev).coerceIn(0.0, 15.0)
            if (hr == null || hr <= 0.0 || dt <= 0.0) continue

            val z = when {
                hr >= floors[4] -> 4
                hr >= floors[3] -> 3
                hr >= floors[2] -> 2
                hr >= floors[1] -> 1
                else -> 0
            }
            counts[z] += dt
            total += dt
        }

        if (total <= 0.0) return emptyList()

        return HR_ZONES_META.mapIndexed { idx, meta ->
            HrZoneTime(
                zone = meta.zone,
                label = meta.label,
                floor = floors[idx],
                seconds = counts[idx],
                pct = (counts[idx] / total) * 100.0,
                color = meta.color
            )
        }
    }

    fun formatPace(secPerKm: Double?): String {
        if (secPerKm == null || secPerKm <= 0.0 || !secPerKm.isFinite()) return "—"
        val rounded = secPerKm.roundToInt()
        val mins = rounded / 60
        val secs = rounded % 60
        return String.format(Locale.US, "%d:%02d /km", mins, secs)
    }

    fun formatDuration(seconds: Int): String {
        val safe = max(0, seconds)
        val h = safe / 3600
        val m = (safe % 3600) / 60
        val s = safe % 60
        return if (h > 0) {
            String.format(Locale.US, "%d:%02d:%02d", h, m, s)
        } else {
            String.format(Locale.US, "%d:%02d", m, s)
        }
    }

    fun formatShortDuration(absSeconds: Double): String {
        val total = abs(absSeconds).roundToInt()
        return if (total < 60) "${total}s" else formatDuration(total)
    }

    fun formatSignedGap(gapSec: Double?): String {
        if (gapSec == null) return "—"
        val rounded = gapSec.roundToInt()
        if (rounded == 0) return "0s"
        val sign = if (rounded > 0) "+" else "-"
        return "$sign${formatShortDuration(abs(rounded).toDouble())}"
    }

    fun formatSignedPaceDiff(diffSecPerKm: Double?): String {
        if (diffSecPerKm == null) return "—"
        val rounded = (diffSecPerKm * 10.0).roundToInt() / 10.0
        if (rounded == 0.0) return "0.0 s/km"
        return String.format(Locale.US, "%+.1f s/km", rounded)
    }

    fun formatDistanceKm(meters: Double): String {
        val km = meters / 1000.0
        return String.format(Locale.US, "%.2f km", km)
    }

    fun formatSleepDuration(seconds: Int?): String {
        if (seconds == null || seconds <= 0) return "—"
        val hours = seconds / 3600
        val minutes = ((seconds % 3600) / 60.0).roundToInt()
        return if (hours > 0) {
            String.format(Locale.US, "%dh %02dm", hours, minutes)
        } else {
            "${minutes}m"
        }
    }

    fun computePaceForDistance(seconds: Int, distanceMeters: Double): Double? {
        if (seconds <= 0 || distanceMeters <= 0.0) return null
        return seconds / (distanceMeters / 1000.0)
    }

    /** Maps TSB linearly onto 0..10: -40 or less -> 0, +20 or more -> 10. */
    fun freshnessScore(tsb: Double): Double = ((tsb + 40.0) / 6.0).coerceIn(0.0, 10.0)

    enum class StatusTone { GOOD, NEUTRAL, WARN }

    fun tsbLabel(tsb: Double): Pair<String, StatusTone> = when {
        tsb >= 5.0 -> "Fresco · listo para competir" to StatusTone.GOOD
        tsb >= -10.0 -> "Equilibrado · zona óptima" to StatusTone.GOOD
        tsb >= -25.0 -> "Cargando · fatiga productiva" to StatusTone.NEUTRAL
        else -> "Fatiga alta · vigila descarga" to StatusTone.WARN
    }

    fun estimateRecoveryHours(
        latestActivity: ActivitySummary?,
        latestLoad: TrainingLoadPoint?,
        nowEpochMs: Long = System.currentTimeMillis()
    ): Int? {
        if (latestActivity == null) return null
        val baseHours = if (latestActivity.trimp != null && latestActivity.trimp > 0.0) {
            (latestActivity.trimp * 0.28).coerceIn(6.0, 72.0)
        } else {
            ((latestActivity.movingSeconds / 3600.0) * 18.0).coerceIn(6.0, 48.0)
        }
        val tsbAdjust = when {
            latestLoad == null -> 0.0
            latestLoad.tsb < -15.0 -> min(8.0, (-15.0 - latestLoad.tsb) * 0.35)
            latestLoad.tsb > 5.0 -> -min(4.0, (latestLoad.tsb - 5.0) * 0.2)
            else -> 0.0
        }
        val startMs = parseIsoInstant(latestActivity.startedAt)?.toEpochMilli() ?: return null
        val endMs = startMs + latestActivity.elapsedSeconds * 1000L
        val elapsedHours = max(0.0, (nowEpochMs - endMs) / 3_600_000.0)
        return max(0, (baseHours + tsbAdjust - elapsedHours).roundToInt())
    }

    fun parseIsoInstant(iso: String): Instant? = runCatching {
        Instant.parse(iso)
    }.recoverCatching {
        OffsetDateTime.parse(iso).toInstant()
    }.getOrNull()

    fun parseLocalDate(iso: String): LocalDate? = runCatching {
        LocalDate.parse(iso.take(10))
    }.getOrNull()

    fun formatShortDate(iso: String): String {
        val date = parseIsoInstant(iso)?.atZone(ZoneId.systemDefault())?.toLocalDate()
            ?: parseLocalDate(iso)
            ?: return iso.take(10)
        return date.format(DateTimeFormatter.ofPattern("d MMM", localeEs))
    }

    fun formatFullDate(iso: String): String {
        val date = parseIsoInstant(iso)?.atZone(ZoneId.systemDefault())?.toLocalDate()
            ?: parseLocalDate(iso)
            ?: return iso.take(10)
        return date.format(DateTimeFormatter.ofPattern("d MMM yyyy", localeEs))
    }

    fun formatActivityDateTime(iso: String): String {
        val zdt = parseIsoInstant(iso)?.atZone(ZoneId.systemDefault()) ?: return iso.take(16)
        return zdt.format(DateTimeFormatter.ofPattern("EEE d MMM · HH:mm", localeEs))
    }

    fun formatActivityTime(iso: String): String {
        val zdt = parseIsoInstant(iso)?.atZone(ZoneId.systemDefault()) ?: return ""
        return zdt.format(DateTimeFormatter.ofPattern("HH:mm", localeEs))
    }

    fun formatLongDay(iso: String): String {
        val zdt = parseIsoInstant(iso)?.atZone(ZoneId.systemDefault()) ?: return iso.take(10)
        return zdt.format(DateTimeFormatter.ofPattern("EEEE d 'de' MMMM", localeEs))
    }

    fun parseTimeToSeconds(input: String): Int? {
        val parts = input.trim().split(":").map { it.trim().toIntOrNull() }
        if (parts.any { it == null || it < 0 }) return null
        val nums = parts.filterNotNull()
        return when (nums.size) {
            2 -> if (nums[1] < 60) nums[0] * 60 + nums[1] else null
            3 -> if (nums[1] < 60 && nums[2] < 60) nums[0] * 3600 + nums[1] * 60 + nums[2] else null
            else -> null
        }
    }

    fun parseOptionalPaceSeconds(raw: String): Double? {
        val trimmed = raw.trim()
        if (trimmed.isEmpty()) return null
        if (trimmed.contains(":")) {
            return parseTimeToSeconds(trimmed)?.toDouble()
        }
        val minsOnly = trimmed.replace(",", ".").toDoubleOrNull()
        return if (minsOnly != null && minsOnly > 0.0) (minsOnly * 60.0).roundToInt().toDouble() else null
    }

    fun parseDecimal(raw: String): Double? {
        val normalized = raw.trim().replace(",", ".")
        if (normalized.isEmpty()) return null
        return normalized.toDoubleOrNull()?.takeIf { it.isFinite() }
    }

    fun sportLabel(sportType: String): String = when (sportType.lowercase()) {
        "running" -> "Asfalto"
        "trail_running" -> "Trail"
        "treadmill_running" -> "Cinta"
        else -> sportType.replace("_", " ")
    }
}
