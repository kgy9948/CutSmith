// 편집 규칙. PC 판(src/Ed.cs · Still.cs · Subs.cs)과 같은 입력에 같은 답을 낸다 → tests/shared 의 시험 파일을 두 앱이 함께 쓴다.
package com.namulabs.cutsmith.core

import java.io.ByteArrayInputStream
import java.io.ByteArrayOutputStream
import java.util.zip.DeflaterOutputStream
import java.util.zip.InflaterInputStream

/** 되돌리기: 바뀔 때마다 프로젝트 전체를 압축해 쌓는다 */
class History(private val cap: Long = 16L shl 20) {
    private class Snap(val z: ByteArray, val what: String)
    private val u = ArrayList<Snap>(); private val r = ArrayList<Snap>(); private lateinit var cur: ByteArray; private var mergeKey: String? = null; private var mergeAt = 0L
    private fun zip(s: String) = ByteArrayOutputStream().also { b -> DeflaterOutputStream(b).use { it.write(s.toByteArray()) } }.toByteArray()
    private fun unzip(z: ByteArray) = InflaterInputStream(ByteArrayInputStream(z)).readBytes().toString(Charsets.UTF_8)
    val canUndo get() = u.isNotEmpty(); val canRedo get() = r.isNotEmpty(); val undoName get() = u.lastOrNull()?.what; val redoName get() = r.lastOrNull()?.what
    fun reset(json: String) { u.clear(); r.clear(); cur = zip(json); mergeKey = null }
    fun amend(json: String) { cur = zip(json); mergeKey = null }
    fun commit(json: String, what: String, merge: String? = null, now: Long = System.currentTimeMillis()): Boolean {
        val z = zip(json); if (z.contentEquals(cur)) return false
        val same = merge != null && merge == mergeKey && now - mergeAt < 1200 && u.isNotEmpty(); mergeKey = merge; mergeAt = now
        if (!same) { u.add(Snap(cur, what)); var n = u.sumOf { it.z.size.toLong() }; while (u.size > 1 && (n > cap || u.size > 300)) n -= u.removeAt(0).z.size }
        r.clear(); cur = z; return true
    }
    fun undo(): String? { val s = u.removeLastOrNull2() ?: return null; r.add(Snap(cur, s.what)); cur = s.z; mergeKey = null; return unzip(cur) }
    fun redo(): String? { val s = r.removeLastOrNull2() ?: return null; u.add(Snap(cur, s.what)); cur = s.z; mergeKey = null; return unzip(cur) }
    private fun <T> ArrayList<T>.removeLastOrNull2(): T? = if (isEmpty()) null else removeAt(size - 1)
}

class Ed(d: Doc) {
    var p = d; private set
    val h = History()
    var sel: Long? = null
    private var _now = 0L
    var now: Long get() = _now; set(v) { _now = v.coerceIn(0, p.dur) }
    /** 프로젝트가 바뀐 횟수 */
    var stamp = 0; private set
    init { h.reset(p.json()) }

    /** 바꾸고 되돌리기에 적는다. what = 되돌리기 이름 */
    fun act(what: String, merge: String? = null, a: () -> Unit): Boolean { a(); for (t in p.tracks) t.sort(); val c = h.commit(p.json(), what, merge); if (c) stamp++; tidy(); return c }
    private fun tidy() { if (sel != null && p.find(sel!!) == null) sel = null; if (_now > p.dur) _now = p.dur }
    private fun load(j: String?) : Boolean { p = Doc.parse(j ?: return false); stamp++; tidy(); return true }
    fun undo(): String? { val n = h.undoName; return if (load(h.undo())) n else null }
    fun redo(): String? { val n = h.redoName; return if (load(h.redo())) n else null }

    val selClip get() = sel?.let { p.find(it)?.second }; val selTrack get() = sel?.let { p.find(it)?.first }
    /** 단추가 다룰 클립: 고른 것, 없으면 지금 선에 걸린 본편 */
    val target: Clip? get() = selClip ?: p.main.at(p.snap(now).coerceAtMost(maxOf(0, p.main.end - 1)))

