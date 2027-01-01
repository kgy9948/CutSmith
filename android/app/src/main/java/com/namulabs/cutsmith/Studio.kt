// 열려 있는 편집 하나: 편집 규칙(Ed) + 재생기 + 저절로 저장. 화면은 여기의 값을 보고 그린다.
@file:androidx.annotation.OptIn(androidx.media3.common.util.UnstableApi::class, androidx.media3.common.util.ExperimentalApi::class)
package com.namulabs.cutsmith

import android.graphics.Bitmap
import android.net.Uri
import android.view.SurfaceView
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.media3.common.AudioAttributes
import androidx.media3.common.C
import androidx.media3.common.PlaybackException
import androidx.media3.common.Player
import androidx.media3.exoplayer.source.DefaultMediaSourceFactory
import androidx.media3.transformer.CompositionPlayer
import com.namulabs.cutsmith.core.*
import java.io.File

object Studio {
    var id: String? by mutableStateOf(null); private set
    lateinit var ed: Ed; private set
    private var links: MutableMap<Int, Ref> = HashMap(); private var gone = HashSet<Int>()
    var name by mutableStateOf(""); private set
    /** 바뀔 때마다 오르는 수: 화면이 다시 그린다 */
    var rev by mutableIntStateOf(0); private set
    /** 지금 위치 (틱). 끌거나 재생할 때마다 */
    var now by mutableLongStateOf(0L); private set
    var playing by mutableStateOf(false); private set
    var busy by mutableStateOf<String?>(null)
    var message by mutableStateOf<String?>(null)
    var scale by mutableFloatStateOf(64f)   // 1초의 폭 (dp)
    var parts by mutableStateOf<List<PcPart>>(emptyList()); private set
    /** 화면에 실제로 나온 순간 (us) */
    @Volatile private var shownUs = -1L; var fresh by mutableStateOf(false); private set; private var moved = 0L

    fun refOf(m: Media): Ref? = if (m.id in gone) null else links[m.id]
    /** 내보내기에 넘길, 지금의 원본 자리 */
    fun snapshot(): Pair<Map<Int, Ref>, Set<Int>> = HashMap(links) to HashSet(gone)
    fun missing(): List<Media> = ed.p.media.filter { m -> refOf(m) == null && ed.p.tracks.any { t -> t.clips.any { it.media == m.id } } }

    /** 다른 스레드에서 읽고 화면 스레드에서 연다 */
    fun open(x: String, done: (Throwable?) -> Unit) = Store.run {
        try { val d = Doc.parse(Store.file(x).readText()); val l = Store.links(x); val g = l.filter { !Source.can(it.value) }.keys.toHashSet(); val n = Store.name(x)
            ui { close(); ed = Ed(d); links = l; gone = g; name = n; now = 0; id = x; refresh(); push(); done(null) } } catch (e: Throwable) { Log.e("열기", e); ui { done(e) } }
    }
    fun close() { val x = id ?: return; pause(); flush(); id = null; dropPlayer(); Thumbs.forget(); Store.reload(); shotThumb(x) }
    private fun shotThumb(x: String) { val c = ed.p.main.clips.firstOrNull { it.type == "video" || it.type == "image" } ?: return; val r = ed.p.mediaOf(c)?.let { refOf(it) } ?: return; val us = ticksToUs(c.inn); Store.run { val b = if (c.type == "image") Source.photo(r, 480) else Source.frame(r, us).let { if (it.width > 480) Bitmap.createScaledBitmap(it, 480, maxOf(1, it.height * 480 / it.width), true) else it }; if (Store.dir(x).exists()) { Store.saveThumb(x, b); Store.reload() } } }

    // ── 저장 ──
    private var dirty = false; private val saver = Runnable { flush() }; private val h = android.os.Handler(android.os.Looper.getMainLooper())
    private fun touch() { dirty = true; h.removeCallbacks(saver); h.postDelayed(saver, 400) }
    fun flush() { h.removeCallbacks(saver); val x = id ?: return; if (!dirty) return; dirty = false; val j = ed.p.json(); val l = HashMap(links); val n = name; val d = ed.p.dur; val c = ed.p.main.clips.size
        Store.run { try { if (Store.dir(x).exists()) Store.save(x, j, l, n, d, c) } catch (e: Throwable) { Log.e("저장", e); ui { message = t("저장하지 못했습니다. ", "Couldn't save. ") + e.say(); dirty = true } } } }

