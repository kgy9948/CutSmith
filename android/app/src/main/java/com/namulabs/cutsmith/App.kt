package com.namulabs.cutsmith

import android.app.Application
import android.content.Context
import android.content.SharedPreferences
import android.os.Handler
import android.os.Looper
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.namulabs.cutsmith.core.Say
import com.namulabs.theme.Look
import com.namulabs.theme.NowThemes
import java.util.Locale

class App : Application() {
    override fun onCreate() {
        super.onCreate(); ctx = this
        Log.init(this); Prefs.init(this)
        NowThemes.init(this, Look.simple(false, 0xB62779), Look.simple(true, 0xEE7FBB)) { isKo() }
        Updater.init(this); Store.init(this)
        bg { cacheDir.listFiles()?.filter { it.name in setOf("report", "send", "export") }?.forEach { it.deleteRecursively() } }
    }
    companion object { lateinit var ctx: App; private set }
}

private val main = Handler(Looper.getMainLooper())
fun ui(a: () -> Unit) { if (Looper.myLooper() == Looper.getMainLooper()) a() else main.post(a) }
fun later(ms: Long, a: () -> Unit) { main.postDelayed(a, ms) }
fun bg(a: () -> Unit) { kotlin.concurrent.thread { try { a() } catch (e: Throwable) { Log.e("bg", e) } } }

/** 한국어 · English: 설정의 언어 (자동 = 폰 언어를 따름) */
fun t(ko: String, en: String) = if (isKo()) ko else en
fun isKo() = when (Prefs.lang) { "ko" -> true; "en" -> false; else -> Locale.getDefault().language == "ko" }
fun noSpace(e: Throwable?): Boolean { var x = e; var n = 0; while (x != null && n++ < 8) { if (x.message?.contains("ENOSPC") == true || x.message?.contains("No space left") == true) return true; x = x.cause }; return false }
fun Throwable.say(): String = when {
    this is Say -> t(ko, en)
    noSpace(this) -> t("저장 공간이 모자랍니다. 공간을 비운 뒤 다시 해 주세요.", "Not enough storage. Free up some space and try again.")
    this is SecurityException || this is java.io.FileNotFoundException -> t("파일을 열 수 없습니다. 지워졌거나 접근이 끊겼습니다.", "Can't open the file. It was deleted or access to it ended.")
    else -> t("뜻밖의 문제가 생겼습니다: ", "Something unexpected happened: ") + (message ?: javaClass.simpleName).take(160)
}
fun toast(s: String) = ui { android.widget.Toast.makeText(App.ctx, s, android.widget.Toast.LENGTH_LONG).show() }

const val SITE = "https://kgy9948.github.io/CutSmith/"
const val MAIL = "kgy9948@naver.com"
const val X_URL = "https://x.com/daenamu_Labs"
const val DONATE = "https://kgy9948.github.io/#support"

object Prefs {
    private lateinit var p: SharedPreferences
    var lang by mutableStateOf("auto"); private set
    var setupDone = false; private set
    /** 내보내기에서 마지막으로 고른 것 */
    var side by mutableStateOf(1080); private set
    var hevc by mutableStateOf(false); private set
    var high by mutableStateOf(false); private set
    fun init(c: Context) { p = c.getSharedPreferences("cutsmith", Context.MODE_PRIVATE); lang = p.getString("lang", "auto")!!; setupDone = p.getBoolean("setup.done", false); side = p.getInt("ex.side", 1080); hevc = p.getBoolean("ex.hevc", false); high = p.getBoolean("ex.high", false) }
    fun saveLang(v: String) { lang = v; p.edit().putString("lang", v).apply() }
    fun saveExport(s: Int, h: Boolean, q: Boolean) { side = s; hevc = h; high = q; p.edit().putInt("ex.side", s).putBoolean("ex.hevc", h).putBoolean("ex.high", q).apply() }
    fun doneSetup() { setupDone = true; p.edit().putBoolean("setup.done", true).apply() }
}

fun sizeText(n: Long): String = when { n < 1024 -> "$n B"; n < 1 shl 20 -> "%.0f KB".format(n / 1024.0); n < 1 shl 30 -> "%.1f MB".format(n / 1048576.0); else -> "%.2f GB".format(n / 1073741824.0) }
fun dateText(t: Long): String = java.text.SimpleDateFormat(if (isKo()) "M월 d일 HH:mm" else "MMM d, HH:mm", if (isKo()) Locale.KOREAN else Locale.ENGLISH).format(java.util.Date(t))
fun lenText(ticks: Long): String { val s = ticks / (com.namulabs.cutsmith.core.TPS / 10); return if (s < 600) "%.1f".format(s / 10.0) + t("초", " s") else "%d:%02d".format(s / 600, s / 10 % 60) }