    // ── 본편(빈틈 없는 줄) ──
    private fun pack() { var t = 0L; for (c in p.main.clips) { c.start = t; t += c.dur } }
    private val others get() = p.tracks.filter { it !== p.main && !it.lock }
    private fun marks(f: (JObj, Long) -> Boolean) { p.markers?.a?.removeAll { m -> m is JObj && f(m, m.long("t")) } }
    /** 본편의 [a, b) 가 사라졌을 때 다른 줄을 함께 당긴다 */
    private fun shiftOut(a: Long, b: Long) { for (t in others) { for (c in t.clips) if (c.start >= b) c.start -= b - a else if (c.start >= a) c.start = a; untangle(t) }; marks { m, t -> if (t >= b) { m.setLong("t", t - (b - a), -1); false } else t >= a } }
    private fun shiftIn(at: Long, len: Long) { for (t in others) for (c in t.clips) if (c.start >= at) c.start += len; marks { m, t -> if (t >= at) m.setLong("t", t + len, -1); false } }
    private fun untangle(t: Track) { t.sort(); var e = 0L; for (c in t.clips) { if (c.start < e) c.start = e; e = c.end } }
    private fun insertMain(cs: List<Clip>, at0: Int) { val m = p.main.clips; val at = at0.coerceIn(0, m.size); val pos = if (at < m.size) m[at].start else p.main.end; if (at < m.size) shiftIn(pos, cs.sumOf { it.dur }); m.addAll(at, cs); pack() }
    private fun removeMain(c: Clip) { val a = c.start; val b = c.end; p.main.clips.remove(c); pack(); shiftOut(a, b) }
    private fun cutMain(a: Long, b: Long) { if (b <= a) return; splitAt(p.main, a); splitAt(p.main, b); p.main.clips.removeAll { it.start >= a && it.end <= b }; pack(); shiftOut(a, b) }
    private fun splitAt(t: Track, at: Long): Clip? {
        val c = t.at(at) ?: return null; if (at <= c.start) return null; val d = at - c.start; val r = c.copy(p.nextId()); r.cutHead(d); c.cutTail(c.dur - d)
        for (k in listOf("tin", "aIn", "vIn", "mi")) r.o.remove(k); for (k in listOf("tout", "aOut", "vOut", "mo")) c.o.remove(k); t.clips.add(t.clips.indexOf(c) + 1, r); return r
    }
    private fun locked(t: Track): Boolean { if (!t.lock) return false; throw Say("이 줄은 PC 에서 잠가 두었습니다. PC 에서 자물쇠를 풀면 고칠 수 있습니다.", "This line was locked on the PC. Unlock it there to edit it.") }
    private fun trackAtNow(at: Long): Track = p.tracks.firstOrNull { it !== p.main && !it.lock && it.at(at)?.id == sel && sel != null } ?: p.main

