package app.pwhs.blockadstv.utils

import app.pwhs.shared.data.entities.ProxyProfile
import app.pwhs.shared.utils.Base64Compat
import timber.log.Timber

data class SubscriptionImportResult(
    val proxyProfiles: List<ProxyProfile> = emptyList(),
    val failedCount: Int = 0
) {
    val totalParsed: Int get() = proxyProfiles.size
}

object SubscriptionImporter {

    fun parseSubscriptionContent(content: String): SubscriptionImportResult {
        val trimmed = content.trim()
        val decodedContent = tryDecodeBase64(trimmed) ?: trimmed
        val lines = decodedContent.lines().map { it.trim() }.filter { it.isNotEmpty() }

        val profiles = mutableListOf<ProxyProfile>()
        var failed = 0

        for (line in lines) {
            if (line.startsWith("#") || line.startsWith("//")) continue
            val result = ProxyLinkParser.parse(line)
            result.onSuccess { profile ->
                profiles.add(profile)
            }.onFailure {
                failed++
                Timber.w("Failed to parse node link in subscription: $line")
            }
        }

        return SubscriptionImportResult(
            proxyProfiles = profiles,
            failedCount = failed
        )
    }

    private fun tryDecodeBase64(input: String): String? {
        val cleaned = input.replace("\r", "").replace("\n", "").trim()
        return try {
            val str = String(Base64Compat.decode(cleaned), Charsets.UTF_8)
            if (str.any { it in "\u0000\u0001\u0002\u0003" }) null else str.takeIf { it.contains("://") }
        } catch (_: Exception) {
            null
        }
    }
}
