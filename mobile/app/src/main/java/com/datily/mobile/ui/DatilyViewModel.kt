package com.datily.mobile.ui

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.datily.mobile.data.ActivitiesQuery
import com.datily.mobile.data.ActivitySummary
import com.datily.mobile.data.AthleteHeartRateProfile
import com.datily.mobile.data.ConnectionSettings
import com.datily.mobile.data.CreateGearPayload
import com.datily.mobile.data.CreateRaceGoalPayload
import com.datily.mobile.data.DailyHealthRow
import com.datily.mobile.data.DatilyApiClient
import com.datily.mobile.data.GearItem
import com.datily.mobile.data.HealthStatus
import com.datily.mobile.data.PersonalRecordSummary
import com.datily.mobile.data.RaceGoalProgress
import com.datily.mobile.data.SettingsStore
import com.datily.mobile.data.TrainingLoadPoint
import com.datily.mobile.data.UpdateGearPayload
import com.datily.mobile.data.UpdateRaceGoalPayload
import com.datily.mobile.data.UpsertPersonalRecordPayload
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

enum class MainTab(val label: String) {
    TODAY("Hoy"),
    ACTIVITIES("Actividades"),
    GOALS("Objetivos"),
    PROGRESS("Progreso")
}

data class DatilyUiState(
    val settings: ConnectionSettings = ConnectionSettings(),
    val health: HealthStatus? = null,
    val recentActivities: List<ActivitySummary> = emptyList(),
    val loadDays: Int = 90,
    val trainingLoad: List<TrainingLoadPoint> = emptyList(),
    val dailyHealth: List<DailyHealthRow> = emptyList(),
    val raceGoals: List<RaceGoalProgress> = emptyList(),
    val personalRecords: List<PersonalRecordSummary> = emptyList(),
    val gear: List<GearItem> = emptyList(),
    val hrProfile: AthleteHeartRateProfile? = null,
    val isRefreshing: Boolean = false,
    val isSyncing: Boolean = false,
    val statusMessage: String? = null,
    val syncVersion: Int = 0
)

class DatilyViewModel(application: Application) : AndroidViewModel(application) {
    private val settingsStore = SettingsStore(application)
    val apiClient = DatilyApiClient()

    private val _uiState = MutableStateFlow(DatilyUiState())
    val uiState: StateFlow<DatilyUiState> = _uiState.asStateFlow()

    init {
        viewModelScope.launch {
            val saved = settingsStore.settingsFlow.first()
            apiClient.updateBaseUrl(saved.apiBaseUrl)
            _uiState.update { it.copy(settings = saved) }
            refreshAll(saved.apiBaseUrl)
        }
    }

    fun dismissStatusMessage() {
        _uiState.update { it.copy(statusMessage = null) }
    }

    fun saveSettings(apiBaseUrl: String, syncSecret: String, onDone: () -> Unit = {}) {
        viewModelScope.launch {
            val normalized = DatilyApiClient.normalizeBaseUrl(apiBaseUrl)
            settingsStore.save(normalized, syncSecret)
            apiClient.updateBaseUrl(normalized)
            _uiState.update {
                it.copy(
                    settings = ConnectionSettings(normalized, syncSecret.trim()),
                    statusMessage = null
                )
            }
            onDone()
            refreshAll(normalized)
        }
    }

    suspend fun testConnection(apiBaseUrl: String): Result<HealthStatus> = runCatching {
        val tempClient = DatilyApiClient(DatilyApiClient.normalizeBaseUrl(apiBaseUrl))
        tempClient.fetchHealth()
    }