    // ── 자르기 ──
    fun split() {
        val at = p.snap(now); val ts = p.tracks.filter { t -> !t.lock && t.at(at).let { it != null && at > it.start } }; val s = ts.filter { it.at(at)!!.id == sel }
        val t = s.firstOrNull() ?: ts.firstOrNull { it === p.main } ?: throw Say("지금 선이 클립 사이에 있어 나눌 것이 없습니다.", "The Now line is between clips, so there's nothing to split.")
        var last: Clip? = null; act("나누기") { last = splitAt(t, at) }; sel = last?.id
    }
    fun cutBefore() {
        val at = p.snap(now); val t = trackAtNow(at); locked(t); val c = t.at(at)
        if (c == null || at <= c.start) throw Say("지금 선 앞쪽에 지울 부분이 없습니다.", "There's nothing before the Now line to remove."); val s = c.start
        act("앞 지우기") { if (t === p.main) cutMain(s, at) else c.cutHead(at - s) }; if (t === p.main) { sel = p.main.at(s)?.id; now = s }
    }
    fun cutAfter() {
        val at = p.snap(now); val t = trackAtNow(at); locked(t); val c = t.at(at); if (c == null || at <= c.start) throw Say("지금 선 뒤쪽에 지울 부분이 없습니다.", "There's nothing after the Now line to remove."); val e = c.end
        act("뒤 지우기") { if (t === p.main) cutMain(at, e) else c.cutTail(e - at) }; now = at
    }
    fun delete(c: Clip) {
        val t = p.find(c.id)!!.first; locked(t); val ix = p.main.clips.indexOf(c); val first = c.start
        act("지우기") { if (t === p.main) removeMain(c) else t.clips.remove(c); dropEmpty() }
        if (ix >= 0 && p.main.clips.isNotEmpty()) { sel = p.main.clips[minOf(ix, p.main.clips.size - 1)].id; now = minOf(first, p.dur) } else sel = null
    }
    private fun dropEmpty() { p.tracks.removeAll { t -> t !== p.main && t.clips.isEmpty() && !t.lock && t.o.str("name") == "" && t.o.obj("dsp")?.bool("on") != true && Par(t.o["vol"], 1.0).let { !it.animated && it.at(0) == 1.0 } } }
    /** 본편의 한 클립을 to 번째 자리로 (to 는 옮기기 전 순서 기준의 틈 번호) */
    fun move(id: Long, to: Int) {
        val m = p.main.clips; val mv = m.firstOrNull { it.id == id } ?: return; locked(p.main); val old = m.associate { it.id to it.start }; val rest = m.filter { it !== mv }; val at = m.take(to).count { it !== mv }
        act("순서 바꾸기") { val tie = others.flatMap { it.clips }.map { it to p.main.at(it.start) }; m.clear(); m.addAll(rest); m.add(at, mv); pack(); for ((c, a) in tie) if (a != null) c.start += a.start - old[a.id]!!; for (t in others) untangle(t) }
    }
    fun moveBy(c: Clip, dir: Int) { val i = p.main.clips.indexOf(c); val to = if (dir < 0) i - 1 else i + 2; if (i < 0 || to < 0 || to > p.main.clips.size) return; move(c.id, to); sel = c.id; now = p.find(c.id)!!.second.start }
    fun duplicate(c: Clip) {
        val t = p.find(c.id)!!.first; locked(t); var made: Clip? = null
        act("복제") { val n = c.copy(p.nextId()); made = n; n.o.remove("grp"); if (t === p.main) { n.o.remove("tin"); insertMain(listOf(n), p.main.clips.indexOf(c) + 1) } else putFree(n, c.end, t, t.role) }; sel = made!!.id
    }
    /** 가장자리 끌기: d = 늘리거나 줄이는 시간. 원본 길이를 넘지 않는다 */
    fun trimLimit(c: Clip, head: Boolean, d0: Long): Long {
        var d = d0; val t = p.find(c.id)!!.first; val sd = if (c.type == "seq") 0 else p.mediaOf(c)?.dur ?: 0; val min = p.frame; val i = t.clips.indexOf(c)
        if (head) { d = minOf(d, c.dur - min); if (c.timed && sd > 0) { val room = if (c.rev) sd - c.inn - c.srcLen else c.inn; d = maxOf(d, -p.frameT(p.frameAt((room / c.speed).toLong() + 1))) }; if (t !== p.main) d = maxOf(d, (if (i > 0) t.clips[i - 1].end else 0) - c.start) }
        else { d = maxOf(d, min - c.dur); if (c.timed && sd > 0) { val room = if (c.rev) c.inn else sd - c.inn - c.srcLen; d = minOf(d, p.frameT(p.frameAt((maxOf(0, room) / c.speed).toLong() + p.frame / 50))) }; if (t !== p.main && i + 1 < t.clips.size) d = minOf(d, t.clips[i + 1].start - c.end) }
        return d
    }
    fun trim(c: Clip, head: Boolean, d0: Long, merge: String? = null) {
        val t = p.find(c.id)!!.first; locked(t); val d = trimLimit(c, head, p.snap(d0)); if (d == 0L) return
        act("길이 바꾸기", merge) { val s = c.start; val e = c.end; if (head) c.cutHead(d) else c.cutTail(-d); if (t === p.main) { pack(); if (head) { if (d > 0) shiftOut(s, s + d) else shiftIn(s, -d) } else if (d < 0) shiftOut(e + d, e) else shiftIn(e, d) } }
    }

