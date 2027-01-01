package com.datily.mobile.ui.screens

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.datily.mobile.BuildConfig
import com.datily.mobile.data.ConnectionSettings
import com.datily.mobile.data.HealthStatus
import com.datily.mobile.ui.theme.DatilyColors
import kotlinx.coroutines.launch

@Composable
fun SettingsDialog(
    current: ConnectionSettings,
    onTestConnection: suspend (String) -> Result<HealthStatus>,
    onSave: (apiBaseUrl: String, syncSecret: String) -> Unit,
    onDismiss: () -> Unit
) {
    var apiUrl by remember(current) { mutableStateOf(current.apiBaseUrl) }
    var syncSecret by remember(current) { mutableStateOf(current.syncSecret) }
    var testing by remember { mutableStateOf(false) }
    var testMessage by remember { mutableStateOf<String?>(null) }
    var testOk by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = DatilyColors.Surface,
        title = {
            Column {
                Text("Conexión con Datily API", color = DatilyColors.TextPrimary, fontWeight = FontWeight.SemiBold)
                Text("v${BuildConfig.VERSION_NAME}", color = DatilyColors.TextMuted, fontSize = 11.sp)
            }
        },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                OutlinedTextField(
                    value = apiUrl,
                    onValueChange = { apiUrl = it },
                    label = { Text("URL de la API") },
                    placeholder = { Text("https://tu-app.azurecontainerapps.io") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
                Text(
                    text = "Por USB con adb reverse usa http://127.0.0.1:5050 · En red local usa http://<IP-PC>:5050 · En nube usa tu URL HTTPS de Azure.",
                    color = DatilyColors.TextMuted,
                    fontSize = 11.sp
                )
                OutlinedTextField(
                    value = syncSecret,
                    onValueChange = { syncSecret = it },
                    label = { Text("X-Sync-Secret (opcional)") },
                    visualTransformation = PasswordVisualTransformation(),
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    OutlinedButton(
                        enabled = !testing,
                        onClick = {
                            scope.launch {
                                testing = true
                                testMessage = null
                                onTestConnection(apiUrl)
                                    .onSuccess { h ->
                                        testOk = h.status == "ok"
                                        testMessage = "Conectado (${h.service}, DB: ${if (h.dbConfigured) "OK" else "sin DB"})"
                                    }
                                    .onFailure { err ->
                                        testOk = false
                                        testMessage = "Error: ${err.message ?: "no accesible"}"
                                    }
                                testing = false
                            }
                        }
                    ) {
                        Text(if (testing) "Probando..." else "Probar conexión", fontSize = 12.sp)
                    }
                }
                if (testMessage != null) {
                    Text(
                        text = testMessage!!,
                        color = if (testOk) DatilyColors.AccentGreen else DatilyColors.AccentRed,
                        fontSize = 12.sp
                    )
                }
            }
        },
        confirmButton = {
            Button(onClick = { onSave(apiUrl, syncSecret) }) {
                Text("Guardar")
            }
        },
        dismissButton = {
            TextButton(onClick = onDismiss) {
                Text("Cancelar", color = DatilyColors.TextMuted)
            }
        }
    )
}
