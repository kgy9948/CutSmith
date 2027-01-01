// 편집 화면: 미리보기 · 타임라인 · 도구
package com.namulabs.cutsmith

import android.view.SurfaceView
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.*
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.*
import androidx.compose.material.icons.outlined.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.ui.viewinterop.AndroidView
import com.namulabs.cutsmith.core.*
import com.namulabs.theme.*

private class T(val icon: ImageVector, val name: String, val on: Boolean = true, val lit: Boolean = false, val flip: Boolean = false, val go: () -> Unit)

@Composable
fun EditorScreen() {
    val l = LocalLook.current; val S = Studio; S.rev; val ed = S.ed; val p = ed.p; var panel by remember { mutableStateOf("") }; var ask by remember { mutableStateOf("") }; var textOf by remember { mutableStateOf<Long?>(null) }; var fix by remember { mutableStateOf<Media?>(null) }
    BackHandler { if (panel != "") panel = "" else if (ed.sel != null) S.select(null) else Nav.home() }
    LaunchedEffect(S.playing) { while (S.playing) withFrameNanos { S.follow() } }
    val pick = rememberLauncherForActivityResult(ActivityResultContracts.PickMultipleVisualMedia(50)) { S.add(it, false) }; val tune = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { u -> if (u != null) S.add(listOf(u), true) }
    val find = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { u -> val m = fix; fix = null; if (u != null && m != null) S.relink(m, u) }
    fun media() = pick.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageAndVideo))
    fun link(m: Media) { fix = m; find.launch(arrayOf(if (m.kind == "audio") "audio/*" else if (m.kind == "image") "image/*" else "video/*")) }
    // 지금 선이 다른 클립으로 넘어갈 때만 도구를 다시 만든다 (재생하는 동안 매 프레임 그리지 않게)
    val tid by remember { derivedStateOf { S.now; S.rev; if (S.id == null) null else S.ed.target?.id } }; val tg = tid?.let { p.find(it)?.second }; val tt = tg?.let { p.find(it.id)?.first }; val isMain = tt === p.main; val sel = ed.selClip; if (panel != "" && tg == null) panel = ""
    val adds = listOf(T(Icons.Outlined.VideoLibrary, t("영상 · 사진", "Video, photo")) { media() }, T(Icons.Outlined.PhotoCamera, t("장면 찍기", "Still"), p.main.end > 0) { S.still() }, T(Icons.Outlined.Title, t("글자", "Text"), p.main.end > 0) { textOf = -1 }, T(Icons.Outlined.MusicNote, t("음악", "Music"), p.main.end > 0) { tune.launch(arrayOf("audio/*")) })
    val edits = if (tg == null || tt == null) emptyList() else buildList {
        add(T(Icons.Outlined.ContentCut, t("나누기", "Split")) { S.edit { split() } }); add(T(Icons.AutoMirrored.Outlined.KeyboardTab, t("앞 지우기", "Cut before")) { S.edit { cutBefore() } }); add(T(Icons.AutoMirrored.Outlined.KeyboardTab, t("뒤 지우기", "Cut after"), flip = true) { S.edit { cutAfter() } }); add(T(Icons.Outlined.Delete, t("지우기", "Delete")) { S.edit { delete(tg) } })
        if (tg.type == "title") { add(T(Icons.Outlined.Edit, t("글자 고치기", "Edit text")) { textOf = tg.id }) }
        if (tg.type == "audio" || tg.type == "video" && (p.mediaOf(tg)?.audio ?: 0) > 0) add(T(if (tg.mute) Icons.AutoMirrored.Outlined.VolumeOff else Icons.AutoMirrored.Outlined.VolumeUp, t("음량", "Volume"), lit = panel == "vol") { panel = if (panel == "vol") "" else "vol"; S.select(tg.id) })
        if (tg.type == "audio" || tg.type == "video") add(T(Icons.Outlined.Speed, t("빠르기", "Speed"), lit = panel == "speed") { panel = if (panel == "speed") "" else "speed"; S.select(tg.id) })
        if (isMain) { val i = p.main.clips.indexOf(tg); add(T(Icons.AutoMirrored.Outlined.ArrowBack, t("앞으로", "Earlier"), i > 0) { S.edit { moveBy(tg, -1) } }); add(T(Icons.AutoMirrored.Outlined.ArrowForward, t("뒤로", "Later"), i < p.main.clips.size - 1) { S.edit { moveBy(tg, 1) } }); if (tg.type == "video" || tg.type == "image") add(T(Icons.Outlined.FitScreen, if (tg.o.int("fit") == 1) t("다 보이게", "Fit") else t("꽉 차게", "Fill")) { S.edit { setFit(tg, if (tg.o.int("fit") == 1) 0 else 1) } }) }
        else add(T(Icons.Outlined.VerticalAlignCenter, t("지금부터", "Start here")) { S.edit { moveToNow(tg) } }); add(T(Icons.Outlined.ContentCopy, t("복제", "Duplicate")) { S.edit { duplicate(tg) } })
    }
    BoxWithConstraints(Modifier.fillMaxSize()) {
        val side = maxWidth > maxHeight && maxWidth >= 560.dp; val low = maxHeight < 480.dp; val toolsW = if (maxWidth >= 840.dp) 292.dp else 222.dp
        Column(Modifier.fillMaxSize()) {
            Row(Modifier.fillMaxWidth().heightIn(min = 48.dp).padding(horizontal = 4.dp), verticalAlignment = Alignment.CenterVertically) {
                IconBtn(Icons.AutoMirrored.Outlined.ArrowBack, t("목록으로", "Back to the list")) { Nav.home() }
                Text(S.name, Modifier.weight(1f).clip(l.btn).clickable(onClickLabel = t("이름 바꾸기", "Rename")) { ask = "name" }.padding(8.dp), color = l.text, fontSize = 16.sp, fontWeight = FontWeight.SemiBold, maxLines = 1, overflow = TextOverflow.Ellipsis)
                IconBtn(Icons.AutoMirrored.Outlined.Undo, t("되돌리기", "Undo"), ed.h.canUndo) { S.undo() }; IconBtn(Icons.AutoMirrored.Outlined.Redo, t("다시 하기", "Redo"), ed.h.canRedo) { S.redo() }
                IconBtn(Icons.Outlined.Computer, t("PC 로 보내기", "Send to PC"), p.media.isNotEmpty()) { S.pause(); S.flush(); ask = "send" }; val out = { S.pause(); Exporter.clear(); Nav.at = "export" }; if (LocalDensity.current.fontScale > 1.3f && !side) IconBtn(Icons.Outlined.FileUpload, t("내보내기", "Export"), p.main.end > 0, true, out) else NowBtn(t("내보내기", "Export"), kind = Kind.FILL, enabled = p.main.end > 0, onClick = out); Spacer(Modifier.width(6.dp))
            }
            Row(Modifier.weight(1f)) {
                Column(Modifier.weight(1f).fillMaxHeight()) { Preview(Modifier.weight(1f), ::media, ::link); Transport(low) }
                if (side) Column(Modifier.width(toolsW).fillMaxHeight().verticalScroll(rememberScrollState()).padding(horizontal = 6.dp), Arrangement.spacedBy(4.dp)) { Parts { ask = "parts" }; if (panel != "" && tg != null) Panel(panel, tg) { panel = "" }; Grid(edits); if (edits.isNotEmpty()) HorizontalDivider(color = l.line); Grid(adds) }
            }
            if (!side) Parts { ask = "parts" }
            if (!side && panel != "" && tg != null) Panel(panel, tg) { panel = "" }
            Timeline(Modifier, low)
            if (!side) { Strip(edits); HorizontalDivider(color = l.line); Strip(adds) }
        }
    }
    when (ask) {
        "name" -> { var n by remember { mutableStateOf(S.name) }; Ask(t("이름 바꾸기", "Rename"), { ask = "" }, { NowBtn(t("취소", "Cancel"), kind = Kind.QUIET) { ask = "" }; NowBtn(t("바꾸기", "Rename"), kind = Kind.FILL, enabled = n.isNotBlank()) { S.rename(n); ask = "" } }) { NowField(n, { n = it.take(60) }, Modifier.fillMaxWidth(), singleLine = true, label = { Text(t("편집 이름", "Name of this edit")) }) } }
        "send" -> SendDialog(S.id ?: "", S.name) { ask = "" }
        "parts" -> Ask(t("이 부분은 PC 에서 편집", "Edited on the PC"), { ask = "" }, { NowBtn(t("닫기", "Close"), kind = Kind.FILL) { ask = "" } }) { Body(t("아래 것들은 지워지지 않고 프로젝트에 그대로 남습니다. PC 로 돌려보내면 그대로 다시 쓸 수 있습니다.", "These stay in the project untouched, and work again when you send it back to the PC.")); for ((k, v) in S.parts.groupBy { t(it.ko, it.en) to it.drawn }.entries.take(30)) { val a = v.first().at; Body("• " + k.first + (if (v.size > 1) " × ${v.size}" else if (a != null) " · " + p.tc(a) else "")); if (k.second) Hint(t("   화면과 내보내기에는 나옵니다.", "   Shown in the preview and the export.")) } }
    }
    textOf?.let { id -> TextDialog(if (id < 0) null else p.find(id)?.second) { textOf = null } }
    S.message?.let { m -> Ask(t("알림", "Note"), { S.message = null }, { NowBtn(t("확인", "OK"), kind = Kind.FILL) { S.message = null } }) { Body(m, modifier = Modifier.semantics { liveRegion = LiveRegionMode.Assertive }) } }
    S.busy?.let { b -> Ask(b, {}, {}) { NowProgress(null) } }
}

