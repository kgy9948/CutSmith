// 내보내기: 포그라운드 서비스에서 Transformer 로 만들고, 다 되면 갤러리(동영상/CutSmith)로 옮긴다. 원본은 읽기만 한다.
@file:androidx.annotation.OptIn(androidx.media3.common.util.UnstableApi::class, androidx.media3.common.util.ExperimentalApi::class)
package com.namulabs.cutsmith

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.ContentValues
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.media.MediaCodecList
import android.net.Uri
import android.os.Build
import android.os.Handler
import android.os.IBinder
import android.os.Looper
import android.os.PowerManager
import android.provider.MediaStore
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.media3.common.MimeTypes
import androidx.media3.common.util.Clock
import androidx.media3.datasource.DataSourceBitmapLoader
import androidx.media3.exoplayer.source.DefaultMediaSourceFactory
import androidx.media3.transformer.*
import com.namulabs.cutsmith.core.*
import java.io.File
import java.io.IOException

class ExportOpt(val side: Int, val hevc: Boolean, val high: Boolean, val saf: Uri? = null)

object Exporter {
    sealed interface State {
        data object Idle : State
        class Running(val name: String, val part: Int, val progress: Float) : State
        class Done(val name: String, val uri: Uri, val size: Long, val w: Int, val h: Int, val note: String?) : State
        class Failed(val text: String) : State
    }
    var state by mutableStateOf<State>(State.Idle); internal set
    val running get() = state is State.Running
    internal class Work(val name: String, val doc: Doc, val refs: Map<Int, Ref>, val gone: Set<Int>, val opt: ExportOpt); internal var work: Work? = null

    fun bits(w: Int, h: Int, fps: Double, hevc: Boolean, high: Boolean): Int = (w.toDouble() * h * fps * (if (high) .2 else .12) * (if (hevc) .6 else 1.0) * Math.sqrt(30 / fps.coerceAtLeast(24.0))).toLong().coerceIn(1_500_000, 120_000_000).toInt()
    fun bytes(d: Doc, o: ExportOpt): Long { val (w, h) = Render.size(d, o.side); return ((bits(w, h, d.fn / d.fd.toDouble(), o.hevc, o.high) + 192_000L) / 8.0 * d.main.end / TPS).toLong() }
    /** 이 폰의 압축기가 이 크기를 만들 수 있는지 */
    fun can(d: Doc, side: Int, hevc: Boolean): Boolean { val (w, h) = Render.size(d, side); val mime = if (hevc) MimeTypes.VIDEO_H265 else MimeTypes.VIDEO_H264; val f = d.fn / d.fd.toDouble()
        return runCatching { MediaCodecList(MediaCodecList.REGULAR_CODECS).codecInfos.any { i -> i.isEncoder && i.supportedTypes.any { it.equals(mime, true) } && i.getCapabilitiesForType(mime).videoCapabilities.let { v -> v != null && (v.areSizeAndRateSupported(w, h, minOf(f, 30.0)) || v.areSizeAndRateSupported(h, w, minOf(f, 30.0))) } } }.getOrDefault(side <= 1080 && !hevc) }

    fun start(ctx: Context, name: String, d: Doc, refs: Map<Int, Ref>, gone: Set<Int>, o: ExportOpt) {
        if (running) return; val need = bytes(d, o) * 2 + (150L shl 20); val free = ctx.cacheDir.usableSpace
        if (free < need) { state = State.Failed(t("저장 공간이 모자랍니다. 만드는 동안 ${sizeText(need)} 가 필요한데 ${sizeText(free)} 남았습니다.", "Not enough storage: this needs ${sizeText(need)} while it works, and ${sizeText(free)} is free.")); return }
        work = Work(name, d, refs, gone, o); state = State.Running(name, 0, 0f)
        try { ctx.startForegroundService(Intent(ctx, ExportService::class.java)) } catch (e: Exception) { Log.e("내보내기 시작", e); work = null; state = State.Failed(e.say()) }
    }
    fun cancel(ctx: Context) { ctx.startService(Intent(ctx, ExportService::class.java).setAction("stop")) }
    fun clear() { if (!running) state = State.Idle }