    // ── 빠르기 · 소리 ──
    fun setSpeed(c: Clip, v: Double) {
        val speed = v.coerceIn(.1, 60.0); if (!c.timed || Math.abs(speed - c.speed) < 1e-9) return; val t = p.find(c.id)!!.first; locked(t)
        act("빠르기", "speed${c.id}") {
            var src = c.srcLen; val old = c.end; if (c.srcKeep > 0 && Math.abs(src - c.srcKeep) <= p.frame * 2 * maxOf(1.0, c.speed)) src = c.srcKeep else c.srcKeep = src
            val dur0 = c.dur; c.speed = speed; c.dur = maxOf(p.frame, p.frameT(p.frameAt((src / speed).toLong() + p.frame / 50))); if (c.dur != dur0) c.eachKeyTime { Math.rint(it * c.dur.toDouble() / dur0).toLong() }
            if (t === p.main) { pack(); if (c.end < old) shiftOut(c.end, old) else if (c.end > old) shiftIn(old, c.end - old) }
            else { val i = t.clips.indexOf(c); if (i + 1 < t.clips.size && t.clips[i + 1].start < c.end) { val d = c.end - t.clips[i + 1].start; for (k in i + 1 until t.clips.size) t.clips[k].start += d } }
        }
    }
    fun setVolume(c: Clip, v: Double) { locked(p.find(c.id)!!.first); act("음량", "vol${c.id}") { c.o.setNum("vol", Math.round(v.coerceIn(0.0, 4.0) * 1000) / 1000.0, 1.0); if (v > 0) c.mute = false } }
    fun setMute(c: Clip, v: Boolean) { locked(p.find(c.id)!!.first); act(if (v) "소리 끄기" else "소리 켜기") { c.mute = v } }
    /** 0 전체가 보이게 · 1 화면을 채우게 */
    fun setFit(c: Clip, v: Int) { locked(p.find(c.id)!!.first); act("화면 맞추기") { c.o.setLong("fit", v.toLong()) } }

