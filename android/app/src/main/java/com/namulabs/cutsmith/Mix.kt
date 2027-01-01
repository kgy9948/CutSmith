// 소리 섞기. Media3 가 클립마다 따로 푸는 소리는 이음매마다 20 ms 쯤 비고 클립이 늘수록 화면과 어긋나서(측정: 40번 이으면 0.1초) 쓰지 않는다.
// 대신 모든 소리를 여기서 표본 하나까지 맞춰 섞어, 하나의 긴 WAV 처럼 미리보기와 내보내기에 똑같이 건넨다.
@file:androidx.annotation.OptIn(androidx.media3.common.util.UnstableApi::class)
package com.namulabs.cutsmith

import android.media.MediaCodec
import android.media.MediaExtractor
import android.media.MediaFormat
import android.net.Uri
import androidx.media3.common.C
import androidx.media3.common.audio.AudioProcessor
import androidx.media3.common.audio.SonicAudioProcessor
import androidx.media3.datasource.BaseDataSource
import androidx.media3.datasource.DataSource
import androidx.media3.datasource.DataSpec
import androidx.media3.datasource.DefaultDataSource
import androidx.media3.datasource.TransferListener
import com.namulabs.cutsmith.core.*
import java.io.IOException
import java.nio.ByteBuffer
import java.nio.ByteOrder
import kotlin.math.abs

const val RATE = 48000
/** 틱 → 표본 번호 */
fun sampleAt(t: Long): Long = Math.floorDiv(t + 7350, 14700L)   // 705,600,000 / 48,000 = 14,700 (나누어떨어짐)

/** 섞을 조각 하나 */
class Piece(val ref: Ref, val name: String, val stream: Int, val srcUs: Double, val speed: Double, val keepPitch: Boolean, val at: Long, val n: Long, val fadeIn: Long, val fadeOut: Long, val gain: (Long) -> Float)
class MixPlan(val pieces: List<Piece>, val total: Long, val master: Float, val limiter: Boolean, val strict: Boolean) { val bytes get() = 44 + total * 4; @Volatile var error: String? = null }

