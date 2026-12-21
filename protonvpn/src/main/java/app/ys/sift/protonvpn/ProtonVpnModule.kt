package app.ys.sift.protonvpn

import app.ys.sift.protonvpn.data.ProtonSessionStore
import app.ys.sift.protonvpn.data.ProtonVpnApiClient
import app.ys.sift.protonvpn.ui.ProtonVpnViewModel
import org.koin.android.ext.koin.androidContext
import org.koin.core.module.dsl.viewModel
import org.koin.dsl.module

/**
 * Self-contained Koin module for the optional `:protonvpn` feature.
 * Remove this module + the Gradle dependency to drop Proton VPN support completely.
 */
val protonVpnModule = module {
    single { ProtonSessionStore(androidContext()) }
    single { ProtonVpnApiClient(httpClient = get()) }
    viewModel { ProtonVpnViewModel(apiClient = get(), sessionStore = get()) }
}
