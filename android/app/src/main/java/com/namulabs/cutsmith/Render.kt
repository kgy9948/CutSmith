// 프로젝트 → Media3 Composition. 미리보기와 내보내기가 같은 것을 쓴다: 영상 한 줄(소리 없음) + 섞은 소리 하나 + 글자
@file:androidx.annotation.OptIn(androidx.media3.common.util.UnstableApi::class, androidx.media3.common.util.ExperimentalApi::class)
package com.namulabs.cutsmith

import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Matrix
import android.graphics.Paint
import android.graphics.RectF
import android.graphics.Typeface
import android.text.Layout
import android.text.StaticLayout
import android.text.TextPaint
import androidx.media3.common.C
import androidx.media3.common.Effect
import androidx.media3.common.MediaItem
import androidx.media3.common.MimeTypes
import androidx.media3.common.SpeedParameters
import androidx.media3.common.audio.SpeedProvider
import androidx.media3.effect.BitmapOverlay
import androidx.media3.effect.MatrixTransformation
import androidx.media3.effect.OverlayEffect
import androidx.media3.effect.Presentation
import androidx.media3.transformer.Composition
import androidx.media3.transformer.EditedMediaItem
import androidx.media3.transformer.EditedMediaItemSequence
import androidx.media3.transformer.Effects
import com.namulabs.cutsmith.core.*

object Render {
    /** 화면을 만들 만큼만 줄인 크기 (짝수) */
    fun size(d: Doc, side: Int): Pair<Int, Int> { val k = side / minOf(d.w, d.h).toDouble(); fun e(v: Int): Int { return maxOf(2, Math.round(v * k / 2).toInt() * 2) }; return e(d.w) to e(d.h) }

    fun mix(d: Doc, refs: (Media) -> Ref?, strict: Boolean): MixPlan {
        val solo = d.tracks.any { it.solo }; val end = d.main.end; val ps = ArrayList<Piece>()
        for (t in d.tracks) { if (t.mute || solo && !t.solo) continue; val tv = Par(t.o["vol"], 1.0)
            for (c in t.clips) { if (c.mute || c.rev || !(c.type == "audio" || c.type == "video" && (t === d.main || c.visual))) continue; if (c.type == "video" && t !== d.main && t.hide) continue; val m = d.mediaOf(c) ?: continue; if (m.audio == 0 && c.type != "audio") continue; val r = refs(m) ?: continue; if (c.start >= end) continue
                val at = sampleAt(c.start); val n = sampleAt(minOf(c.end, end)) - at; if (n <= 0) continue; val cv = c.par("vol", 1.0); val move = cv.animated || tv.animated; val g0 = (cv.at(0) * tv.at(0)).toFloat(); if (!move && g0 == 0f) continue
                ps.add(Piece(r, m.name, c.o.int("as", -1), c.inn / 705.6, c.speed, c.pitch, at, n, sampleAt(c.o.long("aIn")), sampleAt(c.o.long("aOut")), if (!move) { _ -> g0 } else { i -> val x = i * 14700; (cv.at(x) * tv.at(c.start + x)).toFloat() })) } }
        return MixPlan(ps, sampleAt(end), d.masterVol.toFloat(), d.limiter, strict)
    }
    private class Flat(val v: Float) : SpeedProvider { override fun getSpeed(timeUs: Long) = v; override fun getNextSpeedChangeTimeUs(timeUs: Long) = C.TIME_UNSET }

