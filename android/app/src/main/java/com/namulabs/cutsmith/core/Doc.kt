// 프로젝트 (.enow). PC 판과 같은 파일. 시간은 모두 틱 (1초 = 705,600,000).
// 읽은 JSON 을 그대로 들고 그 위에서 고치므로, 이 앱이 모르는 항목은 손대지 않은 채 다시 저장된다.
package com.namulabs.cutsmith.core

import java.math.BigInteger

const val TPS = 705_600_000L
const val FILE_VERSION = 5

/** 사람에게 보여 줄 까닭 */
class Say(val ko: String, val en: String) : Exception(ko)

fun ticksToUs(t: Long): Long = t * 5 / 3528                 // 705.6 틱 = 1 us
fun usToTicks(us: Long): Long = us * 3528 / 5

class Media(val o: JObj) {
    val id get() = o.int("id"); val path get() = o.str("path"); val kind get() = o.str("kind", "video"); val dur get() = o.long("dur")
    val w get() = o.int("w"); val h get() = o.int("h"); val fn get() = o.int("fn", 30).coerceAtLeast(1); val fd get() = o.int("fd", 1).coerceAtLeast(1)
    val audio get() = o.int("audio"); val video get() = o.bool("video"); val hdr get() = o.bool("hdr"); val sig get() = o.str("sig")
    val name get() = path.substringAfterLast('/').substringAfterLast('\\')
    val sigSize get() = sig.substringBefore('-').toLongOrNull() ?: -1L
}

/** 값 하나 또는 키프레임 [[t, v, ease], …] */
class Par(val v: Any?, val def: Double) {
    val animated get() = v is JArr && v.a.isNotEmpty()
    private val k: List<DoubleArray> by lazy { (v as? JArr)?.a?.mapNotNull { x -> (x as? JArr)?.a?.filterIsInstance<JNum>()?.map { it.d }?.toDoubleArray()?.takeIf { it.size >= 2 } } ?: emptyList() }
    fun at(t: Long): Double {
        if (v is JNum) return v.d; if (k.isEmpty()) return def; if (t <= k[0][0]) return k[0][1]; if (t >= k.last()[0]) return k.last()[1]
        var i = 1; while (k[i][0] <= t) i++; val a = k[i - 1]; val b = k[i]; var u = (t - a[0]) / maxOf(1.0, b[0] - a[0])
        when (if (a.size > 2) a[2].toInt() else 0) { 1 -> u = u * u * (3 - 2 * u); 2 -> u = 0.0; 3 -> u *= u; 4 -> u = 1 - (1 - u) * (1 - u) }
        return a[1] + (b[1] - a[1]) * u
    }
}

class Clip(val o: JObj) {
    val id get() = o.long("id"); val type get() = o.str("type", "video"); val media get() = o.int("media", -1); val name get() = o.str("name")
    var start: Long get() = o.long("start"); set(v) = o.setLong("start", v)
    var dur: Long get() = o.long("dur"); set(v) = o.setLong("dur", v)
    var inn: Long get() = o.long("in"); set(v) = o.setLong("in", v)
    var speed: Double get() = o.num("speed", 1.0).let { if (it > 0 && it.isFinite()) it else 1.0 }; set(v) = o.setNum("speed", v, 1.0)
    var mute: Boolean get() = o.bool("mute"); set(v) = o.setBool("mute", v)
    val rev get() = o.bool("rev"); val pitch get() = o.bool("pitch", true)
    val end get() = start + dur; val srcLen get() = Math.rint(dur * speed).toLong()
    val timed get() = type == "video" || type == "audio" || type == "seq"; val visual get() = type != "audio"
    fun par(k: String, d: Double) = Par(o[k], d)
    fun vol(t: Long = 0) = par("vol", 1.0).at(t)
    val text get() = o.obj("text")
    /** 빠르기를 거듭 바꿔도 원본 길이가 줄지 않게 기억 (저장하지 않음) */
    var srcKeep = 0L

