// 내보내기: 고르기 → 만드는 중 → 다 됨
package com.namulabs.cutsmith

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.*
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import com.namulabs.cutsmith.core.*
import com.namulabs.theme.*

@Composable
fun ExportScreen() {
    val s = Exporter.state; val ctx = LocalContext.current; fun leave() { if (!Exporter.running) Exporter.clear(); Nav.at = if (Studio.id != null) "editor" else "home" }; BackHandler { leave() }
    when (s) {
        is Exporter.State.Running -> NowPage(t("영상을 만드는 중", "Making your film"), s.name, { leave() }) {
            NowBox { Body(if (s.part == 0) t("준비하는 중", "Getting ready") else if (s.part == 2) t("갤러리에 담는 중", "Saving to the gallery") else "${(s.progress * 100).toInt()}%", true); NowProgress(if (s.part == 1) s.progress else null); Hint(t("다른 앱을 써도 계속 만듭니다. 알림에서 진행을 볼 수 있습니다.", "It keeps going while you use other apps. The notification shows progress.")); if (s.part < 2) NowBtn(t("그만두기", "Stop")) { Exporter.cancel(ctx) } } }
        is Exporter.State.Done -> NowPage(t("다 되었습니다", "All done"), s.name, { leave() }) {
            NowBox { Body("${s.w} × ${s.h} · ${sizeText(s.size)}", true, Modifier.semantics { liveRegion = LiveRegionMode.Polite }); Hint(if (Build.VERSION.SDK_INT >= 29) t("갤러리의 CutSmith 앨범에 있습니다.", "It's in the CutSmith album of your gallery.") else t("고른 곳에 저장했습니다.", "Saved where you chose.")); s.note?.let { Hint(it) }
                fun send(a: String) { runCatching { val i = Intent(a); if (a == Intent.ACTION_SEND) i.setType("video/mp4").putExtra(Intent.EXTRA_STREAM, s.uri) else i.setDataAndType(s.uri, "video/mp4"); i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION); ctx.startActivity(if (a == Intent.ACTION_SEND) Intent.createChooser(i, null) else i) }.onFailure { toast(t("열 수 있는 앱이 없습니다.", "No app can open it.")) } }
                Buttons { NowBtn(t("보기", "Watch"), kind = Kind.FILL, icon = Icons.Outlined.PlayArrow) { send(Intent.ACTION_VIEW) }; NowBtn(t("공유", "Share"), icon = Icons.Outlined.Share) { send(Intent.ACTION_SEND) }; NowBtn(t("닫기", "Close"), kind = Kind.QUIET) { leave() } } } }
        is Exporter.State.Failed -> NowPage(t("만들지 못했습니다", "It didn't work out"), null, { leave() }) { NowBox { Body(s.text, modifier = Modifier.semantics { liveRegion = LiveRegionMode.Assertive }); Buttons { if (Studio.id != null) NowBtn(t("다시 고르기", "Choose again"), kind = Kind.FILL) { Exporter.clear() }; NowBtn(t("닫기", "Close"), kind = Kind.QUIET) { leave() } } } }
        else -> if (Studio.id == null) LaunchedEffect(Unit) { Nav.at = "home" } else Choose { leave() }
    }
}

