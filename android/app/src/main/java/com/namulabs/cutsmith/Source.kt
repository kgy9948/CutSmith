// 원본 파일 다루기: 정보 읽기 · 작은 그림 · 사진 준비. 원본은 읽기만 한다 (고치거나 지우는 코드가 없음).
package com.namulabs.cutsmith

import android.content.Intent
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.ImageDecoder
import android.graphics.Matrix
import android.media.ExifInterface
import android.media.MediaExtractor
import android.media.MediaFormat
import android.media.MediaMetadataRetriever
import android.net.Uri
import android.os.Build
import android.provider.OpenableColumns
import android.util.LruCache
import com.namulabs.cutsmith.core.*
import java.io.File
import java.io.FileInputStream
import java.security.MessageDigest
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicInteger
import kotlin.math.abs
import kotlin.math.ln

/** 미디어 하나가 이 폰의 어디에 있는지 */
class Ref(val uri: Uri, val file: File? = null, val size: Long = -1)

object Source {
    private val cr get() = App.ctx.contentResolver
    fun uriOf(f: File): Uri = Uri.fromFile(f)
    fun can(r: Ref): Boolean = if (r.file != null) r.file.exists() else runCatching { cr.openFileDescriptor(r.uri, "r")?.use { true } ?: false }.getOrDefault(false)
    /** 다음에 켰을 때도 열 수 있게 (시스템 선택 창이 준 읽기 권한을 이어서 가짐) */
    fun keep(u: Uri) = runCatching { cr.takePersistableUriPermission(u, Intent.FLAG_GRANT_READ_URI_PERMISSION) }.isSuccess
    fun nameSize(u: Uri): Pair<String, Long> { var n = ""; var s = -1L; runCatching { cr.query(u, arrayOf(OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE), null, null, null)?.use { c -> if (c.moveToFirst()) { n = c.getString(0) ?: ""; if (!c.isNull(1)) s = c.getLong(1) } } }; return n.ifEmpty { u.lastPathSegment ?: "media" } to s }

    private fun <T> withFd(r: Ref, f: (java.io.FileDescriptor) -> T): T = if (r.file != null) FileInputStream(r.file).use { f(it.fd) } else (cr.openFileDescriptor(r.uri, "r") ?: throw java.io.FileNotFoundException()).use { f(it.fileDescriptor) }
    fun open(r: Ref): java.io.InputStream = if (r.file != null) FileInputStream(r.file) else cr.openInputStream(r.uri) ?: throw java.io.FileNotFoundException()

    /** PC 와 같은 지문: 크기-(앞 · 가운데 · 뒤 64KB 의 SHA-256 앞부분) */
    fun sig(r: Ref): String = runCatching { withFd(r) { fd -> FileInputStream(fd).channel.let { ch -> val n = ch.size(); val h = MessageDigest.getInstance("SHA-256"); for (at in longArrayOf(0, maxOf(0, n / 2 - 32768), maxOf(0, n - 65536))) { val b = java.nio.ByteBuffer.allocate(65536); var p = at; while (b.hasRemaining()) { val k = ch.read(b, p); if (k <= 0) break; p += k }; h.update(b.array(), 0, b.position()) }; "$n-" + h.digest().take(10).joinToString("") { "%02x".format(it) } } } }.getOrDefault("")

    private val STD = listOf(24000 to 1001, 24 to 1, 25 to 1, 30000 to 1001, 30 to 1, 48 to 1, 50 to 1, 60000 to 1001, 60 to 1, 90 to 1, 120 to 1, 240 to 1)
    /** 첫 장면들의 시각으로 초당 프레임 수를 잰다: (분자, 분모, 고르지 않음) */
    internal fun rate(us: List<Long>): Triple<Int, Int, Boolean> {
        // 읽은 차례는 보여 줄 차례와 달라 끝의 몇 장은 이가 빠져 있다 → 버리고 잰다
        val t = us.distinct().sorted().let { if (it.size >= 40) it.dropLast(18) else it }; if (t.size < 3) return Triple(30, 1, false); val f = (t.size - 1) * 1e6 / (t.last() - t.first()); val s = STD.minByOrNull { abs(ln(it.first / it.second.toDouble() / f)) }!!; val v = s.first / s.second.toDouble()
        val d = t.zipWithNext { a, b -> b - a }; val vfr = d.any { abs(it - 1e6 / f) > 1e6 / f * .25 }; return if (abs(v / f - 1) < .004 || vfr) Triple(s.first, s.second, vfr) else Triple(Math.round(f * 1000).toInt(), 1000, false)
    }

