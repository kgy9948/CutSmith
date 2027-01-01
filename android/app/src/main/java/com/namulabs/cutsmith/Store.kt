// 프로젝트 보관: files/projects/<번호>/ 에 project.enow(PC 와 같은 형식) · links.json(미디어 번호 → 이 폰의 자리) · media/(묶음에서 푼 것 · 캡처) · meta.json
// 고칠 때마다 저절로 저장한다 (옆에 다 쓴 뒤 바꿔치기). 지우면 이 폴더만 지우고, 갤러리의 원본은 건드리지 않는다.
package com.namulabs.cutsmith

import android.content.Context
import android.graphics.Bitmap
import android.net.Uri
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.namulabs.cutsmith.core.*
import java.io.File
import java.io.FileOutputStream
import java.util.concurrent.Executors

class Entry(val id: String, val name: String, val time: Long, val dur: Long, val clips: Int, val bad: Boolean)

object Store {
    private lateinit var root: File; private val ex = Executors.newSingleThreadExecutor { Thread(it, "store") }
    var list by mutableStateOf<List<Entry>?>(null); private set
    fun init(c: Context) { root = File(c.filesDir, "projects").apply { mkdirs() }; reload() }
    fun dir(id: String) = File(root, id); fun file(id: String) = File(dir(id), "project.enow"); fun thumb(id: String) = File(dir(id), "thumb.jpg")
    fun run(a: () -> Unit) { ex.execute { try { a() } catch (e: Throwable) { Log.e("보관", e) } } }
    fun free() = root.usableSpace
    /** 다 쓴 뒤 바꿔치기: 쓰는 중에 꺼져도 앞의 것은 남는다 */
    fun put(f: File, s: String) { val t = File(f.path + ".tmp"); try { FileOutputStream(t).use { it.write(s.toByteArray()); it.flush(); it.fd.sync() }; if (!t.renameTo(f)) throw java.io.IOException("rename") } catch (e: Throwable) { t.delete(); throw e } }
    private fun meta(id: String) = runCatching { Json.parse(File(dir(id), "meta.json").readText()) as JObj }.getOrDefault(JObj())
    fun name(id: String) = meta(id).str("name").ifEmpty { t("이름 없는 편집", "Untitled") }
    fun reload() = run { val l = scan(); ui { list = l } }
    private fun scan() = (root.listFiles() ?: emptyArray()).filter { it.isDirectory && !it.name.startsWith(".") && File(it, "project.enow").exists() }.map { val m = meta(it.name); Entry(it.name, m.str("name").ifEmpty { t("이름 없는 편집", "Untitled") }, m.long("time", it.lastModified()), m.long("dur"), m.int("clips"), false) }.sortedByDescending { it.time }
    private fun newId(): String { var n: String; do { n = java.lang.Long.toString(System.currentTimeMillis(), 36) + (100..999).random() } while (dir(n).exists()); return n }
    fun freshName(): String { val b = java.text.SimpleDateFormat(if (isKo()) "M월 d일 편집" else "MMM d", if (isKo()) java.util.Locale.KOREAN else java.util.Locale.ENGLISH).format(java.util.Date()); val have = (list ?: emptyList()).map { it.name }.toSet(); var n = b; var k = 2; while (n in have) n = "$b ${k++}"; return n }

    fun links(id: String): MutableMap<Int, Ref> { val r = HashMap<Int, Ref>(); val o = runCatching { Json.parse(File(dir(id), "links.json").readText()) as JObj }.getOrNull() ?: return r
        for ((k, v) in o.m) { val n = k.toIntOrNull() ?: continue; val x = v as? JObj ?: continue; val f = x.str("f"); r[n] = if (f.isNotEmpty()) File(File(dir(id), "media"), Bundle.safe(f)).let { Ref(Source.uriOf(it), it, x.long("s", -1)) } else Ref(Uri.parse(x.str("u")), null, x.long("s", -1)) }; return r }
    private fun linksJson(m: Map<Int, Ref>) = Json.write(JObj().also { o -> for ((k, r) in m.toSortedMap()) o.put(k.toString(), JObj().also { x -> if (r.file != null) x.put("f", r.file.name) else x.put("u", r.uri.toString()); x.setLong("s", r.size, -1) }) })
    fun save(id: String, json: String, links: Map<Int, Ref>, name: String, dur: Long, clips: Int) { val d = dir(id); d.mkdirs(); put(File(d, "links.json"), linksJson(links)); put(file(id), json); saveMeta(id, name, dur, clips, System.currentTimeMillis()) }
    private fun saveMeta(id: String, name: String, dur: Long, clips: Int, time: Long) = put(File(dir(id), "meta.json"), Json.write(JObj().put("name", name).put("time", JNum("$time")).put("dur", JNum("$dur")).put("clips", JNum("$clips"))))
    fun create(): String { val id = newId(); save(id, Doc.blank("CutSmith Android ${BuildConfig.VERSION_NAME}").json(), emptyMap(), freshName(), 0, 0); return id }
    fun rename(id: String, n: String) = run { val m = meta(id); saveMeta(id, n.trim().take(60).ifEmpty { m.str("name") }, m.long("dur"), m.int("clips"), m.long("time")); reload() }
    fun delete(id: String) = run { val d = dir(id); val t = File(root, ".$id"); if (d.renameTo(t)) t.deleteRecursively() else d.deleteRecursively(); reload() }
    fun copy(id: String) = run { val n = newId(); try { dir(id).copyRecursively(dir(n)); val m = meta(id); saveMeta(n, (m.str("name") + t(" 사본", " copy")).take(60), m.long("dur"), m.int("clips"), System.currentTimeMillis()) } catch (e: Throwable) { dir(n).deleteRecursively(); toast(e.say()) }; reload() }
    fun saveThumb(id: String, b: Bitmap) = run { if (dir(id).exists()) { val f = File(dir(id), "thumb.tmp"); f.outputStream().use { b.compress(Bitmap.CompressFormat.JPEG, 85, it) }; f.renameTo(thumb(id)) } }

