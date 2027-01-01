package com.datily.mobile.ui.components

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.datily.mobile.data.DatilyFormatters
import com.datily.mobile.data.TrainingLoadPoint
import com.datily.mobile.ui.theme.DatilyColors
import kotlin.math.max
import kotlin.math.min

data class StreamChartPoint(
    val distKm: Double,
    val paceSecKm: Double?,
    val hr: Double?,
    val alt: Double?,
    val lat: Double?,
    val lon: Double?
)

@Composable
fun TrainingLoadChart(
    points: List<TrainingLoadPoint>,
    modifier: Modifier = Modifier
) {
    if (points.size < 2) {
        Text(
            text = "Se necesitan al menos 2 días de datos para mostrar la gráfica.",
            color = DatilyColors.TextMuted,
            fontSize = 13.sp
        )
        return
    }

    val latest = points.last()
    val allVals = points.flatMap { listOf(it.ctl, it.atl, it.tsb) }
    val minVal = min(allVals.minOrNull() ?: -20.0, -10.0)
    val maxVal = max(allVals.maxOrNull() ?: 50.0, 20.0)
    val span = max(1.0, maxVal - minVal)

    Column(modifier = modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween
        ) {
            LegendItem("CTL (Forma)", String.format("%.1f", latest.ctl), DatilyColors.AccentBlue)
            LegendItem("ATL (Fatiga)", String.format("%.1f", latest.atl), DatilyColors.AccentOrange)
            LegendItem("TSB (Frescura)", String.format("%.1f", latest.tsb), DatilyColors.AccentGreen)
        }

        Box(
            modifier = Modifier
                .fillMaxWidth()
                .height(190.dp)
                .clip(RoundedCornerShape(10.dp))
                .background(DatilyColors.Background)
                .padding(horizontal = 8.dp, vertical = 12.dp)
        ) {
            Canvas(modifier = Modifier.fillMaxWidth().height(166.dp)) {
                val w = size.width
                val h = size.height
                fun xOf(idx: Int) = (idx.toFloat() / (points.size - 1).coerceAtLeast(1)) * w
                fun yOf(v: Double) = (h - ((v - minVal) / span).toFloat() * h).coerceIn(0f, h)

                // Zero reference line
                val zeroY = yOf(0.0)
                drawLine(
                    color = DatilyColors.Border,
                    start = Offset(0f, zeroY),
                    end = Offset(w, zeroY),
                    strokeWidth = 2f
                )

                // TSB fill area + line
                val tsbPath = Path()
                val tsbFill = Path()
                points.forEachIndexed { idx, p ->
                    val x = xOf(idx)
                    val y = yOf(p.tsb)
                    if (idx == 0) {
                        tsbPath.moveTo(x, y)
                        tsbFill.moveTo(x, zeroY)
                        tsbFill.lineTo(x, y)
                    } else {
                        tsbPath.lineTo(x, y)
                        tsbFill.lineTo(x, y)
                    }
                }
                tsbFill.lineTo(xOf(points.lastIndex), zeroY)
                tsbFill.close()
                drawPath(tsbFill, color = DatilyColors.AccentGreen.copy(alpha = 0.14f))
                drawPath(
                    tsbPath,
                    color = DatilyColors.AccentGreen,
                    style = Stroke(width = 3f, cap = StrokeCap.Round, join = StrokeJoin.Round)
                )

                // ATL line
                val atlPath = Path()
                points.forEachIndexed { idx, p ->
                    val x = xOf(idx)
                    val y = yOf(p.atl)
                    if (idx == 0) atlPath.moveTo(x, y) else atlPath.lineTo(x, y)
                }
                drawPath(
                    atlPath,
                    color = DatilyColors.AccentOrange,
                    style = Stroke(width = 3.5f, cap = StrokeCap.Round, join = StrokeJoin.Round)
                )

                // CTL line
                val ctlPath = Path()
                points.forEachIndexed { idx, p ->
                    val x = xOf(idx)
                    val y = yOf(p.ctl)
                    if (idx == 0) ctlPath.moveTo(x, y) else ctlPath.lineTo(x, y)
                }
                drawPath(
                    ctlPath,
                    color = DatilyColors.AccentBlue,
                    style = Stroke(width = 4.5f, cap = StrokeCap.Round, join = StrokeJoin.Round)
                )
            }
        }

        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween
        ) {
            Text(
                text = DatilyFormatters.formatShortDate(points.first().date),
                color = DatilyColors.TextMuted,
                fontSize = 11.sp
            )
            Text(
                text = DatilyFormatters.formatShortDate(points[points.size / 2].date),
                color = DatilyColors.TextMuted,
                fontSize = 11.sp
            )
            Text(
                text = DatilyFormatters.formatShortDate(points.last().date),
                color = DatilyColors.TextMuted,
                fontSize = 11.sp
            )
        }
    }
}

@Composable
private fun LegendItem(label: String, value: String, color: Color) {
    Row(
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(5.dp)
    ) {
        Box(
            modifier = Modifier
                .size(8.dp)
                .clip(CircleShape)
                .background(color)
        )
        Column {
            Text(label, color = DatilyColors.TextMuted, fontSize = 10.sp)
            Text(value, color = DatilyColors.TextPrimary, fontSize = 13.sp, fontWeight = FontWeight.Bold)
        }
    }
}

