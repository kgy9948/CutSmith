// 여러 화면이 함께 쓰는 조각
package com.namulabs.cutsmith

import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import com.namulabs.theme.*

@Composable fun Body(s: String, bold: Boolean = false, modifier: Modifier = Modifier) = Text(s, modifier, color = LocalLook.current.text, fontSize = 15.sp, lineHeight = 22.sp, fontWeight = if (bold) FontWeight.SemiBold else null)
@Composable fun Hint(s: String, modifier: Modifier = Modifier) = Text(s, modifier, color = LocalLook.current.sub, fontSize = 13.sp, lineHeight = 19.sp)
@Composable fun Buttons(content: @Composable FlowRowScope.() -> Unit) = FlowRow(Modifier.fillMaxWidth(), Arrangement.spacedBy(8.dp), Arrangement.spacedBy(8.dp), content = content)

/** 창 하나: 제목 · 내용 · 단추 */
@Composable
fun Ask(title: String, onClose: () -> Unit, buttons: @Composable FlowRowScope.() -> Unit, content: @Composable ColumnScope.() -> Unit) = Dialog(onClose, DialogProperties(usePlatformDefaultWidth = false)) { val l = LocalLook.current
    Surface(Modifier.padding(16.dp).widthIn(max = 560.dp).fillMaxWidth(), l.card, l.surface, l.text, border = if (l.dark) null else BorderStroke(1.dp, l.line)) { Column(Modifier.padding(20.dp), Arrangement.spacedBy(14.dp)) {
        Text(title, Modifier.semantics { heading() }, color = l.text, fontSize = 19.sp, lineHeight = 26.sp, fontWeight = FontWeight.Bold); Column(Modifier.weight(1f, false).verticalScroll(rememberScrollState()), Arrangement.spacedBy(10.dp), content = content)
        FlowRow(Modifier.fillMaxWidth(), Arrangement.spacedBy(8.dp, Alignment.End), Arrangement.spacedBy(4.dp), content = buttons) } } }

/** 그림 하나짜리 단추 */
@Composable
fun IconBtn(icon: ImageVector, what: String, enabled: Boolean = true, big: Boolean = false, onClick: () -> Unit) { val l = LocalLook.current
    Box(Modifier.clip(l.btn).then(if (big) Modifier.background(if (enabled) l.accent else l.surface2, l.btn) else Modifier).clickable(enabled, role = Role.Button, onClick = onClick).semantics { contentDescription = what }.size(if (big) 56.dp else 48.dp, 48.dp), Alignment.Center) { Icon(icon, null, Modifier.size(if (big) 28.dp else 24.dp), tint = if (!enabled) l.sub.copy(alpha = .45f) else if (big) l.onAccent else l.text) } }

/** 그림 + 글자 도구 단추 */
@Composable
fun Tool(icon: ImageVector, name: String, enabled: Boolean = true, on: Boolean = false, flip: Boolean = false, modifier: Modifier = Modifier, onClick: () -> Unit) { val l = LocalLook.current; val c = if (enabled) l.text else l.sub.copy(alpha = .5f)
    Column(modifier.clip(l.btn).then(if (on) Modifier.background(l.marker) else Modifier).clickable(enabled, role = Role.Button, onClick = onClick).semantics(mergeDescendants = true) { }.widthIn(min = 62.dp).heightIn(min = 56.dp).padding(horizontal = 6.dp, vertical = 6.dp), Arrangement.spacedBy(3.dp, Alignment.CenterVertically), Alignment.CenterHorizontally) { Icon(icon, null, Modifier.size(23.dp).graphicsLayer { scaleX = if (flip) -1f else 1f }, tint = c); Text(name, color = c, fontSize = 12.sp, lineHeight = 15.sp, maxLines = 1, overflow = TextOverflow.Ellipsis, textAlign = TextAlign.Center) } }

/** 오래 걸리는 일 하나 (묶음 만들기 · 풀기): 진행과 그만두기 */
object Busy {
    var title by mutableStateOf<String?>(null); var frac by mutableStateOf<Float?>(null); var note by mutableStateOf(""); @Volatile var stop = false; private var at = 0L
    fun start(s: String) { title = s; frac = null; note = ""; stop = false }
    fun step(done: Long, all: Long) { val n = System.currentTimeMillis(); if (n - at < 120) return; at = n; ui { frac = if (all > 0) (done.toFloat() / all).coerceIn(0f, 1f) else null; note = sizeText(done) } }
    fun end() = ui { title = null }
}
@Composable fun BusyDialog() { val s = Busy.title ?: return; Ask(s, {}, { NowBtn(t("그만두기", "Stop"), kind = Kind.QUIET) { Busy.stop = true } }) { NowProgress(Busy.frac); if (Busy.note != "") Hint(Busy.note) } }
