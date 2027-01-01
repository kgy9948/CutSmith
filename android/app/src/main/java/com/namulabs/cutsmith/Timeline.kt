// 타임라인: '지금' 선은 가운데 고정, 필름이 손가락 아래에서 움직인다
package com.namulabs.cutsmith

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.*
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.drawscope.clipRect
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.drawText
import androidx.compose.ui.text.rememberTextMeasurer
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.namulabs.cutsmith.core.*
import com.namulabs.theme.*

@Composable
fun Timeline(modifier: Modifier, small: Boolean) {
    val l = LocalLook.current; val S = Studio; S.rev; val p = S.ed.p; val dens = LocalDensity.current; val mainH = if (small) 48.dp else 64.dp; val rowH = if (small) 28.dp else 34.dp
    BoxWithConstraints(modifier.fillMaxWidth().height(36.dp + mainH + rowH * 2).background(l.surface).clipToBounds()) {
        val wpx = constraints.maxWidth.toFloat(); val pps = with(dens) { S.scale.dp.toPx() }; val tick = TPS / pps.toDouble()
        val perPx by rememberUpdatedState(tick); var rest by remember { mutableDoubleStateOf(0.0) }
        val scroll = rememberScrollableState { dx -> val b = S.now; if (S.ed.p.dur == 0L) return@rememberScrollableState 0f; rest -= dx * perPx; val to = b + rest.toLong(); val sn = S.ed.p.snap(to.coerceIn(0, S.ed.p.dur)); if (to < 0 || to > S.ed.p.dur) { rest = 0.0; if (sn != b) S.seek(sn); return@rememberScrollableState if (sn == b) 0f else dx }; if (sn != b) { rest -= (sn - b); S.seek(sn) }; dx }
        val x0 = wpx / 2 - (S.now / tick).toFloat()
        // 누르기와 밀기는 줄과 클립을 모두 덮는 바깥 상자가 받는다 (클립 위에서 밀어도 필름이 움직이게)
        Box(Modifier.fillMaxSize()
            .pointerInput(Unit) { awaitEachGesture { awaitFirstDown(false, PointerEventPass.Initial); do { val e = awaitPointerEvent(PointerEventPass.Initial); if (e.changes.count { it.pressed } >= 2) { val z = e.calculateZoom(); if (z > 0) S.scale = (S.scale * z).coerceIn(4f, 480f); e.changes.forEach { it.consume() } } } while (e.changes.any { it.pressed }) } }   // 두 손가락: 넓히고 좁히기
            .scrollable(scroll, Orientation.Horizontal).clickable(remember { MutableInteractionSource() }, null, onClickLabel = t("고르기 풀기", "Clear the selection")) { S.select(null) }
            .semantics { contentDescription = t("타임라인. 지금 ${p.tc(S.now)}, 전체 ${p.tc(p.dur)}", "Timeline. Now ${p.tc(S.now)} of ${p.tc(p.dur)}"); progressBarRangeInfo = ProgressBarRangeInfo(S.now / TPS.toFloat(), 0f..maxOf(.001f, p.dur / TPS.toFloat())); setProgress { v -> S.seek((v.toDouble() * TPS).toLong()); true } }) { Column(Modifier.fillMaxWidth()) {
            Ruler(x0, pps, p, l)
            Row0(mainH) { for ((i, c) in p.main.clips.withIndex()) ClipBox(c, p.main, x0, pps, wpx, mainH, i) }
            Spacer(Modifier.height(4.dp)); Row0(rowH) { p.sub?.let { t -> for ((i, c) in t.clips.withIndex()) ClipBox(c, t, x0, pps, wpx, rowH, i) } ?: Empty(t("글자 줄", "Text line")) }
            Spacer(Modifier.height(4.dp)); Row0(rowH) { p.music?.let { t -> for ((i, c) in t.clips.withIndex()) ClipBox(c, t, x0, pps, wpx, rowH, i) } ?: Empty(t("음악 줄", "Music line")) }
            Spacer(Modifier.height(6.dp))
        } }
        Box(Modifier.align(Alignment.Center).width(2.5.dp).fillMaxHeight().background(l.accent)); Box(Modifier.align(Alignment.TopCenter).size(11.dp, 8.dp).background(l.accent, RoundedCornerShape(bottomStart = 5.dp, bottomEnd = 5.dp)))
    }
}
@Composable private fun Row0(h: Dp, content: @Composable BoxScope.() -> Unit) = Box(Modifier.fillMaxWidth().height(h), content = content)
@Composable private fun Empty(s: String) = Text(s, Modifier.padding(start = 10.dp, top = 6.dp).clearAndSetSemantics { }, color = LocalLook.current.sub.copy(alpha = .75f), fontSize = 11.sp, lineHeight = 14.sp, maxLines = 1)

