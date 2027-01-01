// PC 와 주고받는 묶음 (.enowz): zip 안에 project.enow · bundle.json(미디어 번호 → 파일) · media/ …  설명: docs/PROJECT-FORMAT.md
// 남이 만든 파일로 다룬다: zip 안의 이름은 경로로 쓰지 않고, 개수 · 크기 · 남은 공간을 지킨다.
package com.namulabs.cutsmith.core

import java.io.File
import java.io.IOException
import java.io.InputStream
import java.io.OutputStream
import java.util.zip.Deflater
import java.util.zip.ZipEntry
import java.util.zip.ZipException
import java.util.zip.ZipInputStream
import java.util.zip.ZipOutputStream

object Bundle {
    const val MAX_ENTRIES = 3000; const val MAX_JSON = 16L shl 20; const val MAX_ZIP = 0xFFFF_0000L
    class Item(val id: Int, val name: String, val size: Long, val open: () -> InputStream)
    class Opened(val doc: Doc, val media: Map<Int, File>, val missing: List<Media>)

    /** 파일 이름으로 쓸 수 있게: 경로 · 제어 문자 · Windows 가 못 쓰는 글자를 뺀다 */
    fun safe(name: String): String { var s = name.substringAfterLast('/').substringAfterLast('\\').map { if (it < ' ' || it in "<>:\"|?*" || it == '\u007F') '_' else it }.joinToString("").trim(' ', '.'); if (s.length > 100) { val e = s.substringAfterLast('.', ""); s = s.take(90) + if (e.length in 1..6) ".$e" else "" }; if (s.isEmpty() || Regex("(?i)(con|prn|aux|nul|com\\d|lpt\\d)(\\..*)?").matches(s)) s = "_$s"; return s }

    /** json: 이미 path 를 정한 프로젝트. 돌려주는 값 없음, 취소는 stop 이 참을 돌려줄 때 */
    fun write(out: OutputStream, json: String, items: List<Item>, progress: (Long, Long) -> Unit = { _, _ -> }, stop: () -> Boolean = { false }) {
        val total = items.sumOf { it.size }; if (total > MAX_ZIP) throw Say("원본이 모두 4GB 가 넘어 한 파일에 담을 수 없습니다. '프로젝트만' 으로 보내 주세요.", "The originals are over 4 GB in total, too big for one file. Send 'project only' instead.")
        val used = HashSet<String>(); val map = JObj(); val names = items.map { i -> var n = safe(i.name); var k = 2; while (!used.add(n.lowercase())) n = safe(i.name).let { s -> val e = s.lastIndexOf('.'); if (e > 0) s.substring(0, e) + "-${k++}" + s.substring(e) else s + "-${k++}" }; map.put(i.id.toString(), "media/$n"); n }
        ZipOutputStream(out.buffered(1 shl 16)).use { z -> z.setLevel(Deflater.BEST_SPEED)
            fun text(n: String, s: String) { z.putNextEntry(ZipEntry(n)); z.write(s.toByteArray()); z.closeEntry() }
            text("project.enow", json); text("bundle.json", Json.write(JObj().put("cutsmith-bundle", JNum("1")).put("media", map)))
            z.setLevel(Deflater.NO_COMPRESSION); val b = ByteArray(1 shl 17); var done = 0L
            for ((i, n) in items.zip(names)) { z.putNextEntry(ZipEntry("media/$n")); i.open().use { s -> while (true) { if (stop()) throw InterruptedException(); val k = s.read(b); if (k < 0) break; z.write(b, 0, k); done += k; progress(done, total) } }; z.closeEntry() } }
    }

