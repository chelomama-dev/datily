package com.datily.mobile.ui.screens

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.Checkbox
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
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
import com.datily.mobile.data.CreateRaceGoalPayload
import com.datily.mobile.data.DatilyFormatters
import com.datily.mobile.data.PersonalRecordSummary
import com.datily.mobile.data.PrDistanceMeta
import com.datily.mobile.data.RaceGoalProgress
import com.datily.mobile.data.UpdateRaceGoalPayload
import com.datily.mobile.data.UpsertPersonalRecordPayload
import com.datily.mobile.ui.components.ConfirmActionDialog
import com.datily.mobile.ui.components.DatilyCard
import com.datily.mobile.ui.components.MetricCell
import com.datily.mobile.ui.components.MiniTag
import com.datily.mobile.ui.components.SectionHeader
import com.datily.mobile.ui.theme.DatilyColors
import kotlinx.coroutines.launch
import java.util.Locale
import kotlin.math.abs
import kotlin.math.roundToInt

@Composable
fun GoalsScreen(
    raceGoals: List<RaceGoalProgress>,
    personalRecords: List<PersonalRecordSummary>,
    onCreateGoal: suspend (CreateRaceGoalPayload) -> Unit,
    onUpdateGoal: suspend (String, UpdateRaceGoalPayload) -> Unit,
    onDeleteGoal: suspend (String) -> Unit,
    onUnlinkGoal: suspend (String) -> Unit,
    onUpsertPr: suspend (String, UpsertPersonalRecordPayload) -> Unit,
    onDeletePr: suspend (String) -> Unit,
    onOpenActivity: (String) -> Unit,
    onNavigateToActivities: () -> Unit
) {
    val scope = rememberCoroutineScope()
    val prByKey = personalRecords.associateBy { it.distanceKey }

    // Goal dialog state
    var showGoalDialog by remember { mutableStateOf(false) }
    var editingGoal by remember { mutableStateOf<RaceGoalProgress?>(null) }
    var goalName by remember { mutableStateOf("") }
    var goalDate by remember { mutableStateOf("") }
    var goalDistKm by remember { mutableStateOf("10") }
    var goalTime by remember { mutableStateOf("40:00") }
    var goalPrimary by remember { mutableStateOf(true) }
    var goalNotes by remember { mutableStateOf("") }
    var goalError by remember { mutableStateOf<String?>(null) }
    var savingGoal by remember { mutableStateOf(false) }
    var goalToDelete by remember { mutableStateOf<RaceGoalProgress?>(null) }
    var deletingGoal by remember { mutableStateOf(false) }

    // PR dialog state
    var editingPrDist by remember { mutableStateOf<PrDistanceMeta?>(null) }
    var prTimeText by remember { mutableStateOf("") }
    var prDateText by remember { mutableStateOf("") }
    var prNotesText by remember { mutableStateOf("") }
    var prError by remember { mutableStateOf<String?>(null) }
    var savingPr by remember { mutableStateOf(false) }
    var prToDelete by remember { mutableStateOf<PrDistanceMeta?>(null) }
    var deletingPr by remember { mutableStateOf(false) }

    fun openNewGoal() {
        editingGoal = null
        goalName = ""
        goalDate = ""
        goalDistKm = "10"
        goalTime = "40:00"
        goalPrimary = raceGoals.none { it.goal.isPrimary && it.daysRemaining >= 0 && it.goal.completedActivityId == null }
        goalNotes = ""
        goalError = null
        showGoalDialog = true
    }

    fun openEditGoal(item: RaceGoalProgress) {
        editingGoal = item
        goalName = item.goal.name
        goalDate = item.goal.raceDate
        goalDistKm = String.format(Locale.US, "%.3f", item.goal.distanceMeters / 1000.0).trimEnd('0').trimEnd('.')
        goalTime = DatilyFormatters.formatDuration(item.goal.targetTimeSeconds)
        goalPrimary = item.goal.isPrimary
        goalNotes = item.goal.notes.orEmpty()
        goalError = null
        showGoalDialog = true
    }

    fun openPrDialog(dist: PrDistanceMeta) {
        val existing = prByKey[dist.key]
        editingPrDist = dist
        prTimeText = existing?.let { DatilyFormatters.formatDuration(it.timeSeconds) } ?: ""
        prDateText = existing?.recordedDate.orEmpty()
        prNotesText = existing?.notes.orEmpty()
        prError = null
    }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(14.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        // Race Goals section
        item {
            DatilyCard {
                SectionHeader(
                    title = "Objetivos de carrera",
                    subtitle = "Planifica tus pruebas y compara tu estado actual.",
                    action = {
                        Button(onClick = { openNewGoal() }) {
                            Text("+ Nuevo", fontSize = 12.sp)
                        }
                    }
                )
                if (raceGoals.isEmpty()) {
                    Text(
                        text = "Todavía no has creado ningún objetivo de carrera.",
                        color = DatilyColors.TextMuted,
                        fontSize = 13.sp
                    )
                } else {
                    Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                        raceGoals.forEach { item ->
                            RaceGoalCard(
                                item = item,
                                onEdit = { openEditGoal(item) },
                                onDelete = { goalToDelete = item },
                                onOpenActivity = onOpenActivity,
                                onUnlink = {
                                    scope.launch { runCatching { onUnlinkGoal(item.goal.id) } }
                                }
                            )
                        }
                    }
                }
            }
        }

        // Personal Records section
        item {
            DatilyCard {
                SectionHeader(
                    title = "Mejores tiempos",
                    subtitle = "Tus marcas en 5 km, 10 km, 21 km y 42 km. Para enlazar una carrera, ábrela en Actividades.",
                    action = {
                        OutlinedButton(onClick = onNavigateToActivities) {
                            Text("Enlazar →", fontSize = 12.sp)
                        }
                    }
                )
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    DatilyFormatters.PR_DISTANCES.forEach { dist ->
                        val pr = prByKey[dist.key]
                        val pace = pr?.let { DatilyFormatters.computePaceForDistance(it.timeSeconds, dist.meters) }
                        val linked = pr?.linkedActivity
                        Surface(
                            color = DatilyColors.SurfaceElevated,
                            shape = RoundedCornerShape(10.dp),
                            border = BorderStroke(1.dp, DatilyColors.Border)
                        ) {
                            Column(
                                modifier = Modifier.fillMaxWidth().padding(12.dp),
                                verticalArrangement = Arrangement.spacedBy(6.dp)
                            ) {
                                Row(
                                    modifier = Modifier.fillMaxWidth(),
                                    horizontalArrangement = Arrangement.SpaceBetween,
                                    verticalAlignment = Alignment.CenterVertically
                                ) {
                                    Text(
                                        dist.label,
                                        color = DatilyColors.AccentBlue,
                                        fontWeight = FontWeight.Bold,
                                        fontSize = 15.sp
                                    )
                                    Row {
                                        TextButton(onClick = { openPrDialog(dist) }) {
                                            Text(if (pr != null) "Editar" else "Añadir", fontSize = 12.sp)
                                        }
                                        if (pr != null) {
                                            TextButton(onClick = { prToDelete = dist }) {
                                                Text("Eliminar", color = DatilyColors.AccentRed, fontSize = 12.sp)
                                            }
                                        }
                                    }
                                }
                                if (pr != null) {
                                    Text(
                                        text = DatilyFormatters.formatDuration(pr.timeSeconds),
                                        color = DatilyColors.TextPrimary,
                                        fontSize = 20.sp,
                                        fontWeight = FontWeight.Bold
                                    )
                                    Text(
                                        text = buildString {
                                            append(DatilyFormatters.formatPace(pace))
                                            pr.recordedDate?.let {
                                                append(" · ")
                                                append(DatilyFormatters.formatFullDate(it))
                                            }
                                        },
                                        color = DatilyColors.TextMuted,
                                        fontSize = 12.sp
                                    )
                                    if (!pr.notes.isNullOrBlank()) {
                                        Text(pr.notes, color = DatilyColors.TextMuted, fontSize = 12.sp)
                                    }
                                    if (linked != null) {
                                        OutlinedButton(onClick = { onOpenActivity(linked.id) }) {
                                            Text("Ver carrera →", color = DatilyColors.AccentBlue, fontSize = 12.sp)
                                        }
                                    }
                                } else {
                                    Text("Sin marca registrada", color = DatilyColors.TextMuted, fontSize = 13.sp)
                                }
                            }
                        }
                    }
                }
            }
        }

        item { Spacer(Modifier.height(16.dp)) }
    }

    // Create / Edit Goal Dialog
    if (showGoalDialog) {
        AlertDialog(
            onDismissRequest = { if (!savingGoal) showGoalDialog = false },
            containerColor = DatilyColors.Surface,
            title = {
                Text(
                    if (editingGoal != null) "Editar objetivo" else "Nuevo objetivo de carrera",
                    color = DatilyColors.TextPrimary,
                    fontWeight = FontWeight.SemiBold
                )
            },
            text = {
                Column(
                    modifier = Modifier.verticalScroll(rememberScrollState()),
                    verticalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    OutlinedTextField(
                        value = goalName,
                        onValueChange = { goalName = it },
                        label = { Text("Nombre (ej. 10K Pamplona)") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                    OutlinedTextField(
                        value = goalDate,
                        onValueChange = { goalDate = it },
                        label = { Text("Fecha (YYYY-MM-DD)") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedTextField(
                            value = goalDistKm,
                            onValueChange = { goalDistKm = it },
                            label = { Text("Distancia (km)") },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                        OutlinedTextField(
                            value = goalTime,
                            onValueChange = { goalTime = it },
                            label = { Text("Tiempo (mm:ss)") },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                    }
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Checkbox(checked = goalPrimary, onCheckedChange = { goalPrimary = it })
                        Text("Objetivo principal", color = DatilyColors.TextPrimary, fontSize = 13.sp)
                    }
                    OutlinedTextField(
                        value = goalNotes,
                        onValueChange = { goalNotes = it },
                        label = { Text("Notas (opcional)") },
                        modifier = Modifier.fillMaxWidth()
                    )
                    if (goalError != null) {
                        Text(goalError!!, color = DatilyColors.AccentRed, fontSize = 12.sp)
                    }
                }
            },
            confirmButton = {
                Button(
                    enabled = !savingGoal,
                    onClick = {
                        val km = DatilyFormatters.parseDecimal(goalDistKm)
                        val secs = DatilyFormatters.parseTimeToSeconds(goalTime)
                        if (goalName.isBlank() || goalDate.trim().length < 10 || km == null || km <= 0 || secs == null || secs <= 0) {
                            goalError = "Completa nombre, fecha (YYYY-MM-DD), distancia válida y tiempo (mm:ss o hh:mm:ss)."
                            return@Button
                        }
                        scope.launch {
                            savingGoal = true
                            goalError = null
                            val distMeters = (km * 10000.0).roundToInt() / 10.0
                            val notes = goalNotes.trim().ifEmpty { null }
                            val res = runCatching {
                                val ed = editingGoal
                                if (ed != null) {
                                    onUpdateGoal(
                                        ed.goal.id,
                                        UpdateRaceGoalPayload(
                                            name = goalName.trim(),
                                            raceDate = goalDate.trim(),
                                            distanceMeters = distMeters,
                                            targetTimeSeconds = secs,
                                            isPrimary = goalPrimary,
                                            status = if (ed.goal.completedActivityId != null) "completed" else ed.goal.status,
                                            completedActivityId = ed.goal.completedActivityId,
                                            notes = notes
                                        )
                                    )
                                } else {
                                    onCreateGoal(
                                        CreateRaceGoalPayload(
                                            name = goalName.trim(),
                                            raceDate = goalDate.trim(),
                                            distanceMeters = distMeters,
                                            targetTimeSeconds = secs,
                                            isPrimary = goalPrimary,
                                            notes = notes
                                        )
                                    )
                                }
                            }
                            savingGoal = false
                            res.onSuccess { showGoalDialog = false }
                                .onFailure { goalError = it.message ?: "Error al guardar" }
                        }
                    }
                ) {
                    Text(if (savingGoal) "Guardando..." else "Guardar")
                }
            },
            dismissButton = {
                TextButton(enabled = !savingGoal, onClick = { showGoalDialog = false }) {
                    Text("Cancelar", color = DatilyColors.TextMuted)
                }
            }
        )
    }

    // Delete Goal Confirm Dialog
    if (goalToDelete != null) {
        ConfirmActionDialog(
            title = "Eliminar objetivo",
            message = "¿Seguro que quieres eliminar \"${goalToDelete!!.goal.name}\"?",
            busy = deletingGoal,
            onConfirm = {
                scope.launch {
                    deletingGoal = true
                    runCatching { onDeleteGoal(goalToDelete!!.goal.id) }
                    deletingGoal = false
                    goalToDelete = null
                }
            },
            onDismiss = { goalToDelete = null }
        )
    }

    // Edit PR Dialog
    if (editingPrDist != null) {
        val dist = editingPrDist!!
        AlertDialog(
            onDismissRequest = { if (!savingPr) editingPrDist = null },
            containerColor = DatilyColors.Surface,
            title = { Text("Mejor tiempo en ${dist.label}", color = DatilyColors.TextPrimary, fontWeight = FontWeight.SemiBold) },
            text = {
                Column(
                    modifier = Modifier.verticalScroll(rememberScrollState()),
                    verticalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    OutlinedTextField(
                        value = prTimeText,
                        onValueChange = { prTimeText = it },
                        label = { Text("Tiempo (mm:ss o hh:mm:ss)") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                    OutlinedTextField(
                        value = prDateText,
                        onValueChange = { prDateText = it },
                        label = { Text("Fecha (YYYY-MM-DD, opcional)") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                    OutlinedTextField(
                        value = prNotesText,
                        onValueChange = { prNotesText = it },
                        label = { Text("Notas (opcional)") },
                        modifier = Modifier.fillMaxWidth()
                    )
                    TextButton(
                        enabled = !savingPr,
                        onClick = {
                            editingPrDist = null
                            onNavigateToActivities()
                        }
                    ) {
                        Text("Enlazar actividad desde Actividades →", color = DatilyColors.AccentBlue, fontSize = 12.sp)
                    }
                    if (prError != null) {
                        Text(prError!!, color = DatilyColors.AccentRed, fontSize = 12.sp)
                    }
                }
            },
            confirmButton = {
                Button(
                    enabled = !savingPr,
                    onClick = {
                        val secs = DatilyFormatters.parseTimeToSeconds(prTimeText)
                        if (secs == null || secs <= 0) {
                            prError = "Introduce un tiempo válido (mm:ss o hh:mm:ss)."
                            return@Button
                        }
                        val payload = UpsertPersonalRecordPayload(
                            timeSeconds = secs,
                            recordedDate = prDateText.trim().ifEmpty { null },
                            activityId = null,
                            notes = prNotesText.trim().ifEmpty { null }
                        )
                        scope.launch {
                            savingPr = true
                            prError = null
                            val res = runCatching { onUpsertPr(dist.key, payload) }
                            savingPr = false
                            res.onSuccess { editingPrDist = null }
                                .onFailure { prError = it.message ?: "No se pudo guardar" }
                        }
                    }
                ) {
                    Text(if (savingPr) "Guardando..." else "Guardar")
                }
            },
            dismissButton = {
                TextButton(enabled = !savingPr, onClick = { editingPrDist = null }) {
                    Text("Cancelar", color = DatilyColors.TextMuted)
                }
            }
        )
    }

    // Delete PR Confirm Dialog
    if (prToDelete != null) {
        ConfirmActionDialog(
            title = "Eliminar marca ${prToDelete!!.label}",
            message = "¿Seguro que quieres borrar tu marca personal de ${prToDelete!!.label}?",
            busy = deletingPr,
            onConfirm = {
                scope.launch {
                    deletingPr = true
                    runCatching { onDeletePr(prToDelete!!.key) }
                    deletingPr = false
                    prToDelete = null
                }
            },
            onDismiss = { prToDelete = null }
        )
    }
}

@Composable
private fun RaceGoalCard(
    item: RaceGoalProgress,
    onEdit: () -> Unit,
    onDelete: () -> Unit,
    onOpenActivity: (String) -> Unit,
    onUnlink: () -> Unit
) {
    val g = item.goal
    Surface(
        color = DatilyColors.SurfaceElevated,
        shape = RoundedCornerShape(12.dp),
        border = BorderStroke(1.dp, if (g.isPrimary) DatilyColors.AccentBlue.copy(alpha = 0.5f) else DatilyColors.Border)
    ) {
        Column(modifier = Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Column(modifier = Modifier.weight(1f)) {
                    Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
                        Text(g.name, color = DatilyColors.TextPrimary, fontSize = 15.sp, fontWeight = FontWeight.Bold)
                        if (g.isPrimary) MiniTag("Principal", DatilyColors.AccentBlue)
                    }
                    Text(
                        "${DatilyFormatters.formatDistanceKm(g.distanceMeters)} · ${DatilyFormatters.formatFullDate(g.raceDate)} · ${
                            when {
                                item.daysRemaining == 0 -> "Hoy"
                                item.daysRemaining > 0 -> "en ${item.daysRemaining}d"
                                else -> "hace ${abs(item.daysRemaining)}d"
                            }
                        }",
                        color = DatilyColors.TextMuted,
                        fontSize = 12.sp
                    )
                }
            }

            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                MetricCell(
                    "Objetivo",
                    DatilyFormatters.formatDuration(g.targetTimeSeconds),
                    DatilyFormatters.formatPace(item.targetPaceSecPerKm),
                    modifier = Modifier.weight(1f)
                )
                if (item.linkedActivity != null) {
                    MetricCell(
                        "Resultado",
                        DatilyFormatters.formatDuration(item.linkedActivity.movingSeconds),
                        DatilyFormatters.formatPace(item.linkedActivity.avgPaceSecPerKm),
                        modifier = Modifier.weight(1f)
                    )
                    MetricCell(
                        "Brecha",
                        DatilyFormatters.formatSignedGap(item.linkedTimeGapSeconds),
                        valueColor = if ((item.linkedTimeGapSeconds ?: 1.0) <= 0) DatilyColors.AccentGreen else DatilyColors.AccentOrange,
                        modifier = Modifier.weight(1f)
                    )
                } else {
                    MetricCell(
                        "Estimación",
                        item.currentEstimate?.let { DatilyFormatters.formatDuration(it.estimatedSeconds.roundToInt()) } ?: "—",
                        modifier = Modifier.weight(1f)
                    )
                    MetricCell(
                        "Brecha",
                        DatilyFormatters.formatSignedGap(item.gapSeconds),
                        valueColor = if ((item.gapSeconds ?: 1.0) <= 0) DatilyColors.AccentGreen else DatilyColors.AccentOrange,
                        modifier = Modifier.weight(1f)
                    )
                }
            }

            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                if (item.linkedActivity != null) {
                    OutlinedButton(onClick = { onOpenActivity(item.linkedActivity.id) }) {
                        Text("Ver carrera →", color = DatilyColors.AccentBlue, fontSize = 12.sp)
                    }
                } else {
                    Spacer(Modifier.height(1.dp))
                }
                Row {
                    if (item.linkedActivity != null) {
                        TextButton(onClick = onUnlink) {
                            Text("Desenlazar", color = DatilyColors.AccentOrange, fontSize = 12.sp)
                        }
                    }
                    TextButton(onClick = onEdit) {
                        Text("Editar", fontSize = 12.sp)
                    }
                    TextButton(onClick = onDelete) {
                        Text("Eliminar", color = DatilyColors.AccentRed, fontSize = 12.sp)
                    }
                }
            }
        }
    }
}