    /** 파일을 읽어 프로젝트의 미디어 항목으로. 못 여는 파일이면 까닭과 함께 예외 */
    fun probe(r: Ref, name: String): JObj {
        val o = JObj().put("path", "CutSmith/media/" + Bundle.safe(name)); val mime = cr.getType(r.uri) ?: ""
        val ex = MediaExtractor(); var v: MediaFormat? = null; var a: MediaFormat? = null; var na = 0; var times = emptyList<Long>()
        try { runCatching { withFd(r) { ex.setDataSource(it) }; for (i in 0 until ex.trackCount) { val f = ex.getTrackFormat(i); val m = f.getString(MediaFormat.KEY_MIME) ?: continue; if (m.startsWith("video/") && v == null) { v = f; ex.selectTrack(i) } else if (m.startsWith("audio/")) { na++; if (a == null) a = f } }
            if (v != null) times = buildList { while (size < 90) { val t = ex.sampleTime; if (t < 0) break; add(t); if (!ex.advance()) break } } } } finally { ex.release() }
        val vf = v; val af = a; val mmr = MediaMetadataRetriever()
        try {
            val video = vf != null && !vf.getString(MediaFormat.KEY_MIME)!!.startsWith("video/mjpeg")
            if (!video && na == 0) { // 사진
                val b = BitmapFactory.Options().apply { inJustDecodeBounds = true }; open(r).use { BitmapFactory.decodeStream(it, null, b) }; if (b.outWidth <= 0) throw Say("'$name' 은 이 폰에서 열 수 없는 파일입니다.", "This phone can't open '$name'."); val turn = exif(r) % 180 != 0
                o.put("kind", "image"); o.setLong("w", (if (turn) b.outHeight else b.outWidth).toLong()); o.setLong("h", (if (turn) b.outWidth else b.outHeight).toLong()); o.put("video", true); o.setStr("vc", (b.outMimeType ?: mime).substringAfter('/')); return o
            }
            withFd(r) { mmr.setDataSource(it) }; val total = (mmr.extractMetadata(MediaMetadataRetriever.METADATA_KEY_DURATION)?.toLongOrNull() ?: 0) * 1000
            fun dur(f: MediaFormat?) = if (f != null && f.containsKey(MediaFormat.KEY_DURATION)) f.getLong(MediaFormat.KEY_DURATION) else 0
            if (video) {
                val f = vf!!; val m = f.getString(MediaFormat.KEY_MIME)!!; if (!canDecode(f)) throw Say("'$name' 의 영상 형식(${m.substringAfter('/')})은 이 폰에서 풀 수 없습니다. PC 에서 H.264 로 바꾸면 쓸 수 있습니다.", "This phone can't decode '$name' (${m.substringAfter('/')}). Convert it to H.264 on the PC first.")
                val turn = (mmr.extractMetadata(MediaMetadataRetriever.METADATA_KEY_VIDEO_ROTATION)?.toIntOrNull() ?: 0); var w = f.getInteger(MediaFormat.KEY_WIDTH); var h = f.getInteger(MediaFormat.KEY_HEIGHT); if (turn % 180 != 0) { val x = w; w = h; h = x }; val (fn, fd, vfr) = rate(times)
                // 마지막 장면이 보이는 시간까지: 어떤 파일은 영상 길이에 마지막 한 장이 빠져 있다
                val one = 1_000_000L * fd / fn; val dv = dur(f); o.setLong("dur", usToTicks(if (dv <= 0 || total - dv in 1..one * 8 / 5) total else dv)); o.setLong("w", w.toLong()); o.setLong("h", h.toLong()); o.setLong("fn", fn.toLong(), 30); o.setLong("fd", fd.toLong(), 1); o.setLong("audio", na.toLong()); o.setLong("rot", turn.toLong()); o.put("video", true)
                val tr = if (f.containsKey(MediaFormat.KEY_COLOR_TRANSFER)) f.getInteger(MediaFormat.KEY_COLOR_TRANSFER) else 0; val hdr = tr == MediaFormat.COLOR_TRANSFER_ST2084 || tr == MediaFormat.COLOR_TRANSFER_HLG; if (hdr) o.setLong("bits", 10, 8); o.setBool("hdr", hdr); o.setBool("vfr", vfr); o.setStr("vc", when { m.endsWith("avc") -> "h264"; m.endsWith("hevc") -> "hevc"; m.contains("av01") -> "av1"; m.contains("vp9") -> "vp9"; else -> m.substringAfter('/') })
            } else { o.put("kind", "audio"); o.setLong("dur", usToTicks(dur(af).let { if (it > 0) it else total })); o.setLong("audio", na.toLong()) }
            if (af != null) o.setStr("ac", af.getString(MediaFormat.KEY_MIME)!!.let { when { it.contains("mp4a") -> "aac"; it.contains("mpeg") -> "mp3"; else -> it.substringAfter('/') } })
            if (o.long("dur") <= 0) throw Say("'$name' 의 길이를 알 수 없어 쓸 수 없습니다.", "Can't tell how long '$name' is, so it can't be used."); return o
        } finally { runCatching { mmr.release() } }
    }
    fun canDecode(f: MediaFormat): Boolean = runCatching { val g = MediaFormat.createVideoFormat(f.getString(MediaFormat.KEY_MIME)!!, f.getInteger(MediaFormat.KEY_WIDTH), f.getInteger(MediaFormat.KEY_HEIGHT)); if (f.containsKey(MediaFormat.KEY_PROFILE)) g.setInteger(MediaFormat.KEY_PROFILE, f.getInteger(MediaFormat.KEY_PROFILE)); android.media.MediaCodecList(android.media.MediaCodecList.REGULAR_CODECS).findDecoderForFormat(g) != null }.getOrDefault(true)
    private fun exif(r: Ref): Int = runCatching { open(r).use { when (ExifInterface(it).getAttributeInt(ExifInterface.TAG_ORIENTATION, 1)) { 3, 4 -> 180; 5, 6 -> 90; 7, 8 -> 270; else -> 0 } } }.getOrDefault(0)

