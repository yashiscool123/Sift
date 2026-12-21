package app.ys.sift.ui.logs.data

import kotlinx.serialization.Serializable

@Serializable
enum class LogFilterStatus {
    ALL,
    BLOCKED,
    ALLOWED
}
