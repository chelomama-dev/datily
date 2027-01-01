package com.datily.mobile

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import com.datily.mobile.ui.DatilyApp
import com.datily.mobile.ui.theme.DatilyTheme

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            DatilyTheme {
                DatilyApp()
            }
        }
    }
}