@Composable private fun Strip(ts: List<T>) = Row(Modifier.fillMaxWidth().heightIn(min = 60.dp).horizontalScroll(rememberScrollState()).padding(horizontal = 6.dp, vertical = 2.dp), Arrangement.spacedBy(2.dp)) { for (x in ts) Tool(x.icon, x.name, x.on, x.lit, x.flip, onClick = x.go) }
@Composable private fun Grid(ts: List<T>) = FlowRow(Modifier.fillMaxWidth(), Arrangement.spacedBy(2.dp), Arrangement.spacedBy(2.dp)) { for (x in ts) Tool(x.icon, x.name, x.on, x.lit, x.flip, onClick = x.go) }

@Composable
private fun Parts(open: () -> Unit) { val n = Studio.parts.size; val l = LocalLook.current; if (n == 0) return
    Row(Modifier.fillMaxWidth().padding(horizontal = 8.dp, vertical = 3.dp).clip(l.btn).background(l.surface2).clickable(role = Role.Button, onClick = open).heightIn(min = 44.dp).padding(horizontal = 12.dp, vertical = 6.dp), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) { Icon(Icons.Outlined.Computer, null, Modifier.size(18.dp), tint = l.sub); Text(t("PC 에서 편집하는 부분 ${n}개", "$n part(s) edited on the PC"), Modifier.weight(1f), color = l.text, fontSize = 13.sp, lineHeight = 17.sp); Icon(Icons.Outlined.ChevronRight, null, Modifier.size(18.dp), tint = l.sub) } }

