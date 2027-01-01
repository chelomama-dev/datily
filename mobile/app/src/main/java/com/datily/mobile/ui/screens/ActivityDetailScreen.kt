package com.datily.mobile.ui.screens

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material3.Button
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.FilterChip
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.datily.mobile.data.ActivityDetailResponse
import com.datily.mobile.data.ActivityStreams
import com.datily.mobile.data.AthleteHeartRateProfile
import com.datily.mobile.data.DatilyApiClient
import com.datily.mobile.data.DatilyFormatters
import com.datily.mobile.data.RaceGoalProgress
import com.datily.mobile.ui.components.DatilyCard
import com.datily.mobile.ui.components.GpsRouteCanvas
import com.datily.mobile.ui.components.MetricCell
import com.datily.mobile.ui.components.ProgressBar
import com.datily.mobile.ui.components.SectionHeader
import com.datily.mobile.ui.components.SimpleStreamChart
import com.datily.mobile.ui.components.StatusPill
import com.datily.mobile.ui.components.StreamChartPoint
import com.datily.mobile.ui.components.ZoneDot
import com.datily.mobile.ui.theme.DatilyColors
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.launch
import java.util.Locale
import kotlin.math.ceil
import kotlin.math.max
import kotlin.math.roundToInt

@Composable
fun ActivityDetailScreen(
    activityId: String,
    apiClient: DatilyApiClient,
    hrProfile: AthleteHeartRateProfile?,
    raceGoals: List<RaceGoalProgress>,
    onLinkGoal: suspend (goalId: String, activityId: String) -> Unit,
    onUnlinkGoal: suspend (goalId: String) -> Unit,
    onBack: () -> Unit
) {
    var detail by remember { mutableStateOf<ActivityDetailResponse?>(null) }
    var streams by remember { mutableStateOf<ActivityStreams?>(null) }
    var loading by remember { mutableStateOf(true) }
    var error by remember { mutableStateOf<String?>(null) }
    var mapColorByPace by remember { mutableStateOf(true) }

    var linkingBusy by remember { mutableStateOf(false) }
    var goalError by remember { mutableStateOf<String?>(null) }
    var goalMenuExpanded by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    LaunchedEffect(activityId) {
        loading = true
        error = null
        try {
            coroutineScope {
                val d = async { apiClient.fetchActivityDetail(activityId) }
                val s = async { apiClient.fetchActivityStreams(activityId) }
                detail = d.await()
                streams = s.await()
            }
        } catch (e: Exception) {
            error = e.message ?: "No se pudo cargar la actividad"
        } finally {
            loading = false
        }
    }

    val chartPoints = remember(streams) { downsampleStreams(streams, 240) }
    val hasGps = remember(chartPoints) { chartPoints.count { it.lat != null && it.lon != null } >= 2 }
    val hrZones = remember(streams, hrProfile) { DatilyFormatters.computeHrZones(streams, hrProfile) }
    val linkedGoals = remember(raceGoals, activityId) {
        raceGoals.filter { it.goal.completedActivityId == activityId }
    }
    val availableGoals = remember(raceGoals) {
        raceGoals.filter { it.goal.completedActivityId == null }
    }
    var selectedGoalId by remember(availableGoals) {
        mutableStateOf(availableGoals.firstOrNull()?.goal?.id ?: "")
    }

    Column(modifier = Modifier.fillMaxSize()) {
        // Back header
        Row(
            modifier = Modifier.fillMaxWidth().padding(horizontal = 8.dp, vertical = 4.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            IconButton(onClick = onBack) {
                Icon(Icons.AutoMirrored.Filled.ArrowBack, contentDescription = "Volver", tint = DatilyColors.TextPrimary)
            }
            Text(
                text = detail?.activity?.name ?: "Detalle de actividad",
                color = DatilyColors.TextPrimary,
                fontSize = 16.sp,
                fontWeight = FontWeight.SemiBold,
                maxLines = 1
            )
        }

        when {
            loading -> {
                Box(modifier = Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                    CircularProgressIndicator(color = DatilyColors.AccentBlue)
                }
            }
            error != null || detail == null -> {
                Box(modifier = Modifier.fillMaxSize().padding(24.dp), contentAlignment = Alignment.Center) {
                    Text(error ?: "Actividad no encontrada", color = DatilyColors.AccentOrange)
                }
            }
            else -> {
                val d = detail!!
                val act = d.activity
                LazyColumn(
                    modifier = Modifier.fillMaxSize(),
                    contentPadding = PaddingValues(14.dp),
                    verticalArrangement = Arrangement.spacedBy(12.dp)
                ) {
                    // Header + KPIs
                    item {
                        DatilyCard {
                            Text(
                                text = act.name,
                                color = DatilyColors.TextPrimary,
                                fontSize = 19.sp,
                                fontWeight = FontWeight.Bold
                            )
                            Text(
                                text = DatilyFormatters.formatActivityDateTime(act.startedAt),
                                color = DatilyColors.TextMuted,
                                fontSize = 12.sp
                            )
                            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                                StatusPill(
                                    text = workoutQualityTag(d, hrProfile),
                                    tone = DatilyFormatters.StatusTone.NEUTRAL
                                )
                                if (!hasGps) {
                                    StatusPill(text = "Sin GPS", tone = DatilyFormatters.StatusTone.WARN)
                                }
                            }

                            HorizontalDivider(color = DatilyColors.Border)

                            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                                MetricCell("Distancia", DatilyFormatters.formatDistanceKm(act.distanceMeters), modifier = Modifier.weight(1f))
                                MetricCell("Tiempo", DatilyFormatters.formatDuration(act.movingSeconds), modifier = Modifier.weight(1f))
                                MetricCell("Ritmo", DatilyFormatters.formatPace(act.avgPaceSecPerKm), modifier = Modifier.weight(1f))
                            }
                            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                                MetricCell("GAP", DatilyFormatters.formatPace(act.gapSecPerKm), modifier = Modifier.weight(1f))
                                MetricCell("FC media", act.avgHr?.let { "$it bpm" } ?: "—", sub = act.maxHr?.let { "Máx $it" }, modifier = Modifier.weight(1f))
                                MetricCell("Desnivel +", act.elevationGainMeters?.let { "${it.roundToInt()} m" } ?: "—", modifier = Modifier.weight(1f))
                            }
                            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                                MetricCell("Cadencia", act.avgCadence?.let { "$it spm" } ?: "—", modifier = Modifier.weight(1f))
                                MetricCell("TRIMP", act.trimp?.let { String.format(Locale.US, "%.0f", it) } ?: "—", modifier = Modifier.weight(1f))
                                MetricCell(
                                    "Deriva",
                                    act.aerobicDecouplingPct?.let { String.format(Locale.US, "%.1f%%", it) } ?: "—",
                                    modifier = Modifier.weight(1f)
                                )
                            }
                        }
                    }

                    // GPS Route Map
                    if (hasGps) {
                        item {
                            DatilyCard {
                                SectionHeader(
                                    title = "Ruta GPS",
                                    action = {
                                        Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                                            FilterChip(
                                                selected = mapColorByPace,
                                                onClick = { mapColorByPace = true },
                                                label = { Text("Ritmo", fontSize = 11.sp) }
                                            )
                                            FilterChip(
                                                selected = !mapColorByPace,
                                                onClick = { mapColorByPace = false },
                                                label = { Text("FC", fontSize = 11.sp) }
                                            )
                                        }
                                    }
                                )
                                GpsRouteCanvas(points = chartPoints, colorByPace = mapColorByPace)
                            }
                        }
                    }

                    // Stream Charts (Pace, HR, Altitude)
                    if (chartPoints.size >= 2) {
                        item {
                            DatilyCard {
                                SectionHeader(title = "Perfiles de la sesión")
                                SimpleStreamChart(
                                    title = "Ritmo (/km)",
                                    values = chartPoints.map { it.paceSecKm },
                                    color = DatilyColors.AccentBlue,
                                    invertY = true,
                                    formatValue = { DatilyFormatters.formatPace(it) }
                                )
                                SimpleStreamChart(
                                    title = "Frecuencia cardíaca (bpm)",
                                    values = chartPoints.map { it.hr },
                                    color = DatilyColors.AccentRed,
                                    formatValue = { "${it.roundToInt()} bpm" }
                                )
                                SimpleStreamChart(
                                    title = "Altitud (m)",
                                    values = chartPoints.map { it.alt },
                                    color = DatilyColors.AccentGreen,
                                    formatValue = { "${it.roundToInt()} m" }
                                )
                            }
                        }
                    }

                    // HR Zones breakdown
                    if (hrZones.isNotEmpty()) {
                        item {
                            DatilyCard {
                                SectionHeader(title = "Zonas de frecuencia cardíaca")
                                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                                    hrZones.forEach { z ->
                                        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                                            Row(
                                                modifier = Modifier.fillMaxWidth(),
                                                horizontalArrangement = Arrangement.SpaceBetween,
                                                verticalAlignment = Alignment.CenterVertically
                                            ) {
                                                Row(
                                                    verticalAlignment = Alignment.CenterVertically,
                                                    horizontalArrangement = Arrangement.spacedBy(6.dp)
                                                ) {
                                                    ZoneDot(z.color)
                                                    Text(z.label, color = DatilyColors.TextPrimary, fontSize = 13.sp, fontWeight = FontWeight.Medium)
                                                }
                                                Text(
                                                    text = "${DatilyFormatters.formatDuration(z.seconds.roundToInt())} (${z.pct.roundToInt()}%)",
                                                    color = DatilyColors.TextMuted,
                                                    fontSize = 12.sp
                                                )
                                            }
                                            ProgressBar(fraction = (z.pct / 100.0).toFloat(), color = z.color)
                                        }
                                    }
                                }
                            }
                        }
                    }

                    // Race goal link card
                    item {
                        DatilyCard {
                            SectionHeader(
                                title = "Objetivo de carrera",
                                subtitle = "Vincula esta actividad como resultado de una carrera objetivo."
                            )
                            if (goalError != null) {
                                Text(goalError!!, color = DatilyColors.AccentRed, fontSize = 12.sp)
                            }
                            if (linkedGoals.isNotEmpty()) {
                                linkedGoals.forEach { g ->
                                    Surface(
                                        color = DatilyColors.SurfaceElevated,
                                        shape = RoundedCornerShape(10.dp),
                                        border = BorderStroke(1.dp, DatilyColors.Border)
                                    ) {
                                        Row(
                                            modifier = Modifier.fillMaxWidth().padding(10.dp),
                                            horizontalArrangement = Arrangement.SpaceBetween,
                                            verticalAlignment = Alignment.CenterVertically
                                        ) {
                                            Column(modifier = Modifier.weight(1f)) {
                                                Text(g.goal.name, color = DatilyColors.TextPrimary, fontWeight = FontWeight.SemiBold, fontSize = 14.sp)
                                                Text(
                                                    text = "Objetivo ${DatilyFormatters.formatDuration(g.goal.targetTimeSeconds)} · Brecha ${DatilyFormatters.formatSignedGap(g.linkedTimeGapSeconds)}",
                                                    color = DatilyColors.TextMuted,
                                                    fontSize = 12.sp
                                                )
                                            }
                                            TextButton(
                                                enabled = !linkingBusy,
                                                onClick = {
                                                    scope.launch {
                                                        linkingBusy = true
                                                        goalError = null
                                                        runCatching { onUnlinkGoal(g.goal.id) }
                                                            .onFailure { goalError = it.message }
                                                        linkingBusy = false
                                                    }
                                                }
                                            ) {
                                                Text("Desvincular", color = DatilyColors.AccentRed, fontSize = 12.sp)
                                            }
                                        }
                                    }
                                }
                            } else if (availableGoals.isNotEmpty()) {
                                val selectedGoal = availableGoals.firstOrNull { it.goal.id == selectedGoalId } ?: availableGoals.first()
                                Row(
                                    modifier = Modifier.fillMaxWidth(),
                                    horizontalArrangement = Arrangement.spacedBy(8.dp),
                                    verticalAlignment = Alignment.CenterVertically
                                ) {
                                    Box(modifier = Modifier.weight(1f)) {
                                        OutlinedButton(
                                            onClick = { goalMenuExpanded = true },
                                            modifier = Modifier.fillMaxWidth()
                                        ) {
                                            Text(selectedGoal.goal.name, maxLines = 1)
                                        }
                                        DropdownMenu(
                                            expanded = goalMenuExpanded,
                                            onDismissRequest = { goalMenuExpanded = false }
                                        ) {
                                            availableGoals.forEach { g ->
                                                DropdownMenuItem(
                                                    text = { Text("${g.goal.name} (${g.goal.raceDate})") },
                                                    onClick = {
                                                        selectedGoalId = g.goal.id
                                                        goalMenuExpanded = false
                                                    }
                                                )
                                            }
                                        }
                                    }
                                    Button(
                                        enabled = !linkingBusy,
                                        onClick = {
                                            scope.launch {
                                                linkingBusy = true
                                                goalError = null
                                                runCatching { onLinkGoal(selectedGoal.goal.id, activityId) }
                                                    .onFailure { goalError = it.message }
                                                linkingBusy = false
                                            }
                                        }
                                    ) {
                                        Text(if (linkingBusy) "..." else "Vincular")
                                    }
                                }
                            } else {
                                Text("No hay objetivos sin completar disponibles.", color = DatilyColors.TextMuted, fontSize = 12.sp)
                            }
                        }
                    }

                    // Laps
                    if (d.laps.isNotEmpty()) {
                        item {
                            DatilyCard {
                                SectionHeader(title = "Parciales (${d.laps.size})")
                                Row(modifier = Modifier.fillMaxWidth()) {
                                    Text("#", color = DatilyColors.TextMuted, fontSize = 11.sp, modifier = Modifier.weight(0.5f))
                                    Text("Dist", color = DatilyColors.TextMuted, fontSize = 11.sp, modifier = Modifier.weight(1f))
                                    Text("Tiempo", color = DatilyColors.TextMuted, fontSize = 11.sp, modifier = Modifier.weight(1f))
                                    Text("Ritmo", color = DatilyColors.TextMuted, fontSize = 11.sp, modifier = Modifier.weight(1.2f))
                                    Text("FC", color = DatilyColors.TextMuted, fontSize = 11.sp, modifier = Modifier.weight(0.8f))
                                }
                                HorizontalDivider(color = DatilyColors.Border)
                                d.laps.forEach { lap ->
                                    Row(
                                        modifier = Modifier.fillMaxWidth().padding(vertical = 3.dp),
                                        verticalAlignment = Alignment.CenterVertically
                                    ) {
                                        Text("${lap.lapIndex}", color = DatilyColors.TextMuted, fontSize = 12.sp, modifier = Modifier.weight(0.5f))
                                        Text(String.format(Locale.US, "%.2f", lap.distanceMeters / 1000.0), color = DatilyColors.TextPrimary, fontSize = 12.sp, modifier = Modifier.weight(1f))
                                        Text(DatilyFormatters.formatDuration(lap.elapsedSeconds), color = DatilyColors.TextPrimary, fontSize = 12.sp, modifier = Modifier.weight(1f))
                                        Text(DatilyFormatters.formatPace(lap.avgPaceSecPerKm), color = DatilyColors.AccentBlue, fontSize = 12.sp, fontWeight = FontWeight.Medium, modifier = Modifier.weight(1.2f))
                                        Text(lap.avgHr?.toString() ?: "—", color = DatilyColors.TextPrimary, fontSize = 12.sp, modifier = Modifier.weight(0.8f))
                                    }
                                }
                            }
                        }
                    }

                    // Best efforts
                    if (d.bestEfforts.isNotEmpty()) {
                        item {
                            DatilyCard {
                                SectionHeader(title = "Mejores esfuerzos en esta sesión")
                                d.bestEfforts.forEach { effort ->
                                    val pace = DatilyFormatters.computePaceForDistance(effort.elapsedSeconds, effort.distanceMeters)
                                    Row(
                                        modifier = Modifier.fillMaxWidth().padding(vertical = 2.dp),
                                        horizontalArrangement = Arrangement.SpaceBetween,
                                        verticalAlignment = Alignment.CenterVertically
                                    ) {
                                        Text(effort.effortName, color = DatilyColors.TextPrimary, fontSize = 13.sp, fontWeight = FontWeight.Medium)
                                        Text(
                                            text = "${DatilyFormatters.formatDuration(effort.elapsedSeconds)} · ${DatilyFormatters.formatPace(pace)}",
                                            color = DatilyColors.AccentGreen,
                                            fontSize = 13.sp,
                                            fontWeight = FontWeight.SemiBold
                                        )
                                    }
                                }
                            }
                        }
                    }

                    item { Spacer(Modifier.height(16.dp)) }
                }
            }
        }
    }
}

