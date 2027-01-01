package com.datily.mobile.data

import android.content.Context
import androidx.datastore.core.DataStore
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.map

private val Context.dataStore: DataStore<Preferences> by preferencesDataStore(name = "datily_settings")

data class ConnectionSettings(
    val apiBaseUrl: String = DatilyApiClient.DEFAULT_API_BASE_URL,
    val syncSecret: String = ""
)

class SettingsStore(private val context: Context) {
    private val keyApiUrl = stringPreferencesKey("api_base_url")
    private val keySyncSecret = stringPreferencesKey("sync_secret")

    val settingsFlow: Flow<ConnectionSettings> = context.dataStore.data.map { prefs ->
        ConnectionSettings(
            apiBaseUrl = prefs[keyApiUrl] ?: DatilyApiClient.DEFAULT_API_BASE_URL,
            syncSecret = prefs[keySyncSecret] ?: ""
        )
    }

    suspend fun save(apiBaseUrl: String, syncSecret: String) {
        val normalized = DatilyApiClient.normalizeBaseUrl(apiBaseUrl)
        context.dataStore.edit { prefs ->
            prefs[keyApiUrl] = normalized
            prefs[keySyncSecret] = syncSecret.trim()
        }
    }
}