    /** out: 만들 화면 크기. 없는 원본 자리는 회색 */
    fun composition(d: Doc, refs: (Media) -> Ref?, w: Int, h: Int, strict: Boolean): Pair<Composition, MixPlan> {
        val items = ArrayList<EditedMediaItem>(); var at = 0L; val fps = Math.ceil(d.fn / d.fd.toDouble() - .01).toInt().coerceIn(1, 240); var hdr = false
        for (c in d.main.clips) {
            val m = d.mediaOf(c); val r = m?.let(refs); val end = ticksToUs(c.end); val len = end - at; if (len <= 0) continue; val fx = ArrayList<Effect>(); val fit = c.o.int("fit")
            fx.add(Presentation.createForWidthAndHeight(w, h, if (fit == 1) Presentation.LAYOUT_SCALE_TO_FIT_WITH_CROP else if (fit == 2) Presentation.LAYOUT_STRETCH_TO_FIT else Presentation.LAYOUT_SCALE_TO_FIT)); place(c, w, h)?.let { fx.add(it) }
            fun still(f: java.io.File, type: String): EditedMediaItem { val ms = maxOf(1, Math.round(len / 1000.0)); at += ms * 1000; return EditedMediaItem.Builder(MediaItem.Builder().setUri(Source.uriOf(f)).setMimeType(type).setImageDurationMs(ms).build()).setFrameRate(fps).setEffects(Effects(listOf(), fx)).build() }
            if (c.type == "video" && m != null && r != null) {
                val a = ticksToUs(c.inn); val b = a + Math.round(len * c.speed); hdr = hdr || m.hdr
                val e = EditedMediaItem.Builder(MediaItem.Builder().setUri(r.uri).setClippingConfiguration(MediaItem.ClippingConfiguration.Builder().setStartPositionUs(a).setEndPositionUs(b).build()).build()).setDurationUs(maxOf(ticksToUs(m.dur), b)).setRemoveAudio(true).setFrameRate(fps).setEffects(Effects(listOf(), fx))
                if (c.speed != 1.0) e.setSpeed(SpeedParameters(Flat(c.speed.toFloat()), false)); items.add(e.build()); at += if (c.speed != 1.0) Math.round((b - a) / c.speed.toFloat().toDouble()) else b - a
            } else if (c.type == "image" && m != null && r != null) items.add(runCatching { still(Source.photoFile(r, "p"), MimeTypes.IMAGE_JPEG) }.getOrElse { if (strict) throw it; still(Source.colorFile(0x2A2C33), MimeTypes.IMAGE_PNG) })
            else items.add(still(Source.colorFile(if (c.type == "color") c.o.long("color", 0xFF000000).toInt() else if (m != null && r == null) 0x2A2C33 else 0), MimeTypes.IMAGE_PNG))
        }
        val mix = mix(d, refs, strict); val snd = EditedMediaItem.Builder(MediaItem.Builder().setUri(MixSource.put(mix)).setMimeType(MimeTypes.AUDIO_WAV).build()).setDurationUs(maxOf(1, mix.total * 1_000_000 / RATE)).setRemoveVideo(true).build()
        val seq = EditedMediaItemSequence.withVideoFrom(items); val titles = d.tracks.filter { it.video && !it.hide }.flatMap { it.clips }.filter { it.type == "title" && it.text != null }; val b = Composition.Builder(seq, EditedMediaItemSequence.withAudioFrom(listOf(snd)))
        if (titles.isNotEmpty()) b.setEffects(Effects(listOf(), listOf(OverlayEffect(listOf(TitleLayer(titles, w, h)))))); if (hdr) b.setHdrMode(Composition.HDR_MODE_TONE_MAP_HDR_TO_SDR_USING_OPEN_GL)
        return b.build() to mix
    }
    /** 위치 · 크기 · 돌리기 · 뒤집기 (움직이는 값은 처음 값으로). x, y 는 화면 크기에 대한 비율이고 y 는 아래가 + */
    private fun place(c: Clip, w: Int, h: Int): MatrixTransformation? {
        val x = c.par("x", 0.0).at(0); val y = c.par("y", 0.0).at(0); val s = c.par("scale", 1.0).at(0); val r = c.par("rot", 0.0).at(0); val fh = c.o.bool("flipH"); val fv = c.o.bool("flipV"); if (x == 0.0 && y == 0.0 && s == 1.0 && r == 0.0 && !fh && !fv) return null
        val m = Matrix().apply { postScale((s * if (fh) -1 else 1).toFloat() * w / h, (s * if (fv) -1 else 1).toFloat()); postRotate(-r.toFloat()); postScale(h / w.toFloat(), 1f); postTranslate((x * 2).toFloat(), (-y * 2).toFloat()) }; return MatrixTransformation { m }
    }
}

/** 글자: 지금 보일 것만 화면 크기의 투명한 그림 한 장에 그려 얹는다. 바뀔 때만 다시 그린다 */
private class TitleLayer(private val ts: List<Clip>, private val w: Int, private val h: Int) : BitmapOverlay() {
    private val none = Bitmap.createBitmap(1, 1, Bitmap.Config.ARGB_8888); private var key = ""; private var bmp = none
    override fun getBitmap(presentationTimeUs: Long): Bitmap {
        val t = usToTicks(presentationTimeUs + 500); val on = ts.filter { it.start <= t && t < it.end }; val k = on.joinToString(",") { it.id.toString() }; if (k == key) return bmp; key = k
        bmp = if (on.isEmpty()) none else Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888).also { val c = Canvas(it); for (x in on) Titles.draw(c, x, w.toFloat(), h.toFloat()) }; return bmp
    }
}

