package app.ys.sift.ui

import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.navigation3.runtime.entryProvider
import androidx.navigation3.runtime.rememberNavBackStack
import androidx.navigation3.ui.NavDisplay
import app.ys.sift.ui.data.HomeAppKey
import app.ys.sift.ui.data.OnboardingKey
import app.ys.sift.ui.data.SplashKey
import app.ys.sift.ui.dialog.VPNConflictDialog
import app.ys.sift.ui.firewall.prompt.FirewallPromptHost
import app.ys.sift.ui.onboarding.OnboardingScreen
import app.ys.sift.ui.splash.SplashScreen


@Composable
fun SiftApp(
    modifier: Modifier = Modifier,
    onRequestVpnPermission: () -> Unit,
    showVpnConflictDialog: Boolean = false,
    onDismissVpnConflictDialog: () -> Unit = {},
    onShowVpnConflictDialog: () -> Unit = {},
) {

    if (showVpnConflictDialog) {
        VPNConflictDialog(
            onDismissVpnConflictDialog = onDismissVpnConflictDialog,
        )
    }

    val backStack = rememberNavBackStack(SplashKey)
    NavDisplay(
        backStack = backStack,
        onBack = { if (backStack.size > 1) backStack.removeLastOrNull() },
        modifier = modifier,
        entryProvider = entryProvider {
            entry<SplashKey> {
                SplashScreen(
                    onNavigateToHome = {
                        backStack.add(HomeAppKey)
                        backStack.remove(SplashKey)
                    },
                    onNavigateToOnboarding = {
                        backStack.add(OnboardingKey)
                        backStack.remove(SplashKey)
                    }
                )
            }
            entry<OnboardingKey> {
                OnboardingScreen(
                    onNavigateToHome = {
                        backStack.add(HomeAppKey)
                        backStack.remove(OnboardingKey)
                    }
                )
            }
            entry<HomeAppKey> {
                FirewallPromptHost()
                HomeApp(
                    onRequestVpnPermission = onRequestVpnPermission,
                    onShowVpnConflictDialog = onShowVpnConflictDialog
                )
            }

        }
    )
}
