// 프로젝트 파일용 JSON. 숫자는 적힌 글자 그대로, 항목은 적힌 순서 그대로 들고 있어 이 앱이 모르는 것도 잃지 않고 다시 쓴다.
// 남이 만든 파일을 읽으므로 크기 · 깊이 · 개수에 한도가 있다.
package com.namulabs.cutsmith.core

class JsonError(msg: String) : Exception(msg)

/** 적힌 그대로의 숫자 */
class JNum(val raw: String) {
    val d: Double get() = raw.toDouble()
    val l: Long get() = raw.toLongOrNull() ?: raw.toDouble().let { if (it.isNaN()) 0 else it.toLong() }
    override fun equals(other: Any?) = other is JNum && (raw == other.raw || d == other.d)
    override fun hashCode() = d.hashCode()
    override fun toString() = raw
}
class JObj(val m: LinkedHashMap<String, Any?> = LinkedHashMap()) {
    operator fun get(k: String) = m[k]
    fun has(k: String) = m.containsKey(k)
    fun remove(k: String) { m.remove(k) }
    fun put(k: String, v: Any?): JObj { m[k] = v; return this }
    fun num(k: String, d: Double = 0.0) = (m[k] as? JNum)?.d ?: d
    fun long(k: String, d: Long = 0) = (m[k] as? JNum)?.l ?: d
    fun int(k: String, d: Int = 0) = long(k, d.toLong()).coerceIn(Int.MIN_VALUE.toLong(), Int.MAX_VALUE.toLong()).toInt()
    fun str(k: String, d: String = "") = m[k] as? String ?: d
    fun bool(k: String, d: Boolean = false) = m[k] as? Boolean ?: d
    fun obj(k: String) = m[k] as? JObj
    fun arr(k: String) = m[k] as? JArr
    /** PC 처럼 기본값이면 적지 않는다 */
    fun setLong(k: String, v: Long, def: Long = 0) { if (v == def) m.remove(k) else m[k] = JNum(v.toString()) }
    fun setNum(k: String, v: Double, def: Double = Double.NaN) { if (v == def) m.remove(k) else m[k] = JNum(Json.num(v)) }
    fun setBool(k: String, v: Boolean, def: Boolean = false) { if (v == def) m.remove(k) else m[k] = v }
    fun setStr(k: String, v: String, def: String = "") { if (v == def) m.remove(k) else m[k] = v }
    fun copy(): JObj = JObj(LinkedHashMap<String, Any?>(m.size * 2).also { for ((k, v) in m) it[k] = Json.copy(v) })
    override fun equals(other: Any?) = other is JObj && m == other.m
    override fun hashCode() = m.hashCode()
}
class JArr(val a: ArrayList<Any?> = ArrayList()) {
    val objs: List<JObj> get() = a.filterIsInstance<JObj>()
    fun copy() = JArr(ArrayList<Any?>(a.size).also { for (v in a) it.add(Json.copy(v)) })
    override fun equals(other: Any?) = other is JArr && a == other.a
    override fun hashCode() = a.hashCode()
}

object Json {
    const val MAX_CHARS = 24 * 1024 * 1024; const val MAX_DEPTH = 48; const val MAX_NODES = 3_000_000
    fun copy(v: Any?): Any? = when (v) { is JObj -> v.copy(); is JArr -> v.copy(); else -> v }
    /** C# 의 "R" 처럼: 정수면 소수점 없이 */
    fun num(v: Double): String { require(v.isFinite()); return if (v == Math.rint(v) && Math.abs(v) < 1e15) v.toLong().toString() else v.toString() }

