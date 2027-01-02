package com.datily.mobile.ui.screens

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.HelpOutline
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.datily.mobile.data.ActivitySummary
import com.datily.mobile.data.DatilyFormatters
import com.datily.mobile.ui.DatilyUiState
import com.datily.mobile.ui.MainTab
import com.datily.mobile.ui.components.DatilyCard
import com.datily.mobile.ui.components.MetricCell
import com.datily.mobile.ui.components.MiniTag
import com.datily.mobile.ui.components.SectionHeader
import com.datily.mobile.ui.components.StatusPill
import com.datily.mobile.ui.components.ZoneDot
import com.datily.mobile.ui.theme.DatilyColors
import java.time.DayOfWeek
import java.time.LocalDate
import java.time.ZoneId
import java.time.temporal.TemporalAdjusters
import java.util.Locale
import kotlin.math.abs
import kotlin.math.roundToInt

@Composable
fun TodayScreen(
    state: DatilyUiState,
    onOpenActivity: (String) -> Unit,
    onNavigate: (MainTab) -> Unit
) {
    val latestLoad = state.trainingLoad.lastOrNull()
    val zoneId = ZoneId.systemDefault()
    val weekStart = LocalDate.now(zoneId).with(TemporalAdjusters.previousOrSame(DayOfWeek.MONDAY))
    val weekRuns = state.recentActivities.filter { act ->
        val d = DatilyFormatters.parseIsoInstant(act.startedAt)?.atZone(zoneId)?.toLocalDate()
        d != null && !d.isBefore(weekStart)
    }
    val weekKm = weekRuns.sumOf { it.distanceMeters / 1000.0 }

    val latestActivity = state.recentActivities.firstOrNull()
    val lastDay = latestActivity?.let { DatilyFormatters.parseIsoInstant(it.startedAt)?.atZone(zoneId)?.toLocalDate() }
    val lastDayRuns = if (lastDay != null) {
        state.recentActivities
            .filter { DatilyFormatters.parseIsoInstant(it.startedAt)?.atZone(zoneId)?.toLocalDate() == lastDay }
            .reversed()
    } else {
        emptyList()
    }

    val latestVo2 = state.dailyHealth.firstOrNull { it.vo2Max != null }
    val latestHrv = state.dailyHealth.firstOrNull { it.hrvAvgMs != null }
    val latestSleep = state.dailyHealth.firstOrNull { (it.sleepSeconds ?: 0) > 0 }
    val recoveryHours = DatilyFormatters.estimateRecoveryHours(latestActivity, latestLoad)

    val upcomingGoals = state.raceGoals.filter {
        it.goal.status == "active" && it.daysRemaining >= 0 && it.goal.completedActivityId == null
    }
    val primaryGoal = upcomingGoals.firstOrNull { it.goal.isPrimary } ?: upcomingGoals.firstOrNull()
    val prByKey = state.personalRecords.associateBy { it.distanceKey }

    val hrProfile = state.hrProfile
    val zoneFloors = listOf(
        hrProfile?.zone1Floor ?: 100,
        hrProfile?.zone2Floor ?: 125,
        hrProfile?.zone3Floor ?: 145,
        hrProfile?.zone4Floor ?: 165,
        hrProfile?.zone5Floor ?: 180
    )

    var showFreshnessHelp by remember { mutableStateOf(false) }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(14.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        // KPIs row: Freshness + Weekly Volume
        item {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(10.dp)
            ) {
                DatilyCard(modifier = Modifier.weight(1f)) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Text("Frescura", color = DatilyColors.TextMuted, fontSize = 12.sp)
                        IconButton(
                            onClick = { showFreshnessHelp = !showFreshnessHelp },
                            modifier = Modifier.height(22.dp).width(22.dp)
                        ) {
                            Icon(
                                Icons.AutoMirrored.Filled.HelpOutline,
                                contentDescription = "Ayuda frescura",
                                tint = DatilyColors.TextMuted
                            )
                        }
                    }
                    Row(verticalAlignment = Alignment.Bottom) {
                        Text(
                            text = latestLoad?.let {
                                String.format(Locale.US, "%.1f", DatilyFormatters.freshnessScore(it.tsb))
                            } ?: "—",
                            color = DatilyColors.TextPrimary,
                            fontSize = 26.sp,
                            fontWeight = FontWeight.Bold
                        )
                        Text(
                            text = " / 10",
                            color = DatilyColors.TextMuted,
                            fontSize = 13.sp,
                            modifier = Modifier.padding(bottom = 3.dp)
                        )
                    }
                    if (latestLoad != null) {
                        val (label, tone) = DatilyFormatters.tsbLabel(latestLoad.tsb)
                        Text(
                            text = "TSB ${String.format(Locale.US, "%.1f", latestLoad.tsb)}",
                            color = DatilyColors.TextMuted,
                            fontSize = 11.sp
                        )
                        StatusPill(text = label, tone = tone)
                    }
                }

                DatilyCard(modifier = Modifier.weight(1f)) {
                    Text("Volumen semana", color = DatilyColors.TextMuted, fontSize = 12.sp)
                    Text(
                        text = String.format(Locale.US, "%.1f km", weekKm),
                        color = DatilyColors.TextPrimary,
                        fontSize = 26.sp,
                        fontWeight = FontWeight.Bold
                    )
                    Text(
                        text = "${weekRuns.size} ${if (weekRuns.size == 1) "sesión" else "sesiones"} desde el lunes",
                        color = DatilyColors.TextMuted,
                        fontSize = 12.sp
                    )
                }
            }
        }

        if (showFreshnessHelp) {
            item {
                DatilyCard {
                    Text(
                        text = "La frescura va de 0 (fatiga máxima) a 10 (totalmente fresco). Se calcula a partir del TSB (CTL 42d − ATL 7d): −40 o menos es 0, −10 es 5 y +20 o más es 10.",
                        color = DatilyColors.TextMuted,
                        fontSize = 12.sp
                    )
                }
            }
        }

        // Health & Recovery
        item {
            DatilyCard {
                SectionHeader(
                    title = "Salud y recuperación",
                    subtitle = "Últimos indicadores fisiológicos y recuperación estimada."
                )
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    HealthTile(
                        label = "VO2 max",
                        value = latestVo2?.vo2Max?.let { String.format(Locale.US, "%.1f", it) } ?: "—",
                        sub = latestVo2?.let { "ml/kg/min · ${DatilyFormatters.formatShortDate(it.date)}" } ?: "Sin datos",
                        modifier = Modifier.weight(1f)
                    )
                    HealthTile(
                        label = "Recuperación",
                        value = when (recoveryHours) {
                            null -> "—"
                            0 -> "Listo"
                            else -> "$recoveryHours h"
                        },
                        sub = if (recoveryHours == null) "Sin sesiones" else "Según carga reciente",
                        valueColor = if (recoveryHours == 0) DatilyColors.AccentGreen else DatilyColors.TextPrimary,
                        modifier = Modifier.weight(1f)
                    )
                }
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    HealthTile(
                        label = "Sueño",
                        value = DatilyFormatters.formatSleepDuration(latestSleep?.sleepSeconds),
                        sub = latestSleep?.let {
                            val score = it.sleepScore?.let { s -> "Nota $s · " } ?: ""
                            "$score${DatilyFormatters.formatShortDate(it.date)}"
                        } ?: "Sin datos",
                        modifier = Modifier.weight(1f)
                    )
                    if (latestHrv?.hrvAvgMs != null) {
                        HealthTile(
                            label = "HRV",
                            value = "${latestHrv.hrvAvgMs.roundToInt()} ms",
                            sub = "${latestHrv.hrvStatus?.let { "$it · " } ?: ""}${DatilyFormatters.formatShortDate(latestHrv.date)}",
                            modifier = Modifier.weight(1f)
                        )
                    } else {
                        val latestRhr = state.dailyHealth.firstOrNull { it.restingHr != null }
                        HealthTile(
                            label = "FC reposo",
                            value = latestRhr?.restingHr?.let { "$it bpm" } ?: "—",
                            sub = latestRhr?.let { DatilyFormatters.formatShortDate(it.date) } ?: "Sin datos",
                            modifier = Modifier.weight(1f)
                        )
                    }
                }
            }
        }

        // Primary Race Goal Spotlight
        item {
            DatilyCard {
                SectionHeader(
                    title = "Objetivo principal",
                    action = {
                        TextButton(onClick = { onNavigate(MainTab.GOALS) }) {
                            Text("Gestionar →", color = DatilyColors.AccentBlue, fontSize = 12.sp)
                        }
                    }
                )
                if (primaryGoal != null) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Text(
                                text = primaryGoal.goal.name,
                                color = DatilyColors.TextPrimary,
                                fontSize = 17.sp,
                                fontWeight = FontWeight.Bold
                            )
                            Text(
                                text = "${DatilyFormatters.formatDistanceKm(primaryGoal.goal.distanceMeters)} · ${DatilyFormatters.formatFullDate(primaryGoal.goal.raceDate)}",
                                color = DatilyColors.TextMuted,
                                fontSize = 12.sp
                            )
                        }
                        Surface(
                            color = DatilyColors.SurfaceElevated,
                            shape = RoundedCornerShape(10.dp),
                            border = BorderStroke(1.dp, DatilyColors.Border)
                        ) {
                            Column(
                                horizontalAlignment = Alignment.CenterHorizontally,
                                modifier = Modifier.padding(horizontal = 12.dp, vertical = 6.dp)
                            ) {
                                Text(
                                    text = if (primaryGoal.daysRemaining == 0) "Hoy" else abs(primaryGoal.daysRemaining).toString(),
                                    color = DatilyColors.AccentBlue,
                                    fontSize = 18.sp,
                                    fontWeight = FontWeight.Bold
                                )
                                if (primaryGoal.daysRemaining != 0) {
                                    Text(
                                        text = if (abs(primaryGoal.daysRemaining) == 1) "día" else "días",
                                        color = DatilyColors.TextMuted,
                                        fontSize = 10.sp
                                    )
                                }
                            }
                        }
                    }

                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.spacedBy(10.dp)
                    ) {
                        MetricCell(
                            label = "Objetivo",
                            value = DatilyFormatters.formatDuration(primaryGoal.goal.targetTimeSeconds),
                            sub = DatilyFormatters.formatPace(primaryGoal.targetPaceSecPerKm),
                            modifier = Modifier.weight(1f)
                        )
                        MetricCell(
                            label = "Estimación",
                            value = primaryGoal.currentEstimate?.let {
                                DatilyFormatters.formatDuration(it.estimatedSeconds.roundToInt())
                            } ?: "—",
                            sub = primaryGoal.currentEstimate?.let {
                                "${DatilyFormatters.formatDuration(it.fastSeconds.roundToInt())}–${DatilyFormatters.formatDuration(it.slowSeconds.roundToInt())}"
                            } ?: "Sin esfuerzos",
                            modifier = Modifier.weight(1f)
                        )
                        val gapSec = primaryGoal.gapSeconds
                        MetricCell(
                            label = "Brecha",
                            value = if (gapSec == null) "—" else DatilyFormatters.formatSignedGap(gapSec),
                            sub = primaryGoal.gapSecPerKm?.let { DatilyFormatters.formatSignedPaceDiff(it) },
                            valueColor = if (gapSec != null && gapSec <= 0) DatilyColors.AccentGreen else DatilyColors.AccentOrange,
                            modifier = Modifier.weight(1f)
                        )
                    }
                } else {
                    Text(
                        text = "No tienes ningún objetivo próximo activo. Crea uno en la pestaña Objetivos.",
                        color = DatilyColors.TextMuted,
                        fontSize = 13.sp
                    )
                }
            }
        }

        // Last training day
        item {
            DatilyCard {
                SectionHeader(
                    title = "Último día entrenado",
                    subtitle = latestActivity?.let {
                        val suffix = if (lastDayRuns.size > 1) " · ${lastDayRuns.size} actividades" else ""
                        DatilyFormatters.formatLongDay(it.startedAt).replaceFirstChar { c -> c.uppercase() } + suffix
                    }
                )
                if (lastDayRuns.isEmpty()) {
                    Text("No hay carreras importadas todavía.", color = DatilyColors.TextMuted, fontSize = 13.sp)
                } else {
                    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        lastDayRuns.forEach { act ->
                            LastDayRunItem(activity = act, onClick = { onOpenActivity(act.id) })
                        }
                    }
                }
            }
        }

        // Personal Records
        item {
            DatilyCard {
                SectionHeader(
                    title = "Mejores tiempos",
                    subtitle = "Tus marcas en 5 km, 10 km, 21 km y 42 km.",
                    action = {
                        TextButton(onClick = { onNavigate(MainTab.GOALS) }) {
                            Text("Gestionar →", color = DatilyColors.AccentBlue, fontSize = 12.sp)
                        }
                    }
                )
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    DatilyFormatters.PR_DISTANCES.chunked(2).forEach { rowItems ->
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.spacedBy(8.dp)
                        ) {
                            rowItems.forEach { dist ->
                                val pr = prByKey[dist.key]
                                val pace = pr?.let { DatilyFormatters.computePaceForDistance(it.timeSeconds, dist.meters) }
                                val linked = pr?.linkedActivity
                                Surface(
                                    modifier = Modifier
                                        .weight(1f)
                                        .then(
                                            if (linked != null) Modifier.clickable { onOpenActivity(linked.id) } else Modifier
                                        ),
                                    color = DatilyColors.SurfaceElevated,
                                    shape = RoundedCornerShape(10.dp),
                                    border = BorderStroke(1.dp, DatilyColors.Border)
                                ) {
                                    Column(modifier = Modifier.padding(10.dp)) {
                                        Row(
                                            modifier = Modifier.fillMaxWidth(),
                                            horizontalArrangement = Arrangement.SpaceBetween,
                                            verticalAlignment = Alignment.CenterVertically
                                        ) {
                                            Text(dist.label, color = DatilyColors.TextMuted, fontSize = 11.sp, fontWeight = FontWeight.SemiBold)
                                            if (linked != null) {
                                                Text("Ver →", color = DatilyColors.AccentBlue, fontSize = 11.sp)
                                            }
                                        }
                                        Text(
                                            text = pr?.let { DatilyFormatters.formatDuration(it.timeSeconds) } ?: "—",
                                            color = DatilyColors.TextPrimary,
                                            fontSize = 18.sp,
                                            fontWeight = FontWeight.Bold
                                        )
                                        Text(
                                            text = if (pr != null) DatilyFormatters.formatPace(pace) else "Sin marca",
                                            color = DatilyColors.TextMuted,
                                            fontSize = 11.sp,
                                            maxLines = 1,
                                            overflow = TextOverflow.Ellipsis
                                        )
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        // HR Zones summary
        item {
            DatilyCard {
                SectionHeader(
                    title = "Zonas de frecuencia cardíaca",
                    subtitle = if (hrProfile != null) {
                        val lt = hrProfile.lactateThresholdHr?.let { " · Umbral $it bpm" } ?: ""
                        "FC reposo ${hrProfile.restingHr} · FC máx ${hrProfile.maxHr}$lt"
                    } else {
                        "Umbrales por defecto (sincroniza Garmin para tus zonas)"
                    }
                )
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    DatilyFormatters.HR_ZONES_META.forEachIndexed { idx, meta ->
                        val floor = zoneFloors[idx]
                        val ceiling = if (idx < 4) zoneFloors[idx + 1] - 1 else null
                        val rangeText = if (ceiling != null) "$floor – $ceiling bpm" else "≥ $floor bpm"
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Row(
                                verticalAlignment = Alignment.CenterVertically,
                                horizontalArrangement = Arrangement.spacedBy(8.dp)
                            ) {
                                ZoneDot(meta.color)
                                Text(meta.label, color = DatilyColors.TextPrimary, fontSize = 13.sp, fontWeight = FontWeight.Medium)
                            }
                            Text(rangeText, color = DatilyColors.TextMuted, fontSize = 12.sp)
                        }
                    }
                }
            }
        }

        item { Spacer(Modifier.height(12.dp)) }
    }
}

@Composable
private fun HealthTile(
    label: String,
    value: String,
    sub: String,
    valueColor: androidx.compose.ui.graphics.Color = DatilyColors.TextPrimary,
    modifier: Modifier = Modifier
) {
    Surface(
        modifier = modifier,
        color = DatilyColors.SurfaceElevated,
        shape = RoundedCornerShape(10.dp),
        border = BorderStroke(1.dp, DatilyColors.Border)
    ) {
        Column(modifier = Modifier.padding(10.dp)) {
            Text(label, color = DatilyColors.TextMuted, fontSize = 11.sp)
            Text(value, color = valueColor, fontSize = 19.sp, fontWeight = FontWeight.Bold)
            Text(sub, color = DatilyColors.TextMuted, fontSize = 11.sp, maxLines = 1, overflow = TextOverflow.Ellipsis)
        }
    }
}

@Composable
private fun LastDayRunItem(
    activity: ActivitySummary,
    onClick: () -> Unit
) {
    val zoneMeta = DatilyFormatters.getHrZoneMeta(activity.primaryHrZone)
    Surface(
        modifier = Modifier.fillMaxWidth().clickable(onClick = onClick),
        color = DatilyColors.SurfaceElevated,
        shape = RoundedCornerShape(10.dp),
        border = BorderStroke(1.dp, DatilyColors.Border)
    ) {
        Column(modifier = Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Column(modifier = Modifier.weight(1f)) {
                    Text(
                        text = activity.name,
                        color = DatilyColors.TextPrimary,
                        fontSize = 14.sp,
                        fontWeight = FontWeight.SemiBold,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                    Text(
                        text = DatilyFormatters.formatActivityTime(activity.startedAt),
                        color = DatilyColors.TextMuted,
                        fontSize = 11.sp
                    )
                }
                MiniTag(DatilyFormatters.sportLabel(activity.sportType))
            }

            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                MetricCell("Distancia", DatilyFormatters.formatDistanceKm(activity.distanceMeters), modifier = Modifier.weight(1f))
                MetricCell("Tiempo", DatilyFormatters.formatDuration(activity.movingSeconds), modifier = Modifier.weight(1f))
                MetricCell("Ritmo", DatilyFormatters.formatPace(activity.avgPaceSecPerKm), modifier = Modifier.weight(1f))
            }
            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                MetricCell("FC media", activity.avgHr?.let { "$it bpm" } ?: "—", modifier = Modifier.weight(1f))
                MetricCell(
                    "Desnivel +",
                    activity.elevationGainMeters?.let { "${it.roundToInt()} m" } ?: "—",
                    modifier = Modifier.weight(1f)
                )
                MetricCell(
                    label = "Zona",
                    value = zoneMeta?.shortLabel ?: "—",
                    sub = activity.primaryHrZonePct?.let { "${it.roundToInt()}%" },
                    valueColor = zoneMeta?.color ?: DatilyColors.TextPrimary,
                    modifier = Modifier.weight(1f)
                )
            }
        }
    }
}
