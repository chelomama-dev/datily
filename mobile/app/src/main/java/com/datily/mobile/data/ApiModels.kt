package com.datily.mobile.data

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
data class HealthStatus(
    val status: String,
    val service: String = "Datily.Api",
    val garminConfigured: Boolean = false,
    val dbConfigured: Boolean = false,
    val storageConfigured: Boolean = false,
    val timestamp: String = ""
)

@Serializable
data class ActivitySummary(
    val id: String,
    val garminActivityId: String = "",
    val name: String,
    val sportType: String = "running",
    val workoutCategory: String? = null,
    val startedAt: String,
    val elapsedSeconds: Int = 0,
    val movingSeconds: Int = 0,
    val distanceMeters: Double = 0.0,
    val elevationGainMeters: Double? = null,
    val elevationLossMeters: Double? = null,
    val avgPaceSecPerKm: Double? = null,
    val gapSecPerKm: Double? = null,
    val avgHr: Int? = null,
    val maxHr: Int? = null,
    val avgCadence: Int? = null,
    val avgPowerWatts: Int? = null,
    val calories: Int? = null,
    val trimp: Double? = null,
    val aerobicDecouplingPct: Double? = null,
    val primaryHrZone: Int? = null,
    val primaryHrZoneSeconds: Double? = null,
    val primaryHrZonePct: Double? = null,
    val startLat: Double? = null,
    val startLon: Double? = null
)

data class ActivitiesQuery(
    val limit: Int = 35,
    val cursor: String? = null,
    val search: String? = null,
    val sportType: String? = null,
    val primaryHrZone: Int? = null,
    val fromDate: String? = null,
    val toDate: String? = null,
    val minDistanceMeters: Double? = null,
    val maxDistanceMeters: Double? = null,
    val minAvgHr: Int? = null,
    val maxAvgHr: Int? = null,
    val minPaceSecPerKm: Double? = null,
    val maxPaceSecPerKm: Double? = null,
    val minElevationGainMeters: Double? = null,
    val maxElevationGainMeters: Double? = null
)

@Serializable
data class PagedActivitiesResponse(
    val items: List<ActivitySummary> = emptyList(),
    val nextCursor: String? = null,
    val hasMore: Boolean = false,
    val totalCount: Int = 0
)

@Serializable
data class ActivityLap(
    val lapIndex: Int,
    val distanceMeters: Double,
    val elapsedSeconds: Int,
    val avgPaceSecPerKm: Double? = null,
    val avgHr: Int? = null,
    val maxHr: Int? = null,
    val avgCadence: Int? = null,
    val elevationGainMeters: Double? = null
)

@Serializable
data class ActivityBestEffort(
    val effortName: String,
    val distanceMeters: Double,
    val elapsedSeconds: Int,
    val avgHr: Int? = null,
    val achievedAt: String = ""
)

@Serializable
data class ActivityDetailResponse(
    val activity: ActivitySummary,
    val laps: List<ActivityLap> = emptyList(),
    val bestEfforts: List<ActivityBestEffort> = emptyList()
)

data class ActivityStreams(
    val sampleCount: Int,
    val timestamps: List<Double>,
    val lat: List<Double?>,
    val lon: List<Double?>,
    val altitude: List<Double?>,
    val distance: List<Double?>,
    val speed: List<Double?>,
    val heartRate: List<Double?>,
    val cadence: List<Double?>,
    val power: List<Double?>
)

@Serializable
data class GearItem(
    val id: String,
    val name: String,
    val brand: String? = null,
    val model: String? = null,
    @SerialName("max_distance_km") val maxDistanceKm: Double = 700.0,
    @SerialName("initial_distance_km") val initialDistanceKm: Double = 0.0,
    @SerialName("total_distance_km") val totalDistanceKm: Double = 0.0,
    @SerialName("is_default") val isDefault: Boolean = false,
    val retired: Boolean = false,
    @SerialName("purchased_at") val purchasedAt: String? = null,
    val notes: String? = null
)

@Serializable
data class CreateGearPayload(
    val name: String,
    val brand: String? = null,
    val model: String? = null,
    val maxDistanceKm: Double = 700.0,
    val initialDistanceKm: Double = 0.0,
    val isDefault: Boolean = false,
    val notes: String? = null
)

@Serializable
data class UpdateGearPayload(
    val name: String,
    val brand: String? = null,
    val model: String? = null,
    val maxDistanceKm: Double = 700.0,
    val initialDistanceKm: Double = 0.0,
    val isDefault: Boolean = false,
    val retired: Boolean = false,
    val notes: String? = null
)

