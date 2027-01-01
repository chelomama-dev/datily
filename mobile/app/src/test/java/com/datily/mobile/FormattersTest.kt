package com.datily.mobile

import com.datily.mobile.data.DatilyFormatters
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class FormattersTest {
    @Test
    fun formatPaceAndDuration() {
        assertEquals("4:15 /km", DatilyFormatters.formatPace(255.0))
        assertEquals("—", DatilyFormatters.formatPace(null))
        assertEquals("33:05", DatilyFormatters.formatDuration(1985))
        assertEquals("1:05:09", DatilyFormatters.formatDuration(3909))
    }

    @Test
    fun parseTimeToSecondsHandlesMmSsAndHhMmSs() {
        assertEquals(1980, DatilyFormatters.parseTimeToSeconds("33:00"))
        assertEquals(10800, DatilyFormatters.parseTimeToSeconds("3:00:00"))
        assertNull(DatilyFormatters.parseTimeToSeconds("33:75"))
        assertNull(DatilyFormatters.parseTimeToSeconds("invalid"))
    }

    @Test
    fun freshnessScoreMapsTsbOntoZeroToTen() {
        assertEquals(0.0, DatilyFormatters.freshnessScore(-45.0), 0.001)
        assertEquals(5.0, DatilyFormatters.freshnessScore(-10.0), 0.001)
        assertEquals(10.0, DatilyFormatters.freshnessScore(25.0), 0.001)
    }

    @Test
    fun formatSleepDuration() {
        assertEquals("7h 30m", DatilyFormatters.formatSleepDuration(27000))
        assertEquals("45m", DatilyFormatters.formatSleepDuration(2700))
        assertEquals("—", DatilyFormatters.formatSleepDuration(null))
    }
}
