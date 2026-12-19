package app.pwhs.shared.ml

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class MlDomainClassifierTest {

    private val classifier = MlDomainClassifier()

    @Test
    fun `ads category blocks and reports reason`() {
        assertBlockedCategory("doubleclick.net", "ml_ads", MlCategory.ADS)
    }

    @Test
    fun `telemetry category blocks and reports reason`() {
        assertBlockedCategory("google-analytics.com", "ml_telemetry", MlCategory.TELEMETRY)
    }

    @Test
    fun `tracking category blocks and reports reason`() {
        assertBlockedCategory("connect.facebook.net", "ml_tracking", MlCategory.TRACKING)
    }

    @Test
    fun `phishing category blocks and reports reason`() {
        assertBlockedCategory("paypal-secure-login.xyz", "ml_phishing", MlCategory.PHISHING)
    }

    @Test
    fun `dga category blocks and reports reason`() {
        assertBlockedCategory("xqzkvbnmrtpl.com", "ml_dga", MlCategory.DGA)
    }

    @Test
    fun `blocked domain creates one dynamic rule and reuses it`() {
        assertTrue(classifier.shouldBlock("doubleclick.net"))

        val rule = classifier.dynamicRulesSnapshot().single()
        assertEquals("doubleclick.net", rule.domain)
        assertEquals(MlCategory.ADS, rule.category)
        assertTrue("expected score at least threshold, was ${rule.score}", rule.score >= 45)
        assertEquals("ml_ads", classifier.blockReason("doubleclick.net"))

        assertTrue(classifier.shouldBlock("doubleclick.net"))
        assertEquals(1, classifier.dynamicRulesSnapshot().size)

        val stats = classifier.statsSnapshot()
        assertEquals(1L, stats.evaluated)
        assertEquals(2L, stats.blocked)
    }

    @Test
    fun `exceptions skip matching domains and subdomains and remove dynamic rules`() {
        assertTrue(classifier.shouldBlock("doubleclick.net"))
        assertEquals(1, classifier.dynamicRulesSnapshot().size)

        classifier.updateConfig(MlClassifierConfig(exceptions = setOf("doubleclick.net")))

        assertFalse(classifier.shouldBlock("doubleclick.net"))
        assertFalse(classifier.shouldBlock("ads.doubleclick.net"))
        assertEquals("", classifier.blockReason("doubleclick.net"))
        assertTrue(classifier.dynamicRulesSnapshot().isEmpty())
        assertEquals(1L, classifier.statsSnapshot().evaluated)

        classifier.updateConfig(MlClassifierConfig())
        assertTrue(classifier.shouldBlock("doubleclick.net"))
        assertEquals("ml_ads", classifier.blockReason("doubleclick.net"))
    }

    @Test
    fun `temporary pause blocks scoring until deadline passes`() {
        val now = System.currentTimeMillis()
        classifier.updateConfig(MlClassifierConfig(pausedUntilMs = now + 60_000L))

        assertFalse(classifier.shouldBlock("doubleclick.net"))
        assertEquals("", classifier.blockReason("doubleclick.net"))
        assertEquals(0L, classifier.statsSnapshot().evaluated)
        assertTrue(classifier.dynamicRulesSnapshot().isEmpty())

        classifier.updateConfig(MlClassifierConfig(pausedUntilMs = now - 1L))
        assertTrue(classifier.shouldBlock("doubleclick.net"))
        assertEquals("ml_ads", classifier.blockReason("doubleclick.net"))
    }

    @Test
    fun `disabled classifier blocks nothing and reports no reason`() {
        assertTrue(classifier.shouldBlock("doubleclick.net"))
        classifier.updateConfig(MlClassifierConfig(enabled = false))

        assertFalse(classifier.shouldBlock("doubleclick.net"))
        assertEquals("", classifier.blockReason("doubleclick.net"))
    }

    @Test
    fun `average classification latency stays inside budget`() {
        repeat(2_000) { index ->
            classifier.shouldBlock("site$index.com")
        }

        val iterations = 5_000
        val start = System.nanoTime()
        repeat(iterations) { index ->
            classifier.shouldBlock("site${2_000 + index}.com")
        }
        val elapsedNanos = System.nanoTime() - start
        val averageMicros = elapsedNanos.toDouble() / iterations / 1_000.0

        assertEquals((2_000 + iterations).toLong(), classifier.statsSnapshot().evaluated)
        // Matches the UI budget: under 0.02 ms (20 us) per domain.
        assertTrue(
            "Average latency was $averageMicros us, budget is 20 us",
            averageMicros < 20.0
        )
    }

    private fun assertBlockedCategory(
        domain: String,
        expectedReason: String,
        expectedCategory: MlCategory
    ) {
        assertTrue("$domain should be blocked", classifier.shouldBlock(domain))
        assertEquals(expectedReason, classifier.blockReason(domain))
        val rule = classifier.dynamicRulesSnapshot().single { it.domain == domain }
        assertEquals(expectedCategory, rule.category)
    }
}
