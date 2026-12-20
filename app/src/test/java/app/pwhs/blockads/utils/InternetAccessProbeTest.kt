package app.pwhs.blockads.utils

import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class InternetAccessProbeTest {

    @Test
    fun parseStatusCode_accepts204And200() {
        assertEquals(204, InternetAccessProbe.parseStatusCode("HTTP/1.1 204 No Content"))
        assertEquals(200, InternetAccessProbe.parseStatusCode("HTTP/1.0 200 OK"))
    }

    @Test
    fun parseStatusCode_rejectsInvalidLines() {
        assertNull(InternetAccessProbe.parseStatusCode(""))
        assertNull(InternetAccessProbe.parseStatusCode("SSH-2.0-OpenSSH"))
        assertNull(InternetAccessProbe.parseStatusCode("HTTP/1.1 abc"))
    }

    @Test
    fun probe_unprotectedSocketFailure_returnsErrorInsteadOfHanging() = runBlocking {
        val result = InternetAccessProbe.probe(timeoutMs = 1000) { false }
        assertFalse(result.ok)
        assertTrue(result.error.contains("protect", ignoreCase = true))
    }
}