    private val BAD = { Say("묶음 파일이 깨져 있어 열 수 없습니다.", "This bundle is damaged and can't be opened.") }
    /** dir(빈 폴더) 안의 media/ 에 풀고 프로젝트를 읽는다. 실패하면 푼 것을 지우고 예외. free: 지금 쓸 수 있는 바이트 */
    fun read(input: InputStream, dir: File, free: () -> Long, progress: (Long) -> Unit = {}, stop: () -> Boolean = { false }): Opened {
        val md = File(dir, "media"); try {
            var json: String? = null; var map: JObj? = null; val files = LinkedHashMap<String, File>(); var n = 0; var total = 0L; md.mkdirs()
            try { ZipInputStream(input.buffered(1 shl 16)).use { z -> while (true) {
                val e = z.nextEntry ?: break; if (++n > MAX_ENTRIES) throw Say("묶음 안의 파일이 너무 많습니다.", "There are too many files in this bundle."); val name = e.name.replace('\\', '/').removePrefix("./"); if (e.isDirectory || name.endsWith("/")) continue
                val base = name.substringAfterLast('/'); val depth = name.count { it == '/' }
                if (base.startsWith("._") || name.startsWith("__MACOSX/")) continue
                if (base.endsWith(".enow", true) && depth <= 1) { if (json == null || base.equals("project.enow", true)) json = text(z); continue }
                if (base == "bundle.json" && depth <= 1) { map = runCatching { Json.parse(text(z)) as? JObj }.getOrNull(); continue }
                if (!isMedia(base)) continue
                val f = File(md, "%03d-%s".format(files.size + 1, safe(base))); if (f.canonicalFile.parentFile != md.canonicalFile) continue
                var left = free() - RESERVE; f.outputStream().use { o -> val b = ByteArray(1 shl 17); while (true) { if (stop()) throw InterruptedException(); val k = z.read(b); if (k < 0) break; left -= k; if (left < 0) throw Say("저장 공간이 모자라 묶음을 풀 수 없습니다. 공간을 비운 뒤 다시 열어 주세요.", "Not enough storage to unpack this bundle. Free up some space and try again."); o.write(b, 0, k); total += k; progress(total) } }
                files[name] = f
            } } } catch (e: ZipException) { throw BAD() } catch (e: IllegalArgumentException) { throw BAD() } catch (e: java.io.EOFException) { throw BAD() }
            val doc = Doc.parse(json ?: throw Say("이 파일 안에 CutSmith 프로젝트가 없습니다.", "There's no CutSmith project in this file."))
            val got = HashMap<Int, File>(); val mm = map?.obj("media")
            for (m in doc.media) { val want = mm?.str(m.id.toString())?.replace('\\', '/')?.ifEmpty { null }; val f = if (want != null) files[want] ?: files.entries.firstOrNull { it.key.endsWith("/$want") }?.value else files.entries.filter { it.key.substringAfterLast('/').equals(m.name, true) }.let { l -> l.singleOrNull()?.value ?: l.firstOrNull { m.sigSize < 0 || it.value.length() == m.sigSize }?.value }; if (f != null) got[m.id] = f }
            files.values.filter { it !in got.values }.forEach { it.delete() }
            return Opened(doc, got, doc.media.filter { it.id !in got })
        } catch (e: Throwable) { dir.deleteRecursively(); throw e }
    }
    private fun text(z: InputStream): String { val o = java.io.ByteArrayOutputStream(); val b = ByteArray(1 shl 16); while (true) { val k = z.read(b); if (k < 0) break; if (o.size() + k > MAX_JSON) throw Say("프로젝트 파일이 너무 큽니다.", "The project file is too big."); o.write(b, 0, k) }; return o.toByteArray().toString(Charsets.UTF_8) }
    private val EXT = "mp4 mov m4v mkv webm avi ts m2ts mts mpg mpeg vob wmv flv 3gp ogv mxf y4m gif mp3 m4a aac wav flac ogg opus wma aiff aif ac3 mka png jpg jpeg bmp webp tif tiff avif heic heif".split(' ').toSet()
    fun isMedia(n: String) = n.substringAfterLast('.', "").lowercase() in EXT
    const val RESERVE = 200L shl 20
}