    /** 사진을 바로 세우고 max 안으로 줄여 읽는다 */
    fun photo(r: Ref, max: Int): Bitmap {
        if (Build.VERSION.SDK_INT >= 28) return ImageDecoder.decodeBitmap(if (r.file != null) ImageDecoder.createSource(r.file) else ImageDecoder.createSource(cr, r.uri)) { d, i, _ -> d.allocator = ImageDecoder.ALLOCATOR_SOFTWARE; d.setTargetColorSpace(android.graphics.ColorSpace.get(android.graphics.ColorSpace.Named.SRGB)); val m = maxOf(i.size.width, i.size.height); if (m > max) d.setTargetSize(maxOf(1, i.size.width * max / m), maxOf(1, i.size.height * max / m)) }
        val b = BitmapFactory.Options().apply { inJustDecodeBounds = true }; open(r).use { BitmapFactory.decodeStream(it, null, b) }; val q = BitmapFactory.Options().apply { inSampleSize = 1; while (maxOf(b.outWidth, b.outHeight) / (inSampleSize * 2) >= max) inSampleSize *= 2 }; val x = open(r).use { BitmapFactory.decodeStream(it, null, q) } ?: throw java.io.IOException("image"); val e = exif(r)
        return if (e == 0) x else Bitmap.createBitmap(x, 0, 0, x.width, x.height, Matrix().apply { postRotate(e.toFloat()) }, true)
    }
    /** 미리보기 · 내보내기에 쓸 사진 사본 (앱 임시 폴더). 크기 · 방향 · 색이 정리되어 있어 기기를 덜 탄다 */
    @Synchronized fun photoFile(r: Ref, key: String): File { val d = File(App.ctx.cacheDir, "photo").apply { mkdirs() }; val f = File(d, MessageDigest.getInstance("SHA-1").digest("$key|${r.uri}|${r.size}|${r.file?.lastModified()}".toByteArray()).joinToString("") { "%02x".format(it) } + ".jpg"); if (f.length() == 0L) { val b = photo(r, 3840); val flat = if (b.hasAlpha()) Bitmap.createBitmap(b.width, b.height, Bitmap.Config.ARGB_8888).also { android.graphics.Canvas(it).run { drawColor(android.graphics.Color.BLACK); drawBitmap(b, 0f, 0f, null) } } else b; val t = File(f.path + ".tmp"); t.outputStream().use { flat.compress(Bitmap.CompressFormat.JPEG, 95, it) }; t.renameTo(f) }; return f }
    /** 한 가지 색 그림 (단색 클립 · 빈 화면) */
    @Synchronized fun colorFile(c: Int): File { val d = File(App.ctx.cacheDir, "photo").apply { mkdirs() }; val f = File(d, "c%08x.png".format(c)); if (f.length() == 0L) f.outputStream().use { Bitmap.createBitmap(64, 64, Bitmap.Config.ARGB_8888).also { it.eraseColor(c or (0xFF shl 24)) }.compress(Bitmap.CompressFormat.PNG, 100, it) }; return f }

