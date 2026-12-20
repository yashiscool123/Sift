package app.pwhs.shared.ml

data class MlDynamicRule(
    val domain: String,
    val category: MlCategory,
    val score: Int,
    val createdAtMs: Long,
    val source: String = SOURCE_CLASSIFIER
) {
    val reason: String get() = category.reason

    fun encode(): String = listOf(
        domain,
        category.code.toString(),
        score.toString(),
        createdAtMs.toString(),
        source
    ).joinToString(SEPARATOR)

    companion object {
        const val SOURCE_CLASSIFIER = "classifier"
        const val SOURCE_FILTERS = "filters"
        private const val SEPARATOR = "|"

        fun decode(raw: String): MlDynamicRule? {
            val parts = raw.split(SEPARATOR)
            if (parts.size < 4) return null
            val domain = MlDomainClassifier.sanitizeDomainInput(parts[0]) ?: return null
            val category = MlCategory.fromCode(parts[1].toIntOrNull() ?: return null) ?: return null
            val score = parts[2].toIntOrNull() ?: return null
            val createdAt = parts[3].toLongOrNull() ?: return null
            val source = parts.getOrNull(4)?.takeIf { it.isNotBlank() } ?: SOURCE_CLASSIFIER
            return MlDynamicRule(domain, category, score, createdAt, source)
        }
    }
}
