package com.namulabs.cutsmith

import com.namulabs.cutsmith.core.UpdateCore
import org.json.JSONArray
import org.junit.Assert.*
import org.junit.Test

class UpdateTest {
    private fun rel(tag: String, pre: Boolean, vararg files: String) = """{"tag_name":"$tag","prerelease":$pre,"body":"한국어\n---\nEnglish","assets":[${files.joinToString(",") { """{"name":"$it","size":5,"digest":"sha256:AB","browser_download_url":"https://github.com/kgy9948/CutSmith/releases/download/$tag/$it"}""" }}]}"""
    /** 폰 판의 번호는 PC 릴리스의 태그가 아니라 파일 이름에 있다 */
    @Test fun phoneVersionFromFileName() {
        val l = JSONArray("[" + listOf(rel("v1.17.0", false, "CutSmith-1.17.0-Setup.exe"), rel("v1.16.1", false, "CutSmith-1.16.1-Setup.exe", "CutSmith-0.1.1.apk", "CutSmith-1.16.1-linux-x64.AppImage"), rel("v1.16.0", false, "CutSmith-0.1.0.apk"), rel("v1.18.0", true, "CutSmith-0.2.0.apk")).joinToString(",") + "]")
        val r = UpdateCore.best(l, false)!!; assertEquals("0.1.1", r.version); assertEquals("ab", r.sha256); assertTrue(r.url.endsWith("/v1.16.1/CutSmith-0.1.1.apk")); assertEquals("0.2.0", UpdateCore.best(l, true)!!.version)
        assertTrue(UpdateCore.newer("0.1.10", "0.1.9")); assertFalse(UpdateCore.newer("0.1.0", "0.1.0")); assertNull(UpdateCore.best(JSONArray("[${rel("v9", false, "Other-9.9.9.apk")}]"), true)); assertEquals("English", UpdateCore.notes(r.notes, false))
    }
}