    /** 클립 안에서 흐르는 시간에 매인 값들 (자르면 같이 당긴다) */
    private fun keys(): List<JArr> { val r = ArrayList<JArr>(); fun add(v: Any?) { if (v is JArr && v.a.isNotEmpty() && v.a.all { it is JArr }) r.add(v) }
        for (k in PARAMS) add(o[k]); o.arr("fx")?.objs?.forEach { f -> f.obj("p")?.m?.values?.forEach(::add) }; o.obj("mask")?.let { m -> for (k in MASK) add(m[k]) }; return r }
    fun eachKeyTime(f: (Long) -> Long) { for (k in keys()) for (x in k.a) { val p = (x as JArr).a; (p.getOrNull(0) as? JNum)?.let { p[0] = JNum(f(it.l).toString()) } } }
    fun cutHead(d: Long) {
        if (timed && !rev) inn = maxOf(0, inn + Math.rint(d * speed).toLong()); start += d; dur -= d; eachKeyTime { it - d }
        text?.arr("wt")?.a?.forEach { w -> ((w as? JArr)?.a)?.let { p -> (p.getOrNull(1) as? JNum)?.let { p[1] = JNum(Json.num(it.d - d / TPS.toDouble())) } } }
    }
    fun cutTail(d: Long) { if (timed && rev) inn = maxOf(0, inn + Math.rint(d * speed).toLong()); dur -= d }
    fun copy(id: Long) = Clip(o.copy().also { it.put("id", JNum(id.toString())) }).also { it.srcKeep = srcKeep }
    companion object { private val PARAMS = listOf("opacity", "x", "y", "scale", "sx", "sy", "rot", "vol", "pan"); private val MASK = listOf("x", "y", "w", "h", "rot", "feather", "round") }
}

class Track(val o: JObj) {
    val id get() = o.long("id"); val video get() = o.bool("video", true); val role get() = o.str("role"); val lock get() = o.bool("lock")
    val mute get() = o.bool("mute"); val solo get() = o.bool("solo"); val hide get() = o.bool("hide")
    private val arr: JArr = o.arr("clips") ?: JArr().also { o.put("clips", it) }
    val clips = ArrayList(arr.objs.map { Clip(it) }).also { l -> l.sortBy { it.start } }
    /** 고친 클립 목록을 JSON 에 되돌려 적는다 */
    fun flush() { arr.a.clear(); for (c in clips) arr.a.add(c.o) }
    val end get() = clips.lastOrNull()?.end ?: 0
    fun at(t: Long) = clips.firstOrNull { it.start <= t && t < it.end }
    fun over(a: Long, b: Long) = clips.filter { it.start < b && it.end > a }
    fun sort() = clips.sortBy { it.start }
}

class Doc private constructor(val root: JObj) {
    val w get() = root.int("w", 1920).coerceIn(16, 16384); val h get() = root.int("h", 1080).coerceIn(16, 16384)
    val fn: Int; val fd: Int
    val cur: Int; private val seq: JObj
    val media = ArrayList((root.arr("media") ?: JArr().also { root.put("media", it) }).objs.map { Media(it) })
    val tracks: ArrayList<Track>
    val seqCount get() = 1 + (root.arr("seqs")?.objs?.size ?: 0)
    val masterVol get() = root.num("master", 1.0); val limiter get() = root.bool("limiter", true)

    init {
        var a = root.int("fn", 30); var b = root.int("fd", 1); if (a < 1 || b < 1 || a / b.toDouble() > 1000) { a = 30; b = 1 }; fn = a; fd = b
        val qs = root.arr("seqs")?.objs ?: emptyList(); cur = root.int("cur").coerceIn(0, qs.size); seq = if (cur == 0) root else qs[cur - 1]
        val ta = seq.arr("tracks") ?: JArr().also { seq.put("tracks", it) }
        if (ta.objs.none { it.bool("video", true) && it.str("role") == "" }) ta.a.add(0, JObj().put("id", JNum("0")).put("name", "본편").put("clips", JArr()))
        tracks = ArrayList(ta.objs.map { Track(it) })
        for (t in tracks) for (c in t.clips) if (c.start < 0 || c.dur < 0 || c.inn < 0 || c.end < 0 || c.end > MAX_T || c.inn > MAX_T || c.speed > 1000) throw Say("프로젝트 파일 안의 시간이 올바르지 않습니다.", "The times inside this project file aren't valid.")
    }
    val main get() = tracks.first { it.video && it.role == "" }
    val sub get() = tracks.firstOrNull { it.role == "sub" }
    /** 이 앱이 고치는 음악 줄: 첫 소리 트랙 */
    val music get() = tracks.firstOrNull { !it.video }
    val dur get() = tracks.maxOf { it.end }
    val markers: JArr? get() = seq.arr("markers")
    fun mediaOf(c: Clip) = if (c.media < 0) null else media.firstOrNull { it.id == c.media }
    fun find(id: Long): Pair<Track, Clip>? { for (t in tracks) for (c in t.clips) if (c.id == id) return t to c; return null }
    fun nextId(): Long { val all = maxOf(root.long("next", 1), 1 + (allTracks().maxOfOrNull { t -> maxOf(t.long("id"), t.arr("clips")?.objs?.maxOfOrNull { it.long("id") } ?: 0) } ?: 0), 1 + (tracks.maxOfOrNull { t -> maxOf(t.id, t.clips.maxOfOrNull { it.id } ?: 0) } ?: 0)); root.setLong("next", all + 1, -1); return all }
    private fun allTracks() = (listOf(root) + (root.arr("seqs")?.objs ?: emptyList())).flatMap { it.arr("tracks")?.objs ?: emptyList() }
    fun addMedia(o: JObj): Media { o.put("id", JNum(((media.maxOfOrNull { it.id } ?: 0) + 1).toString())); val m = Media(JObj(LinkedHashMap<String, Any?>().also { it["id"] = o["id"]; it.putAll(o.m) })); media.add(m); return m }
    fun setFormat(m: Media) { root.setLong("w", maxOf(16, m.w and 1.inv()).toLong(), -1); root.setLong("h", maxOf(16, m.h and 1.inv()).toLong(), -1); root.setBool("auto", false, true); val f = m.fn / m.fd.toDouble(); if (f in 1.0..240.0) { root.setLong("fn", m.fn.toLong(), -1); root.setLong("fd", m.fd.toLong(), -1) } }