    /** 그 순간의 화면을 원래 크기로 */
    fun frame(r: Ref, us: Long): Bitmap { val m = MediaMetadataRetriever(); try { withFd(r) { m.setDataSource(it) }; return m.getFrameAtTime(us, MediaMetadataRetriever.OPTION_CLOSEST) ?: throw Say("이 순간의 화면을 꺼내지 못했습니다.", "Couldn't take the picture at this moment.") } finally { runCatching { m.release() } } }
}

/** 타임라인의 작은 그림. 한 줄로 차례차례 뽑고, 가장 나중에 부탁한 것부터 한다 */
object Thumbs {
    private val mem = object : LruCache<String, Bitmap>(24 shl 20) { override fun sizeOf(k: String, v: Bitmap) = v.byteCount }
    private val ex = Executors.newSingleThreadExecutor { Thread(it, "thumbs").apply { isDaemon = true; priority = Thread.MIN_PRIORITY } }
    private val want = LinkedHashMap<String, () -> Bitmap?>(); private val bad = HashSet<String>(); val tick = androidx.compose.runtime.mutableIntStateOf(0); private val posted = AtomicInteger()
    private var mmr: MediaMetadataRetriever? = null; private var mmrKey = ""
    const val H = 180
    fun key(r: Ref, sec: Int) = "${r.uri}@$sec"
    fun get(r: Ref, image: Boolean, sec: Int): Bitmap? {
        val k = key(r, if (image) 0 else sec); mem.get(k)?.let { return it }
        synchronized(want) { if (k in bad) return null; want.remove(k); want[k] = { if (image) Source.photo(r, H * 2).let { scale(it) } else shot(r, sec) }; while (want.size > 60) want.remove(want.keys.first()) }
        ex.execute { val (q, f) = synchronized(want) { val q = want.keys.lastOrNull() ?: return@execute; q to want.remove(q)!! }; if (mem.get(q) != null) return@execute; val b = runCatching { f() }.getOrNull(); if (b != null) mem.put(q, b) else synchronized(want) { bad.add(q) }; if (posted.getAndIncrement() == 0) later(60) { posted.set(0); tick.intValue++ } }
        return null
    }
    /** 이미 뽑아 둔 것 가운데 가장 가까운 것 */
    fun near(r: Ref, image: Boolean, sec: Int): Bitmap? { if (image) return mem.get(key(r, 0)); for (d in 0..6) { mem.get(key(r, sec - d))?.let { return it }; mem.get(key(r, sec + d))?.let { return it } }; return null }
    private fun scale(b: Bitmap) = if (b.height <= H) b else Bitmap.createScaledBitmap(b, maxOf(1, b.width * H / b.height), H, true)
    private fun shot(r: Ref, sec: Int): Bitmap? { if (mmrKey != r.uri.toString()) { mmr?.release(); mmr = null; mmrKey = ""; val m = MediaMetadataRetriever(); if (r.file != null) m.setDataSource(r.file.path) else m.setDataSource(App.ctx, r.uri); mmr = m; mmrKey = r.uri.toString() }; val m = mmr!!; val us = sec * 1_000_000L + 100_000
        return if (Build.VERSION.SDK_INT >= 27) { val w = m.extractMetadata(MediaMetadataRetriever.METADATA_KEY_VIDEO_WIDTH)?.toIntOrNull() ?: 320; val h = m.extractMetadata(MediaMetadataRetriever.METADATA_KEY_VIDEO_HEIGHT)?.toIntOrNull() ?: 180; val t = (m.extractMetadata(MediaMetadataRetriever.METADATA_KEY_VIDEO_ROTATION)?.toIntOrNull() ?: 0) % 180 != 0; val (a, b) = if (t) h to w else w to h; m.getScaledFrameAtTime(us, MediaMetadataRetriever.OPTION_CLOSEST_SYNC, maxOf(2, a * H / maxOf(1, b)), H) } else m.getFrameAtTime(us, MediaMetadataRetriever.OPTION_CLOSEST_SYNC)?.let { scale(it) } }
    fun forget() { mem.evictAll(); synchronized(want) { bad.clear(); want.clear() } }
}
