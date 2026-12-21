package app.ys.sift.ui.onboarding

import app.ys.sift.data.entities.DnsProvider

data class OnboardingUiState(
    val selectedDnsProvider: DnsProvider,
)

sealed interface OnboardingUiIntent {
    data class SelectDnsProvider(val provider: DnsProvider) : OnboardingUiIntent
    data class SetCrashReportingEnabled(val enabled: Boolean) : OnboardingUiIntent
    data object Complete : OnboardingUiIntent
}

sealed interface OnboardingUiEffect {
    data object Completed : OnboardingUiEffect
}