@Composable
private fun Ruler(x0: Float, pps: Float, p: Doc, l: Look) {
    val m = rememberTextMeasurer(); val st = TextStyle(color = l.sub, fontSize = 10.sp)
    Canvas(Modifier.fillMaxWidth().height(22.dp)) {
        val min = 64.dp.toPx(); val step = doubleArrayOf(.5, 1.0, 2.0, 5.0, 10.0, 15.0, 30.0, 60.0, 120.0, 300.0, 600.0).firstOrNull { it * pps >= min } ?: 1800.0; var i = maxOf(0, Math.floor((-x0 - 80) / (step * pps)).toLong()); val end = p.dur / TPS.toDouble() + step
        while (true) { val s = i * step; val x = x0 + (s * pps).toFloat(); if (x > size.width || s > end) break; drawLine(l.line, Offset(x, size.height - 6.dp.toPx()), Offset(x, size.height), 1.dp.toPx()); val lb = if (step < 1) "%d:%04.1f".format((s / 60).toInt(), s % 60) else "%d:%02d".format((s / 60).toInt(), (s % 60).toInt()); drawText(m.measure(lb, st), topLeft = Offset(x + 3.dp.toPx(), 1.dp.toPx())); i++ }
    }
}

@Composable
private fun ClipBox(c: Clip, tr: Track, x0: Float, pps: Float, wpx: Float, h: Dp, i: Int) {
    val a = x0 + (c.start / TPS.toDouble() * pps).toFloat(); val w = (c.dur / TPS.toDouble() * pps).toFloat(); if (a > wpx + 40 || a + w < -40) return
    val S = Studio; S.rev; val l = LocalLook.current; val p = S.ed.p; val m = p.mediaOf(c); val ref = m?.let { S.refOf(it) }; val on = S.ed.sel == c.id; val dens = LocalDensity.current; val pc = S.parts.any { it.clip == c.id && !it.drawn }; val main = tr === p.main
    // 아주 긴 클립도 보이는 만큼만 만든다
    val l0 = maxOf(a, -60f); val r0 = minOf(a + w, wpx + 60f); val vis = maxOf(2f, r0 - l0 - with(dens) { 1.5.dp.toPx() })
    val kind = when (c.type) { "video" -> t("영상", "Video"); "image" -> t("사진", "Photo"); "title" -> t("글자", "Text"); "audio" -> t("음악", "Music"); "color" -> t("단색", "Colour"); else -> t("PC 에서 편집하는 클립", "Clip edited on the PC") }
    val what = if (c.type == "title") c.text?.str("text") ?: "" else c.name.ifEmpty { m?.name ?: "" }; val extra = (if (c.speed != 1.0) " ${num(c.speed)}×" else "") + (if (c.mute) t(" · 소리 끔", " · muted") else "")
    val bg = when { c.type == "title" -> if (l.dark) Color(0xFF4A3A66) else Color(0xFFE3D8F7); c.type == "audio" -> if (l.dark) Color(0xFF1F4B45) else Color(0xFFCDEBE4); else -> l.surface2 }
    Box(Modifier.offset { IntOffset(l0.toInt(), 0) }.width(with(dens) { vis.toDp() }).height(h)) {
        Box(Modifier.fillMaxSize().clip(RoundedCornerShape(6.dp)).background(bg).then(if (on) Modifier.border(2.5.dp, l.accent, RoundedCornerShape(6.dp)) else Modifier.border(1.dp, l.line, RoundedCornerShape(6.dp)))
            .clickable(onClickLabel = if (on) t("고르기 풀기", "Clear the selection") else t("고르기", "Select")) { S.select(if (on) null else c.id) }
            .semantics { selected = on; contentDescription = "$kind ${i + 1}/${tr.clips.size}, ${what.take(60)}, ${lenText(c.dur)}$extra" + if (pc) t(", 이 부분은 PC 에서 편집", ", part of this is edited on the PC") else "" }) {
            if (main && ref != null && (c.type == "video" || c.type == "image") && m != null) Film(c, m, ref, l0 - a, pps)
            if (main && m != null && ref == null) Text(t("원본 없음", "Original missing"), Modifier.align(Alignment.Center).padding(4.dp), color = l.text, fontSize = 11.sp, maxLines = 1)
            val tag = if (main) extra.trim(' ', '·') + (if (c.type !in setOf("video", "image", "color")) kind else "") else what.replace('\n', ' ') + extra
            if (tag.isNotEmpty() || pc) Row(Modifier.align(if (main) Alignment.BottomStart else Alignment.CenterStart).padding(start = if (on) 20.dp else 5.dp, end = 5.dp, bottom = if (main) 4.dp else 0.dp), Arrangement.spacedBy(4.dp), Alignment.CenterVertically) { if (pc) Chip("PC"); if (tag.isNotEmpty()) if (main) Chip(tag) else Text(tag, color = l.text, fontSize = 12.sp, lineHeight = 15.sp, maxLines = 1, overflow = TextOverflow.Ellipsis) }
        }
        if (on && !tr.lock && !S.playing) { if (a > -60) Edge(c, true, pps, Modifier.align(Alignment.CenterStart)); if (a + w < wpx + 60) Edge(c, false, pps, Modifier.align(Alignment.CenterEnd)) }
    }
}
fun num(v: Double) = "%.2f".format(v).trimEnd('0').trimEnd('.')
@Composable private fun Chip(s: String) = Text(s, Modifier.background(Color(0xB3000000), RoundedCornerShape(4.dp)).padding(horizontal = 5.dp, vertical = 1.dp), color = Color.White, fontSize = 10.sp, lineHeight = 14.sp, maxLines = 1)