/** 조각의 from 번째 표본부터 48 kHz 스테레오로 차례대로 읽는다 */
private class PieceReader(val p: Piece, from: Long) {
    private val ex = MediaExtractor(); private var dec: MediaCodec? = null; private var sonic: SonicAudioProcessor? = null; private var out = FloatArray(0); private var oi = 0; private var on = 0
    private var sr = 0; private var ch = 0; private var float = false; private var next = -1L; private val startUs = p.srcUs + from * p.speed * 1e6 / RATE; private var fed = false; private var ended = false; private var eos = false; private val info = MediaCodec.BufferInfo()
    init {
        try {
            if (p.ref.file != null) ex.setDataSource(p.ref.file.path) else ex.setDataSource(App.ctx, p.ref.uri, null)
            val ts = (0 until ex.trackCount).filter { ex.getTrackFormat(it).getString(MediaFormat.KEY_MIME)?.startsWith("audio/") == true }; val i = ts.getOrNull(maxOf(0, p.stream)) ?: ts.firstOrNull() ?: throw IOException("no audio")
            ex.selectTrack(i); val f = ex.getTrackFormat(i); ex.seekTo(maxOf(0L, (startUs - 80_000).toLong()), MediaExtractor.SEEK_TO_PREVIOUS_SYNC); format(f)
            dec = MediaCodec.createDecoderByType(f.getString(MediaFormat.KEY_MIME)!!).also { it.configure(f, null, null, 0); it.start() }
        } catch (e: Throwable) { close(); throw e }
    }
    private fun format(f: MediaFormat) { sr = f.getInteger(MediaFormat.KEY_SAMPLE_RATE); ch = f.getInteger(MediaFormat.KEY_CHANNEL_COUNT); float = f.containsKey(MediaFormat.KEY_PCM_ENCODING) && f.getInteger(MediaFormat.KEY_PCM_ENCODING) == android.media.AudioFormat.ENCODING_PCM_FLOAT }
    private fun setSonic() { val s = SonicAudioProcessor(); s.setSpeed(p.speed.toFloat()); s.setPitch(if (p.keepPitch) 1f else p.speed.toFloat()); s.setOutputSampleRateHz(RATE); s.configure(AudioProcessor.AudioFormat(sr, 2, C.ENCODING_PCM_16BIT)); s.flush(AudioProcessor.StreamMetadata.DEFAULT); sonic = if (s.isActive) s else null; fed = true }
    private fun put(a: FloatArray, n: Int) { out = a; oi = 0; on = n }
    private fun drain(): Boolean { val s = sonic ?: return false; val b = s.output; if (!b.hasRemaining()) return false; val q = b.order(ByteOrder.nativeOrder()).asShortBuffer(); val a = FloatArray(q.remaining()); for (i in a.indices) a[i] = q.get(i) / 32768f; b.position(b.limit()); put(a, a.size); return a.isNotEmpty() }
    private fun feed(a: FloatArray, n: Int) { if (!fed) setSonic(); val s = sonic; if (s == null) { put(a, n); return }; val b = ByteBuffer.allocateDirect(n * 2).order(ByteOrder.nativeOrder()); for (i in 0 until n) b.putShort((a[i] * 32767f).coerceIn(-32768f, 32767f).toInt().toShort()); b.flip(); s.queueInput(b); drain() }
    /** 다음 덩이를 out 에. 더 없으면 false */
    private fun fill(): Boolean {
        if (drain()) return true; if (ended) return false; val d = dec!!; var idle = 0
        while (true) {
            if (!eos) { val i = d.dequeueInputBuffer(0); if (i >= 0) { val b = d.getInputBuffer(i)!!; val n = ex.readSampleData(b, 0); if (n < 0) { d.queueInputBuffer(i, 0, 0, 0, MediaCodec.BUFFER_FLAG_END_OF_STREAM); eos = true } else { d.queueInputBuffer(i, 0, n, ex.sampleTime, 0); ex.advance() } } }
            val o = d.dequeueOutputBuffer(info, 10_000)
            if (o == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) { format(d.outputFormat); continue }; if (o < 0) { if (++idle > 600) throw IOException("decoder stalled"); continue }; idle = 0
            val b = d.getOutputBuffer(o)!!.order(ByteOrder.nativeOrder()); b.position(info.offset); b.limit(info.offset + info.size); val w = if (float) 4 else 2; val fr = info.size / w / maxOf(1, ch); var a = FloatArray(0); var k = 0
            if (fr > 0) {
                val first = Math.round(info.presentationTimeUs * sr / 1e6); if (next < 0 || abs(first - next) > sr / 50) next = first
                if (want < 0) want = Math.round(startUs * sr / 1e6)
                val gap = if (k0 && next > want) (next - want).coerceAtMost(sr * 3600L) else 0L   // 소리가 영상보다 늦게 시작하는 원본: 그만큼 비워 둔다
                val skip = (want - next).coerceIn(0, fr.toLong()).toInt(); val g = gap.coerceAtMost(sr * 10L).toInt(); a = FloatArray((g + fr - skip) * 2); k = g * 2
                fun s(i: Int): Float = if (float) b.getFloat(info.offset + i * 4) else b.getShort(info.offset + i * 2) / 32768f
                for (i in skip until fr) { val j = i * ch; val l: Float; val r: Float
                    when { ch == 1 -> { l = s(j); r = l }; ch == 2 -> { l = s(j); r = s(j + 1) }; ch >= 6 -> { val c = s(j + 2) * .5f; l = s(j) * .7f + c + s(j + 4) * .5f; r = s(j + 1) * .7f + c + s(j + 5) * .5f }; else -> { l = s(j); r = s(j + 1) } }; a[k++] = l; a[k++] = r }
                if (k > 0) k0 = false; next += fr
            }
            d.releaseOutputBuffer(o, false); if (info.flags and MediaCodec.BUFFER_FLAG_END_OF_STREAM != 0) { ended = true; if (!fed) setSonic(); if (k > 0) { feed(a, k); if (on > oi) { sonic?.queueEndOfStream(); return true } }; sonic?.queueEndOfStream(); return drain() }
            if (k > 0) { feed(a, k); if (on > oi) return true }
        }
    }
    private var want = -1L; private var k0 = true
    fun next(): Float { while (oi >= on) { if (!fill()) return Float.NaN }; return out[oi++] }
    fun close() { runCatching { dec?.stop() }; runCatching { dec?.release() }; dec = null; runCatching { ex.release() } }
}

/** pos 부터 차례대로 섞어 낸다 */
class Mixer(private val m: MixPlan, private var pos: Long) {
    private val open = HashMap<Piece, PieceReader?>(); private var lim = 1f
    fun read(to: ShortArray, frames: Int) {
        val a = FloatArray(frames * 2); val end = pos + frames
        for (p in m.pieces) {
            if (p.at >= end) continue; if (p.at + p.n <= pos) { if (p in open) open.remove(p)?.close(); continue }
            val s0 = maxOf(pos, p.at); val s1 = minOf(end, p.at + p.n)
            val r = if (p in open) open[p] else { val q = runCatching { PieceReader(p, s0 - p.at) }.getOrElse { bad(p, it); null }; open[p] = q; q } ?: continue
            try { for (s in s0 until s1) { val l = r.next(); if (l.isNaN()) { open[p] = null; r.close(); break }; val rr = r.next(); val i = s - p.at; var g = p.gain(i); if (i < p.fadeIn) g *= i / p.fadeIn.toFloat(); if (p.n - i < p.fadeOut) g *= (p.n - i) / p.fadeOut.toFloat(); val k = ((s - pos) * 2).toInt(); a[k] += l * g; a[k + 1] += rr * g } } catch (e: Exception) { bad(p, e); open[p] = null; r.close() }
        }
        for (i in 0 until frames) { var l = a[i * 2] * m.master; var r = a[i * 2 + 1] * m.master
            if (m.limiter) { val pk = maxOf(abs(l), abs(r)) * lim; if (pk > .98f) lim *= .98f / pk else lim = minOf(1f, lim + 1f / (RATE * .4f)); l *= lim; r *= lim }
            to[i * 2] = (l * 32767f).coerceIn(-32768f, 32767f).toInt().toShort(); to[i * 2 + 1] = (r * 32767f).coerceIn(-32768f, 32767f).toInt().toShort() }
        pos = end
    }
    private fun bad(p: Piece, e: Throwable) { Log.e("소리", e); m.error = p.name; if (m.strict) throw IOException("audio: ${p.name}", e) }
    fun close() { for (r in open.values) r?.close(); open.clear() }
}

