// 첫 화면: 편집 목록
package com.namulabs.cutsmith

import android.content.Intent
import android.graphics.BitmapFactory
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.grid.*
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.content.FileProvider
import com.namulabs.cutsmith.core.Bundle
import com.namulabs.cutsmith.core.Say
import com.namulabs.theme.*
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.File

@Composable
fun HomeScreen() {
    val l = LocalLook.current; val list = Store.list; var ask by remember { mutableStateOf<Pair<String, Entry>?>(null) }
    val pick = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { u -> if (u != null) importFrom(u) }
    LaunchedEffect(Unit) { Store.reload() }
    LazyVerticalGrid(GridCells.Adaptive(300.dp), Modifier.fillMaxSize(), contentPadding = PaddingValues(16.dp, 8.dp, 16.dp, 28.dp), horizontalArrangement = Arrangement.spacedBy(12.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        item(span = { GridItemSpan(maxLineSpan) }) { Row(verticalAlignment = Alignment.CenterVertically) { Text("CutSmith", Modifier.weight(1f).semantics { heading() }, fontSize = 24.sp, fontWeight = FontWeight.Bold, color = l.text); IconBtn(Icons.Outlined.Settings, t("설정", "Settings")) { Nav.at = "settings" } } }
        item(span = { GridItemSpan(maxLineSpan) }) { Buttons { NowBtn(t("새 편집", "New edit"), kind = Kind.FILL, icon = Icons.Outlined.Add) { Store.run { val id = Store.create(); Store.reload(); ui { Nav.openProject(id) } } }; NowBtn(t("PC 에서 가져오기", "Bring from PC"), icon = Icons.Outlined.FolderOpen) { pick.launch(arrayOf("*/*")) } } }
        if (Exporter.state !is Exporter.State.Idle) item(span = { GridItemSpan(maxLineSpan) }) { val s = Exporter.state; NowBox(onClick = { Nav.at = "export" }) { Body(when (s) { is Exporter.State.Running -> t("'${s.name}' 을 만드는 중", "Making '${s.name}'"); is Exporter.State.Done -> t("'${s.name}' 이 다 되었습니다", "'${s.name}' is ready"); else -> t("내보내기가 끝나지 못했습니다", "The export didn't finish") }, true); if (s is Exporter.State.Running) NowProgress(if (s.part == 1) s.progress else null) } }
        if (list != null && list.isEmpty()) item(span = { GridItemSpan(maxLineSpan) }) { NowEmpty(t("아직 편집한 것이 없습니다.\n'새 편집' 을 누르고 영상이나 사진을 고르면 시작합니다.", "No edits yet.\nTap 'New edit' and pick some videos or photos to begin.")) }
        items(list ?: emptyList(), key = { it.id }) { e -> Card(e) { ask = it to e } }
    }
    val a = ask; if (a != null) { val (what, e) = a; val close = { ask = null }
        when (what) {
            "rename" -> { var n by remember { mutableStateOf(e.name) }; Ask(t("이름 바꾸기", "Rename"), close, { NowBtn(t("취소", "Cancel"), kind = Kind.QUIET, onClick = close); NowBtn(t("바꾸기", "Rename"), kind = Kind.FILL, enabled = n.isNotBlank()) { Store.rename(e.id, n); close() } }) { NowField(n, { n = it.take(60) }, Modifier.fillMaxWidth(), singleLine = true, label = { Text(t("편집 이름", "Name of this edit")) }) } }
            "delete" -> Ask(t("'${e.name}' 을 지울까요?", "Delete '${e.name}'?"), close, { NowBtn(t("취소", "Cancel"), kind = Kind.QUIET, onClick = close); NowBtn(t("지우기", "Delete"), kind = Kind.DANGER) { Store.delete(e.id); close() } }) { Body(t("편집한 내용이 지워지고 되돌릴 수 없습니다. 갤러리의 원본 영상과 이미 내보낸 영상은 그대로 있습니다.", "The edit is removed for good. The originals in your gallery and films you've already exported stay.")) }
            "send" -> SendDialog(e.id, e.name, close)
        } }
}

@Composable
private fun Card(e: Entry, menu: (String) -> Unit) {
    val l = LocalLook.current; var open by remember { mutableStateOf(false) }; val f = Store.thumb(e.id); val img by produceState<ImageBitmap?>(null, e.id, e.time, f.lastModified()) { value = withContext(Dispatchers.IO) { runCatching { BitmapFactory.decodeFile(f.path)?.asImageBitmap() }.getOrNull() } }
    Surface(Modifier.fillMaxWidth(), l.card, l.surface, l.text, border = if (l.dark) null else androidx.compose.foundation.BorderStroke(1.dp, l.line)) {
        Row(Modifier.clickable(onClickLabel = t("열기", "Open")) { Nav.openProject(e.id) }.padding(10.dp), Arrangement.spacedBy(12.dp), Alignment.CenterVertically) {
            Box(Modifier.size(104.dp, 64.dp).clip(l.btn).background(l.surface2), Alignment.Center) { img?.let { Image(it, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop) } ?: Icon(Icons.Outlined.Movie, null, tint = l.sub) }
            Column(Modifier.weight(1f), Arrangement.spacedBy(3.dp)) { Text(e.name, color = l.text, fontSize = 16.sp, lineHeight = 21.sp, fontWeight = FontWeight.SemiBold, maxLines = 2, overflow = TextOverflow.Ellipsis); Hint(if (e.clips == 0) t("비어 있음", "Empty") else t("${lenText(e.dur)} · 클립 ${e.clips}개", "${lenText(e.dur)} · ${e.clips} clip(s)")); Hint(dateText(e.time)) }
            Box { IconBtn(Icons.Outlined.MoreVert, t("'${e.name}' 더 보기", "More for '${e.name}'")) { open = true }
                DropdownMenu(open, { open = false }) { for ((k, s) in listOf("send" to t("PC 로 보내기", "Send to PC"), "rename" to t("이름 바꾸기", "Rename"), "copy" to t("복제", "Duplicate"), "delete" to t("지우기", "Delete"))) DropdownMenuItem({ Text(s, fontSize = 15.sp) }, { open = false; if (k == "copy") Store.copy(e.id) else menu(k) }) } }
        } }
}

/** PC 로 보내기: 원본까지 · 프로젝트만 */
@Composable
fun SendDialog(id: String, name: String, close: () -> Unit) {
    val ctx = LocalContext.current; var full by remember { mutableStateOf(true) }; val size by produceState<Pair<Long, Int>?>(null) { value = withContext(Dispatchers.IO) { runCatching { val l = Store.links(id); l.values.sumOf { if (it.file != null) it.file.length() else maxOf(0, it.size) } to l.size }.getOrNull() } }
    fun go(done: (() -> Unit)?, out: () -> java.io.OutputStream, fail: () -> Unit) { Busy.start(t("PC 로 보낼 묶음을 만드는 중", "Packing for the PC")); val f = full; bg { try { Store.export(id, f, out(), { a, b -> Busy.step(a, b) }) { Busy.stop }; Busy.end(); ui { done?.invoke() } } catch (e: Throwable) { Busy.end(); fail(); if (e !is InterruptedException) { Log.e("묶음 만들기", e); toast(e.say()) } } } }
    val save = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/octet-stream")) { u -> if (u != null) { go({ toast(t("묶음을 저장했습니다. PC 의 CutSmith 에서 여세요.", "Saved. Open it in CutSmith on the PC.")) }, { ctx.contentResolver.openOutputStream(u, "w")!! }, { runCatching { android.provider.DocumentsContract.deleteDocument(ctx.contentResolver, u) } }); close() } }
    Ask(t("PC 로 보내기", "Send to PC"), close, { NowBtn(t("취소", "Cancel"), kind = Kind.QUIET, onClick = close)
        NowBtn(t("공유", "Share"), icon = Icons.Outlined.Share) { val f = File(File(ctx.cacheDir, "send").apply { deleteRecursively(); mkdirs() }, Bundle.safe("$name.enowz")); if (full && f.parentFile!!.usableSpace < (size?.first ?: 0) + Bundle.RESERVE) { toast(t("저장 공간이 모자랍니다. '파일로 저장' 이나 '프로젝트만' 으로 해 주세요.", "Not enough storage. Use 'Save as file' or 'Project only'.")); return@NowBtn }
            go({ ctx.startActivity(Intent.createChooser(Intent(Intent.ACTION_SEND).setType("application/octet-stream").putExtra(Intent.EXTRA_STREAM, FileProvider.getUriForFile(ctx, ctx.packageName + ".files", f)).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION), null)) }, { f.outputStream() }, { f.delete() }); close() }
        NowBtn(t("파일로 저장", "Save as file"), kind = Kind.FILL) { save.launch(Bundle.safe("$name.enowz")) } }) {
        NowChips(listOf("1" to t("원본까지", "With originals") + (size?.let { " · " + sizeText(it.first) } ?: ""), "0" to t("프로젝트만", "Project only")), if (full) "1" else "0") { full = it == "1" }
        Body(if (full) t("PC 에서 풀면 바로 이어서 편집할 수 있습니다.", "Ready to edit as soon as the PC unpacks it.") else t("원본이 이미 PC 에 있을 때 고르세요. 파일이 아주 작습니다.", "For when the originals are already on the PC. The file is tiny."))
        Hint(t("PC 의 CutSmith 1.16 부터 열 수 있습니다. 그 앞 버전에서는 확장자를 .zip 으로 바꿔 풀고 안의 project.enow 를 여세요.", "Opens in CutSmith 1.16 or newer on the PC. In older ones, rename it to .zip, unpack it and open project.enow.")) }
}
