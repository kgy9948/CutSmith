package com.namulabs.cutsmith

import android.util.Log
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import com.namulabs.cutsmith.core.*
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import java.io.File

/** 번호 적힌 장면과 삐 소리가 든 영상으로 실제 내보내기를 돌린다. 결과는 tests/android/read.py 로 읽는다 */
@RunWith(AndroidJUnit4::class)
class ExportTest {
    private val ins = InstrumentationRegistry.getInstrumentation(); private val ctx get() = ins.targetContext; private val src by lazy { File(ctx.filesDir, "tm").also { d -> d.mkdirs(); File("/data/local/tmp/cm").listFiles()!!.forEach { f -> f.copyTo(File(d, f.name), true) } } }   // 시스템의 그림 꺼내기는 /data/local/tmp 를 읽지 못함
    private val out get() = ctx.getExternalFilesDir(null)!!
    private val refs = HashMap<Int, Ref>()
    private fun add(e: Ed, vararg f: String): List<JObj> = f.map { val r = File(src, it).let { x -> Ref(Source.uriOf(x), x, x.length()) }; refs[refs.size + 1] = r; Source.probe(r, it) }
    private fun fr(n: Int, fn: Int, fd: Int = 1) = TPS * fd / fn * n
    private fun save(name: String, e: Ed, side: Int = 720, fail: Boolean = false, hevc: Boolean = false): Exporter.State {
        val t0 = System.currentTimeMillis(); ins.runOnMainSync { Exporter.clear(); Exporter.start(ctx, name, Doc.parse(e.p.json()), refs, emptySet(), ExportOpt(side, hevc, false)) }
        while (Exporter.running) { Thread.sleep(200); if (System.currentTimeMillis() - t0 > 400_000) fail("timeout") }; val s = Exporter.state
        Log.i("CUTTEST", "$name ${s.javaClass.simpleName} ${System.currentTimeMillis() - t0} ms ${(s as? Exporter.State.Failed)?.text ?: (s as? Exporter.State.Done)?.let { "${it.w}x${it.h} ${it.size}" }}"); if (fail) return s
        ctx.contentResolver.openInputStream((s as Exporter.State.Done).uri)!!.use { i -> File(out, "$name.mp4").outputStream().use { i.copyTo(it) } }; ctx.contentResolver.delete(s.uri, null, null); return s
    }
    private fun new() = Ed(Doc.blank("t")).also { refs.clear() }
    private fun cut(e: Ed, media: Int, a: Long, n: Int, speed: Double = 1.0) { val d = e.p; val c = Clip(JObj().put("id", JNum("${d.nextId()}")).put("media", JNum("$media"))); c.start = d.main.end; c.dur = d.frameT(d.frameAt(d.main.end) + n) - d.main.end; c.inn = a; c.speed = speed; d.main.clips.add(c) }
    @Test fun joined() {
        var e = new(); e.addVisual(add(e, "cont.mp4")); assertEquals(30, e.p.fn); assertEquals(1280, e.p.w); val n = e.p.main.clips.size; assertEquals(1, n); e.now = fr(90, 30); e.split(); e.now = fr(165, 30); e.split(); e.now = fr(30, 30); e.sel = null; e.cutBefore(); save("cont", e)
        e = new(); e.addVisual(add(e, "a.mp4", "b.mp4", "c.mp4")); assertEquals(30000 to 1001, e.p.media[1].fn to e.p.media[1].fd); assertEquals(60, e.p.media[2].fn); assertEquals("hevc", e.p.media[2].o.str("vc")); e.p.main.clips.clear(); cut(e, 1, fr(60, 30), 90); cut(e, 2, fr(30, 30000, 1001), 120); cut(e, 3, fr(60, 60), 90); save("three", e)
        e = new(); e.addVisual(add(e, "a.mp4")); e.p.main.clips.clear(); cut(e, 1, fr(60, 30), 90, 2.0); cut(e, 1, fr(60, 30), 180, .5); cut(e, 1, fr(150, 30), 60); save("speed", e)
    }
    @Test fun many() { val e = new(); e.addVisual(add(e, "a.mp4", "b.mp4", "c.mp4")); e.p.main.clips.clear(); for (i in 0 until 40) when (i % 3) { 0 -> cut(e, 1, fr(15 + i, 30), 37); 1 -> cut(e, 2, fr(15 + i, 30000, 1001), 41); else -> cut(e, 3, fr(30 + i * 2, 60), 37) }; save("many", e) }
    @Test fun layers() {
        val e = new(); e.addVisual(add(e, "cont.mp4")); e.now = fr(120, 30); val b = Source.frame(refs[1]!!, 4_000_500); val f = File(ctx.cacheDir, "still-t.jpg"); f.outputStream().use { b.compress(android.graphics.Bitmap.CompressFormat.JPEG, 96, it) }; refs[2] = Ref(Source.uriOf(f), f, f.length()); e.addStill(Source.probe(refs[2]!!, "still-t.jpg"), "장면")
        e.now = fr(150, 30); e.addTitle("가운데 글자 Ag\n둘째 줄"); e.now = fr(240, 30); refs[3] = File(src, "music.m4a").let { Ref(Source.uriOf(it), it, it.length()) }; e.addMusic(Source.probe(refs[3]!!, "music.m4a")); e.setVolume(e.selClip!!, .5); e.now = fr(330, 30); e.cutAfter(); File(out, "layers.enow").writeText(e.p.json()); save("layers", e)
        val c = e.p.main.clips[0]; e.setMute(c, true); e.setFit(c, 1); save("small", e, 360)
    }
    /** 가운데가 상한 영상: 2분 안에 까닭을 알리고 멈춘다 */
    @Test fun broken() {
        val e = new(); e.addVisual(add(e, "cont.mp4"))
        refs[1] = File(ctx.cacheDir, "broken.mp4").let { it.writeBytes(File(src, "cont.mp4").readBytes().also { b -> for (i in b.size / 3 until b.size * 2 / 3) b[i] = (i * 31).toByte() }); Ref(Source.uriOf(it), it) }; Log.i("CUTTEST", "broken " + save("broken", e, fail = true).javaClass.simpleName)
    }
    @Test fun failures() {
        val e = new(); e.addVisual(add(e, "cont.mp4")); refs[1] = Ref(Source.uriOf(File(src, "nothing.mp4")), File(src, "nothing.mp4")); val s = save("gone", e, fail = true); assertTrue(s is Exporter.State.Failed)
        for (n in listOf("b.mp4.txt")) try { Source.probe(File(ctx.cacheDir, n).let { it.writeText("hello"); Ref(Source.uriOf(it), it) }, n); fail() } catch (x: Say) { }
        // 도중에 그만두기: 남는 것이 없어야 함
        val g = new(); g.addVisual(add(g, "cont.mp4")); ins.runOnMainSync { Exporter.clear(); Exporter.start(ctx, "stopped", g.p, refs, emptySet(), ExportOpt(720, false, false)) }; Thread.sleep(2500); assertTrue(Exporter.running); ins.runOnMainSync { Exporter.cancel(ctx) }; Thread.sleep(1500); assertEquals(Exporter.State.Idle, Exporter.state); assertEquals(0, File(ctx.cacheDir, "export").list()?.size ?: 0)
        save("again", g)   // 그만둔 바로 뒤에도 다시 된다
        assertEquals(1, File(src, "cont.mp4").let { if (it.exists()) 1 else 0 })
    }
}