object Titles {
    private fun face(name: String, bold: Boolean, italic: Boolean): Typeface { val s = (if (bold) Typeface.BOLD else 0) or (if (italic) Typeface.ITALIC else 0); return if (name.isEmpty() || name == "맑은 고딕" || name == "Malgun Gothic") Typeface.create(Typeface.DEFAULT, s) else if (name.contains("바탕") || name.contains("명조") || name.contains("Serif", true) && !name.contains("Sans", true) || name.contains("Batang")) Typeface.create(Typeface.SERIF, s) else Typeface.create(name, s) }
    private fun paint(o: JObj, px: Float) = TextPaint(Paint.ANTI_ALIAS_FLAG).apply { textSize = px; typeface = face(o.str("font"), o.bool("bold"), o.bool("italic")); letterSpacing = (o.num("spacing") / 100).toFloat(); strokeJoin = Paint.Join.ROUND; strokeCap = Paint.Cap.ROUND }
    private class Lay(val lines: List<Pair<String, Float>>, val tw: Float, val th: Float, val lh: Float, val base: Float, val pad: Float, val p: TextPaint)
    private fun lay(o: JObj, w: Float, h: Float): Lay {
        val px = maxOf(4f, (o.num("size", 6.0) / 100 * h).toFloat().coerceAtMost(h)); val p = paint(o, px); val mw = maxOf(px, (w * o.num("maxW", 90.0) / 100).toFloat()); val s = o.str("text").take(2000).ifEmpty { " " }
        val l = StaticLayout.Builder.obtain(s, 0, s.length, p, Math.ceil(mw.toDouble()).toInt()).setBreakStrategy(Layout.BREAK_STRATEGY_SIMPLE).setIncludePad(false).build(); val ls = (0 until minOf(40, l.lineCount)).map { i -> s.substring(l.getLineStart(i), l.getLineEnd(i)).trimEnd('\n', ' ').let { it to p.measureText(it) } }
        val k = (o.num("lineH", 1.2).let { if (it > 0) it / 1.2 else 1.0 }).toFloat(); val lh = 1.33008f * px * k; return Lay(ls, maxOf(1f, ls.maxOf { it.second }), ls.size * lh, lh, 1.08789f * px * k, Math.ceil(maxOf(maxOf(edge(o, "outline", "outlineW", h) * 1.5f, edge(o, "box", "boxPad", h)), 2f) + edge(o, "shadow", "shadowD", h) + px * .12).toFloat(), p)
    }
    private fun col(o: JObj, k: String, d: Long) = o.long(k, d).toInt(); private fun edge(o: JObj, c: String, k: String, h: Float): Float = if (Color.alpha(col(o, c, if (c == "outline") 0xFF000000 else 0)) != 0) (o.num(k, if (k == "outlineW") .4 else if (k == "boxPad") 1.0 else 0.0) / 100 * h).toFloat() else 0f
    /** 글자가 차지하는 네모 (화면 픽셀) */
    fun box(c: Clip, w: Float, h: Float): RectF { val o = c.text ?: return RectF(); val l = lay(o, w, h); val s = c.par("scale", 1.0).at(0).toFloat(); val bw = (l.tw + l.pad * 2) * s; val bh = (l.th + l.pad * 2) * s; val cx = w * (.5f + c.par("x", 0.0).at(0).toFloat()); var cy = h * (.5f + c.par("y", 0.0).at(0).toFloat()); when (o.int("valign", 1)) { 0 -> cy += bh / 2; 2 -> cy -= bh / 2 }; return RectF(cx - bw / 2, cy - bh / 2, cx + bw / 2, cy + bh / 2) }
    fun draw(cv: Canvas, c: Clip, w: Float, h: Float) {
        val o = c.text ?: return; val l = lay(o, w, h); val r = box(c, w, h); val s = c.par("scale", 1.0).at(0).toFloat(); val ow = edge(o, "outline", "outlineW", h); val sd = edge(o, "shadow", "shadowD", h); val bp = edge(o, "box", "boxPad", h); val al = o.int("align", 1); val p = l.p
        cv.save(); cv.rotate(c.par("rot", 0.0).at(0).toFloat(), r.centerX(), r.centerY()); cv.translate(r.left, r.top); cv.scale(s, s); cv.translate(l.pad, l.pad)
        if (bp > 0 || Color.alpha(col(o, "box", 0)) != 0) { p.style = Paint.Style.FILL; p.color = col(o, "box", 0); cv.drawRoundRect(-bp, -bp, l.tw + bp, l.th + bp, bp * .5f, bp * .5f, p) }
        fun all(d: Float) { for ((i, x) in l.lines.withIndex()) cv.drawText(x.first, (if (al == 0) 0f else if (al == 2) l.tw - x.second else (l.tw - x.second) / 2) + d, i * l.lh + l.base + d, p) }
        if (sd > 0) { p.color = col(o, "shadow", 0); p.style = if (ow > 0) Paint.Style.FILL_AND_STROKE else Paint.Style.FILL; p.strokeWidth = ow * 2; all(sd) }; if (ow > 0) { p.color = col(o, "outline", 0xFF000000); p.style = Paint.Style.FILL_AND_STROKE; p.strokeWidth = ow * 2; all(0f) }
        p.style = Paint.Style.FILL; p.color = col(o, "color", 0xFFFFFFFF); all(0f); cv.restore()
    }
}
