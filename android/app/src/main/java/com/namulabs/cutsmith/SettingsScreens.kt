// 설정 · 처음 설정 · 업데이트 창
package com.namulabs.cutsmith

import android.content.Intent
import android.net.Uri
import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.*
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.BugReport
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import com.namulabs.cutsmith.core.Release
import com.namulabs.cutsmith.core.UpdateCore
import com.namulabs.theme.*

@Composable private fun LookSettings() { NowChips(listOf("auto" to t("자동", "Auto"), "light" to t("밝게", "Light"), "dark" to t("어둡게", "Dark")), NowThemes.id) { NowThemes.choose(it) } }
@Composable private fun LangSettings() { NowChips(listOf("auto" to t("폰을 따름", "Same as phone"), "ko" to "한국어", "en" to "English"), Prefs.lang) { Prefs.saveLang(it) } }

@Composable
fun SettingsScreen() = NowPage(t("설정", "Settings"), null, { Nav.at = "home" }) {
    NowPanes(listOf(
        Pane(t("화면", "Look")) { LookSettings(); Body(t("언어", "Language")); LangSettings(); val ctx = LocalContext.current; var boot by remember { mutableStateOf(NowBoot.wanted(ctx)) }; NowToggle(t("켤 때 대장간 애니메이션 보기", "Forge animation at start"), null, boot) { boot = it; NowBoot.setWanted(ctx, it) } },
        Pane(t("원본과 저장", "Originals and storage")) { Body(t("원본 영상은 읽기만 합니다. 고치거나 지우지 않습니다.", "Your originals are only read, never changed or deleted.")); Body(t("편집은 바꿀 때마다 저절로 저장됩니다.", "Edits save themselves with every change.")); Hint(t("갤러리에서 원본을 지우면 편집에서 그 자리가 비고, 다른 곳에 있는 같은 파일로 다시 이을 수 있습니다. 앱을 지우면 편집도 함께 지워지니 필요한 것은 먼저 PC 로 보내세요.", "If you delete an original from the gallery its place goes blank, and you can link the same file from elsewhere. Uninstalling the app removes your edits, so send the ones you need to the PC first.")) },
        Pane(t("업데이트", "Updates")) { UpdateSettings() }, Pane(t("정보", "About")) { About() }))
}

@Composable
private fun UpdateSettings() {
    NowToggle(t("하루에 한 번 새 버전 보기", "Look for new versions daily"), t("앱을 열 때만 확인합니다.", "Only checks when you open the app."), Updater.auto) { Updater.saveAuto(it) }
    val cx = LocalContext.current; var re by remember { mutableStateOf(AfterUpdate.on(cx)) }; NowToggle(t("업데이트한 뒤 다시 켜기", "Reopen after updating"), t("바로 열리지 않으면 알림이 옵니다.", "If it can't open by itself you get a notification."), re) { re = it; AfterUpdate.setOn(cx, it) }
    NowToggle(t("베타도 받기", "Include betas"), t("이 앱은 아직 베타입니다. 끄면 정식판이 나올 때까지 기다립니다.", "This app is still a beta. Turn it off to wait for the first full version."), Updater.betas) { Updater.saveBetas(it) }
    val s = Updater.state; val has = s is Updater.State.Found || s is Updater.State.Getting || s is Updater.State.Ready; NowBtn(if (has) t("새 버전 보기", "See the new version") else t("지금 확인", "Check now")) { if (has) Updater.open = true else Updater.check() }
}