private fun downsampleStreams(streams: ActivityStreams?, maxPoints: Int): List<StreamChartPoint> {
    if (streams == null || streams.sampleCount <= 0) return emptyList()
    val n = streams.sampleCount
    val step = max(1, ceil(n.toDouble() / maxPoints).toInt())
    val out = ArrayList<StreamChartPoint>(minOf(n, maxPoints + 1))
    var i = 0
    while (i < n) {
        val speed = streams.speed.getOrNull(i)
        val paceSecKm = if (speed != null && speed > 0.8) (1000.0 / speed).coerceIn(150.0, 720.0) else null
        out.add(
            StreamChartPoint(
                distKm = (streams.distance.getOrNull(i) ?: 0.0) / 1000.0,
                paceSecKm = paceSecKm,
                hr = streams.heartRate.getOrNull(i),
                alt = streams.altitude.getOrNull(i),
                lat = streams.lat.getOrNull(i),
                lon = streams.lon.getOrNull(i)
            )
        )
        i += step
    }
    return out
}

private fun workoutQualityTag(detail: ActivityDetailResponse, hrProfile: AthleteHeartRateProfile?): String {
    val act = detail.activity
    val distKm = act.distanceMeters / 1000.0
    val parts = mutableListOf<String>()

    if (hrProfile?.zone2Floor != null && hrProfile.zone3Floor != null && act.avgHr != null) {
        when {
            act.avgHr < hrProfile.zone3Floor -> parts.add("Rodaje aeróbico")
            hrProfile.zone4Floor != null && act.avgHr < hrProfile.zone4Floor -> parts.add("Ritmo tempo / Z3")
            else -> parts.add("Esfuerzo intenso / umbral")
        }
    } else if (distKm >= 18.0) {
        parts.add("Tirada larga")
    } else {
        parts.add("Sesión de carrera")
    }

    if (act.aerobicDecouplingPct != null && distKm >= 8.0) {
        val dec = String.format(Locale.US, "%.1f%%", act.aerobicDecouplingPct)
        when {
            act.aerobicDecouplingPct <= 5.0 -> parts.add("deriva controlada ($dec)")
            act.aerobicDecouplingPct <= 8.0 -> parts.add("deriva moderada ($dec)")
            else -> parts.add("deriva alta ($dec)")
        }
    }
    return parts.joinToString(" · ")
}
