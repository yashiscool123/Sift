package app.ys.sifttv

import android.net.VpnService
import android.os.Bundle
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.RectangleShape
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.lifecycleScope
import androidx.tv.material3.ExperimentalTvMaterial3Api
import androidx.tv.material3.Surface
import app.ys.sifttv.data.datastore.TvPreferences
import app.ys.sifttv.service.RootProxyService
import app.ys.sifttv.service.ServiceController
import app.ys.sifttv.service.TvVpnService
import app.ys.sifttv.ui.navigation.TvNavigationDrawer
import app.ys.sifttv.ui.navigation.TvScreen
import app.ys.sifttv.ui.screens.apps.WhitelistAppScreen
import app.ys.sifttv.ui.screens.dns.DnsSetupScreen
import app.ys.sifttv.ui.screens.filters.FiltersScreen
import app.ys.sifttv.ui.screens.home.HomeScreen
import app.ys.sifttv.ui.screens.logs.LogsScreen
import app.ys.sifttv.ui.screens.proxy.ProxyScreen
import app.ys.sifttv.ui.screens.rules.DomainRulesScreen
import app.ys.sifttv.ui.screens.settings.SettingsScreen
import app.ys.sifttv.ui.theme.SiftTheme
import app.ys.sifttv.ui.update.TvUpdateDialog
import app.ys.sifttv.ui.update.findActivity
import app.ys.sifttv.update.TvUpdateController
import app.ys.sifttv.update.UpdateChannel
import app.ys.sifttv.update.UpdateState
import app.ys.sifttv.utils.TvLocaleHelper
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch
import org.koin.android.ext.android.inject
import org.koin.compose.koinInject

class MainActivity : AppCompatActivity() {

    private val tvPrefs: TvPreferences by inject()

    private val vpnPermissionLauncher = registerForActivityResult(
        ActivityResultContracts.StartActivityForResult()
    ) { result ->
        if (result.resultCode == RESULT_OK) {
            TvVpnService.start(this)
        }
    }

    @OptIn(ExperimentalTvMaterial3Api::class)
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        lifecycleScope.launch {
            val savedLang = tvPrefs.appLanguage.first()
            TvLocaleHelper.setLocale(this@MainActivity, savedLang)
        }

        setContent {
            val themeMode by tvPrefs.themeMode.collectAsStateWithLifecycle(
                initialValue = TvPreferences.THEME_DARK
            )
            SiftTheme(themeMode = themeMode) {
                Surface(
                    modifier = Modifier.fillMaxSize(),
                    shape = RectangleShape,
                ) {
                    SiftTvApp(
                        onRequestVpnPermission = { requestProtectionToggle() },
                        onStopVpn = { ServiceController.requestStop(this@MainActivity) },
                    )
                }
            }
        }
    }

    private fun requestProtectionToggle() {
        lifecycleScope.launch {
            val mode = tvPrefs.getRoutingModeSnapshot()
            if (mode == TvPreferences.ROUTING_MODE_ROOT) {
                RootProxyService.start(this@MainActivity)
            } else {
                requestVpnPermission()
            }
        }
    }

    private fun requestVpnPermission() {
        val prepareIntent = VpnService.prepare(this)
        if (prepareIntent != null) {
            vpnPermissionLauncher.launch(prepareIntent)
        } else {
            TvVpnService.start(this)
        }
    }
}

@Composable
fun SiftTvApp(
    onRequestVpnPermission: () -> Unit,
    onStopVpn: () -> Unit,
) {
    var selectedScreen by remember { mutableStateOf(TvScreen.Home) }
    val context = androidx.compose.ui.platform.LocalContext.current

    // TV convention: Back returns to the first screen before leaving the app.
    BackHandler(enabled = selectedScreen != TvScreen.Home) {
        selectedScreen = TvScreen.Home
    }
    val tvPrefs: TvPreferences = koinInject()
    val updateController: TvUpdateController = koinInject()
    val updateState by updateController.state.collectAsStateWithLifecycle()
    val updateScope = rememberCoroutineScope()

    LaunchedEffect(Unit) {
        if (updateController.supportsInAppUpdate) {
            val savedChannel = tvPrefs.getUpdateChannelSnapshot()
            val channel = if (savedChannel != null) {
                UpdateChannel.fromId(savedChannel)
            } else {
                UpdateChannel.fromVersionName(BuildConfig.VERSION_NAME)
            }
            updateController.checkForUpdate(channel = channel, manual = false)
            when (val state = updateController.state.value) {
                is UpdateState.Available, is UpdateState.Downloaded ->
                    context.findActivity()?.let { activity ->
                        updateScope.launch { updateController.startUpdate(activity) }
                    }
                is UpdateState.PlayReadyToInstall -> updateController.completeUpdate()
                else -> Unit
            }
        }
    }

    TvNavigationDrawer(
        selectedScreen = selectedScreen,
        onScreenSelected = { selectedScreen = it },
    ) {
        when (selectedScreen) {
            TvScreen.Home -> HomeScreen(
                onRequestVpnPermission = onRequestVpnPermission,
                onStopVpn = onStopVpn,
            )
            TvScreen.Filters -> FiltersScreen()
            TvScreen.Rules -> DomainRulesScreen()
            TvScreen.Apps -> WhitelistAppScreen()
            TvScreen.Logs -> LogsScreen()
            TvScreen.Dns -> DnsSetupScreen()
            TvScreen.Proxy -> ProxyScreen()
            TvScreen.Settings -> SettingsScreen()
        }
    }

    if (updateController.supportsInAppUpdate) {
        TvUpdateDialog(
            state = updateState,
            onStartUpdate = {
                val activity = context.findActivity() ?: return@TvUpdateDialog
                updateScope.launch { updateController.startUpdate(activity) }
            },
            onCompleteUpdate = { updateController.completeUpdate() },
            onDismiss = { skip ->
                updateScope.launch { updateController.dismissUpdate(skip) }
            },
        )
    }
}