@Composable
fun UpdateDialog() {
    if (!Updater.open) return; val s = Updater.state; val ctx = LocalContext.current; val close = { Updater.open = false }; val busy = Exporter.running
    @Composable fun Notes(r: Release) { Body("${BuildConfig.VERSION_NAME} → ${r.version}" + if (r.size > 0) " · " + sizeText(r.size) else "", true); Hint(UpdateCore.notes(r.notes, isKo()).ifEmpty { t("바뀐 점은 웹사이트에 적혀 있습니다.", "The website lists what changed.") }) }
    Ask(if (s is Updater.State.Found || s is Updater.State.Getting || s is Updater.State.Ready) t("새 CutSmith 가 나왔습니다", "A new CutSmith is out") else t("새 버전 확인", "Checking for updates"), close, {
        if (s is Updater.State.Found) NowBtn(t("이 버전 건너뛰기", "Skip this version"), kind = Kind.QUIET) { Updater.skip(s.r) }; NowBtn(t("나중에", "Later"), kind = Kind.QUIET, onClick = close)
        when (s) { is Updater.State.Found -> NowBtn(t("받기", "Download"), kind = Kind.FILL) { AfterUpdate.ask(ctx); Updater.download(s.r) }; is Updater.State.Getting -> NowBtn(t("멈추기", "Stop")) { Updater.cancel() }; is Updater.State.Ready -> NowBtn(if (Updater.needPermission) t("설치 허용 열기", "Open the permission") else t("설치", "Install"), kind = Kind.FILL, enabled = !busy) { if (Updater.needPermission) Updater.askPermission(ctx) else Updater.install(ctx) }; is Updater.State.Failed -> NowBtn(t("다시 시도", "Try again"), kind = Kind.FILL) { s.again?.let { Updater.download(it) } ?: Updater.check() }; else -> {} } }) {
        when (s) { Updater.State.Idle, Updater.State.Checking -> NowProgress(null); Updater.State.Latest -> Body(t("가장 새 버전(${BuildConfig.VERSION_NAME})을 쓰고 있습니다.", "You have the newest version, ${BuildConfig.VERSION_NAME}.")); is Updater.State.Failed -> Body(s.text); is Updater.State.Found -> Notes(s.r); is Updater.State.Getting -> { NowProgress(if (s.total > 0) s.done.toFloat() / s.total else null); Hint(sizeText(s.done)) }
            is Updater.State.Ready -> { Body(if (Updater.needPermission) t("CutSmith 가 새 버전을 설치할 수 있게 허용해 주세요. 받은 파일은 그대로 있습니다.", "Allow CutSmith to install its new version. The download is kept.") else if (busy) t("영상을 다 만든 뒤에 설치할 수 있습니다.", "You can install it once the film is finished.") else t("확인을 마쳤습니다. 설치해도 편집은 모두 남습니다.", "Checked and ready. All your edits stay.")); Notes(s.r) } } }
}

@Composable
private fun About() {
    val ctx = LocalContext.current; var report by remember { mutableStateOf(false) }; var lic by remember { mutableStateOf(false) }; fun open(u: String) { runCatching { ctx.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(u))) } }
    Body("CutSmith ${BuildConfig.VERSION_NAME}" + if (BuildConfig.BETA) t(" 베타", " beta") else "", true); Hint(t("폰에서 고르고 자른 뒤, 여기서 끝내거나 PC 의 CutSmith 로 넘겨 마무리합니다. 영상은 이 폰 밖으로 나가지 않습니다.", "Pick and cut on the phone, then finish here or hand over to CutSmith on the PC. Your videos never leave this phone.")); Hint("NAMU.LABS · GPL-3.0")
    Buttons { NowBtn(t("문제 알리기", "Report a problem"), icon = Icons.Outlined.BugReport) { report = true }; NowBtn(t("이메일", "Email")) { open("mailto:$MAIL?subject=" + Uri.encode("[CutSmith Android ${BuildConfig.VERSION_NAME}]")) }; NowBtn("X") { open(X_URL) }; NowBtn(t("후원", "Support")) { open(DONATE) }; NowBtn(t("웹사이트", "Website")) { open(SITE) }; NowBtn(t("처음 안내 다시 보기", "Show the intro again")) { Nav.setup = true }; NowBtn(t("오픈소스", "Open source")) { lic = true } }
    NowBtn(FreeDroidWarn.againText()) { FreeDroidWarn.again(ctx) { warnLook(ctx) } }
    if (lic) Ask(t("오픈소스", "Open source"), { lic = false }, { NowBtn(t("닫기", "Close"), kind = Kind.FILL) { lic = false } }) { Body("AndroidX Media3 · Jetpack Compose · AndroidX\nKotlin · kotlinx.coroutines\nGuava (Google)\nFreeDroidWarn — woheller69 (text and links)"); Hint("Apache License 2.0\nhttps://www.apache.org/licenses/LICENSE-2.0") }
    if (report) { var what by remember { mutableStateOf("") }
        Ask(t("문제 알리기", "Report a problem"), { report = false }, { NowBtn(t("취소", "Cancel"), kind = Kind.QUIET) { report = false }; NowBtn(t("메일로", "To mail"), kind = Kind.FILL) { report = false; Log.report(ctx, what) } }) { Body(t("최근 기록에서 파일 이름과 주소를 가린 뒤 메일 쓰기 화면에 붙입니다. 영상은 담기지 않고, 보내기는 직접 누릅니다.", "Attaches the recent log to a mail draft with file names and addresses hidden. No videos are included, and you press send yourself.")); NowField(what, { what = it }, Modifier.fillMaxWidth().heightIn(min = 96.dp), placeholder = { Text(t("무엇을 하다가 어떻게 되었나요?", "What were you doing, and what happened?")) }); Hint(Log.device(ctx)) } }
}