    fun refreshAll(overrideUrl: String? = null, days: Int = _uiState.value.loadDays) {
        viewModelScope.launch {
            overrideUrl?.let { apiClient.updateBaseUrl(it) }
            _uiState.update { it.copy(isRefreshing = true) }
            try {
                val health = apiClient.fetchHealth()
                _uiState.update { it.copy(health = health, statusMessage = null) }
                if (health.dbConfigured) {
                    coroutineScope {
                        val actsDef = async { apiClient.fetchActivities(ActivitiesQuery(limit = 30)) }
                        val loadDef = async { apiClient.fetchTrainingLoad(days) }
                        val healthDef = async { apiClient.fetchDailyHealth(30) }
                        val goalsDef = async { apiClient.fetchRaceGoals(90) }
                        val prsDef = async { apiClient.fetchPersonalRecords() }
                        val gearDef = async { apiClient.fetchGear() }
                        val hrDef = async { apiClient.fetchHrProfile() }

                        val acts = actsDef.await()
                        val load = loadDef.await()
                        val daily = healthDef.await()
                        val goals = goalsDef.await()
                        val prs = prsDef.await()
                        val gear = gearDef.await()
                        val hr = hrDef.await()

                        _uiState.update {
                            it.copy(
                                recentActivities = acts.items,
                                loadDays = days,
                                trainingLoad = load,
                                dailyHealth = daily,
                                raceGoals = goals,
                                personalRecords = prs,
                                gear = gear,
                                hrProfile = hr,
                                syncVersion = it.syncVersion + 1
                            )
                        }
                    }
                }
            } catch (e: Exception) {
                _uiState.update {
                    it.copy(
                        health = null,
                        statusMessage = "API no accesible (${e.message ?: "error"}). Revisa Ajustes de conexión."
                    )
                }
            } finally {
                _uiState.update { it.copy(isRefreshing = false) }
            }
        }
    }

    fun changeLoadDays(days: Int) {
        _uiState.update { it.copy(loadDays = days) }
        viewModelScope.launch {
            try {
                val load = apiClient.fetchTrainingLoad(days)
                _uiState.update { it.copy(trainingLoad = load) }
            } catch (e: Exception) {
                _uiState.update { it.copy(statusMessage = "Error cargando CTL/ATL: ${e.message}") }
            }
        }
    }

    fun triggerSync() {
        viewModelScope.launch {
            _uiState.update { it.copy(isSyncing = true, statusMessage = null) }
            try {
                val res = apiClient.triggerSync(_uiState.value.settings.syncSecret)
                val msg = res.warning ?: "Sincronizado: ${res.activitiesImported} actividades nuevas, ${res.healthDaysUpdated} días de salud."
                _uiState.update { it.copy(statusMessage = msg) }
                refreshAll()
            } catch (e: Exception) {
                _uiState.update { it.copy(statusMessage = "Error al sincronizar: ${e.message}") }
            } finally {
                _uiState.update { it.copy(isSyncing = false) }
            }
        }
    }

    suspend fun refreshGoals() {
        val goals = apiClient.fetchRaceGoals(90)
        _uiState.update { it.copy(raceGoals = goals) }
    }

    suspend fun refreshPersonalRecords() {
        val prs = apiClient.fetchPersonalRecords()
        _uiState.update { it.copy(personalRecords = prs) }
    }

    suspend fun refreshGear() {
        val gear = apiClient.fetchGear()
        _uiState.update { it.copy(gear = gear) }
    }

    suspend fun createRaceGoal(payload: CreateRaceGoalPayload) {
        apiClient.createRaceGoal(payload)
        refreshGoals()
    }

    suspend fun updateRaceGoal(id: String, payload: UpdateRaceGoalPayload) {
        apiClient.updateRaceGoal(id, payload)
        refreshGoals()
    }

    suspend fun deleteRaceGoal(id: String) {
        apiClient.deleteRaceGoal(id)
        refreshGoals()
    }

    suspend fun linkRaceGoal(goalId: String, activityId: String) {
        apiClient.linkRaceGoalActivity(goalId, activityId)
        refreshGoals()
    }

    suspend fun unlinkRaceGoal(goalId: String) {
        apiClient.unlinkRaceGoalActivity(goalId)
        refreshGoals()
    }

    suspend fun upsertPersonalRecord(distanceKey: String, payload: UpsertPersonalRecordPayload) {
        apiClient.upsertPersonalRecord(distanceKey, payload)
        refreshPersonalRecords()
    }

    suspend fun deletePersonalRecord(distanceKey: String) {
        apiClient.deletePersonalRecord(distanceKey)
        refreshPersonalRecords()
    }

    suspend fun createGear(payload: CreateGearPayload) {
        apiClient.createGear(payload)
        refreshGear()
    }

    suspend fun updateGear(id: String, payload: UpdateGearPayload) {
        apiClient.updateGear(id, payload)
        refreshGear()
    }

    suspend fun deleteGear(id: String) {
        apiClient.deleteGear(id)
        refreshGear()
    }
}