/** 필름: 원본의 그 시각 그림을 이어 붙인다 */
@Composable
private fun Film(c: Clip, m: Media, r: Ref, skip: Float, pps: Float) {
    Studio.rev; val n = Thumbs.tick.intValue; val asp = (m.w / maxOf(1, m.h).toFloat()).coerceIn(.4f, 2.6f)
    Canvas(Modifier.fillMaxSize()) { n; val tw = size.height * asp; val first = (skip / tw).toInt()
        clipRect { var i = first; while (true) { val x = i * tw - skip; if (x > size.width) break; val sec = ((c.inn / TPS.toDouble()) + (i * tw + tw * .3f) / pps * c.speed); val b = Thumbs.get(r, c.type == "image", sec.toInt()) ?: Thumbs.near(r, c.type == "image", sec.toInt()); if (b != null) drawImage(b.asImageBitmap(), dstOffset = IntOffset(x.toInt(), 0), dstSize = androidx.compose.ui.unit.IntSize(Math.ceil(tw.toDouble()).toInt() + 1, size.height.toInt())); i++ } } }
}

/** 고른 클립의 가장자리: 끌어서 길이 바꾸기 */
@Composable
private fun Edge(c: Clip, head: Boolean, pps: Float, modifier: Modifier) {
    val l = LocalLook.current; val S = Studio; val f = S.ed.p.frame; val k by rememberUpdatedState(TPS / pps.toDouble()); val cc by rememberUpdatedState(c)
    fun nudge(n: Int): Boolean { S.trimLive(cc, head, n * f); S.trimDone(); return true }
    Box(modifier.width(18.dp).fillMaxHeight().clip(RoundedCornerShape(topStart = if (head) 6.dp else 0.dp, bottomStart = if (head) 6.dp else 0.dp, topEnd = if (head) 0.dp else 6.dp, bottomEnd = if (head) 0.dp else 6.dp)).background(l.accent)
        .pointerInput(c.id, head) { var acc = 0.0; detectHorizontalDragGestures(onDragStart = { acc = 0.0 }, onDragEnd = { S.trimDone() }, onDragCancel = { S.trimDone() }) { ch, dx -> ch.consume(); acc += dx * k; val d = S.ed.p.snap(acc.toLong()); if (d != 0L) { S.trimLive(cc, head, d); acc -= d } } }
        .semantics { contentDescription = if (head) t("앞 가장자리", "Front edge") else t("뒤 가장자리", "Back edge"); customActions = listOf(CustomAccessibilityAction(t("한 프레임 늘리기", "One frame longer")) { nudge(if (head) -1 else 1) }, CustomAccessibilityAction(t("한 프레임 줄이기", "One frame shorter")) { nudge(if (head) 1 else -1) }) }, Alignment.Center) { Box(Modifier.size(2.5.dp, 16.dp).background(l.onAccent, RoundedCornerShape(2.dp))) }
}