@Composable
private fun Choose(back: () -> Unit) {
    val ctx = LocalContext.current; val d = Studio.ed.p; val sides = remember { listOf(720, 1080, 2160).filter { it <= maxOf(1080, minOf(d.w, d.h)) || it == 2160 }.filter { Exporter.can(d, it, false) || Exporter.can(d, it, true) }.ifEmpty { listOf(720) } }
    var side by remember { mutableIntStateOf(Prefs.side.takeIf { it in sides } ?: sides.last { it <= 1080 || it == sides[0] }) }; val hevcOk = remember(side) { Exporter.can(d, side, true) }; val avcOk = remember(side) { Exporter.can(d, side, false) }; var hevc by remember { mutableStateOf(Prefs.hevc) }; var high by remember { mutableStateOf(Prefs.high) }
    val h = (hevc && hevcOk) || !avcOk; val o = ExportOpt(side, h, high); val miss = Studio.missing(); val (w, hh) = Render.size(d, side); val parts = Studio.parts.filter { !it.drawn }; val hdr = d.media.any { m -> m.hdr && d.main.clips.any { it.media == m.id } }; val long = d.main.end > TPS * 3600 * 6
    fun go(saf: android.net.Uri?) { Prefs.saveExport(side, hevc, high); Studio.pause(); Studio.flush(); val (r, g) = Studio.snapshot(); Exporter.start(ctx, Studio.name, Doc.parse(d.json()), r, g, ExportOpt(side, h, high, saf)) }
    val save = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("video/mp4")) { u -> if (u != null) go(u) }
    fun begin() { if (Build.VERSION.SDK_INT >= 29) go(null) else save.launch(Bundle.safe(Studio.name + ".mp4")) }
    val ask = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { begin() }
    NowPage(t("내보내기", "Export"), "${Studio.name} · ${lenText(d.main.end)}", back, dock = { NowDock(t("약 ${sizeText(Exporter.bytes(d, o))}", "About ${sizeText(Exporter.bytes(d, o))}")) { NowBtn(t("만들기", "Make film"), kind = Kind.FILL, enabled = miss.isEmpty() && d.main.end > 0 && !long) { if (Build.VERSION.SDK_INT >= 33 && ctx.checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) ask.launch(Manifest.permission.POST_NOTIFICATIONS) else begin() } } }) {
        if (miss.isNotEmpty()) NowSection(t("먼저 원본을 이어 주세요", "Link the originals first")) { Body(miss.take(5).joinToString("\n") { it.name + if (it.dur > 0) " · ${lenText(it.dur)}" else "" }); NowBtn(t("편집으로 돌아가기", "Back to the edit"), onClick = back) }
        if (long) NowSection(t("너무 깁니다", "Too long")) { Body(t("한 번에 6시간까지 만들 수 있습니다.", "Up to 6 hours at a time.")) }
        NowSection(t("크기", "Size"), "$w × $hh · ${"%.2f".format(d.fn / d.fd.toDouble()).trimEnd('0').trimEnd('.')} fps") { NowChips(sides.map { "$it" to if (it == 2160) "4K" else "${it}p" }, "$side") { side = it.toInt() }; if (side > minOf(d.w, d.h)) Hint(t("원본보다 큰 크기라 더 또렷해지지는 않습니다.", "Bigger than the originals, so it won't look sharper.")) }
        NowSection(t("화질", "Quality")) { NowChips(listOf("0" to t("보통", "Normal"), "1" to t("높게", "High")), if (high) "1" else "0") { high = it == "1" }
            if (hevcOk && avcOk) NowToggle(t("HEVC 로 더 작게", "Smaller file with HEVC"), t("오래된 기기에서는 열리지 않을 수 있습니다.", "Some older devices can't play it."), hevc) { hevc = it } }
        if (parts.isNotEmpty()) NowSection(t("이 부분은 빠집니다", "These parts are left out"), t("PC 에서만 그릴 수 있는 것입니다. 프로젝트에는 그대로 남아 있으니 모두 넣으려면 PC 에서 내보내세요.", "Only the PC version can draw them. They stay in the project; export on the PC to include them.")) { Body(parts.groupBy { t(it.ko, it.en) }.entries.take(8).joinToString("\n") { "• " + it.key + if (it.value.size > 1) " × ${it.value.size}" else "" }) }
        if (hdr) NowSection(t("HDR 영상", "HDR video")) { Body(t("밝은 HDR 색을 보통 색(SDR)으로 바꿔 만듭니다.", "HDR colours are converted to standard (SDR).")) }
    }
}
