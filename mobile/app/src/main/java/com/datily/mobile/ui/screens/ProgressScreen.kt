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
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.Checkbox
import androidx.compose.material3.FilterChip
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
import com.datily.mobile.data.CreateGearPayload
import com.datily.mobile.data.DatilyFormatters
import com.datily.mobile.data.GearItem
import com.datily.mobile.data.TrainingLoadPoint
import com.datily.mobile.data.UpdateGearPayload
import com.datily.mobile.ui.components.ConfirmActionDialog
import com.datily.mobile.ui.components.DatilyCard
import com.datily.mobile.ui.components.MiniTag
import com.datily.mobile.ui.components.ProgressBar
import com.datily.mobile.ui.components.SectionHeader
import com.datily.mobile.ui.components.TrainingLoadChart
import com.datily.mobile.ui.theme.DatilyColors
import kotlinx.coroutines.launch
import kotlin.math.min
import kotlin.math.roundToInt

private val LOAD_WINDOWS = listOf(30, 90, 180, 365)

@Composable
fun ProgressScreen(
    trainingLoad: List<TrainingLoadPoint>,
    loadDays: Int,
    onChangeLoadDays: (Int) -> Unit,
    gear: List<GearItem>,
    onCreateGear: suspend (CreateGearPayload) -> Unit,
    onUpdateGear: suspend (String, UpdateGearPayload) -> Unit,
    onDeleteGear: suspend (String) -> Unit
) {
    val scope = rememberCoroutineScope()

    var showGearDialog by remember { mutableStateOf(false) }
    var editingGear by remember { mutableStateOf<GearItem?>(null) }
    var shoeName by remember { mutableStateOf("") }
    var shoeBrand by remember { mutableStateOf("") }
    var shoeMaxKm by remember { mutableStateOf("700") }
    var shoeInitialKm by remember { mutableStateOf("0") }
    var shoeDefault by remember { mutableStateOf(false) }
    var shoeRetired by remember { mutableStateOf(false) }
    var gearError by remember { mutableStateOf<String?>(null) }
    var savingGear by remember { mutableStateOf(false) }
    var gearToDelete by remember { mutableStateOf<GearItem?>(null) }
    var deletingGear by remember { mutableStateOf(false) }

    fun openNewGear() {
        editingGear = null
        shoeName = ""
        shoeBrand = ""
        shoeMaxKm = "700"
        shoeInitialKm = "0"
        shoeDefault = false
        shoeRetired = false
        gearError = null
        showGearDialog = true
    }

    fun openEditGear(item: GearItem) {
        editingGear = item
        shoeName = item.name
        shoeBrand = item.brand.orEmpty()
        shoeMaxKm = item.maxDistanceKm.roundToInt().toString()
        shoeInitialKm = item.initialDistanceKm.roundToInt().toString()
        shoeDefault = item.isDefault
        shoeRetired = item.retired
        gearError = null
        showGearDialog = true
    }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(14.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        // CTL / ATL / TSB Chart
        item {
            DatilyCard {
                SectionHeader(
                    title = "Fitness, Fatiga y Forma",
                    subtitle = "Carga crónica (CTL 42d), aguda (ATL 7d) y frescura (TSB)."
                )
                Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    LOAD_WINDOWS.forEach { d ->
                        FilterChip(
                            selected = loadDays == d,
                            onClick = { onChangeLoadDays(d) },
                            label = { Text("${d}d", fontSize = 12.sp) }
                        )
                    }
                }
                TrainingLoadChart(points = trainingLoad)
            }
        }

        // Gear / Shoes section
        item {
            DatilyCard {
                SectionHeader(
                    title = "Zapatillas",
                    subtitle = "Control de kilometraje acumulado y avisos de desgaste.",
                    action = {
                        Button(onClick = { openNewGear() }) {
                            Text("+ Añadir", fontSize = 12.sp)
                        }
                    }
                )
                if (gear.isEmpty()) {
                    Text("Todavía no has registrado zapatillas.", color = DatilyColors.TextMuted, fontSize = 13.sp)
                } else {
                    Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                        gear.forEach { item ->
                            val pct = if (item.maxDistanceKm > 0) {
                                min(100.0, (item.totalDistanceKm / item.maxDistanceKm) * 100.0)
                            } else 0.0
                            val worn = pct >= 85.0
                            Surface(
                                color = DatilyColors.SurfaceElevated,
                                shape = RoundedCornerShape(10.dp),
                                border = BorderStroke(1.dp, DatilyColors.Border)
                            ) {
                                Column(
                                    modifier = Modifier.padding(12.dp),
                                    verticalArrangement = Arrangement.spacedBy(6.dp)
                                ) {
                                    Row(
                                        modifier = Modifier.fillMaxWidth(),
                                        horizontalArrangement = Arrangement.SpaceBetween,
                                        verticalAlignment = Alignment.CenterVertically
                                    ) {
                                        Column(modifier = Modifier.weight(1f)) {
                                            Text(item.name, color = DatilyColors.TextPrimary, fontWeight = FontWeight.SemiBold, fontSize = 14.sp)
                                            if (!item.brand.isNullOrBlank()) {
                                                Text(item.brand, color = DatilyColors.TextMuted, fontSize = 12.sp)
                                            }
                                        }
                                        Text(
                                            text = "${item.totalDistanceKm.roundToInt()} / ${item.maxDistanceKm.roundToInt()} km (${pct.roundToInt()}%)",
                                            color = if (worn && !item.retired) DatilyColors.AccentRed else DatilyColors.TextPrimary,
                                            fontSize = 12.sp,
                                            fontWeight = FontWeight.SemiBold
                                        )
                                    }

                                    Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                                        if (item.isDefault) MiniTag("Por defecto", DatilyColors.AccentBlue)
                                        if (item.retired) MiniTag("Retiradas", DatilyColors.TextMuted)
                                        if (worn && !item.retired) MiniTag("Revisar desgaste", DatilyColors.AccentRed)
                                    }

                                    ProgressBar(
                                        fraction = (pct / 100.0).toFloat(),
                                        color = if (worn) DatilyColors.AccentRed else DatilyColors.AccentBlue
                                    )

                                    Row(
                                        modifier = Modifier.fillMaxWidth(),
                                        horizontalArrangement = Arrangement.End
                                    ) {
                                        TextButton(onClick = { openEditGear(item) }) {
                                            Text("Editar", fontSize = 12.sp)
                                        }
                                        TextButton(onClick = { gearToDelete = item }) {
                                            Text("Eliminar", color = DatilyColors.AccentRed, fontSize = 12.sp)
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        item { Spacer(Modifier.height(16.dp)) }
    }

    // Create / Edit Gear Dialog
    if (showGearDialog) {
        AlertDialog(
            onDismissRequest = { if (!savingGear) showGearDialog = false },
            containerColor = DatilyColors.Surface,
            title = {
                Text(
                    if (editingGear != null) "Editar zapatillas" else "Añadir zapatillas",
                    color = DatilyColors.TextPrimary,
                    fontWeight = FontWeight.SemiBold
                )
            },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedTextField(
                        value = shoeName,
                        onValueChange = { shoeName = it },
                        label = { Text("Nombre (ej. Vaporfly 3)") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                    OutlinedTextField(
                        value = shoeBrand,
                        onValueChange = { shoeBrand = it },
                        label = { Text("Marca (opcional)") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedTextField(
                            value = shoeMaxKm,
                            onValueChange = { shoeMaxKm = it },
                            label = { Text("Km máximos") },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                        OutlinedTextField(
                            value = shoeInitialKm,
                            onValueChange = { shoeInitialKm = it },
                            label = { Text("Km iniciales") },
                            singleLine = true,
                            modifier = Modifier.weight(1f)
                        )
                    }
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Checkbox(checked = shoeDefault, onCheckedChange = { shoeDefault = it })
                        Text("Por defecto", color = DatilyColors.TextPrimary, fontSize = 13.sp)
                    }
                    if (editingGear != null) {
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Checkbox(checked = shoeRetired, onCheckedChange = { shoeRetired = it })
                            Text("Retiradas", color = DatilyColors.TextPrimary, fontSize = 13.sp)
                        }
                    }
                    if (gearError != null) {
                        Text(gearError!!, color = DatilyColors.AccentRed, fontSize = 12.sp)
                    }
                }
            },
            confirmButton = {
                Button(
                    enabled = !savingGear,
                    onClick = {
                        val maxKm = DatilyFormatters.parseDecimal(shoeMaxKm)
                        val initKm = DatilyFormatters.parseDecimal(shoeInitialKm) ?: 0.0
                        if (shoeName.isBlank() || maxKm == null || maxKm <= 0 || initKm < 0) {
                            gearError = "Introduce un nombre válido, km máximos positivos y km iniciales ≥ 0."
                            return@Button
                        }
                        scope.launch {
                            savingGear = true
                            gearError = null
                            val res = runCatching {
                                val ed = editingGear
                                if (ed != null) {
                                    onUpdateGear(
                                        ed.id,
                                        UpdateGearPayload(
                                            name = shoeName.trim(),
                                            brand = shoeBrand.trim().ifEmpty { null },
                                            maxDistanceKm = maxKm,
                                            initialDistanceKm = initKm,
                                            isDefault = shoeDefault,
                                            retired = shoeRetired
                                        )
                                    )
                                } else {
                                    onCreateGear(
                                        CreateGearPayload(
                                            name = shoeName.trim(),
                                            brand = shoeBrand.trim().ifEmpty { null },
                                            maxDistanceKm = maxKm,
                                            initialDistanceKm = initKm,
                                            isDefault = shoeDefault
                                        )
                                    )
                                }
                            }
                            savingGear = false
                            res.onSuccess { showGearDialog = false }
                                .onFailure { gearError = it.message ?: "No se pudieron guardar las zapatillas." }
                        }
                    }
                ) {
                    Text(if (savingGear) "Guardando..." else "Guardar")
                }
            },
            dismissButton = {
                TextButton(enabled = !savingGear, onClick = { showGearDialog = false }) {
                    Text("Cancelar", color = DatilyColors.TextMuted)
                }
            }
        )
    }

    if (gearToDelete != null) {
        ConfirmActionDialog(
            title = "Eliminar zapatillas",
            message = "¿Seguro que quieres eliminar \"${gearToDelete!!.name}\"?",
            busy = deletingGear,
            onConfirm = {
                scope.launch {
                    deletingGear = true
                    runCatching { onDeleteGear(gearToDelete!!.id) }
                    deletingGear = false
                    gearToDelete = null
                }
            },
            onDismiss = { gearToDelete = null }
        )
    }
}