    // ── 넣기 ──
    fun newClip(m: Media, name: String, still: Boolean = false): Clip { var d = if (still) p.snap(TPS * 2) else if (m.kind == "image") TPS * 5 else m.dur; d = p.frameT(maxOf(1, p.frameAt(d + p.frame / 50)))
        return Clip(JObj().put("id", JNum(p.nextId().toString())).also { o -> o.setStr("type", m.kind, "video"); o.setLong("dur", d); o.setStr("name", name); o.put("media", JNum(m.id.toString())) }) }
    /** 영상 · 사진을 지금 선에서 가장 가까운 이음매에 (끝이면 끝에). 첫 영상이 프로젝트의 크기와 프레임 수를 정한다 */
    fun addVisual(ms: List<JObj>, atEnd: Boolean = false): List<Media> {
        locked(p.main); val made = ArrayList<Media>(); var first: Long? = null
        act("가져오기") {
            for (o in ms) made.add(p.addMedia(o)); if (p.root.bool("auto", true)) made.firstOrNull { it.kind == "video" }?.let { m -> val f0 = p.fn to p.fd; p.setFormat(m); if (f0 != p.root.int("fn") to p.root.int("fd")) p = Doc.parse(p.json()) } ?: Unit
            val cs = made.map { m -> newClip(p.media.first { it.id == m.id }, m.name) }; val at = p.snap(now); val i = p.main.clips.indexOfFirst { at < it.end }; val ix = if (atEnd || i < 0) p.main.clips.size else p.main.clips[i].let { if (at - it.start < it.end - at) i else i + 1 }
            insertMain(cs, ix); first = cs.firstOrNull()?.id
        }
        first?.let { sel = it; now = p.find(it)!!.second.start }; return made
    }
    /** 찍은 장면을 지금 자리에 끼운다 (PC 의 '지금 자리에 끼우기' 와 같음) */
    fun addStill(m: JObj, name: String) { locked(p.main); var id = 0L; act("장면 캡처") { val md = p.addMedia(m); val c = newClip(md, name, true); id = c.id; wedge(c, p.snap(now)) }; sel = id }
    private fun wedge(n: Clip, at: Long) {
        pack(); val under = p.main.at(at); for (t in others) { val c = t.at(at) ?: continue; if (c.start >= at) continue; if (t.video || under != null && under.media >= 0 && c.media == under.media) splitAt(t, at) }
        splitAt(p.main, at); val i = p.main.clips.count { it.start < at }; if (i == p.main.clips.size) shiftIn(at, n.dur); insertMain(listOf(n), i)
    }
    /** 겹치지 않는 자리를 찾아 놓는다. 자리가 없으면 새 줄 */
    private fun putFree(c: Clip, at0: Long, want: Track?, role: String): Track {
        val at = maxOf(0, p.snap(at0)); val ok = (if (want != null && want !== p.main && want.video == c.visual && !want.lock) listOf(want) else emptyList()) + p.tracks.filter { it !== p.main && it.video == c.visual && it.role == role && !it.lock }; c.start = at
        var t = ok.firstOrNull { x -> x.over(at, at + c.dur).none { it !== c } }
        if (t == null) { t = Track(JObj().put("id", JNum(p.nextId().toString())).also { it.setBool("video", c.visual, true); it.setStr("role", role); it.put("clips", JArr()) }); val ix = if (c.visual) (if (role == "sub") p.tracks.count { it.video } else p.tracks.indexOfLast { it.video && it.role != "sub" } + 1) else p.tracks.size; p.tracks.add(ix, t) }
        t.clips.add(c); t.sort(); return t
    }
    private fun roomAt(t: Track?, at: Long, full: Boolean = false): Long { if (t == null) return Long.MAX_VALUE; if (t.lock) locked(t); if (t.at(at) != null) throw if (t.video) Say("이 자리에는 이미 글자가 있습니다. 빈자리로 옮긴 뒤 넣어 주세요.", "There's already text here. Move to an empty spot first.") else Say("이 자리에는 이미 음악이 있습니다. 빈자리로 옮긴 뒤 넣어 주세요.", "There's already music here. Move to an empty spot first."); return (t.clips.firstOrNull { it.start > at }?.start ?: return Long.MAX_VALUE) - at }
    fun addTitle(text: String, font: String = "맑은 고딕", look: (Clip) -> Unit = {}) {
        val at = p.snap(now); var d = p.snap(TPS * 5 / 2); val room = roomAt(p.sub, at); if (room < p.frame * 8) throw Say("다음 글자와 너무 가깝습니다.", "Too close to the next text."); d = minOf(d, room); var id = 0L
        act("자막 넣기") { val c = Clip(JObj().put("id", JNum(p.nextId().toString())).put("type", "title").also { it.setLong("dur", d); it.setNum("y", .43); it.put("text", style(text, font)) }); look(c); id = c.id; putFree(c, at, p.sub, "sub") }; sel = id
    }
    fun editText(c: Clip, merge: String? = null, f: (JObj) -> Unit) { locked(p.find(c.id)!!.first); act("글자 고치기", merge) { val t = c.text ?: return@act; val b = t.str("text"); f(t); if (t.str("text") != b) t.remove("wt") } }
    fun addMusic(m: JObj) {
        val at = p.snap(now); if (p.main.end == 0L) throw Say("먼저 영상이나 사진을 넣어 주세요.", "Add a video or photo first."); if (at >= p.main.end) throw Say("영상이 끝난 자리입니다. 음악을 시작할 곳으로 옮겨 주세요.", "That's past the end of the film. Move to where the music should start."); val room = roomAt(p.music, at); var id = 0L
        act("음악 넣기") { val md = p.addMedia(m); val c = newClip(md, md.name); c.dur = minOf(c.dur, room, p.main.end - at); id = c.id; putFree(c, at, p.music, "") }; sel = id
    }
    /** 글자 · 음악을 지금 선에서 시작하게 옮긴다 */
    fun moveToNow(c: Clip) { val t = p.find(c.id)!!.first; if (t === p.main) return; locked(t); val at = p.snap(now); if (t.over(at, at + c.dur).any { it !== c }) throw Say("그 자리에는 다른 것이 있어 옮길 수 없습니다.", "Something else is already there."); act("옮기기") { c.start = at } }

    companion object {
        /** PC 의 새 자막과 같은 모양 */
        fun style(text: String, font: String) = JObj().also { o -> o.setStr("text", text); o.put("font", font); for ((k, v) in listOf("size" to 5.2, "outlineW" to .35, "shadowD" to 0.0, "spacing" to 0.0, "lineH" to 1.2, "boxPad" to 1.0, "maxW" to 88.0)) o.put(k, JNum(Json.num(v))); for ((k, v) in listOf("color" to 0xFFFFFFFF, "outline" to 0xE6000000, "box" to 0L, "shadow" to 0L)) o.put(k, JNum(v.toString())); o.put("bold", true); o.put("align", JNum("1")); o.put("valign", JNum("2")) }
    }
}