@Composable
private fun Preview(modifier: Modifier, add: () -> Unit, link: (Media) -> Unit) {
    val S = Studio; S.rev; val p = S.ed.p; val l = LocalLook.current
    BoxWithConstraints(modifier.fillMaxWidth().background(if (l.dark) Color.Black else l.surface2), Alignment.Center) {
        if (p.main.end == 0L) { Column(Modifier.verticalScroll(rememberScrollState()).padding(20.dp), Arrangement.spacedBy(12.dp), Alignment.CenterHorizontally) { Text(t("영상이나 사진을 골라 시작하세요.", "Pick videos or photos to begin."), color = if (l.dark) Color(0xFFC9CBD6) else l.text, fontSize = 15.sp, textAlign = TextAlign.Center); NowBtn(t("영상 · 사진 고르기", "Pick videos, photos"), kind = Kind.FILL, icon = Icons.Outlined.VideoLibrary, onClick = add) }; return@BoxWithConstraints }
        val k = minOf(maxWidth.value / p.w, maxHeight.value / p.h); val size = Modifier.size((p.w * k).dp, (p.h * k).dp)
        Box(size.semantics { contentDescription = t("미리보기", "Preview") }.clickable(remember { MutableInteractionSource() }, null, onClickLabel = if (S.playing) t("멈춤", "Pause") else t("재생", "Play")) { S.toggle() }, Alignment.Center) {
            AndroidView({ c -> SurfaceView(c).also { S.attach(it) } }, Modifier.fillMaxSize(), onRelease = { S.detach(it) })
            val c = p.main.at(minOf(S.now, p.main.end - 1)); val m = c?.let { p.mediaOf(it) }; val r = m?.let { S.refOf(it) }
            if (c != null && m != null && r == null) Column(Modifier.fillMaxSize().background(Color(0xFF2A2C33)).padding(12.dp), Arrangement.spacedBy(8.dp, Alignment.CenterVertically), Alignment.CenterHorizontally) { Text(t("원본이 없습니다: ", "Original missing: ") + m.name + (if (m.dur > 0) " (${lenText(m.dur)})" else ""), color = Color.White, fontSize = 13.sp, lineHeight = 18.sp, textAlign = TextAlign.Center, maxLines = 3, overflow = TextOverflow.Ellipsis); NowBtn(t("다시 찾기", "Find it")) { link(m) } }
            else if (c != null && c.type !in setOf("video", "image", "color")) Text(t("이 부분은 PC 에서 편집", "This part is edited on the PC"), color = Color(0xFFC9CBD6), fontSize = 14.sp, textAlign = TextAlign.Center)
            else if (!S.fresh && !S.playing && c != null && r != null && (c.type == "video" || c.type == "image")) { Thumbs.tick.intValue; val b = Thumbs.near(r, c.type == "image", ((c.inn + (S.now - c.start) * c.speed) / TPS).toInt()); if (b != null) Image(b.asImageBitmap(), null, Modifier.fillMaxSize().background(Color.Black), contentScale = if (c.o.int("fit") == 1) ContentScale.Crop else ContentScale.Fit) }
        }
    }
}

