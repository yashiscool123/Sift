package app.pwhs.shared.ml

data class MlDynamicRule(
    val domain: String,
    val category: MlCategory,
    val score: Int,
    val createdAtMs: Long
) {
    val reason: String get() = category.reason
}
