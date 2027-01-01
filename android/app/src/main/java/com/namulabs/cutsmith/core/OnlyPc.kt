// 이 앱이 고치거나 그리지 못하는 부분 찾기. 지우지 않고 그대로 저장하며, 화면에는 '이 부분은 PC 에서 편집' 으로 보여 준다.
package com.namulabs.cutsmith.core

/** drawn = 화면 · 내보내기에는 나오지만 고치는 것은 PC 에서 */
class PcPart(val ko: String, val en: String, val drawn: Boolean, val clip: Long? = null, val at: Long? = null)

object OnlyPc {
    private fun changed(o: JObj, k: String, d: Double) = o[k].let { it is JArr || it is JNum && it.d != d }
    private val KNOWN_TEXT = setOf("text", "font", "size", "outlineW", "shadowD", "spacing", "lineH", "boxPad", "maxW", "color", "outline", "box", "shadow", "bold", "italic", "align", "valign")
    private val KNOWN_CLIP = setOf("id", "type", "start", "dur", "in", "name", "media", "tint", "note", "grp", "fm", "takes", "speed", "rev", "mute", "pitch", "as", "opacity", "x", "y", "scale", "sx", "sy", "rot", "vol", "pan", "crop", "fit", "blend", "matte", "flipH", "flipV", "aIn", "aOut", "vIn", "vOut", "mi", "mo", "tin", "tout", "fx", "afxl", "color", "text", "mask", "seq", "angle", "aangle", "baked")

    fun of(d: Doc): List<PcPart> {
        val r = ArrayList<PcPart>(); fun add(ko: String, en: String, drawn: Boolean = false, c: Clip? = null) { r.add(PcPart(ko, en, drawn, c?.id, c?.start)) }
        if (d.seqCount > 1) add("다른 타임라인 ${d.seqCount - 1}개", "${d.seqCount - 1} other timeline(s)")
        if (d.root.long("bg", 0xFF000000) and 0xFFFFFF != 0L) add("바탕 색", "Background colour")
        for (t in d.tracks) {
            val line = t === d.main || t === d.sub || t === d.music
            if (t.clips.isNotEmpty() && !line && !t.hide) { val titles = t.video && t.clips.all { it.type == "title" }; if (!t.video) add("둘째 소리 줄 (${t.clips.size}개)", "Another sound line (${t.clips.size})", true) else if (titles) add("다른 글자 줄 (${t.clips.size}개)", "Another text line (${t.clips.size})", true) else add("위에 겹친 화면 (${t.clips.size}개)", "Picture layers on top (${t.clips.size})") }
            if (t.o.obj("dsp")?.bool("on") == true) add("줄 전체의 소리 다듬기", "Sound shaping of a whole line"); if (changed(t.o, "pan", 0.0)) add("소리 좌우 위치", "Left-right balance")
            for (c in t.clips) if (line || c.type == "title" || !t.video) for ((ko, en) in clip(c)) add(ko, en, false, c)
        }
        return r
    }
    /** 클립 하나에서 이 앱이 그리지 못하는 것들 */
    fun clip(c: Clip): List<Pair<String, String>> { val o = c.o; val r = ArrayList<Pair<String, String>>(); fun add(ko: String, en: String) { r.add(ko to en) }
        when (c.type) { "video", "image", "title", "audio", "color" -> {}; "seq" -> add("묶음 · 멀티캠", "Nested clip or multicam"); "adjust" -> add("조정 레이어", "Adjustment layer"); else -> add("모르는 종류의 클립", "Unknown kind of clip") }
        if (c.rev) add("거꾸로 재생", "Reverse"); if (c.visual) { if (o["tin"] != null || o["tout"] != null) add("화면 전환", "Transition"); if (o["mi"] != null || o["mo"] != null) add("나타나고 사라지는 움직임", "In and out motion"); if (o.long("vIn") > 0 || o.long("vOut") > 0) add("서서히 밝게 · 어둡게", "Fade in or out")
            if (o.arr("fx")?.objs?.any { it.bool("on", true) } == true) add("색 · 효과", "Colour and effects"); if ((o.obj("mask")?.int("type") ?: 0) > 0) add("마스크", "Mask"); if (o.int("blend") > 0 || o.int("matte") > 0) add("섞기", "Blending"); if (o["crop"] != null) add("가장자리 자르기", "Crop")
            if (changed(o, "sx", 1.0) || changed(o, "sy", 1.0)) add("가로 · 세로 따로 늘리기", "Separate width and height"); if (o.int("fit") > 2) add("원래 크기로 놓기", "Original size"); if (changed(o, "opacity", 1.0)) add("투명도", "Opacity")
            if (listOf("x", "y", "scale", "rot").any { Par(o[it], 0.0).animated }) add("움직이는 위치 · 크기 (멈춘 채로 보임)", "Moving position or size (shown still)") }
        if (c.type == "title" && c.text?.m?.keys?.any { it !in KNOWN_TEXT } == true) add("글자 꾸밈 · 움직임", "Text styling and motion")
        if (o.arr("afxl")?.objs?.any { it.bool("on", true) } == true) add("소리 효과", "Sound effects"); if (changed(o, "pan", 0.0)) add("소리 좌우 위치", "Left-right balance")
        if (o.m.keys.any { it !in KNOWN_CLIP }) add("이 앱이 모르는 항목", "Items this app doesn't know"); return r
    }
}