/** mix://번호 → 섞은 소리를 담은 (실제로는 없는) WAV 파일 */
class MixSource private constructor() : BaseDataSource(false) {
    private var plan: MixPlan? = null; private var uri: Uri? = null; private var at = 0L; private var left = 0L; private var mix: Mixer? = null; private val buf = ShortArray(2048); private var have = 0; private var bi = 0; private var head = ByteArray(0)
    override fun open(s: DataSpec): Long {
        transferInitializing(s); uri = s.uri; val p = plans[s.uri.host ?: ""] ?: throw IOException("mix gone"); plan = p; at = s.position; head = header(p); have = 0; bi = 0; mix = null
        if (at > p.bytes) throw androidx.media3.datasource.DataSourceException(androidx.media3.common.PlaybackException.ERROR_CODE_IO_READ_POSITION_OUT_OF_RANGE); left = if (s.length == C.LENGTH_UNSET.toLong()) p.bytes - at else minOf(s.length, p.bytes - at); transferStarted(s); return left
    }
    override fun read(b: ByteArray, off: Int, len: Int): Int {
        if (len == 0) return 0; if (left <= 0) return C.RESULT_END_OF_INPUT; val p = plan!!; var n = 0; val want = minOf(len.toLong(), left).toInt()
        if (at < 44) { n = minOf(want, (44 - at).toInt()); System.arraycopy(head, at.toInt(), b, off, n) }
        else { val m = mix ?: Mixer(p, (at - 44) / 4).also { mix = it; val f = minOf(1024L, p.total - (at - 44) / 4).toInt(); it.read(buf, f); have = f * 4; bi = ((at - 44) % 4).toInt() }
            if (bi >= have) { val f = minOf(1024L, p.total - (at - 44) / 4).toInt(); m.read(buf, f); have = f * 4; bi = 0 }; n = minOf(want, have - bi); for (i in 0 until n) { val s = buf[(bi + i) shr 1].toInt(); b[off + i] = (if ((bi + i) and 1 == 0) s else s shr 8).toByte() }; bi += n }
        at += n; left -= n; bytesTransferred(n); return n
    }
    override fun getUri() = uri
    override fun close() { mix?.close(); mix = null; if (uri != null) { uri = null; transferEnded() } }
    private fun header(p: MixPlan): ByteArray { val d = minOf(p.total * 4, 0xFFFF_FF00L); return ByteBuffer.allocate(44).order(ByteOrder.LITTLE_ENDIAN).put("RIFF".toByteArray()).putInt((d + 36).toInt()).put("WAVEfmt ".toByteArray()).putInt(16).putShort(1).putShort(2).putInt(RATE).putInt(RATE * 4).putShort(4).putShort(16).put("data".toByteArray()).putInt(d.toInt()).array() }

    /** mix:// 만 여기서, 나머지는 보통 길로 */
    class Factory : DataSource.Factory { private val normal = DefaultDataSource.Factory(App.ctx)
        override fun createDataSource(): DataSource = object : DataSource { private val a = MixSource(); private val b = normal.createDataSource(); private var c: DataSource? = null
            override fun addTransferListener(l: TransferListener) { a.addTransferListener(l); b.addTransferListener(l) }
            override fun open(s: DataSpec): Long { val d = if (s.uri.scheme == "mix") a else b; c = d; return d.open(s) }
            override fun read(x: ByteArray, o: Int, n: Int) = c!!.read(x, o, n); override fun getUri() = c?.uri; override fun close() { c?.close(); c = null } } }
    companion object {
        private val plans = object : LinkedHashMap<String, MixPlan>() { override fun removeEldestEntry(e: Map.Entry<String, MixPlan>) = size > 12 }.let { java.util.Collections.synchronizedMap(it) }; private var no = 0
        @Synchronized fun put(p: MixPlan): Uri { val k = "m${++no}"; plans[k] = p; return Uri.parse("mix://$k/mix.wav") }
    }
}