/** 처음 안내: 단계마다 건너뛸 수 있음 */
@Composable
fun SetupScreen() {
    var step by remember { mutableIntStateOf(0) }; fun end() { Prefs.doneSetup(); Nav.setup = false }; BackHandler { if (step > 0) step-- else end() }
    NowPage(listOf(t("안녕하세요", "Hello"), t("이렇게 자릅니다", "How cutting works"))[step], "${step + 1} / 2", dock = { NowDock { if (step == 0) NowBtn(t("건너뛰기", "Skip"), kind = Kind.QUIET) { end() } else NowBtn(t("이전", "Back")) { step-- }; NowBtn(if (step == 0) t("다음", "Next") else t("시작하기", "Start"), kind = Kind.FILL) { if (step == 0) step++ else end() } } }) {
        if (step == 0) { NowSection(t("폰에서 자르는 CutSmith", "CutSmith for cutting on the phone")) { Body(t("• 영상과 사진을 골라 잇고 자릅니다.\n• 글자 한 줄과 음악 한 줄을 얹습니다.\n• 여기서 끝내거나 PC 의 CutSmith 로 넘깁니다.", "• Pick videos and photos, join them and cut.\n• Add a line of text and a line of music.\n• Finish here or hand over to CutSmith on the PC.")); Hint(t("베타입니다. 중요한 작업은 PC 에도 남겨 두세요.", "This is a beta. Keep a copy of important work on the PC.")) }; NowSection(t("언어", "Language")) { LangSettings() }; NowSection(t("화면", "Look")) { LookSettings() } }
        else { NowSection(t("선은 가만히, 필름이 움직입니다", "The line stays, the film moves")) { Body(t("가운데 세로선이 '지금' 입니다. 손가락으로 필름을 밀어 자를 곳을 선에 맞추고 단추를 누르세요.", "The line in the middle is Now. Slide the film until the spot is on the line, then tap a button.")); Body(t("• 나누기: 선에서 둘로\n• 앞 지우기 · 뒤 지우기: 선의 앞이나 뒤를 버리고 당김\n• 장면: 지금 화면을 사진으로 찍어 끼움", "• Split: in two at the line\n• Cut before / after: drop what's on that side and close up\n• Still: freeze the picture at the line and insert it")) }
            NowSection(t("원본은 안전합니다", "Your originals are safe")) { Body(t("갤러리의 영상은 읽기만 합니다. 고른 것 말고는 보지 않고, 어디로도 보내지 않습니다.", "Videos in your gallery are only read. The app sees just what you pick and sends nothing anywhere.")) } } }
}
