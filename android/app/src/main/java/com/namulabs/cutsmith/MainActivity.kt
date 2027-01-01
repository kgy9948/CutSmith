package com.namulabs.cutsmith

import android.content.Intent
import android.net.Uri
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.toArgb
import com.namulabs.theme.*

/** 켤 때 나오는 'Android 개발자 확인' 안내의 색 (설정 '안내 다시 보기'도 같이 씀) */
internal fun warnLook(c: android.content.Context) = NowThemes.lookNow(c).let { FreeDroidWarn.Look(it.surface.toArgb(), it.text.toArgb(), it.sub.toArgb(), it.line.toArgb(), it.accent.toArgb(), it.cardRadius.value) }

object Nav {
    /** home · editor · export · settings */
    var at by mutableStateOf("home"); var setup by mutableStateOf(!Prefs.setupDone); var opening by mutableStateOf(false)
    fun openProject(id: String) { if (opening) return; opening = true; Studio.open(id) { e -> opening = false; if (e != null) toast(e.say()) else at = "editor" } }
    fun home() { Studio.close(); at = "home" }
}

class MainActivity : ComponentActivity() {
    override fun onCreate(b: Bundle?) {
        super.onCreate(b); AfterUpdate.korean = { isKo() }; AfterUpdate.seen(this); if (b == null) take(intent)
        setContent { NowLook { Root() } }
        NowBoot.play(this, b, NowThemes.isDark(this))
        FreeDroidWarn.korean = { isKo() }; FreeDroidWarn.attach(this, b, { warnLook(this) }, ready = { !Nav.setup && !NowBoot.showing && Nav.at == "home" && Busy.title == null })
        if (Prefs.setupDone) Updater.quiet()
    }
    override fun onNewIntent(i: Intent) { super.onNewIntent(i); FreeDroidWarn.newIntent(this, i); setIntent(i); take(i) }
    override fun onStart() { super.onStart(); front = true; Studio.back() }
    override fun onStop() { front = false; if (!isChangingConfigurations) Studio.stopForBackground(); super.onStop() }
    override fun onResume() { super.onResume(); Updater.resumed(this) }
    private fun take(i: Intent?) {
        if (i?.getStringExtra("open") == "export" && Exporter.state !is Exporter.State.Idle) { Nav.at = "export"; return }
        val u: Uri = when (i?.action) { Intent.ACTION_VIEW -> i.data; Intent.ACTION_SEND -> @Suppress("DEPRECATION") if (Build.VERSION.SDK_INT >= 33) i.getParcelableExtra(Intent.EXTRA_STREAM, Uri::class.java) else i.getParcelableExtra(Intent.EXTRA_STREAM); else -> null } ?: return
        if (u.scheme == "content" && u.authority != "$packageName.files") importFrom(u)
    }
    companion object { @Volatile var front = false }
}

/** 묶음 · 프로젝트 가져오기 → 바로 연다 */
fun importFrom(u: Uri) { if (Busy.title != null) return; Busy.start(t("묶음을 여는 중", "Opening the bundle"))
    bg { try { val (id, miss) = Store.import(u, { Busy.step(it, 0) }) { Busy.stop }; Busy.end(); ui { Nav.home(); Nav.openProject(id); if (miss > 0) Log.i("원본 $miss 개 없음") } } catch (e: Throwable) { Busy.end(); if (e !is InterruptedException) { Log.e("묶음 열기", e); toast(e.say()) } } } }

@Composable
private fun Root() {
    val l = LocalLook.current
    Box(Modifier.fillMaxSize().background(l.window).safeDrawingPadding()) {
        if (Nav.setup) SetupScreen() else when (Nav.at) {
            "editor" -> if (Studio.id != null) EditorScreen() else LaunchedEffect(Unit) { Nav.at = "home" }
            "export" -> ExportScreen(); "settings" -> SettingsScreen(); else -> HomeScreen()
        }
    }
    BackHandler(!Nav.setup && Nav.at == "settings") { Nav.at = "home" }
    BusyDialog(); UpdateDialog()
}