    // ── 바꾸기 ──
    private fun refresh() { rev++; now = ed.now; parts = OnlyPc.of(ed.p) }
    /** 편집 하나. 할 수 없는 것이면 까닭을 띄운다 */
    fun edit(f: Ed.() -> Unit) { if (id == null) return; pause(); ed.now = now; val s = ed.stamp; try { ed.f() } catch (e: Say) { message = e.say(); return } catch (e: Throwable) { Log.e("편집", e); message = e.say() }; if (ed.stamp != s) { touch(); refresh(); push() } else { rev++; seek(ed.now) } }
    fun undo() { var n: String? = null; edit { n = undo() } }; fun redo() = edit { redo() }
    fun select(c: Long?) { ed.sel = c; rev++ }
    /** 가장자리를 끄는 동안: 화면의 줄만 바꾸고, 손을 떼면 그림을 새로 만든다 */
    fun trimLive(c: Clip, head: Boolean, d: Long) { pause(); try { val s = ed.stamp; val len = c.dur; ed.trim(c, head, d, "trim${c.id}$head"); if (ed.stamp != s) { if (head && ed.p.main.clips.any { it.id == c.id }) { now = (now - (len - c.dur)).coerceIn(0, ed.p.dur); ed.now = now }   // 본편의 앞 가장자리는 뒤쪽이 당겨지므로, 가장자리가 손가락을 따라 보이게 필름을 그만큼 민다
            touch(); rev++; parts = OnlyPc.of(ed.p) } } catch (e: Say) { message = e.say() } }
    fun trimDone() { now = now.coerceAtMost(ed.p.dur); ed.now = now; push() }

    /** 고른 영상 · 사진 · 음악 넣기 */
    fun add(us: List<Uri>, music: Boolean) {
        val x = id ?: return; if (us.isEmpty()) return; busy = t("파일을 읽는 중", "Reading files")
        bg { val got = ArrayList<Pair<JObj, Ref>>(); val err = ArrayList<String>()
            for (u in us) try { Source.keep(u); val (n, s) = Source.nameSize(u); val r = Ref(u, null, s); val o = Source.probe(r, n); if (music && o.int("audio") == 0) throw Say("'$n' 에는 소리가 없습니다.", "'$n' has no sound."); if (!music && o.str("kind", "video") == "audio") throw Say("'$n' 은 소리 파일입니다. '음악' 으로 넣어 주세요.", "'$n' is a sound file. Use 'Music' for it."); if (music) { o.put("kind", "audio"); o.remove("video") }; got.add(o to r) } catch (e: Throwable) { Log.e("읽기", e); err.add(e.say()) }
            ui { busy = null; if (id == x) { if (got.isNotEmpty()) { unique(got.map { it.first }); edit { val base = ed.p.media.maxOfOrNull { it.id } ?: 0; got.forEachIndexed { i, (_, r) -> links[base + 1 + i] = r; gone.remove(base + 1 + i) }; if (music) addMusic(got[0].first) else addVisual(got.map { it.first }) } }; if (err.isNotEmpty()) message = err.take(4).joinToString("\n") } } }
    }
    private fun unique(l: List<JObj>) { val have = ed.p.media.map { it.path.lowercase() }.toHashSet(); for (o in l) { val p = o.str("path"); var q = p; var k = 2; while (!have.add(q.lowercase())) { val e = p.lastIndexOf('.'); q = if (e > p.lastIndexOf('/')) p.substring(0, e) + "-${k++}" + p.substring(e) else "$p-${k++}" }; o.put("path", q) } }
    /** 사라진 원본을 다시 잇는다 */
    fun relink(m: Media, u: Uri) { val x = id ?: return; busy = t("파일을 확인하는 중", "Checking the file"); bg { try { Source.keep(u); val (n, s) = Source.nameSize(u); val r = Ref(u, null, s); val o = Source.probe(r, n); if (o.str("kind", "video") != m.kind && !(m.kind == "audio" && o.int("audio") > 0)) throw Say("종류가 다른 파일입니다.", "That's a different kind of file."); if (m.kind != "image" && o.long("dur") < m.dur - TPS / 2) throw Say("원래 파일보다 짧습니다. 같은 영상인지 확인해 주세요.", "It's shorter than the original. Make sure it's the same one.")
        val same = m.sigSize < 0 || m.sigSize == s; ui { busy = null; if (id == x) { links[m.id] = r; gone.remove(m.id); dirty = true; touch(); Thumbs.forget(); rev++; push(); if (!same) message = t("이름이나 크기가 처음과 다르지만 이어 두었습니다. 장면이 맞는지 확인해 주세요.", "Linked, though the size differs from the original. Please check that the scenes match.") } } } catch (e: Throwable) { Log.e("다시 잇기", e); ui { busy = null; message = e.say() } } } }
    /** 지금 화면을 사진으로 찍어 그 자리에 2초 끼운다 */
    fun still() {
        val x = id ?: return; pause(); val at = ed.p.snap(now).coerceAtMost(maxOf(0, ed.p.main.end - ed.p.frame)); val c = ed.p.main.at(at); val m = c?.let { ed.p.mediaOf(it) }; val r = m?.let { refOf(it) }; if (c == null || m == null || r == null || c.type != "video") { message = if (c?.type == "image") t("이미 멈춘 사진입니다. 길이를 늘리면 됩니다.", "This is a still already. Just make it longer.") else t("지금 선에 영상이 없습니다.", "There's no video at the Now line."); return }
        busy = t("장면을 담는 중", "Taking the still"); val us = ticksToUs(c.inn + Math.rint((at - c.start) * c.speed).toLong()) + 500; val tc = lenText(at)
        bg { try { val b = Source.frame(r, us); val d = File(Store.dir(x), "media").apply { mkdirs() }; val f = File(d, "still-" + java.lang.Long.toString(System.currentTimeMillis(), 36) + ".jpg"); f.outputStream().use { b.compress(Bitmap.CompressFormat.JPEG, 96, it) }; val o = JObj().put("path", "CutSmith/media/${f.name}").put("kind", "image").put("w", JNum("${b.width}")).put("h", JNum("${b.height}")).put("video", true).put("vc", "jpeg")
            ui { busy = null; if (id == x) { now = at.let { if (now >= ed.p.main.end) ed.p.main.end else it }; edit { links[(ed.p.media.maxOfOrNull { it.id } ?: 0) + 1] = Ref(Source.uriOf(f), f, f.length()); addStill(o, t("장면 ", "Still ") + tc) } } } } catch (e: Throwable) { Log.e("장면", e); ui { busy = null; message = e.say() } } }
    }
    fun rename(n: String) { name = n.trim().take(60).ifEmpty { name }; touch() }

