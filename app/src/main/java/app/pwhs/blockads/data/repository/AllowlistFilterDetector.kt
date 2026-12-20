package app.pwhs.blockads.data.repository

/** Detects filter subscriptions that only carry allowlist / exception rules. */
object AllowlistFilterDetector {
    private val keywords = listOf(
        "allowlist",
        "allow list",
        "allow-list",
        "whitelist",
        "white list",
        "white-list",
        "exception list",
        "exceptions",
        "unblock"
    )

    fun isAllowlist(name: String, url: String = "", description: String = ""): Boolean {
        val text = "$name $description".lowercase()
        if (keywords.any { text.contains(it) }) return true
        val lowerUrl = url.lowercase()
        return lowerUrl.contains("allowlist") ||
            lowerUrl.contains("whitelist") ||
            lowerUrl.contains("allow-list") ||
            lowerUrl.contains("white-list")
    }
}
