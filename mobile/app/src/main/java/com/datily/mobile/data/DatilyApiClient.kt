package com.datily.mobile.data

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.doubleOrNull
import kotlinx.serialization.json.intOrNull
import kotlinx.serialization.json.jsonObject
import okhttp3.HttpUrl.Companion.toHttpUrlOrNull
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import java.io.IOException
import java.util.concurrent.TimeUnit

class DatilyApiClient(
    private var baseUrl: String = DEFAULT_API_BASE_URL
) {
    private val json = Json {
        ignoreUnknownKeys = true
        isLenient = true
        coerceInputValues = true
        encodeDefaults = true
    }

    private val client = OkHttpClient.Builder()
        .connectTimeout(15, TimeUnit.SECONDS)
        .readTimeout(45, TimeUnit.SECONDS)
        .writeTimeout(30, TimeUnit.SECONDS)
        .build()

    private val jsonMediaType = "application/json; charset=utf-8".toMediaType()

    fun updateBaseUrl(url: String) {
        baseUrl = normalizeBaseUrl(url)
    }

    fun getBaseUrl(): String = baseUrl

    private fun buildUrl(path: String, queryParams: Map<String, String> = emptyMap()): String {
        val base = baseUrl.toHttpUrlOrNull()
            ?: throw IOException("URL de API no válida: $baseUrl")
        val builder = base.newBuilder()
        val cleanPath = path.trimStart('/')
        if (cleanPath.isNotEmpty()) {
            builder.addPathSegments(cleanPath)
        }
        queryParams.forEach { (k, v) -> builder.addQueryParameter(k, v) }
        return builder.build().toString()
    }

    private suspend fun execute(request: Request): Pair<Int, String> = withContext(Dispatchers.IO) {
        client.newCall(request).execute().use { response ->
            val body = response.body?.string().orEmpty()
            response.code to body
        }
    }

    private fun extractError(prefix: String, code: Int, body: String): IOException {
        val serverMsg = runCatching {
            json.decodeFromString<ErrorResponse>(body).error
        }.getOrNull()
        return IOException(serverMsg?.takeIf { it.isNotBlank() } ?: "$prefix HTTP $code")
    }

    suspend fun fetchHealth(): HealthStatus {
        val req = Request.Builder().url(buildUrl("/health")).get().build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("API", code, body)
        return json.decodeFromString(body)
    }

    suspend fun fetchActivities(query: ActivitiesQuery = ActivitiesQuery()): PagedActivitiesResponse {
        val params = buildMap {
            put("limit", query.limit.toString())
            query.cursor?.takeIf { it.isNotBlank() }?.let { put("cursor", it) }
            query.search?.trim()?.takeIf { it.isNotEmpty() }?.let { put("search", it) }
            query.sportType?.takeIf { it.isNotBlank() && it != "all" }?.let { put("sportType", it) }
            query.primaryHrZone?.let { put("primaryHrZone", it.toString()) }
            query.fromDate?.takeIf { it.isNotBlank() }?.let { put("fromDate", it) }
            query.toDate?.takeIf { it.isNotBlank() }?.let { put("toDate", it) }
            query.minDistanceMeters?.let { put("minDistanceMeters", it.toString()) }
            query.maxDistanceMeters?.let { put("maxDistanceMeters", it.toString()) }
            query.minAvgHr?.let { put("minAvgHr", it.toString()) }
            query.maxAvgHr?.let { put("maxAvgHr", it.toString()) }
            query.minPaceSecPerKm?.let { put("minPaceSecPerKm", it.toString()) }
            query.maxPaceSecPerKm?.let { put("maxPaceSecPerKm", it.toString()) }
            query.minElevationGainMeters?.let { put("minElevationGainMeters", it.toString()) }
            query.maxElevationGainMeters?.let { put("maxElevationGainMeters", it.toString()) }
        }
        val req = Request.Builder().url(buildUrl("/api/activities", params)).get().build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("Activities", code, body)
        return json.decodeFromString(body)
    }

    suspend fun fetchActivityDetail(id: String): ActivityDetailResponse {
        val req = Request.Builder().url(buildUrl("/api/activities/$id")).get().build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("ActivityDetail", code, body)
        return json.decodeFromString(body)
    }

    suspend fun fetchActivityStreams(id: String): ActivityStreams? {
        val req = Request.Builder().url(buildUrl("/api/activities/$id/streams")).get().build()
        val (code, body) = execute(req)
        if (code == 404) return null
        if (code !in 200..299) throw extractError("ActivityStreams", code, body)

        val root = json.parseToJsonElement(body).jsonObject
        val sampleCount = (root["sample_count"] as? JsonPrimitive)?.intOrNull ?: 0
        return ActivityStreams(
            sampleCount = sampleCount,
            timestamps = parseDoubleList(root["timestamps"]).map { it ?: 0.0 },
            lat = parseDoubleList(root["lat"]),
            lon = parseDoubleList(root["lon"]),
            altitude = parseDoubleList(root["altitude"]),
            distance = parseDoubleList(root["distance"]),
            speed = parseDoubleList(root["speed"]),
            heartRate = parseDoubleList(root["heart_rate"]),
            cadence = parseDoubleList(root["cadence"]),
            power = parseDoubleList(root["power"])
        )
    }

    private fun parseDoubleList(element: JsonElement?): List<Double?> {
        if (element == null || element is JsonNull) return emptyList()
        val array = when (element) {
            is JsonArray -> element
            is JsonPrimitive -> {
                if (!element.isString) return emptyList()
                runCatching { json.parseToJsonElement(element.content) as? JsonArray }.getOrNull()
                    ?: return emptyList()
            }
            is JsonObject -> return emptyList()
        }
        return array.map { item ->
            when (item) {
                is JsonNull -> null
                is JsonPrimitive -> item.doubleOrNull
                else -> null
            }
        }
    }

    suspend fun fetchTrainingLoad(days: Int = 90): List<TrainingLoadPoint> {
        val req = Request.Builder()
            .url(buildUrl("/api/training-load", mapOf("days" to days.toString())))
            .get()
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("TrainingLoad", code, body)
        return json.decodeFromString(body)
    }

    suspend fun fetchDailyHealth(days: Int = 30): List<DailyHealthRow> {
        val req = Request.Builder()
            .url(buildUrl("/api/health/daily", mapOf("days" to days.toString())))
            .get()
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("DailyHealth", code, body)
        return json.decodeFromString(body)
    }

    suspend fun fetchHrProfile(): AthleteHeartRateProfile? {
        val req = Request.Builder().url(buildUrl("/api/profile/hr-zones")).get().build()
        val (code, body) = execute(req)
        if (code == 404) return null
        if (code !in 200..299) throw extractError("HrProfile", code, body)
        return json.decodeFromString(body)
    }

    suspend fun triggerSync(syncSecret: String?): SyncResponse {
        val reqBuilder = Request.Builder()
            .url(buildUrl("/api/sync"))
            .post("".toRequestBody(jsonMediaType))
        syncSecret?.trim()?.takeIf { it.isNotEmpty() }?.let {
            reqBuilder.header("X-Sync-Secret", it)
        }
        val (code, body) = execute(reqBuilder.build())
        if (code !in 200..299) throw extractError("Sync", code, body)
        return json.decodeFromString(body)
    }

    suspend fun fetchRaceGoals(effortWindowDays: Int = 90): List<RaceGoalProgress> {
        val req = Request.Builder()
            .url(buildUrl("/api/race-goals", mapOf("effortWindowDays" to effortWindowDays.toString())))
            .get()
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("RaceGoals", code, body)
        return json.decodeFromString(body)
    }

    suspend fun createRaceGoal(payload: CreateRaceGoalPayload): String {
        val req = Request.Builder()
            .url(buildUrl("/api/race-goals"))
            .post(json.encodeToString(payload).toRequestBody(jsonMediaType))
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("CreateRaceGoal", code, body)
        return json.decodeFromString<IdResponse>(body).id
    }

    suspend fun updateRaceGoal(id: String, payload: UpdateRaceGoalPayload) {
        val req = Request.Builder()
            .url(buildUrl("/api/race-goals/$id"))
            .put(json.encodeToString(payload).toRequestBody(jsonMediaType))
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("UpdateRaceGoal", code, body)
    }

    suspend fun linkRaceGoalActivity(goalId: String, activityId: String) {
        val req = Request.Builder()
            .url(buildUrl("/api/race-goals/$goalId/link"))
            .post(json.encodeToString(LinkActivityRequest(activityId)).toRequestBody(jsonMediaType))
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("LinkRaceGoal", code, body)
    }

    suspend fun unlinkRaceGoalActivity(goalId: String) {
        val req = Request.Builder()
            .url(buildUrl("/api/race-goals/$goalId/link"))
            .delete()
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("UnlinkRaceGoal", code, body)
    }

    suspend fun deleteRaceGoal(id: String) {
        val req = Request.Builder()
            .url(buildUrl("/api/race-goals/$id"))
            .delete()
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("DeleteRaceGoal", code, body)
    }

    suspend fun fetchPersonalRecords(): List<PersonalRecordSummary> {
        val req = Request.Builder().url(buildUrl("/api/personal-records")).get().build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("PersonalRecords", code, body)
        return json.decodeFromString(body)
    }

    suspend fun upsertPersonalRecord(distanceKey: String, payload: UpsertPersonalRecordPayload) {
        val req = Request.Builder()
            .url(buildUrl("/api/personal-records/$distanceKey"))
            .put(json.encodeToString(payload).toRequestBody(jsonMediaType))
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("UpsertPersonalRecord", code, body)
    }

    suspend fun deletePersonalRecord(distanceKey: String) {
        val req = Request.Builder()
            .url(buildUrl("/api/personal-records/$distanceKey"))
            .delete()
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("DeletePersonalRecord", code, body)
    }

    suspend fun fetchGear(): List<GearItem> {
        val req = Request.Builder().url(buildUrl("/api/gear")).get().build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("Gear", code, body)
        return json.decodeFromString(body)
    }

    suspend fun createGear(payload: CreateGearPayload): String {
        val req = Request.Builder()
            .url(buildUrl("/api/gear"))
            .post(json.encodeToString(payload).toRequestBody(jsonMediaType))
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("CreateGear", code, body)
        return json.decodeFromString<IdResponse>(body).id
    }

    suspend fun updateGear(id: String, payload: UpdateGearPayload) {
        val req = Request.Builder()
            .url(buildUrl("/api/gear/$id"))
            .put(json.encodeToString(payload).toRequestBody(jsonMediaType))
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("UpdateGear", code, body)
    }

    suspend fun deleteGear(id: String) {
        val req = Request.Builder()
            .url(buildUrl("/api/gear/$id"))
            .delete()
            .build()
        val (code, body) = execute(req)
        if (code !in 200..299) throw extractError("DeleteGear", code, body)
    }

    companion object {
        const val DEFAULT_API_BASE_URL = "http://127.0.0.1:5050"

        fun normalizeBaseUrl(raw: String): String {
            val trimmed = raw.trim().trimEnd('/')
            if (trimmed.isEmpty()) return DEFAULT_API_BASE_URL
            return if (trimmed.startsWith("http://") || trimmed.startsWith("https://")) {
                trimmed
            } else {
                "http://$trimmed"
            }
        }
    }
}