@Composable
private fun Transport(low: Boolean) { val S = Studio; S.rev; val p = S.ed.p; val l = LocalLook.current; val has = p.dur > 0
    val big = LocalDensity.current.fontScale > 1.3f && !low
    val at = @Composable { m: Modifier -> Text(p.tc(S.now), m.clearAndSetSemantics { }, color = l.text, fontSize = 13.sp, maxLines = 1) }; val all = @Composable { m: Modifier -> Text(p.tc(p.dur), m.semantics { contentDescription = t("전체 길이 ${p.tc(p.dur)}", "Total ${p.tc(p.dur)}") }, color = l.sub, fontSize = 13.sp, textAlign = TextAlign.End, maxLines = 1) }
    if (big) Row(Modifier.fillMaxWidth().padding(horizontal = 12.dp), Arrangement.SpaceBetween) { at(Modifier); all(Modifier) }   // 큰 글자에서는 시각을 윗줄로
    Row(Modifier.fillMaxWidth().padding(horizontal = 8.dp, vertical = if (low) 0.dp else 4.dp), if (big) Arrangement.Center else Arrangement.SpaceBetween, Alignment.CenterVertically) {
        if (!big) at(Modifier.weight(1f)); Row(verticalAlignment = Alignment.CenterVertically) {
            IconBtn(Icons.Outlined.SkipPrevious, t("앞 이음매로", "Previous cut"), has) { S.cut(-1) }; IconBtn(Icons.Outlined.ChevronLeft, t("한 프레임 앞으로", "One frame back"), has) { S.step(-1) }
            IconBtn(if (S.playing) Icons.Outlined.Pause else Icons.Outlined.PlayArrow, if (S.playing) t("멈춤", "Pause") else t("재생", "Play"), has, true) { S.toggle() }
            IconBtn(Icons.Outlined.ChevronRight, t("한 프레임 뒤로", "One frame forward"), has) { S.step(1) }; IconBtn(Icons.Outlined.SkipNext, t("다음 이음매로", "Next cut"), has) { S.cut(1) } }
        if (!big) all(Modifier.weight(1f)) } }

/** 음량 · 빠르기 */
@Composable
private fun Panel(what: String, c: Clip, close: () -> Unit) { val S = Studio; S.rev; val l = LocalLook.current; val vol = what == "vol"; val now = if (vol) (if (c.mute) 0.0 else c.vol()) else c.speed; var live by remember(c.id, what, S.rev) { mutableFloatStateOf((if (vol) now else Math.log(now) / Math.log(2.0)).toFloat()) }; val v = if (vol) live.toDouble() else Math.pow(2.0, live.toDouble())
    fun set(x: Double) { S.edit { if (vol) setVolume(c, x) else setSpeed(c, x) } }
    Column(Modifier.fillMaxWidth().background(l.surface).padding(horizontal = 12.dp, vertical = 4.dp)) { Row(verticalAlignment = Alignment.CenterVertically) { Text((if (vol) t("음량", "Volume") else t("빠르기", "Speed")) + "  " + (if (vol) "${Math.round(v * 100)}%" else num(v) + "×"), Modifier.weight(1f), color = l.text, fontSize = 15.sp, fontWeight = FontWeight.SemiBold); IconBtn(Icons.Outlined.Close, t("닫기", "Close"), onClick = close) }
        Slider(live, { live = it }, Modifier.semantics { contentDescription = if (vol) t("음량", "Volume") else t("빠르기", "Speed"); stateDescription = if (vol) "${Math.round(v * 100)}%" else num(v) + "×" }, valueRange = if (vol) 0f..2f else -2f..3f, onValueChangeFinished = { set(if (vol) Math.round(v * 20) / 20.0 else Math.round(v * 20) / 20.0) })
        Row(Modifier.horizontalScroll(rememberScrollState()).padding(bottom = 6.dp), Arrangement.spacedBy(6.dp)) { for (x in if (vol) listOf(0.0, .25, .5, 1.0, 1.5) else listOf(.5, 1.0, 1.5, 2.0, 4.0)) { val on = Math.abs(x - now) < .001; Box(Modifier.clip(l.btn).border(1.dp, if (on) l.accent else l.ctl.copy(alpha = .5f), l.btn).background(if (on) l.marker else Color.Transparent).clickable(role = Role.Button) { set(x) }.heightIn(min = 44.dp).widthIn(min = 54.dp).padding(horizontal = 10.dp), Alignment.Center) { Text(if (vol) (if (x == 0.0) t("끔", "Off") else "${(x * 100).toInt()}%") else num(x) + "×", color = l.text, fontSize = 14.sp) } } } } }

