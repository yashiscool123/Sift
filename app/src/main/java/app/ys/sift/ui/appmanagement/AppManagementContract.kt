package app.ys.sift.ui.appmanagement

import app.ys.sift.ui.appmanagement.data.AppManagementData
import app.ys.sift.ui.appmanagement.data.AppSortOption
import app.ys.sift.ui.appmanagement.data.AppUsageTimeRange
import app.ys.shared.data.entities.CountryTopDomain

data class AppManagementUiState(
    val apps: List<AppManagementData> = emptyList(),
    val isLoading: Boolean = true,
    val searchQuery: String = "",
    val sortOption: AppSortOption = AppSortOption.NAME,
    val totalAppCount: Int = 0,
    val hasUsageStatsPermission: Boolean = false,
    val usageTimeRange: AppUsageTimeRange = AppUsageTimeRange.TODAY,
    val selectedAppPackage: String? = null,
    val selectedAppDomains: List<CountryTopDomain> = emptyList(),
)

sealed interface AppManagementUiIntent {
    data object RefreshUsageStats : AppManagementUiIntent
    data object RefreshApps : AppManagementUiIntent
    data class SetUsageTimeRange(val range: AppUsageTimeRange) : AppManagementUiIntent
    data class SelectApp(val packageName: String?) : AppManagementUiIntent
    data class ToggleApp(val packageName: String) : AppManagementUiIntent
    data class SetSortOption(val option: AppSortOption) : AppManagementUiIntent
    data class SetSearchQuery(val query: String) : AppManagementUiIntent
}

sealed interface AppManagementUiEffect {
    data object VpnRestartRequested : AppManagementUiEffect
}