@Serializable
data class TrainingLoadPoint(
    val date: String,
    @SerialName("daily_trimp") val dailyTrimp: Double = 0.0,
    val ctl: Double = 0.0,
    val atl: Double = 0.0,
    val tsb: Double = 0.0
)

@Serializable
data class DailyHealthRow(
    val date: String,
    @SerialName("resting_hr") val restingHr: Int? = null,
    @SerialName("hrv_avg_ms") val hrvAvgMs: Double? = null,
    @SerialName("hrv_status") val hrvStatus: String? = null,
    @SerialName("sleep_seconds") val sleepSeconds: Int? = null,
    @SerialName("sleep_score") val sleepScore: Int? = null,
    @SerialName("body_battery_max") val bodyBatteryMax: Int? = null,
    @SerialName("stress_avg") val stressAvg: Int? = null,
    @SerialName("vo2_max") val vo2Max: Double? = null
)

@Serializable
data class AthleteHeartRateProfile(
    val restingHr: Int,
    val maxHr: Int,
    val lactateThresholdHr: Int? = null,
    val zone1Floor: Int? = null,
    val zone2Floor: Int? = null,
    val zone3Floor: Int? = null,
    val zone4Floor: Int? = null,
    val zone5Floor: Int? = null,
    val trainingMethod: String? = null,
    val sport: String = "running"
)

@Serializable
data class RacePrediction(
    val targetDistanceMeters: Double,
    val estimatedSeconds: Double,
    val fastSeconds: Double,
    val slowSeconds: Double,
    val targetPaceSecPerKm: Double,
    val sourceEffortName: String? = null,
    val sourceDistanceMeters: Double? = null,
    val sourceElapsedSeconds: Int? = null
)

@Serializable
data class RaceGoalSummary(
    val id: String,
    val name: String,
    val raceDate: String,
    val distanceMeters: Double,
    val targetTimeSeconds: Int,
    val isPrimary: Boolean = false,
    val status: String = "active",
    val completedActivityId: String? = null,
    val notes: String? = null,
    val createdAt: String = "",
    val updatedAt: String = ""
)

@Serializable
data class LinkedActivitySummary(
    val id: String,
    val name: String,
    val startedAt: String,
    val distanceMeters: Double,
    val elapsedSeconds: Int,
    val movingSeconds: Int,
    val avgPaceSecPerKm: Double? = null,
    val avgHr: Int? = null
)

@Serializable
data class RaceGoalProgress(
    val goal: RaceGoalSummary,
    val daysRemaining: Int,
    val targetPaceSecPerKm: Double,
    val currentEstimate: RacePrediction? = null,
    val gapSeconds: Double? = null,
    val gapSecPerKm: Double? = null,
    val linkedActivity: LinkedActivitySummary? = null,
    val linkedTimeGapSeconds: Double? = null,
    val linkedPaceGapSecPerKm: Double? = null
)

@Serializable
data class CreateRaceGoalPayload(
    val name: String,
    val raceDate: String,
    val distanceMeters: Double,
    val targetTimeSeconds: Int,
    val isPrimary: Boolean = false,
    val notes: String? = null
)

@Serializable
data class UpdateRaceGoalPayload(
    val name: String,
    val raceDate: String,
    val distanceMeters: Double,
    val targetTimeSeconds: Int,
    val isPrimary: Boolean = false,
    val status: String = "active",
    val completedActivityId: String? = null,
    val notes: String? = null
)

@Serializable
data class LinkActivityRequest(
    val activityId: String
)

@Serializable
data class PersonalRecordSummary(
    val distanceKey: String,
    val distanceMeters: Double,
    val timeSeconds: Int,
    val recordedDate: String? = null,
    val activityId: String? = null,
    val notes: String? = null,
    val updatedAt: String = "",
    val linkedActivity: LinkedActivitySummary? = null
)

@Serializable
data class UpsertPersonalRecordPayload(
    val timeSeconds: Int? = null,
    val recordedDate: String? = null,
    val activityId: String? = null,
    val notes: String? = null
)

@Serializable
data class SyncResponse(
    val activitiesImported: Int = 0,
    val healthDaysUpdated: Int = 0,
    val warning: String? = null
)

@Serializable
data class IdResponse(
    val id: String
)

@Serializable
data class ErrorResponse(
    val error: String? = null
)