private val INKS = listOf(0xFFFFFFFF to ("흰색" to "White"), 0xFFFFD84A to ("노랑" to "Yellow"), 0xFF7BE0FF to ("하늘" to "Sky"), 0xFFFF8FB8 to ("분홍" to "Pink"), 0xFF9CF08A to ("연두" to "Green"), 0xFF15171C to ("검정" to "Black"))
/** 글자 넣기 · 고치기. 확인을 눌러야 들어간다 */
@Composable
private fun TextDialog(c: Clip?, close: () -> Unit) { val l = LocalLook.current; val o = c?.text; var s by remember { mutableStateOf(o?.str("text") ?: "") }; var size by remember { mutableFloatStateOf((o?.num("size", 6.0) ?: 5.2).toFloat()) }; var ink by remember { mutableLongStateOf(o?.long("color", 0xFFFFFFFF) ?: 0xFFFFFFFF) }; var box by remember { mutableStateOf((o?.long("box") ?: 0) ushr 24 != 0L) }; val y0 = c?.par("y", 0.0)?.at(0) ?: .43; var pos by remember { mutableStateOf(if (o == null) "b" else if (y0 < -.2) "t" else if (y0 > .2) "b" else "m") }; val pos0 = remember { pos }; val moving = c?.o?.get("y") is JArr
    fun put(t: JObj) { t.put("text", s); t.put("size", JNum(Json.num(Math.round(size * 10) / 10.0))); t.put("color", JNum("$ink")); if (ink == 0xFF15171C) t.put("outline", JNum("${0xE6FFFFFF}")) else if (t.long("outline") == 0xE6FFFFFF) t.put("outline", JNum("${0xE6000000}")); if (box != (t.long("box") ushr 24 != 0L)) t.put("box", JNum(if (box) "${if (ink == 0xFF15171C) 0xB3FFFFFF else 0xA6000000}" else "0")) }
    fun place(x: Clip) { if (!moving && (c == null || pos != pos0)) { x.o.setNum("y", when (pos) { "t" -> -.43; "m" -> 0.0; else -> .43 }, 0.0); x.text?.put("valign", JNum(when (pos) { "t" -> "0"; "m" -> "1"; else -> "2" })) } }
    Ask(if (c == null) t("글자 넣기", "Add text") else t("글자 고치기", "Edit text"), close, { NowBtn(t("취소", "Cancel"), kind = Kind.QUIET, onClick = close); NowBtn(if (c == null) t("넣기", "Add") else t("고치기", "Apply"), kind = Kind.FILL, enabled = s.isNotBlank()) { Studio.edit { if (c == null) addTitle(s, look = { x -> put(x.text!!); place(x) }) else editText(c) { t -> put(t); place(c) } }; close() } }) {
        NowField(s, { s = it.take(500) }, Modifier.fillMaxWidth(), label = { Text(t("화면에 나올 글", "Words on the screen")) }, maxLines = 4)
        Body(t("크기", "Size") + " ${num(size.toDouble())}"); Slider(size, { size = it }, Modifier.semantics { contentDescription = t("글자 크기", "Text size") }, valueRange = 2f..20f)
        Body(t("색", "Colour")); FlowRow(Modifier.fillMaxWidth(), Arrangement.spacedBy(6.dp)) { for ((v, n) in INKS) { val on = v == ink; Box(Modifier.size(48.dp).clip(CircleShape).clickable(role = Role.RadioButton) { ink = v }.semantics { contentDescription = t(n.first, n.second); selected = on }.padding(5.dp).border(if (on) 3.dp else 1.dp, if (on) l.accent else l.ctl, CircleShape).padding(5.dp).background(Color(v), CircleShape)) } }
        Body(t("자리", "Place")); NowChips(listOf("t" to t("위", "Top"), "m" to t("가운데", "Middle"), "b" to t("아래", "Bottom")), pos) { pos = it }; NowToggle(t("글자 뒤에 바탕 상자", "Box behind the text"), null, box) { box = it } }
}
