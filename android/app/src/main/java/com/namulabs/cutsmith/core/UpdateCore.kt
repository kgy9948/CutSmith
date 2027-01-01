// 업데이트의 판단 부분 (Android 의존 없음 → 단위 시험): 릴리스 JSON 읽기 · 버전 비교 · 파일 확인
package com.namulabs.cutsmith.core

import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.security.MessageDigest

/** 새 버전 하나. size 0 = 모름, sha256 빈칸 = 릴리스 정보에 없음 */
data class Release(val version: String, val notes: String, val url: String, val size: Long, val sha256: String, val beta: Boolean = false)

object UpdateCore {
    const val FRESH_MS = 3 * 3600_000L

    fun newer(a: String, b: String): Boolean {
        val x = a.split('.').map { it.toIntOrNull() ?: 0 }; val y = b.split('.').map { it.toIntOrNull() ?: 0 }
        for (i in 0 until maxOf(x.size, y.size)) { val d = x.getOrElse(i) { 0 } - y.getOrElse(i) { 0 }; if (d != 0) return d > 0 }
        return false
    }
    fun assetName(version: String) = "CutSmith-$version.apk"

    private val APK = Regex("""^CutSmith-(\d+\.\d+\.\d+)\.apk$""")

    /** GitHub 릴리스 하나 → Release. 폰 판은 PC 릴리스에 함께 붙고 번호가 따로라서, 버전은 태그가 아니라 APK 파일 이름에서 읽는다 (APK 가 없으면 null) */
    fun release(o: JSONObject): Release? {
        val assets = o.optJSONArray("assets") ?: return null
        return (0 until assets.length()).mapNotNull { assets.optJSONObject(it) }.mapNotNull { a ->
            val v = APK.find(a.optString("name"))?.groupValues?.get(1) ?: return@mapNotNull null; val d = if (a.isNull("digest")) "" else a.optString("digest")
            Release(v, if (o.isNull("body")) "" else o.optString("body"), a.optString("browser_download_url"), a.optLong("size"), if (d.startsWith("sha256:")) d.substring(7).lowercase() else "", o.optBoolean("prerelease"))
        }.reduceOrNull { x, y -> if (newer(y.version, x.version)) y else x }
    }

    /** 사이트의 releases.json. 3시간이 지났거나 이 앱이 없으면 null (→ 다음 방법으로) */
    fun fromSite(text: String, now: Long, betas: Boolean): Release? {
        val j = JSONObject(text)
        val age = now - j.optLong("generated") * 1000
        if (age > FRESH_MS || age < -FRESH_MS) return null
        val l: JSONArray = j.optJSONObject("repos")?.optJSONArray("CutSmith") ?: return null
        return best(l, betas)
    }
    /** 릴리스 목록에서 가장 새것. betas 가 꺼져 있으면 사전 릴리스는 보지 않는다 */
    fun best(l: JSONArray, betas: Boolean): Release? = (0 until l.length()).mapNotNull { l.optJSONObject(it) }.filter { !it.optBoolean("draft") && (betas || !it.optBoolean("prerelease")) }
        .mapNotNull { release(it) }.reduceOrNull { a, b -> if (newer(b.version, a.version)) b else a }

    /** 변경 내역에서 화면 언어 쪽만 (한국어 먼저, --- 아래가 영어), 꾸밈 기호는 뺌 */
    fun notes(body: String, ko: Boolean): String {
        val parts = body.replace("\r", "").split(Regex("""(?m)^---+\s*$"""), 2)
        val s = if (!ko && parts.size > 1) parts[1] else parts[0]
        return s.lines().joinToString("\n") { l ->
            l.replace(Regex("""^#+\s*"""), "").replace(Regex("""^(\s*)[-*]\s+"""), "$1• ").replace("**", "").replace("`", "").replace(Regex("""\[([^\]]+)]\([^)]*\)"""), "$1")
        }.trim()
    }

    fun sha256(f: File): String {
        val md = MessageDigest.getInstance("SHA-256"); val b = ByteArray(1 shl 16)
        f.inputStream().use { i -> while (true) { val n = i.read(b); if (n < 0) break; md.update(b, 0, n) } }
        return md.digest().joinToString("") { "%02x".format(it) }
    }

    enum class Bad { SIZE, HASH, NOT_APK, PACKAGE, SIGNER, OLD }
    /** 받은 파일이 릴리스 정보와 같은지 (크기 · SHA-256) */
    fun checkFile(f: File, r: Release): Bad? = when {
        r.size > 0 && f.length() != r.size -> Bad.SIZE
        r.sha256.isNotEmpty() && sha256(f) != r.sha256 -> Bad.HASH
        else -> null
    }
    /** APK 안의 정보가 이 앱의 다음 버전이 맞는지 */
    fun checkApk(pkg: String?, code: Long, signers: Set<String>, myPkg: String, myCode: Long, mySigners: Set<String>): Bad? = when {
        pkg == null -> Bad.NOT_APK
        pkg != myPkg -> Bad.PACKAGE
        signers.isEmpty() || signers != mySigners -> Bad.SIGNER
        code <= myCode -> Bad.OLD
        else -> null
    }
}
