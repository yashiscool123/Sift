package app.ys.shared.data.entities

data class HourlyStat(
    val hour: Long,
    val total: Int,
    val blocked: Int
)