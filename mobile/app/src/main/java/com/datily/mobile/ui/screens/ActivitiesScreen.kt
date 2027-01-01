package com.datily.mobile.ui.screens

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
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
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.FilterList
import androidx.compose.material.icons.filled.Search
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.derivedStateOf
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
import com.datily.mobile.data.ActivitiesQuery
import com.datily.mobile.data.ActivitySummary
import com.datily.mobile.data.DatilyApiClient
import com.datily.mobile.data.DatilyFormatters
import com.datily.mobile.ui.components.MetricCell
import com.datily.mobile.ui.components.MiniTag
import com.datily.mobile.ui.theme.DatilyColors
import kotlinx.coroutines.delay
import kotlin.math.roundToInt

private val SPORT_FILTERS = listOf(
    "all" to "Todas",
    "running" to "Asfalto",
    "trail_running" to "Trail",
    "treadmill_running" to "Cinta"
)

@Composable
fun ActivitiesScreen(
    apiClient: DatilyApiClient,
    refreshKey: Int,
    onSelectActivity: (String) -> Unit
) {
    var search by remember { mutableStateOf("") }
    var sportFilter by remember { mutableStateOf("all") }
    var zoneFilter by remember { mutableStateOf<Int?>(null) }
    var fromDate by remember { mutableStateOf("") }
    var toDate by remember { mutableStateOf("") }
    var minDistKm by remember { mutableStateOf("") }
    var maxDistKm by remember { mutableStateOf("") }
    var minHr by remember { mutableStateOf("") }
    var maxHr by remember { mutableStateOf("") }
    var minPace by remember { mutableStateOf("") }
    var maxPace by remember { mutableStateOf("") }
    var showAdvancedFilters by remember { mutableStateOf(false) }

    var items by remember { mutableStateOf<List<ActivitySummary>>(emptyList()) }
    var totalCount by remember { mutableStateOf(0) }
    var nextCursor by remember { mutableStateOf<String?>(null) }
    var hasMore by remember { mutableStateOf(false) }
    var loading by remember { mutableStateOf(true) }
    var loadingMore by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<String?>(null) }

    val query = remember(
        search, sportFilter, zoneFilter, fromDate, toDate,
        minDistKm, maxDistKm, minHr, maxHr, minPace, maxPace
    ) {
        val paceA = DatilyFormatters.parseOptionalPaceSeconds(minPace)
        val paceB = DatilyFormatters.parseOptionalPaceSeconds(maxPace)
        val (pMin, pMax) = if (paceA != null && paceB != null && paceA > paceB) paceB to paceA else paceA to paceB
        ActivitiesQuery(
            limit = 35,
            search = search.trim().ifEmpty { null },
            sportType = sportFilter.takeIf { it != "all" },
            primaryHrZone = zoneFilter,
            fromDate = fromDate.trim().ifEmpty { null },
            toDate = toDate.trim().ifEmpty { null },
            minDistanceMeters = DatilyFormatters.parseDecimal(minDistKm)?.let { it * 1000.0 },
            maxDistanceMeters = DatilyFormatters.parseDecimal(maxDistKm)?.let { it * 1000.0 },
            minAvgHr = DatilyFormatters.parseDecimal(minHr)?.roundToInt(),
            maxAvgHr = DatilyFormatters.parseDecimal(maxHr)?.roundToInt(),
            minPaceSecPerKm = pMin,
            maxPaceSecPerKm = pMax
        )
    }

    val hasAdvanced = fromDate.isNotBlank() || toDate.isNotBlank() ||
        minDistKm.isNotBlank() || maxDistKm.isNotBlank() ||
        minHr.isNotBlank() || maxHr.isNotBlank() ||
        minPace.isNotBlank() || maxPace.isNotBlank()

    // Debounced initial / filtered load
    LaunchedEffect(query, refreshKey) {
        delay(220)
        loading = true
        error = null
        try {
            val res = apiClient.fetchActivities(query.copy(cursor = null))
            items = res.items
            totalCount = res.totalCount
            nextCursor = res.nextCursor
            hasMore = res.hasMore
        } catch (e: Exception) {
            error = e.message ?: "Error cargando actividades"
        } finally {
            loading = false
        }
    }

    val listState = rememberLazyListState()
    val shouldLoadMore by remember {
        derivedStateOf {
            val lastVisible = listState.layoutInfo.visibleItemsInfo.lastOrNull()?.index ?: 0
            hasMore && !loading && !loadingMore && items.isNotEmpty() && lastVisible >= items.size - 5
        }
    }

    LaunchedEffect(shouldLoadMore) {
        if (shouldLoadMore && nextCursor != null) {
            loadingMore = true
            try {
                val res = apiClient.fetchActivities(query.copy(cursor = nextCursor))
                items = items + res.items
                totalCount = res.totalCount
                nextCursor = res.nextCursor
                hasMore = res.hasMore
            } catch (_: Exception) {
                // Keep existing items on pagination error
            } finally {
                loadingMore = false
            }
        }
    }

    Column(modifier = Modifier.fillMaxSize()) {
        // Search & filters bar
        Column(
            modifier = Modifier.fillMaxWidth().padding(horizontal = 14.dp, vertical = 10.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(8.dp),
                verticalAlignment = Alignment.CenterVertically
            ) {
                OutlinedTextField(
                    value = search,
                    onValueChange = { search = it },
                    modifier = Modifier.weight(1f),
                    placeholder = { Text("Buscar actividad...", fontSize = 13.sp) },
                    leadingIcon = { Icon(Icons.Default.Search, contentDescription = null) },
                    trailingIcon = {
                        if (search.isNotEmpty()) {
                            IconButton(onClick = { search = "" }) {
                                Icon(Icons.Default.Close, contentDescription = "Limpiar")
                            }
                        }
                    },
                    singleLine = true,
                    shape = RoundedCornerShape(10.dp)
                )
                Surface(
                    color = if (hasAdvanced) DatilyColors.AccentBlue.copy(alpha = 0.2f) else DatilyColors.Surface,
                    shape = RoundedCornerShape(10.dp),
                    border = BorderStroke(1.dp, if (hasAdvanced) DatilyColors.AccentBlue else DatilyColors.Border),
                    modifier = Modifier.clickable { showAdvancedFilters = true }
                ) {
                    Box(modifier = Modifier.padding(14.dp)) {
                        Icon(
                            Icons.Default.FilterList,
                            contentDescription = "Filtros avanzados",
                            tint = if (hasAdvanced) DatilyColors.AccentBlue else DatilyColors.TextMuted
                        )
                    }
                }
            }

            // Sport & HR Zone chips
            Row(
                modifier = Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
                horizontalArrangement = Arrangement.spacedBy(6.dp)
            ) {
                SPORT_FILTERS.forEach { (key, label) ->
                    FilterChip(
                        selected = sportFilter == key,
                        onClick = { sportFilter = key },
                        label = { Text(label, fontSize = 12.sp) },
                        colors = FilterChipDefaults.filterChipColors(
                            selectedContainerColor = DatilyColors.AccentBlue.copy(alpha = 0.2f),
                            selectedLabelColor = DatilyColors.AccentBlue
                        )
                    )
                }
                DatilyFormatters.HR_ZONES_META.forEach { meta ->
                    FilterChip(
                        selected = zoneFilter == meta.zone,
                        onClick = { zoneFilter = if (zoneFilter == meta.zone) null else meta.zone },
                        label = { Text(meta.shortLabel, fontSize = 12.sp) },
                        colors = FilterChipDefaults.filterChipColors(
                            selectedContainerColor = meta.color.copy(alpha = 0.22f),
                            selectedLabelColor = meta.color
                        )
                    )
                }
            }

            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Text(
                    text = if (loading) "Cargando..." else "$totalCount actividades",
                    color = DatilyColors.TextMuted,
                    fontSize = 12.sp
                )
                if (search.isNotBlank() || sportFilter != "all" || zoneFilter != null || hasAdvanced) {
                    TextButton(onClick = {
                        search = ""
                        sportFilter = "all"
                        zoneFilter = null
                        fromDate = ""
                        toDate = ""
                        minDistKm = ""
                        maxDistKm = ""
                        minHr = ""
                        maxHr = ""
                        minPace = ""
                        maxPace = ""
                    }) {
                        Text("Limpiar filtros", color = DatilyColors.AccentBlue, fontSize = 12.sp)
                    }
                }
            }
        }

        when {
            loading && items.isEmpty() -> {
                Box(modifier = Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                    CircularProgressIndicator(color = DatilyColors.AccentBlue)
                }
            }
            error != null && items.isEmpty() -> {
                Box(modifier = Modifier.fillMaxSize().padding(24.dp), contentAlignment = Alignment.Center) {
                    Text(error!!, color = DatilyColors.AccentOrange)
                }
            }
            items.isEmpty() -> {
                Box(modifier = Modifier.fillMaxSize().padding(24.dp), contentAlignment = Alignment.Center) {
                    Text("No hay actividades que coincidan con los filtros.", color = DatilyColors.TextMuted)
                }
            }
            else -> {
                LazyColumn(
                    state = listState,
                    modifier = Modifier.fillMaxSize(),
                    contentPadding = PaddingValues(horizontal = 14.dp, vertical = 4.dp),
                    verticalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    items(items, key = { it.id }) { act ->
                        ActivityListCard(activity = act, onClick = { onSelectActivity(act.id) })
                    }
                    if (loadingMore) {
                        item {
                            Box(
                                modifier = Modifier.fillMaxWidth().padding(16.dp),
                                contentAlignment = Alignment.Center
                            ) {
                                CircularProgressIndicator(color = DatilyColors.AccentBlue)
                            }
                        }
                    }
                    item { Spacer(Modifier.height(16.dp)) }
                }
            }
        }
    }

    if (showAdvancedFilters) {
        AlertDialog(
            onDismissRequest = { showAdvancedFilters = false },
            containerColor = DatilyColors.Surface,
            title = { Text("Filtros avanzados", color = DatilyColors.TextPrimary, fontWeight = FontWeight.SemiBold) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedTextField(
                            value = fromDate,
                            onValueChange = { fromDate = it },
                            label = { Text("Desde (YYYY-MM-DD)", fontSize = 11.sp) },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                        OutlinedTextField(
                            value = toDate,
                            onValueChange = { toDate = it },
                            label = { Text("Hasta (YYYY-MM-DD)", fontSize = 11.sp) },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedTextField(
                            value = minDistKm,
                            onValueChange = { minDistKm = it },
                            label = { Text("Dist mín (km)", fontSize = 11.sp) },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                        OutlinedTextField(
                            value = maxDistKm,
                            onValueChange = { maxDistKm = it },
                            label = { Text("Dist máx (km)", fontSize = 11.sp) },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedTextField(
                            value = minPace,
                            onValueChange = { minPace = it },
                            label = { Text("Ritmo mín (4:00)", fontSize = 11.sp) },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                        OutlinedTextField(
                            value = maxPace,
                            onValueChange = { maxPace = it },
                            label = { Text("Ritmo máx (5:30)", fontSize = 11.sp) },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedTextField(
                            value = minHr,
                            onValueChange = { minHr = it },
                            label = { Text("FC mín", fontSize = 11.sp) },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                        OutlinedTextField(
                            value = maxHr,
                            onValueChange = { maxHr = it },
                            label = { Text("FC máx", fontSize = 11.sp) },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                    }
                }
            },
            confirmButton = {
                Button(onClick = { showAdvancedFilters = false }) {
                    Text("Aplicar")
                }
            },
            dismissButton = {
                TextButton(onClick = {
                    fromDate = ""
                    toDate = ""
                    minDistKm = ""
                    maxDistKm = ""
                    minHr = ""
                    maxHr = ""
                    minPace = ""
                    maxPace = ""
                    showAdvancedFilters = false
                }) {
                    Text("Limpiar", color = DatilyColors.TextMuted)
                }
            }
        )
    }
}

@Composable
private fun ActivityListCard(
    activity: ActivitySummary,
    onClick: () -> Unit
) {
    val zoneMeta = DatilyFormatters.getHrZoneMeta(activity.primaryHrZone)
    Surface(
        modifier = Modifier.fillMaxWidth().clickable(onClick = onClick),
        color = DatilyColors.Surface,
        shape = RoundedCornerShape(12.dp),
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
                        fontSize = 15.sp,
                        fontWeight = FontWeight.SemiBold,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                    Text(
                        text = DatilyFormatters.formatActivityDateTime(activity.startedAt),
                        color = DatilyColors.TextMuted,
                        fontSize = 11.sp
                    )
                }
                Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    if (zoneMeta != null) {
                        MiniTag(zoneMeta.shortLabel, color = zoneMeta.color)
                    }
                    MiniTag(DatilyFormatters.sportLabel(activity.sportType))
                }
            }

            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                MetricCell("Distancia", DatilyFormatters.formatDistanceKm(activity.distanceMeters), modifier = Modifier.weight(1f))
                MetricCell("Ritmo", DatilyFormatters.formatPace(activity.avgPaceSecPerKm), modifier = Modifier.weight(1f))
                MetricCell("Tiempo", DatilyFormatters.formatDuration(activity.movingSeconds), modifier = Modifier.weight(1f))
                MetricCell("FC", activity.avgHr?.let { "$it" } ?: "—", modifier = Modifier.weight(0.7f))
            }
        }
    }
}