    // ── 재생 ──
    private var pl: CompositionPlayer? = null; private var view: SurfaceView? = null; private var ready = false; private val builder = Runnable { build() }
    private fun push() { h.removeCallbacks(builder); h.postDelayed(builder, 120) }
    /** 화면 크기가 바뀌면(돌리기 · 도구 칸) 재생기가 옛 크기로 그리므로 다시 붙이고, 멈춰 있을 때는 장면도 새로 만든다 */
    private var shape = 0 to 0
    private val resized = object : android.view.SurfaceHolder.Callback { override fun surfaceCreated(h: android.view.SurfaceHolder) {}; override fun surfaceDestroyed(h: android.view.SurfaceHolder) {}; override fun surfaceChanged(x: android.view.SurfaceHolder, f: Int, w: Int, hh: Int) { val old = shape; shape = w to hh; if (old != shape) h.post { val p = pl; val v = view; if (p != null && v != null && v.holder === x) { p.clearVideoSurfaceView(v); p.setVideoSurfaceView(v); if (!playing) push() } } } }
    fun attach(v: SurfaceView) { view = v; v.holder.addCallback(resized); pl?.setVideoSurfaceView(v) ?: push() }
    fun detach(v: SurfaceView) { if (view === v) { pl?.clearVideoSurfaceView(v); view = null } }
    private fun player(): CompositionPlayer = pl ?: CompositionPlayer.Builder(App.ctx).setMediaSourceFactory(DefaultMediaSourceFactory(MixSource.Factory())).setAudioAttributes(AudioAttributes.Builder().setUsage(C.USAGE_MEDIA).setContentType(C.AUDIO_CONTENT_TYPE_MOVIE).build(), true).build().also { p -> pl = p
        p.addListener(object : Player.Listener {
            override fun onPlayerError(e: PlaybackException) { Log.e("재생", e); playing = false; ready = false; message = failText(e); dropPlayer() }
            override fun onIsPlayingChanged(on: Boolean) { if (!on && playing && p.playbackState == Player.STATE_ENDED) { playing = false; now = ed.p.dur; ed.now = now } }
            override fun onPlayWhenReadyChanged(w: Boolean, why: Int) { if (!w && playing) pause() } })
        p.setVideoFrameMetadataListener { us, _, _, _ -> shownUs = us; ui { check() } }; view?.let { p.setVideoSurfaceView(it) } }
    private fun failText(e: Throwable) = if (e is PlaybackException && e.errorCode in 4000..4999) t("이 폰이 영상 하나를 풀지 못해 미리보기를 멈췄습니다. PC 에서 H.264 로 바꾸면 쓸 수 있습니다.", "Preview stopped: this phone couldn't decode one of the videos. Converting it to H.264 on the PC helps.") else t("미리보기를 만들지 못했습니다. ", "Couldn't show the preview. ") + e.say()
    private fun build() {
        if (id == null || view == null) return; val p = ed.p; if (p.main.end == 0L) { dropPlayer(); return }; val x = id
        val (w, hh) = Render.size(p, minOf(540, p.w, p.h)); val snap = Doc.parse(p.json()); val l = HashMap(links); val g = HashSet(gone); val st = ed.stamp
        Store.run { val c = try { Render.composition(snap, { m -> if (m.id in g) null else l[m.id] }, w, hh, false).first } catch (e: Throwable) { ui { message = failText(e) }; return@run }
            ui { if (x == id && st == ed.stamp && view != null) try { val q = player(); shownUs = -1; q.setComposition(c, ms(now)); q.prepare(); ready = true; if (playing) q.play(); moved = System.currentTimeMillis(); check() } catch (e: Throwable) { Log.e("재생 준비", e); message = failText(e); dropPlayer() } } }
    }
    private fun dropPlayer() { h.removeCallbacks(builder); pl?.let { runCatching { it.release() } }; pl = null; ready = false; playing = false; shownUs = -1 }
    /** 그 프레임 안에 드는 밀리초 */
    private fun ms(t: Long): Long { val u = ticksToUs(ed.p.snap(minOf(t, maxOf(0, ed.p.main.end - ed.p.frame)))); return (u + 999) / 1000 }
    private fun check() { if (id == null) return; fresh = shownUs >= 0 && Math.abs(shownUs - ticksToUs(minOf(now, maxOf(0, ed.p.main.end - ed.p.frame)))) < ticksToUs(ed.p.frame) * 3 / 2 }
    fun play() { if (id == null || ed.p.main.end == 0L) return; val p = pl; if (p == null || !ready) { push() }; if (now >= ed.p.main.end - ed.p.frame) { now = 0; ed.now = 0; p?.seekTo(0) } ; p?.setScrubbingModeEnabled(false); playing = true; p?.play() }
    fun pause() { if (!playing) return; playing = false; pl?.pause(); now = ed.p.snap(now); ed.now = now; pl?.seekTo(ms(now)) }
    fun toggle() = if (playing) pause() else play()
    /** 재생하는 동안 화면이 매 프레임 부른다 */
    fun follow() { val p = pl ?: return; if (!playing || p.playbackState != Player.STATE_READY) return; now = usToTicks(p.currentPosition * 1000).coerceIn(0, ed.p.dur); ed.now = now }
    private var last = 0L; private val settle: Runnable = Runnable { if (id != null && ready && !playing) { pl?.setScrubbingModeEnabled(false); pl?.seekTo(ms(now)); check() } }
    fun seek(t: Long) { if (id == null) return; if (playing) pause(); now = ed.p.snap(t.coerceIn(0, ed.p.dur)); ed.now = now; moved = System.currentTimeMillis(); check(); if (pl != null && ready) { h.removeCallbacks(settle); h.postDelayed(settle, 90); val n = System.currentTimeMillis(); if (n - last > 70) { last = n; pl!!.setScrubbingModeEnabled(true); pl!!.seekTo(ms(now)) } } }
    fun step(n: Int) { pauseQuiet(); seek(ed.p.frameT(ed.p.frameAt(now) + n)) }
    private fun pauseQuiet() { if (playing) pause() }
    fun cut(dir: Int) { pauseQuiet(); val e = (ed.p.tracks.flatMap { t -> t.clips.flatMap { listOf(it.start, it.end) } } + 0L).distinct().sorted(); seek(if (dir < 0) e.lastOrNull { it < now } ?: 0 else e.firstOrNull { it > now } ?: ed.p.dur) }
    fun stopForBackground() { val x = id ?: return; pause(); flush(); dropPlayer(); if (!Store.thumb(x).exists()) shotThumb(x) }
    fun back() { if (id != null && view != null) push() }
}