    fun parse(s: String): Any? {
        if (s.length > MAX_CHARS) throw JsonError("too big")
        val p = Parser(s); p.ws(); val v = p.value(0); p.ws(); if (!p.end) throw JsonError("trailing text at ${p.i}"); return v
    }
    private class Parser(val s: String) {
        var i = 0; var nodes = 0; val end get() = i >= s.length
        fun fail(w: String): Nothing = throw JsonError("$w at $i")
        fun ws() { while (i < s.length && (s[i] == ' ' || s[i] == '\n' || s[i] == '\r' || s[i] == '\t' || s[i] == '\uFEFF')) i++ }
        fun value(depth: Int): Any? {
            if (depth > MAX_DEPTH) fail("too deep"); if (++nodes > MAX_NODES) fail("too many items"); if (end) fail("cut off")
            return when (val c = s[i]) {
                '{' -> { i++; val o = JObj(); ws(); if (!end && s[i] == '}') { i++; return o }
                    while (true) { ws(); if (end || s[i] != '"') fail("name expected"); val k = str(); ws(); if (end || s[i] != ':') fail("':' expected"); i++; ws(); o.m[k] = value(depth + 1); ws(); if (end) fail("cut off"); when (s[i++]) { ',' -> {}; '}' -> return o; else -> fail("',' expected") } } ; @Suppress("UNREACHABLE_CODE") o }
                '[' -> { i++; val a = JArr(); ws(); if (!end && s[i] == ']') { i++; return a }
                    while (true) { ws(); a.a.add(value(depth + 1)); ws(); if (end) fail("cut off"); when (s[i++]) { ',' -> {}; ']' -> return a; else -> fail("',' expected") } } ; @Suppress("UNREACHABLE_CODE") a }
                '"' -> str()
                't' -> word("true", true); 'f' -> word("false", false); 'n' -> word("null", null)
                else -> if (c == '-' || c in '0'..'9') number() else fail("unexpected '$c'")
            }
        }
        fun word(w: String, v: Any?): Any? { if (!s.startsWith(w, i)) fail("unexpected text"); i += w.length; return v }
        fun number(): JNum { val a = i; if (s[i] == '-') i++; while (i < s.length && (s[i] in '0'..'9' || s[i] == '.' || s[i] == 'e' || s[i] == 'E' || s[i] == '+' || s[i] == '-')) i++
            if (i - a > 40) fail("number"); val r = s.substring(a, i); val d = r.toDoubleOrNull() ?: fail("number"); if (!d.isFinite()) fail("number"); return JNum(r) }
        fun str(): String {
            val a = ++i; while (i < s.length && s[i] != '"' && s[i] != '\\') i++; if (i < s.length && s[i] == '"') return s.substring(a, i++)
            val b = StringBuilder(s.substring(a, i))
            while (true) { if (end) fail("cut off"); val c = s[i++]
                if (c == '"') return b.toString()
                if (c != '\\') { b.append(c); continue }; if (end) fail("cut off")
                when (val e = s[i++]) { 'n' -> b.append('\n'); 't' -> b.append('\t'); 'r' -> b.append('\r'); 'b' -> b.append('\b'); 'f' -> b.append('\u000C'); '"', '\\', '/' -> b.append(e)
                    'u' -> { if (i + 4 > s.length) fail("cut off"); b.append((s.substring(i, i + 4).toIntOrNull(16) ?: fail("\\u")).toChar()); i += 4 }; else -> fail("\\$e") } }
        }
    }

    fun write(v: Any?): String = StringBuilder(4096).also { put(it, v) }.toString()
    private fun put(b: StringBuilder, v: Any?) { when (v) {
        null -> b.append("null"); is Boolean, is JNum -> b.append(v.toString()); is String -> quote(b, v)
        is JObj -> { b.append('{'); var f = true; for ((k, x) in v.m) { if (!f) b.append(','); f = false; quote(b, k); b.append(':'); put(b, x) }; b.append('}') }
        is JArr -> { b.append('['); var f = true; for (x in v.a) { if (!f) b.append(','); f = false; put(b, x) }; b.append(']') }
        else -> throw IllegalArgumentException() } }
    private fun quote(b: StringBuilder, s: String) { b.append('"'); for (c in s) when { c == '"' || c == '\\' -> b.append('\\').append(c); c == '\n' -> b.append("\\n"); c < ' ' -> b.append("\\u").append(c.code.toString(16).padStart(4, '0')); else -> b.append(c) }; b.append('"') }
}