    internal fun why(e: Throwable, free: Long): String = when {
        noSpace(e) || free < (30L shl 20) -> t("저장 공간이 가득 차서 멈췄습니다. 공간을 비운 뒤 다시 내보내 주세요. 편집한 것은 그대로 있습니다.", "Storage filled up, so the export stopped. Free some space and export again. Your edit is untouched.")
        e is ExportException && e.errorCode in 3000..3999 -> t("이 폰이 원본 하나를 풀지 못했습니다. 그 영상을 PC 에서 H.264 로 바꾸거나 빼고 다시 해 주세요.", "This phone couldn't decode one of the originals. Convert it to H.264 on the PC, or leave it out.")
        e is ExportException && e.errorCode in 4000..4999 -> t("이 폰의 압축기가 이 크기를 만들지 못했습니다. 더 작은 크기나 H.264 로 다시 해 주세요.", "This phone's encoder couldn't make that size. Try a smaller size or H.264.")
        e is ExportException && (e.errorCode == ExportException.ERROR_CODE_IO_FILE_NOT_FOUND || e.errorCode == ExportException.ERROR_CODE_IO_NO_PERMISSION) -> t("원본 파일 하나가 사라졌습니다. 편집 화면에서 다시 이어 주세요.", "One of the original files is gone. Link it again in the editor.")
        e is ExportException && generateSequence(e as Throwable) { it.cause }.take(8).any { it.message?.startsWith("audio: ") == true } -> t("소리를 읽지 못한 파일이 있습니다: ", "Couldn't read the sound of: ") + generateSequence(e as Throwable) { it.cause }.take(8).first { it.message?.startsWith("audio: ") == true }.message!!.substring(7)
        e is ExportException && (e.errorCode == ExportException.ERROR_CODE_MUXING_TIMEOUT || e.errorCode in 2000..2999) -> t("원본 하나를 읽다가 멈췄습니다. 파일이 상했는지 그 영상을 갤러리에서 끝까지 틀어 보세요. 상했다면 빼고 다시 내보내 주세요.", "Reading one of the originals stalled. Play it through in the gallery to see if it's damaged, and leave it out if it is.")
        e is ExportException -> t("내보내다가 멈췄습니다 (${e.errorCodeName}). 다시 해도 같으면 '문제 알리기' 로 알려 주세요.", "The export stopped (${e.errorCodeName}). If it happens again, please use 'Report a problem'.")
        else -> e.say()
    }
}