@Composable
fun GpsRouteCanvas(
    points: List<StreamChartPoint>,
    colorByPace: Boolean,
    modifier: Modifier = Modifier
) {
    val gps = points.filter { it.lat != null && it.lon != null }
    if (gps.size < 2) return

    val minLat = gps.minOf { it.lat!! }
    val maxLat = gps.maxOf { it.lat!! }
    val minLon = gps.minOf { it.lon!! }
    val maxLon = gps.maxOf { it.lon!! }
    val latSpan = max(1e-5, maxLat - minLat)
    val lonSpan = max(1e-5, maxLon - minLon)

    val metricValues = gps.mapNotNull { if (colorByPace) it.paceSecKm else it.hr }
    val minMetric = metricValues.minOrNull() ?: 0.0
    val maxMetric = metricValues.maxOrNull() ?: 1.0
    val metricSpan = max(1.0, maxMetric - minMetric)

    Box(
        modifier = modifier
            .fillMaxWidth()
            .height(210.dp)
            .clip(RoundedCornerShape(10.dp))
            .background(DatilyColors.Background)
            .padding(14.dp)
    ) {
        Canvas(modifier = Modifier.fillMaxWidth().height(182.dp)) {
            val w = size.width
            val h = size.height
            val scale = min(w / lonSpan.toFloat(), h / latSpan.toFloat())
            val xOff = (w - lonSpan.toFloat() * scale) / 2f
            val yOff = (h - latSpan.toFloat() * scale) / 2f

            fun pos(p: StreamChartPoint): Offset {
                val x = xOff + ((p.lon!! - minLon).toFloat() * scale)
                val y = h - yOff - ((p.lat!! - minLat).toFloat() * scale)
                return Offset(x, y)
            }

            for (i in 1 until gps.size) {
                val p0 = gps[i - 1]
                val p1 = gps[i]
                val v = if (colorByPace) p1.paceSecKm else p1.hr
                val color = if (v != null) {
                    val ratio = ((v - minMetric) / metricSpan).toFloat().coerceIn(0f, 1f)
                    // Faster pace (lower sec/km) => hotter color; higher HR => hotter color
                    val intensity = if (colorByPace) 1f - ratio else ratio
                    Color.hsv((215f - intensity * 210f).coerceIn(0f, 360f), 0.85f, 0.92f)
                } else {
                    DatilyColors.AccentBlue
                }
                drawLine(
                    color = color,
                    start = pos(p0),
                    end = pos(p1),
                    strokeWidth = 6f,
                    cap = StrokeCap.Round
                )
            }

            // Start (green) and Finish (red) markers
            drawCircle(color = DatilyColors.AccentGreen, radius = 9f, center = pos(gps.first()))
            drawCircle(color = DatilyColors.AccentRed, radius = 9f, center = pos(gps.last()))
        }
    }
}

@Composable
fun SimpleStreamChart(
    title: String,
    values: List<Double?>,
    color: Color,
    invertY: Boolean = false,
    formatValue: (Double) -> String,
    modifier: Modifier = Modifier
) {
    val valid = values.filterNotNull()
    if (valid.size < 2) return

    val minV = valid.minOrNull() ?: 0.0
    val maxV = valid.maxOrNull() ?: 1.0
    val span = max(1e-3, maxV - minV)

    Column(modifier = modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Text(title, color = DatilyColors.TextPrimary, fontSize = 13.sp, fontWeight = FontWeight.SemiBold)
            Text(
                text = if (invertY) {
                    "Rápido ${formatValue(minV)} · Lento ${formatValue(maxV)}"
                } else {
                    "Mín ${formatValue(minV)} · Máx ${formatValue(maxV)}"
                },
                color = DatilyColors.TextMuted,
                fontSize = 11.sp
            )
        }

        Box(
            modifier = Modifier
                .fillMaxWidth()
                .height(92.dp)
                .clip(RoundedCornerShape(8.dp))
                .background(DatilyColors.Background)
                .padding(horizontal = 6.dp, vertical = 8.dp)
        ) {
            Canvas(modifier = Modifier.fillMaxWidth().height(76.dp)) {
                val w = size.width
                val h = size.height
                val path = Path()
                var started = false

                values.forEachIndexed { idx, v ->
                    if (v == null) {
                        started = false
                    } else {
                        val x = (idx.toFloat() / (values.size - 1).coerceAtLeast(1)) * w
                        val norm = ((v - minV) / span).toFloat().coerceIn(0f, 1f)
                        val y = if (invertY) norm * h else h - norm * h
                        if (!started) {
                            path.moveTo(x, y)
                            started = true
                        } else {
                            path.lineTo(x, y)
                        }
                    }
                }

                drawPath(
                    path = path,
                    color = color,
                    style = Stroke(width = 3.5f, cap = StrokeCap.Round, join = StrokeJoin.Round)
                )
            }
        }
    }
}
