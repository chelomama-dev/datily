package com.datily.mobile.ui

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.DirectionsRun
import androidx.compose.material.icons.automirrored.filled.ShowChart
import androidx.compose.material.icons.filled.EmojiEvents
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material.icons.filled.Sync
import androidx.compose.material.icons.filled.Today
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import com.datily.mobile.R
import com.datily.mobile.data.DatilyFormatters
import com.datily.mobile.ui.components.StatusPill
import com.datily.mobile.ui.screens.ActivitiesScreen
import com.datily.mobile.ui.screens.ActivityDetailScreen
import com.datily.mobile.ui.screens.GoalsScreen
import com.datily.mobile.ui.screens.ProgressScreen
import com.datily.mobile.ui.screens.SettingsDialog
import com.datily.mobile.ui.screens.TodayScreen
import com.datily.mobile.ui.theme.DatilyColors

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun DatilyApp(viewModel: DatilyViewModel = viewModel()) {
    val state by viewModel.uiState.collectAsStateWithLifecycle()
    var currentTab by remember { mutableStateOf(MainTab.TODAY) }
    var selectedActivityId by remember { mutableStateOf<String?>(null) }
    var showSettings by remember { mutableStateOf(false) }

    Scaffold(
        containerColor = DatilyColors.Background,
        topBar = {
            TopAppBar(
                colors = TopAppBarDefaults.topAppBarColors(
                    containerColor = DatilyColors.Surface,
                    titleContentColor = DatilyColors.TextPrimary
                ),
                title = {
                    Row(
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.spacedBy(8.dp)
                    ) {
                        Image(
                            painter = painterResource(id = R.drawable.datily_logo),
                            contentDescription = "Datily",
                            modifier = Modifier
                                .size(30.dp)
                                .clip(RoundedCornerShape(8.dp))
                        )
                        Text("Datily", fontWeight = FontWeight.Bold, fontSize = 19.sp)
                        StatusPill(
                            text = if (state.health?.status == "ok") "Conectada" else "Sin conexión",
                            tone = if (state.health?.status == "ok") DatilyFormatters.StatusTone.GOOD else DatilyFormatters.StatusTone.WARN
                        )
                    }
                },
                actions = {
                    IconButton(
                        enabled = !state.isRefreshing,
                        onClick = { viewModel.refreshAll() }
                    ) {
                        if (state.isRefreshing) {
                            CircularProgressIndicator(modifier = Modifier.size(18.dp), strokeWidth = 2.dp, color = DatilyColors.AccentBlue)
                        } else {
                            Icon(Icons.Default.Refresh, contentDescription = "Recargar", tint = DatilyColors.TextMuted)
                        }
                    }
                    IconButton(
                        enabled = !state.isSyncing && state.health != null,
                        onClick = { viewModel.triggerSync() }
                    ) {
                        if (state.isSyncing) {
                            CircularProgressIndicator(modifier = Modifier.size(18.dp), strokeWidth = 2.dp, color = DatilyColors.AccentGreen)
                        } else {
                            Icon(Icons.Default.Sync, contentDescription = "Sincronizar Garmin", tint = DatilyColors.AccentBlue)
                        }
                    }
                    IconButton(onClick = { showSettings = true }) {
                        Icon(Icons.Default.Settings, contentDescription = "Ajustes", tint = DatilyColors.TextMuted)
                    }
                }
            )
        },
        bottomBar = {
            NavigationBar(
                containerColor = DatilyColors.Surface,
                tonalElevation = 0.dp
            ) {
                MainTab.entries.forEach { tab ->
                    val selected = currentTab == tab && selectedActivityId == null
                    val icon = when (tab) {
                        MainTab.TODAY -> Icons.Default.Today
                        MainTab.ACTIVITIES -> Icons.AutoMirrored.Filled.DirectionsRun
                        MainTab.GOALS -> Icons.Default.EmojiEvents
                        MainTab.PROGRESS -> Icons.AutoMirrored.Filled.ShowChart
                    }
                    NavigationBarItem(
                        selected = selected,
                        onClick = {
                            selectedActivityId = null
                            currentTab = tab
                        },
                        icon = { Icon(icon, contentDescription = tab.label) },
                        label = { Text(tab.label, fontSize = 11.sp) },
                        colors = NavigationBarItemDefaults.colors(
                            selectedIconColor = DatilyColors.AccentBlue,
                            selectedTextColor = DatilyColors.AccentBlue,
                            unselectedIconColor = DatilyColors.TextMuted,
                            unselectedTextColor = DatilyColors.TextMuted,
                            indicatorColor = DatilyColors.SurfaceElevated
                        )
                    )
                }
            }
        }
    ) { innerPadding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(innerPadding)
        ) {
            if (state.statusMessage != null) {
                Surface(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(horizontal = 14.dp, vertical = 8.dp),
                    color = DatilyColors.SurfaceElevated,
                    shape = RoundedCornerShape(10.dp),
                    border = BorderStroke(1.dp, DatilyColors.Border)
                ) {
                    Row(
                        modifier = Modifier.fillMaxWidth().padding(horizontal = 12.dp, vertical = 8.dp),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Text(
                            text = state.statusMessage!!,
                            color = DatilyColors.TextPrimary,
                            fontSize = 12.sp,
                            modifier = Modifier.weight(1f)
                        )
                        TextButton(onClick = { viewModel.dismissStatusMessage() }) {
                            Text("OK", fontSize = 12.sp)
                        }
                    }
                }
            }

            Box(modifier = Modifier.weight(1f).fillMaxWidth()) {
                val activeId = selectedActivityId
                if (activeId != null) {
                    ActivityDetailScreen(
                        activityId = activeId,
                        apiClient = viewModel.apiClient,
                        hrProfile = state.hrProfile,
                        raceGoals = state.raceGoals,
                        personalRecords = state.personalRecords,
                        onLinkGoal = { gId, aId -> viewModel.linkRaceGoal(gId, aId) },
                        onUnlinkGoal = { gId -> viewModel.unlinkRaceGoal(gId) },
                        onUpsertPr = { k, p -> viewModel.upsertPersonalRecord(k, p) },
                        onDeletePr = { viewModel.deletePersonalRecord(it) },
                        onNavigateToGoals = {
                            selectedActivityId = null
                            currentTab = MainTab.GOALS
                        },
                        onBack = { selectedActivityId = null }
                    )
                } else {
                    when (currentTab) {
                        MainTab.TODAY -> TodayScreen(
                            state = state,
                            onOpenActivity = { id ->
                                selectedActivityId = id
                                currentTab = MainTab.ACTIVITIES
                            },
                            onNavigate = { tab ->
                                selectedActivityId = null
                                currentTab = tab
                            }
                        )
                        MainTab.ACTIVITIES -> ActivitiesScreen(
                            apiClient = viewModel.apiClient,
                            refreshKey = state.syncVersion,
                            onSelectActivity = { id -> selectedActivityId = id }
                        )
                        MainTab.GOALS -> GoalsScreen(
                            raceGoals = state.raceGoals,
                            personalRecords = state.personalRecords,
                            onCreateGoal = { viewModel.createRaceGoal(it) },
                            onUpdateGoal = { id, p -> viewModel.updateRaceGoal(id, p) },
                            onDeleteGoal = { viewModel.deleteRaceGoal(it) },
                            onUnlinkGoal = { viewModel.unlinkRaceGoal(it) },
                            onUpsertPr = { k, p -> viewModel.upsertPersonalRecord(k, p) },
                            onDeletePr = { viewModel.deletePersonalRecord(it) },
                            onOpenActivity = { id ->
                                selectedActivityId = id
                                currentTab = MainTab.ACTIVITIES
                            },
                            onNavigateToActivities = {
                                selectedActivityId = null
                                currentTab = MainTab.ACTIVITIES
                            }
                        )
                        MainTab.PROGRESS -> ProgressScreen(
                            trainingLoad = state.trainingLoad,
                            loadDays = state.loadDays,
                            onChangeLoadDays = { viewModel.changeLoadDays(it) },
                            gear = state.gear,
                            onCreateGear = { viewModel.createGear(it) },
                            onUpdateGear = { id, p -> viewModel.updateGear(id, p) },
                            onDeleteGear = { viewModel.deleteGear(it) }
                        )
                    }
                }
            }
        }
    }

    if (showSettings) {
        SettingsDialog(
            current = state.settings,
            onTestConnection = { url -> viewModel.testConnection(url) },
            onSave = { url, secret ->
                viewModel.saveSettings(url, secret) { showSettings = false }
            },
            onDismiss = { showSettings = false }
        )
    }
}
