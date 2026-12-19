package app.pwhs.shared.ml

enum class MlCategory(val key: String, val code: Int) {
    ADS("ads", 1),
    TELEMETRY("telemetry", 2),
    TRACKING("tracking", 3),
    PHISHING("phishing", 4),
    DGA("dga", 5);

    val reason: String get() = "ml_$key"

    companion object {
        fun fromCode(code: Int): MlCategory? = when (code) {
            1 -> ADS
            2 -> TELEMETRY
            3 -> TRACKING
            4 -> PHISHING
            5 -> DGA
            else -> null
        }
    }
}