class ExportService : Service() {
    private val h = Handler(Looper.getMainLooper()); private var tr: Transformer? = null; private var file: File? = null; private var wake: PowerManager.WakeLock? = null; private var note: String? = null; @Volatile private var stop = false; private var w = 0; private var hh = 0; private var busy = false; private var last = 0
    override fun onBind(i: Intent?): IBinder? = null
    override fun onStartCommand(i: Intent?, f: Int, id: Int): Int {
        last = id
        if (i?.action == "stop") { if (!busy) { stopSelf(id); return START_NOT_STICKY }; cancel(); return START_NOT_STICKY }
        if (busy) return START_NOT_STICKY; val k = Exporter.work; if (k == null) { stopSelf(id); return START_NOT_STICKY }; busy = true; stop = false; note = null; shown = -1   // 앞의 것이 막 끝난 서비스가 그대로 이어서 받을 수도 있다
        try { foreground(k.name) } catch (e: Exception) { Log.e("서비스", e); finish(Exporter.State.Failed(t("지금은 내보내기를 시작할 수 없습니다. 앱을 연 채로 다시 눌러 주세요.", "Can't start the export right now. Keep the app open and try again."))); return START_NOT_STICKY }
        wake = (getSystemService(POWER_SERVICE) as PowerManager).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "cutsmith:export").apply { setReferenceCounted(false); acquire(6 * 3600_000L) }
        bg { try { val (a, b) = Render.size(k.doc, k.opt.side); w = a; hh = b; val c = Render.composition(k.doc, { m -> if (m.id in k.gone) null else k.refs[m.id] }, a, b, true).first; h.post { if (stop) finish(Exporter.State.Idle) else begin(k, c) } } catch (e: Throwable) { Log.e("내보내기 준비", e); h.post { finish(Exporter.State.Failed(Exporter.why(e, cacheDir.usableSpace))) } } }
        return START_NOT_STICKY
    }
    private fun begin(k: Exporter.Work, c: Composition) {
        val d = File(cacheDir, "export").apply { mkdirs() }; d.listFiles()?.forEach { it.delete() }; val f = File(d, "out.mp4"); file = f; val o = k.opt
        val enc = DefaultEncoderFactory.Builder(this).setRequestedVideoEncoderSettings(VideoEncoderSettings.Builder().setBitrate(Exporter.bits(w, hh, k.doc.fn / k.doc.fd.toDouble(), o.hevc, o.high)).build()).setRequestedAudioEncoderSettings(AudioEncoderSettings.Builder().setBitrate(192_000).build()).build()
        val t = Transformer.Builder(this).setVideoMimeType(if (o.hevc) MimeTypes.VIDEO_H265 else MimeTypes.VIDEO_H264).setAudioMimeType(MimeTypes.AUDIO_AAC).setEncoderFactory(enc).setMaxDelayBetweenMuxerSamplesMs(120_000)   // 느린 폰이나 뒤로 간 앱이 25초(기본)를 넘겨 멈추지 않게
            
            .setAssetLoaderFactory(DefaultAssetLoaderFactory(this, DefaultDecoderFactory.Builder(this).build(), Clock.DEFAULT, DefaultMediaSourceFactory(MixSource.Factory()), DataSourceBitmapLoader.Builder(this).build()))
            .addListener(object : Transformer.Listener {
                override fun onCompleted(c: Composition, r: ExportResult) { tr = null; if (r.width > 0) { w = r.width; hh = r.height }; move(k, f) }
                override fun onError(c: Composition, r: ExportResult, e: ExportException) { tr = null; Log.i("내보내기 실패 ${e.errorCodeName} ${generateSequence(e as Throwable) { it.cause }.take(6).joinToString(" < ") { "${it.javaClass.simpleName}: ${it.message}" }}"); val free = cacheDir.usableSpace; f.delete(); finish(Exporter.State.Failed(Exporter.why(e, free))) }
                override fun onFallbackApplied(c: Composition, a: TransformationRequest, b: TransformationRequest) { if (a.videoMimeType != b.videoMimeType) note = t("이 폰이 HEVC 를 만들지 못해 H.264 로 만들었습니다.", "This phone couldn't make HEVC, so it's H.264."); if (b.outputHeight != a.outputHeight) note = t("이 폰의 압축기에 맞춰 크기를 줄였습니다.", "The size was reduced to fit this phone's encoder.") }
            }).build(); tr = t
        try { t.start(c, f.path); tick(k.name) } catch (e: Throwable) { tr = null; f.delete(); finish(Exporter.State.Failed(Exporter.why(e, cacheDir.usableSpace))) }
    }
    private val holder = ProgressHolder(); private var shown = -1
    private fun tick(name: String) { val t = tr ?: return; if (t.getProgress(holder) == Transformer.PROGRESS_STATE_AVAILABLE) { Exporter.state = Exporter.State.Running(name, 1, holder.progress / 100f); if (holder.progress != shown) { shown = holder.progress; show(note(name, shown)) } } else if (Exporter.running) Exporter.state = Exporter.State.Running(name, 1, 0f); h.postDelayed({ tick(name) }, 400) }
    /** 다 만든 것을 갤러리로 */
    private fun move(k: Exporter.Work, f: File) { Exporter.state = Exporter.State.Running(k.name, 2, 1f)
        bg { var u: Uri? = null; try { val title = Bundle.safe(k.name + ".mp4")
            val to: Uri = k.opt.saf ?: if (Build.VERSION.SDK_INT >= 29) contentResolver.insert(MediaStore.Video.Media.getContentUri(MediaStore.VOLUME_EXTERNAL_PRIMARY), ContentValues().apply { put(MediaStore.Video.Media.DISPLAY_NAME, title); put(MediaStore.Video.Media.MIME_TYPE, "video/mp4"); put(MediaStore.Video.Media.RELATIVE_PATH, "Movies/CutSmith"); put(MediaStore.Video.Media.IS_PENDING, 1) }) ?: throw IOException("MediaStore") else throw IOException("no place"); u = to
            (contentResolver.openOutputStream(to, "w") ?: throw IOException("open")).use { o -> f.inputStream().use { i -> val b = ByteArray(1 shl 18); while (true) { if (stop) throw InterruptedException(); val n = i.read(b); if (n < 0) break; o.write(b, 0, n) } } }
            if (k.opt.saf == null) contentResolver.update(to, ContentValues().apply { put(MediaStore.Video.Media.IS_PENDING, 0) }, null, null); val size = f.length(); f.delete(); Log.i("내보냄 ${w}x$hh ${size / 1024} KB"); h.post { finish(Exporter.State.Done(k.name, to, size, w, hh, note)) }
        } catch (e: Throwable) { if (k.opt.saf == null) u?.let { runCatching { contentResolver.delete(it, null, null) } }; val free = cacheDir.usableSpace; f.delete(); h.post { finish(if (e is InterruptedException) Exporter.State.Idle else { Log.e("옮기기", e); Exporter.State.Failed(Exporter.why(e, free)) }) } } }
    }
    private fun cancel() { stop = true; tr?.let { it.cancel(); tr = null; file?.delete(); finish(Exporter.State.Idle) } }
    private fun finish(s: Exporter.State) { busy = false; h.removeCallbacksAndMessages(null); Exporter.work = null; Exporter.state = s; runCatching { wake?.release() }; stopForeground(STOP_FOREGROUND_REMOVE)
        if (s !is Exporter.State.Idle && !MainActivity.front) end(s); stopSelf(last) }
    override fun onTimeout(startId: Int, type: Int) { tr?.cancel(); tr = null; file?.delete(); finish(Exporter.State.Failed(t("Android 가 정한 작업 시간을 넘어 멈췄습니다. 나누어 내보내 주세요.", "Android's time limit for background work ran out. Export it in parts."))) }
    override fun onDestroy() { h.removeCallbacksAndMessages(null); tr?.cancel(); tr = null; runCatching { wake?.release() }; super.onDestroy() }

    // ── 알림 ──
    private fun nm() = getSystemService(NotificationManager::class.java)
    private fun open() = PendingIntent.getActivity(this, 1, Intent(this, MainActivity::class.java).putExtra("open", "export").addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
    private fun note(name: String, p: Int): Notification = Notification.Builder(this, "export").setSmallIcon(R.drawable.ic_stat).setContentTitle(t("영상을 만드는 중", "Making your film")).setContentText(name).setProgress(100, p, p < 0).setOngoing(true).setOnlyAlertOnce(true).setContentIntent(open())
        .addAction(Notification.Action.Builder(null, t("그만두기", "Stop"), PendingIntent.getService(this, 2, Intent(this, ExportService::class.java).setAction("stop"), PendingIntent.FLAG_IMMUTABLE)).build()).build()
    private fun show(n: Notification) { runCatching { nm().notify(41, n) } }
    private fun foreground(name: String) {
        nm().createNotificationChannel(NotificationChannel("export", t("내보내기", "Export"), NotificationManager.IMPORTANCE_LOW)); val n = note(name, -1)
        if (Build.VERSION.SDK_INT >= 35) startForeground(41, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROCESSING) else if (Build.VERSION.SDK_INT >= 29) startForeground(41, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_DATA_SYNC) else startForeground(41, n)
    }
    private fun end(s: Exporter.State) { val (a, b) = if (s is Exporter.State.Done) t("영상이 다 되었습니다", "Your film is ready") to s.name else t("영상을 만들지 못했습니다", "The export didn't finish") to (s as Exporter.State.Failed).text; runCatching { nm().notify(42, Notification.Builder(this, "export").setSmallIcon(R.drawable.ic_stat).setContentTitle(a).setContentText(b).setStyle(Notification.BigTextStyle().bigText(b)).setAutoCancel(true).setContentIntent(open()).build()) } }
}