    /** 묶음(.enowz · zip)이나 프로젝트 파일(.enow) 가져오기. 다른 스레드에서. 돌려주는 값: 새 번호, 못 찾은 원본 수 */
    fun import(u: Uri, progress: (Long) -> Unit, stop: () -> Boolean): Pair<String, Int> {
        val (fn, _) = Source.nameSize(u); val id = newId(); val tmp = File(root, ".$id"); tmp.mkdirs()
        try {
            val head = ByteArray(4); App.ctx.contentResolver.openInputStream(u)!!.use { it.read(head) }; val zip = head[0] == 'P'.code.toByte() && head[1] == 'K'.code.toByte(); val doc: Doc; val links = HashMap<Int, Ref>()
            if (zip) { val o = App.ctx.contentResolver.openInputStream(u)!!.use { Bundle.read(it, tmp, { free() }, progress, stop) }; doc = o.doc; for ((k, f) in o.media) links[k] = Ref(Source.uriOf(f), f, f.length()) }
            else { val b = App.ctx.contentResolver.openInputStream(u)!!.use { i -> val o = java.io.ByteArrayOutputStream(); val b = ByteArray(65536); while (true) { val n = i.read(b); if (n < 0) break; if (o.size() + n > Bundle.MAX_JSON) throw Say("프로젝트 파일이 너무 큽니다.", "The project file is too big."); o.write(b, 0, n) }; o.toByteArray() }; doc = Doc.parse(b.toString(Charsets.UTF_8)) }
            tmp.mkdirs(); put(File(tmp, "links.json"), linksJson(links)); put(File(tmp, "project.enow"), doc.json()); val name = fn.substringBeforeLast('.').trim().take(60).ifEmpty { freshName() }
            put(File(tmp, "meta.json"), Json.write(JObj().put("name", name).put("time", JNum("${System.currentTimeMillis()}")).put("dur", JNum("${doc.dur}")).put("clips", JNum("${doc.main.clips.size}")))); if (!tmp.renameTo(dir(id))) throw java.io.IOException("rename"); reload(); return id to doc.media.count { it.id !in links }
        } catch (e: Throwable) { tmp.deleteRecursively(); throw e }
    }
    /** PC 로 보낼 묶음을 만든다. full: 원본까지 담기 */
    fun export(id: String, full: Boolean, out: java.io.OutputStream, progress: (Long, Long) -> Unit, stop: () -> Boolean) {
        val d = Doc.parse(file(id).readText()); val l = links(id); val its = if (!full) emptyList() else d.media.mapNotNull { m -> val r = l[m.id] ?: return@mapNotNull null; if (!Source.can(r)) throw Say("'${m.name}' 을 열 수 없어 묶음에 담지 못했습니다. 편집 화면에서 다시 찾아 주세요.", "Can't open '${m.name}', so it couldn't be packed. Find it again in the editor."); Bundle.Item(m.id, m.name, if (r.file != null) r.file.length() else maxOf(0, r.size)) { Source.open(r) } }
        // 사진 등 이 폰에서 더한 것에 지문을 적어 PC 가 내용으로도 찾게 한다
        for (m in d.media) if (m.sig.isEmpty()) l[m.id]?.let { r -> Source.sig(r).let { if (it.isNotEmpty()) m.o.put("sig", it) } }
        // '프로젝트만' 일 때도 앱 안에서 만든 장면은 다른 데 없으므로 담는다
        val extra = if (full) emptyList() else d.media.mapNotNull { m -> val r = l[m.id]; if (r?.file != null && r.file.name.startsWith("still-")) Bundle.Item(m.id, m.name, r.file.length()) { Source.open(r) } else null }
        Bundle.write(out, d.json(), its + extra, progress, stop)
    }
}