    // 프레임 ↔ 시간 (PC 와 같은 셈)
    private fun big(x: Long) = BigInteger.valueOf(x)
    fun frameT(n: Long): Long = big(n).multiply(big(TPS * fd)).divide(big(fn.toLong())).toLong()
    fun frameAt(t: Long): Long { val b = TPS * fd; val q = big(t).multiply(big(fn.toLong())).add(big(b / 10000)).divideAndRemainder(big(b)); return if (q[1].signum() < 0) q[0].toLong() - 1 else q[0].toLong() }
    fun snap(t: Long): Long { val b = big(TPS * fd); val q = big(t).multiply(big(fn.toLong())).divideAndRemainder(b); var n = q[0].toLong(); val c = q[1].abs().shiftLeft(1).compareTo(b); if (c > 0 || c == 0 && n % 2 != 0L) n += if (t < 0) -1 else 1; return frameT(n) }
    val frame get() = frameT(1)
    fun tc(t: Long): String { val f = fn / fd.toDouble(); val fi = Math.rint(f).toLong(); val n = frameAt(maxOf(0, t)); val s = Math.floor(maxOf(0, t) / TPS.toDouble() + 1e-6).toLong(); val ff = (n - Math.ceil(s * f - 1e-6).toLong()).coerceIn(0, maxOf(0, fi - 1)); return "%02d:%02d:%02d".format(s / 60, s % 60, ff).let { if (s >= 3600) "%d:%02d:%02d:%02d".format(s / 3600, s / 60 % 60, s % 60, ff) else it } }

    fun json(): String { val ta = seq.arr("tracks")!!; ta.a.clear(); for (t in tracks) { t.flush(); ta.a.add(t.o) }; root.arr("media")!!.a.let { it.clear(); for (m in media) it.add(m.o) }; return Json.write(root) }

    companion object {
        const val MAX_T = TPS * 3600L * 100
        fun parse(s: String): Doc {
            val o = try { Json.parse(s) as? JObj } catch (e: JsonError) { throw Say("프로젝트 파일이 깨져 있어 읽을 수 없습니다.", "This project file is damaged and can't be read.") } catch (e: StackOverflowError) { throw Say("프로젝트 파일이 깨져 있어 읽을 수 없습니다.", "This project file is damaged and can't be read.") }
            if (o == null || o.num("enow") < 1) throw Say("CutSmith 프로젝트 파일이 아닙니다.", "This isn't a CutSmith project file.")
            if (o.num("enow") > FILE_VERSION) throw Say("더 새로운 CutSmith 에서 만든 프로젝트입니다. 앱을 업데이트해 주세요.", "This project was made with a newer CutSmith. Please update the app.")
            return Doc(o)
        }
        fun blank(app: String) = Doc(JObj().put("enow", JNum("1")).put("app", app).put("next", JNum("2")).put("w", JNum("1920")).put("h", JNum("1080")).put("fn", JNum("30")).put("fd", JNum("1")).put("bg", JNum("4278190080")).put("media", JArr())
            .put("tracks", JArr(arrayListOf(JObj().put("id", JNum("1")).put("name", "본편").put("clips", JArr())))).put("markers", JArr()))
    }
}
