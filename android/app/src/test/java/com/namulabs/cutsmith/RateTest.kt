package com.namulabs.cutsmith

import org.junit.Assert.assertEquals
import org.junit.Test

class RateTest {
    private fun order(n: Int, fn: Int, fd: Int, b: Int = 3) = (0 until n).chunked(b + 1).flatMap { g -> listOf(g.last()) + g.dropLast(1) }.map { it * 1_000_000L * fd / fn }
    /** 압축된 차례(B 프레임이 뒤섞임)로 읽은 시각에서도 프레임 수가 맞아야 한다 */
    @Test fun rates() {
        for ((fn, fd) in listOf(24000 to 1001, 24 to 1, 25 to 1, 30000 to 1001, 30 to 1, 50 to 1, 60000 to 1001, 60 to 1, 120 to 1)) for (n in listOf(90, 89, 87)) assertEquals(Triple(fn, fd, false), Source.rate(order(200, fn, fd).take(n)))
        assertEquals(Triple(15000, 1000, false), Source.rate(order(90, 15, 1)))
        assertEquals(true, Source.rate((0 until 90L.toInt()).map { it * 33_333L + if (it % 3 == 0) 15_000 else 0 }).third)
    }
}
