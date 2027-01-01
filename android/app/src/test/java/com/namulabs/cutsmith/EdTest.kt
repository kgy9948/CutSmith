package com.namulabs.cutsmith

import com.namulabs.cutsmith.core.*
import org.junit.Assert.*
import org.junit.Test
import java.io.ByteArrayInputStream
import java.io.ByteArrayOutputStream
import java.io.File
import java.util.zip.ZipEntry
import java.util.zip.ZipOutputStream

class EdTest {
    private val shared = File(System.getProperty("shared")!!)
    private fun dump(d: Doc) = JObj().put("tracks", JArr(ArrayList<Any?>(d.tracks.map { t -> JObj().put("video", t.video).put("role", t.role).put("clips", JArr(ArrayList<Any?>(t.clips.map { c -> JObj().also { o -> c.o["type"]?.let { o.put("type", it) }; for (k in listOf("start", "dur", "in", "speed")) c.o[k]?.let { o.put(k, it) }; o.put("media", JNum("${c.media}")) } }))) }))).put("markers", JArr(ArrayList<Any?>(d.markers?.objs?.map { it["t"] } ?: emptyList<Any?>())))

    /** PC 가 적어 둔 답(tests/shared/rules.json)과 한 동작씩 견준다 */
    @Test fun sameAsPc() {
        val all = Json.parse(File(shared, "rules.json").readText()) as JObj; var n = 0
        for ((set, v) in all.m) { val o = v as JObj; val e = Ed(Doc.parse(Json.write(o["start"])))
            fun t(s: String) = Math.rint(s.toDouble() * TPS).toLong()
            for (s in o.arr("steps")!!.objs) { val w = s.str("op").split(' '); val m = e.p.main.clips
                try { when (w[0]) { "now" -> e.now = e.p.snap(t(w[1])); "split" -> e.split(); "head" -> e.cutBefore(); "tail" -> e.cutAfter(); "undo" -> e.undo(); "redo" -> e.redo(); "sel" -> e.sel = w.getOrNull(1)?.let { m[it.toInt()].id }; "del" -> e.delete(e.selClip!!)
                    "move" -> e.move(m[w[1].toInt()].id, w[2].toInt()); "dup" -> e.duplicate(e.selClip!!); "trimhead" -> e.trim(m[w[1].toInt()], true, t(w[2])); "trimtail" -> e.trim(m[w[1].toInt()], false, t(w[2])); "speed" -> e.setSpeed(m[w[1].toInt()], w[2].toDouble()); else -> fail("?? ${w[0]}") } } catch (x: Say) { }
                assertEquals("$set: ${s.str("op")}", Json.write(JObj().put("t", s["tracks"]).put("m", s["markers"])), dump(e.p).let { Json.write(JObj().put("t", it["tracks"]).put("m", it["markers"])) }); n++ } }
        assertTrue("$n", n > 50)
    }
    /** PC 에서 만든 꾸밈 많은 프로젝트: 그대로 쓰면 글자 하나 다르지 않고, 고쳐도 모르는 것이 남는다 */
    @Test fun roundTrip() {
        val s = File(shared, "rich.enow").readText(); val d = Doc.parse(s); assertEquals(s, d.json())
        val e = Ed(Doc.parse(s)); val fx = { x: String -> Regex("\"(fx|tin|mask|seqs|dsp|takes|mi|afxl)\":").findAll(x).count() }; val n = fx(s); assertTrue("$n", n > 5)
        e.now = TPS * 5 / 2; e.sel = null; e.split(); assertTrue(fx(e.p.json()) >= n); e.undo(); assertEquals(s, e.p.json())
        val parts = OnlyPc.of(d); assertTrue(parts.size > 4); assertTrue(parts.any { it.ko.contains("전환") }); assertTrue(parts.any { it.ko.contains("다른 타임라인") })
        val o = Json.parse(s) as JObj; o.put("future", JObj().put("a", JArr(arrayListOf(JNum("1.50"), null, "가\u0001\"\\")))); o.arr("tracks")!!.objs[0].arr("clips")!!.objs[0].put("new-thing", JNum("1E-05")); val t = Json.write(o)
        val e2 = Ed(Doc.parse(t)); e2.now = TPS; e2.split(); val r = e2.p.json(); assertTrue(r.contains("\"future\":{\"a\":[1.50,null,\"가\\u0001\\\"\\\\\"]}")); assertEquals(2, Regex("\"new-thing\":1E-05").findAll(r).count())
    }
    private fun media(name: String, sec: Double, kind: String = "video", fn: Int = 30, fd: Int = 1, w: Int = 1280, h: Int = 720) = JObj().put("path", "CutSmith/media/$name").also { o -> o.setStr("kind", kind, "video"); o.setLong("dur", if (kind == "image") 0 else (sec * TPS).toLong()); o.setLong("w", w.toLong()); o.setLong("h", h.toLong()); o.setLong("fn", fn.toLong(), 30); o.setLong("fd", fd.toLong(), 1); o.setLong("audio", if (kind == "image") 0 else 1); o.setBool("video", kind != "audio") }
    /** 폰에서 만든 프로젝트. writeShared 로 켜면 tests/shared/phone.enow 로 적어 PC 가 열어 본다 */
    @Test fun phoneProject() {
        val e = Ed(Doc.blank("CutSmith Android")); e.addVisual(listOf(media("산.mp4", 10.0, fn = 60000, fd = 1001, w = 1920, h = 1081), media("b.mp4", 6.0)))
        assertEquals(1920 to 1080, e.p.w to e.p.h); assertEquals(60000 to 1001, e.p.fn to e.p.fd); assertEquals(2, e.p.main.clips.size); assertEquals(0, e.now)
        e.now = TPS * 4; e.addStill(media("장면 1.jpg", 0.0, "image"), "장면 00:00:04"); assertEquals(4, e.p.main.clips.size); assertEquals("image", e.p.main.clips[1].type); assertEquals(e.p.snap(TPS * 4), e.p.main.clips[1].start)
        e.addTitle("안녕 \"하세요\"\n둘째 줄"); assertEquals(e.p.snap(e.now), e.selClip!!.start); try { e.addTitle("또"); fail() } catch (_: Say) { }
        e.now = 0; e.addMusic(media("노래.m4a", 300.0, "audio")); val m = e.selClip!!; assertEquals(e.p.main.end, m.end); e.setVolume(m, .25); e.now = TPS * 6; e.cutAfter(); assertEquals(e.p.snap(TPS * 6), m.let { e.p.music!!.clips[0] }.end)
        e.sel = null; e.now = TPS * 9; e.addVisual(listOf(media("사진.heic", 0.0, "image", w = 4000, h = 3000))); e.setSpeed(e.p.main.clips.first { it.type == "video" }, 2.0); e.setFit(e.p.main.clips.last(), 1)
        var z = 0L; for (c in e.p.main.clips) { assertEquals(z, c.start); z = c.end; assertEquals(c.end, e.p.snap(c.end)) }
        val s = e.p.json(); assertEquals(s, Doc.parse(s).json()); assertTrue(OnlyPc.of(e.p).isEmpty())
        while (e.h.canUndo) e.undo(); assertEquals(0, e.p.media.size); while (e.h.canRedo) e.redo(); assertEquals(s, e.p.json())
        if (System.getProperty("write") == "1") File(shared, "phone.enow").writeText(s) else assertEquals(File(shared, "phone.enow").readText(), s)
    }
    @Test fun frames() {
        val d = Doc.parse("{\"enow\":1,\"fn\":30000,\"fd\":1001}"); assertEquals(TPS * 1001 / 30000, d.frame); for (n in longArrayOf(0, 1, 29, 1799, 107892, 5_000_000)) { assertEquals(n, d.frameAt(d.frameT(n))); assertEquals(d.frameT(n), d.snap(d.frameT(n) + 1000)); assertEquals(d.frameT(n), d.snap(d.frameT(n))) }; assertEquals("01:00:01", d.tc(d.frameT(1800)))
        assertEquals(1_000_000, ticksToUs(TPS)); assertEquals(TPS, usToTicks(1_000_000)); assertEquals(33_333, ticksToUs(TPS / 30))
    }
    @Test fun badProjects() {
        fun bad(s: String) { try { Doc.parse(s); fail(s.take(60)) } catch (e: Say) { } }
        for (s in listOf("", "{", "[]", "{}", "null", "{\"enow\":9}", "{\"enow\":1,}", "{\"enow\":1}x", "{\"enow\":1e999}", "{\"enow\":1,\"a\":" + "[".repeat(5000) + "]".repeat(5000) + "}", "{\"enow\":1,\"tracks\":[{\"clips\":[{\"start\":-5,\"dur\":1}]}]}", "{\"enow\":1,\"tracks\":[{\"clips\":[{\"start\":9000000000000000000,\"dur\":9000000000000000000}]}]}", "\u0000\u0001PK")) bad(s)
        val d = Doc.parse("{\"enow\":1,\"fn\":0,\"fd\":-3,\"w\":-1,\"h\":99999999,\"tracks\":[{\"clips\":[{\"dur\":5,\"speed\":-2,\"media\":77},7,null]}]}"); assertEquals(30, d.fn); assertEquals(16, d.w); assertEquals(1.0, d.main.clips[0].speed, 0.0); assertNull(d.mediaOf(d.main.clips[0])); OnlyPc.of(d)
    }
    private fun zip(vararg f: Pair<String, ByteArray>) = ByteArrayOutputStream().also { o -> ZipOutputStream(o).use { z -> for ((n, b) in f) { z.putNextEntry(ZipEntry(n)); z.write(b); z.closeEntry() } } }.toByteArray()
    private fun tmp() = File.createTempFile("cut", "").also { it.delete(); it.mkdirs() }
    @Test fun bundle() {
        val a = ByteArray(300_000) { (it * 7).toByte() }; val b = ByteArray(5) { 1 }; val j = File(shared, "phone.enow").readText(); val d = Doc.parse(j); val o = ByteArrayOutputStream()
        Bundle.write(o, j, listOf(Bundle.Item(1, "a:b?.mp4", a.size.toLong()) { a.inputStream() }, Bundle.Item(2, "A:B?.mp4", 5) { b.inputStream() }, Bundle.Item(3, "../../x.jpg", 5) { b.inputStream() }))
        val t = tmp(); val r = Bundle.read(ByteArrayInputStream(o.toByteArray()), t, { 1L shl 40 }); assertEquals(j, r.doc.json()); assertArrayEquals(a, r.media[1]!!.readBytes()); assertArrayEquals(b, r.media[2]!!.readBytes()); assertTrue(r.media.values.all { it.canonicalPath.startsWith(File(t, "media").canonicalPath) }); assertEquals(d.media.size - 3, r.missing.size); t.deleteRecursively()
        // bundle.json 없이 손으로 묶은 것: 이름으로 찾기
        val t2 = tmp(); val r2 = Bundle.read(ByteArrayInputStream(zip("내 영화/p.enow" to j.toByteArray(), "내 영화/영상/산.mp4" to a, "내 영화/readme.txt" to b)), t2, { 1L shl 40 }); assertEquals(setOf(1), r2.media.keys); assertEquals(1, File(t2, "media").list()!!.size); t2.deleteRecursively()
    }
    @Test fun badBundles() {
        val j = File(shared, "phone.enow").readText().toByteArray(); val root = tmp(); var k = 0
        fun bad(b: ByteArray, free: Long = 1L shl 40) { val t = File(root, "d${k++}/in"); t.mkdirs(); try { Bundle.read(ByteArrayInputStream(b), t, { free }); fail("$k") } catch (e: Say) { }; assertFalse("$k", t.exists()) }
        bad(ByteArray(0)); bad("PK\u0003\u0004zzzz".toByteArray()); bad(zip("a.mp4" to j)); bad(zip("project.enow" to "{".toByteArray())); bad(zip("project.enow" to j, "media/1.mp4" to ByteArray(4096)), free = 1000)
        val good = zip("project.enow" to j, "media/1.mp4" to ByteArray(400_000) { (it * 31 xor (it shr 7)).toByte() }); bad(good.copyOf(good.size / 2)); bad(zip("project.enow" to ByteArray(17 shl 20) { ' '.code.toByte() })); bad(zip(*Array(3005) { "media/$it.mp4" to ByteArray(0) }))
        // 경로 벗어나기: 풀리더라도 폴더 밖에는 아무것도 생기지 않음
        val t = File(root, "safe/in"); t.mkdirs(); val evil = JObj().put("cutsmith-bundle", JNum("1")).put("media", JObj().put("1", "../../../evil.mp4").put("2", "C:\\Windows\\evil.mp4"))
        val r = Bundle.read(ByteArrayInputStream(zip("project.enow" to j, "bundle.json" to Json.write(evil).toByteArray(), "../../../evil.mp4" to ByteArray(9), "C:\\Windows\\evil.mp4" to ByteArray(9), "/etc/evil.mp4" to ByteArray(9))), t, { 1L shl 40 })
        assertTrue(root.walk().filter { it.isFile }.all { it.canonicalPath.startsWith(File(t, "media").canonicalPath) }); assertTrue(r.media.values.all { it.name.matches(Regex("\\d{3}-evil\\.mp4")) }); root.deleteRecursively()
        assertEquals("_con.mp4", Bundle.safe("con.mp4")); assertEquals("a_b.mp4", Bundle.safe("x/a\u0000b.mp4")); assertTrue(Bundle.safe("가".repeat(300) + ".mp4").length <= 100)
    }
}
