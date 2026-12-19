package app.pwhs.shared.ml

import androidx.datastore.core.DataStore
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.emptyPreferences
import app.pwhs.shared.data.prefs.MlClassifierPreferences
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class MlClassifierSettingsTest {

    private class InMemoryDataStore : DataStore<Preferences> {
        private val state = MutableStateFlow(emptyPreferences())
        override val data: Flow<Preferences> = state

        override suspend fun updateData(transform: suspend (t: Preferences) -> Preferences): Preferences {
            val updated = transform(state.value)
            state.value = updated
            return updated
        }
    }

    private val classifier = MlDomainClassifier()
    private val settings = MlClassifierSettings(
        prefs = MlClassifierPreferences(InMemoryDataStore()),
        classifier = classifier
    )

    @Test
    fun `exception input is validated and duplicates are rejected`() = runTest {
        assertEquals(AddExceptionResult.Invalid, settings.addException("not a domain"))
        assertEquals(AddExceptionResult.Invalid, settings.addException("localhost"))

        assertEquals(
            AddExceptionResult.Added("doubleclick.net"),
            settings.addException("https://DoubleClick.net/path")
        )
        assertEquals(AddExceptionResult.AlreadyExists, settings.addException("doubleclick.net"))

        assertFalse(classifier.shouldBlock("doubleclick.net"))
        assertFalse(classifier.shouldBlock("ads.doubleclick.net"))
    }

    @Test
    fun `adding exception removes existing dynamic rule`() = runTest {
        assertTrue(classifier.shouldBlock("doubleclick.net"))
        assertEquals(1, classifier.dynamicRulesSnapshot().size)

        assertEquals(AddExceptionResult.Added("doubleclick.net"), settings.addException("doubleclick.net"))

        assertTrue(classifier.dynamicRulesSnapshot().isEmpty())
        assertFalse(classifier.shouldBlock("doubleclick.net"))
    }

    @Test
    fun `pauseFor pauses classifier and resume restores blocking`() = runTest {
        settings.pauseFor(15)
        assertFalse(classifier.shouldBlock("doubleclick.net"))
        assertEquals("", classifier.blockReason("doubleclick.net"))

        settings.resume()
        assertTrue(classifier.shouldBlock("doubleclick.net"))
        assertEquals("ml_ads", classifier.blockReason("doubleclick.net"))
    }
}
