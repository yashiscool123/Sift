package app.pwhs.blockads.data.datastore.prefs

import androidx.datastore.core.DataStore
import androidx.datastore.preferences.core.MutablePreferences
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.booleanPreferencesKey
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.intPreferencesKey
import androidx.datastore.preferences.core.longPreferencesKey
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.core.stringSetPreferencesKey
import app.pwhs.blockads.data.logging.DnsLogRetention
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.runBlocking

class VpnSecurityPreferences(private val dataStore: DataStore<Preferences>) {

    companion object {
        val KEY_VPN_ENABLED = booleanPreferencesKey("vpn_enabled")
        val KEY_AUTO_RECONNECT = booleanPreferencesKey("auto_reconnect")
        val KEY_ONBOARDING_COMPLETED = booleanPreferencesKey("onboarding_completed")
        val KEY_WHITELISTED_APPS = stringSetPreferencesKey("whitelisted_apps")
        val KEY_DAILY_SUMMARY_ENABLED = booleanPreferencesKey("daily_summary_enabled")
        val KEY_MILESTONE_NOTIFICATIONS_ENABLED =
            booleanPreferencesKey("milestone_notifications_enabled")
        val KEY_HOME_TIPS_ENABLED = booleanPreferencesKey("home_tips_enabled")
        val KEY_LAST_MILESTONE_BLOCKED = longPreferencesKey("last_milestone_blocked")
        val KEY_LAST_SEEN_MILESTONE_DIALOG = longPreferencesKey("last_seen_milestone_dialog")
        val KEY_ACTIVE_PROFILE_ID = longPreferencesKey("active_profile_id")
        val KEY_RECORD_DNS_LOGS = booleanPreferencesKey("record_dns_logs")
        val KEY_LOG_RETENTION_DAYS = intPreferencesKey("log_retention_days")
        val KEY_FIREWALL_ENABLED = booleanPreferencesKey("firewall_enabled")
        val KEY_FIREWALL_PROMPT_ENABLED = booleanPreferencesKey("firewall_prompt_enabled")
        val KEY_FIREWALL_DEFAULT_DENY = booleanPreferencesKey("firewall_default_deny")
        val KEY_BLOCK_LOCAL_DISCOVERY = booleanPreferencesKey("block_local_discovery")
        val KEY_RANDOMIZE_HOSTNAME = booleanPreferencesKey("randomize_hostname")
        val KEY_HOSTNAME_ORIGINAL_NET = stringPreferencesKey("hostname_original_net")
        val KEY_HOSTNAME_ORIGINAL_DEVICE = stringPreferencesKey("hostname_original_device")
        val KEY_HOSTNAME_APPLIED = stringPreferencesKey("hostname_applied")
        val KEY_HOSTNAME_APPLIED_BOOT = stringPreferencesKey("hostname_applied_boot")
        val KEY_MINIMAL_NOTIFICATION = booleanPreferencesKey("minimal_notification")
        val KEY_AUTO_PROFILES_ENABLED = booleanPreferencesKey("auto_profiles_enabled")
        val KEY_AUTO_PROFILE_RULES = stringPreferencesKey("auto_profile_rules")
        val KEY_HTTPS_FILTERING_ENABLED = booleanPreferencesKey("https_filtering_enabled")
        val KEY_FILTER_HTTP3 = booleanPreferencesKey("filter_http3")
        val KEY_FILTER_EXEMPT_APPS = stringSetPreferencesKey("filter_exempt_apps")
        val KEY_USE_BUILTIN_HTTPS_RULES = booleanPreferencesKey("use_builtin_https_rules")
        val KEY_SELECTED_BROWSERS = stringSetPreferencesKey("selected_browsers")
        val KEY_CRASH_REPORTING_ENABLED = booleanPreferencesKey("crash_reporting_enabled")
        val KEY_DIAGNOSTIC_LOGGING_ENABLED = booleanPreferencesKey("diagnostic_logging_enabled")
        val KEY_HIDE_FROM_RECENTS = booleanPreferencesKey("hide_from_recents")
        val KEY_TRUSTED_SSIDS = stringSetPreferencesKey("trusted_ssids")
        val KEY_PAUSE_ON_TRUSTED = booleanPreferencesKey("pause_on_trusted")
        val KEY_PAUSE_UNTIL_MS = longPreferencesKey("pause_until_ms")
        val KEY_PAUSE_UNTIL_WIFI = booleanPreferencesKey("pause_until_wifi")
        val KEY_PAUSE_WIFI_NETWORK_ID = intPreferencesKey("pause_wifi_network_id")
        val KEY_PAUSE_ROOT_PROXY = booleanPreferencesKey("pause_root_proxy")
        val KEY_USE_SYSTEM_DNS_ON_TRUSTED = booleanPreferencesKey("use_system_dns_on_trusted")
        val KEY_PAUSED_BY_TRUSTED = booleanPreferencesKey("paused_by_trusted")
        val KEY_PAUSED_TRUSTED_SSID = stringPreferencesKey("paused_trusted_ssid")
        val KEY_VPN_REVOKED_BY_ANOTHER_APP = booleanPreferencesKey("vpn_revoked_by_another_app")
        val KEY_STABILITY_TIP_DISMISSED = booleanPreferencesKey("stability_tip_dismissed")
        val KEY_STABILITY_TIP_DISMISSED_AT = longPreferencesKey("stability_tip_dismissed_at")
        val KEY_STABILITY_TIP_LAST_BATTERY_IGNORED =
            booleanPreferencesKey("stability_tip_last_battery_ignored")
        val KEY_STABILITY_TIP_LAST_ALWAYS_ON =
            booleanPreferencesKey("stability_tip_last_always_on")
        val KEY_DISMISSED_FEATURE_TIPS = stringSetPreferencesKey("dismissed_feature_tips")
        val KEY_PREFERRED_IP_TYPE = stringPreferencesKey("preferred_ip_type")
        val KEY_HAS_RATED_APP = booleanPreferencesKey("has_rated_app")
        val KEY_RATE_PROMPT_LAST_DISMISSED = longPreferencesKey("rate_prompt_last_dismissed")
        val KEY_SNI_PROXY_RULES = stringPreferencesKey("sni_proxy_rules")
        val KEY_AUTOMATION_ENABLED = booleanPreferencesKey("automation_enabled")
        val KEY_AUTOMATION_TOKEN = stringPreferencesKey("automation_token")

        const val PREFERRED_IP_AUTO = "auto"
        const val PREFERRED_IP_IPV4 = "ipv4"
        const val PREFERRED_IP_IPV6 = "ipv6"

        fun reset(prefs: MutablePreferences) {
            prefs.remove(KEY_AUTO_RECONNECT)
            prefs.remove(KEY_WHITELISTED_APPS)
            prefs.remove(KEY_DAILY_SUMMARY_ENABLED)
            prefs.remove(KEY_MILESTONE_NOTIFICATIONS_ENABLED)
            prefs.remove(KEY_RECORD_DNS_LOGS)
            prefs.remove(KEY_FIREWALL_ENABLED)
            prefs.remove(KEY_FIREWALL_PROMPT_ENABLED)
            prefs.remove(KEY_FIREWALL_DEFAULT_DENY)
            prefs.remove(KEY_BLOCK_LOCAL_DISCOVERY)
            prefs.remove(KEY_RANDOMIZE_HOSTNAME)
            prefs.remove(KEY_HOSTNAME_ORIGINAL_NET)
            prefs.remove(KEY_HOSTNAME_ORIGINAL_DEVICE)
            prefs.remove(KEY_HOSTNAME_APPLIED)
            prefs.remove(KEY_HOSTNAME_APPLIED_BOOT)
            prefs.remove(KEY_MINIMAL_NOTIFICATION)
            prefs.remove(KEY_AUTO_PROFILES_ENABLED)
            prefs.remove(KEY_AUTO_PROFILE_RULES)
            prefs.remove(KEY_HTTPS_FILTERING_ENABLED)
            prefs.remove(KEY_FILTER_HTTP3)
            prefs.remove(KEY_FILTER_EXEMPT_APPS)
            prefs.remove(KEY_SELECTED_BROWSERS)
            prefs.remove(KEY_CRASH_REPORTING_ENABLED)
            prefs.remove(KEY_HIDE_FROM_RECENTS)
            prefs.remove(KEY_TRUSTED_SSIDS)
            prefs.remove(KEY_PAUSE_ON_TRUSTED)
            prefs.remove(KEY_PAUSE_UNTIL_MS)
            prefs.remove(KEY_PAUSE_UNTIL_WIFI)
            prefs.remove(KEY_PAUSE_WIFI_NETWORK_ID)
            prefs.remove(KEY_PAUSE_ROOT_PROXY)
            prefs.remove(KEY_USE_SYSTEM_DNS_ON_TRUSTED)
            prefs.remove(KEY_PAUSED_BY_TRUSTED)
            prefs.remove(KEY_PAUSED_TRUSTED_SSID)
            prefs.remove(KEY_PREFERRED_IP_TYPE)
            prefs.remove(KEY_AUTOMATION_ENABLED)
            prefs.remove(KEY_AUTOMATION_TOKEN)
        }
    }

    val stabilityTipDismissed: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_STABILITY_TIP_DISMISSED] ?: false
    }

    val stabilityTipDismissedAt: Flow<Long> = dataStore.data.map { prefs ->
        prefs[KEY_STABILITY_TIP_DISMISSED_AT] ?: 0L
    }

    val stabilityTipLastBatteryIgnored: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_STABILITY_TIP_LAST_BATTERY_IGNORED] ?: false
    }

    val stabilityTipLastAlwaysOn: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_STABILITY_TIP_LAST_ALWAYS_ON] ?: false
    }

    val dismissedFeatureTips: Flow<Set<String>> = dataStore.data.map { prefs ->
        prefs[KEY_DISMISSED_FEATURE_TIPS] ?: emptySet()
    }

    val vpnRevokedByAnotherApp: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_VPN_REVOKED_BY_ANOTHER_APP] ?: false
    }

    val vpnEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_VPN_ENABLED] ?: false
    }

    val autoReconnect: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_AUTO_RECONNECT] ?: true
    }


    val onboardingCompleted: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_ONBOARDING_COMPLETED] ?: false
    }

    val whitelistedApps: Flow<Set<String>> = dataStore.data.map { prefs ->
        prefs[KEY_WHITELISTED_APPS] ?: emptySet()
    }

    val dailySummaryEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_DAILY_SUMMARY_ENABLED] ?: false
    }

    val milestoneNotificationsEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_MILESTONE_NOTIFICATIONS_ENABLED] ?: false
    }

    val homeTipsEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_HOME_TIPS_ENABLED] ?: true
    }

    val lastMilestoneBlocked: Flow<Long> = dataStore.data.map { prefs ->
        prefs[KEY_LAST_MILESTONE_BLOCKED] ?: 0L
    }

    val lastSeenMilestoneDialog: Flow<Long> = dataStore.data.map { prefs ->
        prefs[KEY_LAST_SEEN_MILESTONE_DIALOG] ?: 0L
    }

    val activeProfileId: Flow<Long> = dataStore.data.map { prefs ->
        prefs[KEY_ACTIVE_PROFILE_ID] ?: -1L
    }

    val recordDnsLogs: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_RECORD_DNS_LOGS] ?: true
    }

    val logRetentionDays: Flow<Int> = dataStore.data.map { prefs ->
        prefs[KEY_LOG_RETENTION_DAYS] ?: DnsLogRetention.DEFAULT_DAYS
    }

    val firewallEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_FIREWALL_ENABLED] ?: false
    }

    val firewallPromptEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_FIREWALL_PROMPT_ENABLED] ?: false
    }

    val firewallDefaultDeny: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_FIREWALL_DEFAULT_DENY] ?: false
    }

    val blockLocalDiscovery: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_BLOCK_LOCAL_DISCOVERY] ?: false
    }

    suspend fun setBlockLocalDiscovery(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_BLOCK_LOCAL_DISCOVERY] = enabled }
    }

    suspend fun getBlockLocalDiscoverySnapshot(): Boolean =
        dataStore.data.first()[KEY_BLOCK_LOCAL_DISCOVERY] ?: false

    val randomizeHostname: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_RANDOMIZE_HOSTNAME] ?: false
    }

    suspend fun setRandomizeHostname(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_RANDOMIZE_HOSTNAME] = enabled }
    }

    suspend fun getRandomizeHostnameSnapshot(): Boolean =
        dataStore.data.first()[KEY_RANDOMIZE_HOSTNAME] ?: false

    suspend fun getHostnameOriginalsSnapshot(): Triple<Boolean, String, String> {
        val prefs = dataStore.data.first()
        return Triple(
            !prefs[KEY_HOSTNAME_APPLIED].isNullOrEmpty(),
            prefs[KEY_HOSTNAME_ORIGINAL_NET] ?: "",
            prefs[KEY_HOSTNAME_ORIGINAL_DEVICE] ?: ""
        )
    }

    suspend fun hasHostnameOriginalsSnapshot(): Boolean {
        val prefs = dataStore.data.first()
        return prefs.contains(KEY_HOSTNAME_ORIGINAL_NET) || prefs.contains(KEY_HOSTNAME_ORIGINAL_DEVICE)
    }

    suspend fun setHostnameApplied(originalNet: String, originalDevice: String, applied: String) {
        dataStore.edit { prefs ->
            if (!prefs.contains(KEY_HOSTNAME_ORIGINAL_NET) && !prefs.contains(KEY_HOSTNAME_ORIGINAL_DEVICE)) {
                prefs[KEY_HOSTNAME_ORIGINAL_NET] = originalNet
                prefs[KEY_HOSTNAME_ORIGINAL_DEVICE] = originalDevice
            }
            prefs[KEY_HOSTNAME_APPLIED] = applied
        }
    }

    suspend fun getHostnameAppliedBootSnapshot(): String =
        dataStore.data.first()[KEY_HOSTNAME_APPLIED_BOOT] ?: ""

    suspend fun setHostnameAppliedBoot(bootMarker: String) {
        dataStore.edit { prefs ->
            if (bootMarker.isEmpty()) prefs.remove(KEY_HOSTNAME_APPLIED_BOOT) else prefs[KEY_HOSTNAME_APPLIED_BOOT] = bootMarker
        }
    }

    suspend fun clearHostnameApplied() {
        dataStore.edit { prefs ->
            prefs.remove(KEY_HOSTNAME_APPLIED)
            prefs.remove(KEY_HOSTNAME_APPLIED_BOOT)
        }
    }

    suspend fun clearHostnameOriginals() {
        dataStore.edit { prefs ->
            prefs.remove(KEY_HOSTNAME_ORIGINAL_NET)
            prefs.remove(KEY_HOSTNAME_ORIGINAL_DEVICE)
        }
    }

    val minimalNotification: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_MINIMAL_NOTIFICATION] ?: false
    }

    val autoProfilesEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_AUTO_PROFILES_ENABLED] ?: false
    }

    val autoProfileRules: Flow<String> = dataStore.data.map { prefs ->
        prefs[KEY_AUTO_PROFILE_RULES] ?: "[]"
    }

    val httpsFilteringEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_HTTPS_FILTERING_ENABLED] ?: false
    }

    val filterHttp3: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_FILTER_HTTP3] ?: true
    }

    // Apps allowed to keep HTTP/3 and DoH while those blocks are on.
    val filterExemptApps: Flow<Set<String>> = dataStore.data.map { prefs ->
        prefs[KEY_FILTER_EXEMPT_APPS] ?: emptySet()
    }

    val useBuiltInHttpsRules: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_USE_BUILTIN_HTTPS_RULES] ?: true
    }

    val crashReportingEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_CRASH_REPORTING_ENABLED] ?: false
    }

    val diagnosticLoggingEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_DIAGNOSTIC_LOGGING_ENABLED] ?: true
    }

    val hideFromRecents: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_HIDE_FROM_RECENTS] ?: false
    }

    val trustedSsids: Flow<Set<String>> = dataStore.data.map { prefs ->
        prefs[KEY_TRUSTED_SSIDS] ?: emptySet()
    }

    val pauseOnTrustedEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_PAUSE_ON_TRUSTED] ?: false
    }

    val pausedByTrusted: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_PAUSED_BY_TRUSTED] ?: false
    }

    val pausedTrustedSsid: Flow<String> = dataStore.data.map { prefs ->
        prefs[KEY_PAUSED_TRUSTED_SSID] ?: ""
    }

    val pauseUntilMs: Flow<Long> = dataStore.data.map { prefs ->
        prefs[KEY_PAUSE_UNTIL_MS] ?: 0L
    }

    val pauseUntilWifiChange: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_PAUSE_UNTIL_WIFI] ?: false
    }

    val useSystemDnsOnTrustedEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_USE_SYSTEM_DNS_ON_TRUSTED] ?: false
    }

    suspend fun setVpnEnabled(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_VPN_ENABLED] = enabled }
    }

    suspend fun setAutoReconnect(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_AUTO_RECONNECT] = enabled }
    }


    suspend fun setOnboardingCompleted(completed: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_ONBOARDING_COMPLETED] = completed }
    }

    suspend fun setWhitelistedApps(apps: Set<String>) {
        dataStore.edit { prefs -> prefs[KEY_WHITELISTED_APPS] = apps }
    }

    suspend fun toggleWhitelistedApp(packageName: String) {
        dataStore.edit { prefs ->
            val current = prefs[KEY_WHITELISTED_APPS] ?: emptySet()
            prefs[KEY_WHITELISTED_APPS] = if (packageName in current) {
                current - packageName
            } else {
                current + packageName
            }
        }
    }

    suspend fun getWhitelistedAppsSnapshot(): Set<String> = whitelistedApps.first()

    suspend fun setDailySummaryEnabled(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_DAILY_SUMMARY_ENABLED] = enabled }
    }

    suspend fun setMilestoneNotificationsEnabled(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_MILESTONE_NOTIFICATIONS_ENABLED] = enabled }
    }

    suspend fun setHomeTipsEnabled(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_HOME_TIPS_ENABLED] = enabled }
    }

    val sniProxyRulesJson: Flow<String> = dataStore.data.map { prefs ->
        prefs[KEY_SNI_PROXY_RULES] ?: ""
    }

    suspend fun getSniProxyRulesJsonSnapshot(): String = sniProxyRulesJson.first()

    suspend fun setSniProxyRulesJson(json: String) {
        dataStore.edit { prefs -> prefs[KEY_SNI_PROXY_RULES] = json }
    }

    suspend fun setLastMilestoneBlocked(count: Long) {
        dataStore.edit { prefs -> prefs[KEY_LAST_MILESTONE_BLOCKED] = count }
    }

    suspend fun setLastSeenMilestoneDialog(milestone: Long) {
        dataStore.edit { prefs -> prefs[KEY_LAST_SEEN_MILESTONE_DIALOG] = milestone }
    }

    suspend fun setActiveProfileId(id: Long) {
        dataStore.edit { prefs -> prefs[KEY_ACTIVE_PROFILE_ID] = id }
    }

    suspend fun setRecordDnsLogs(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_RECORD_DNS_LOGS] = enabled }
    }

    suspend fun setLogRetentionDays(days: Int) {
        dataStore.edit { prefs -> prefs[KEY_LOG_RETENTION_DAYS] = days }
    }

    suspend fun setFirewallEnabled(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_FIREWALL_ENABLED] = enabled }
    }

    suspend fun setFirewallPromptEnabled(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_FIREWALL_PROMPT_ENABLED] = enabled }
    }

    suspend fun setFirewallDefaultDeny(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_FIREWALL_DEFAULT_DENY] = enabled }
    }

    suspend fun setMinimalNotification(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_MINIMAL_NOTIFICATION] = enabled }
    }

    suspend fun setAutoProfilesEnabled(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_AUTO_PROFILES_ENABLED] = enabled }
    }

    suspend fun getAutoProfilesEnabledSnapshot(): Boolean =
        dataStore.data.first()[KEY_AUTO_PROFILES_ENABLED] ?: false

    suspend fun setAutoProfileRules(json: String) {
        dataStore.edit { prefs -> prefs[KEY_AUTO_PROFILE_RULES] = json }
    }

    suspend fun getAutoProfileRulesSnapshot(): String =
        dataStore.data.first()[KEY_AUTO_PROFILE_RULES] ?: "[]"

    suspend fun getMinimalNotificationSnapshot(): Boolean =
        dataStore.data.first()[KEY_MINIMAL_NOTIFICATION] ?: false

    suspend fun setHttpsFilteringEnabled(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_HTTPS_FILTERING_ENABLED] = enabled }
    }

    suspend fun getHttpsFilteringEnabledSnapshot(): Boolean =
        dataStore.data.first()[KEY_HTTPS_FILTERING_ENABLED] ?: false

    suspend fun setFilterHttp3(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_FILTER_HTTP3] = enabled }
    }

    suspend fun getFilterHttp3Snapshot(): Boolean =
        dataStore.data.first()[KEY_FILTER_HTTP3] ?: true

    suspend fun setFilterExemptApps(packages: Set<String>) {
        dataStore.edit { prefs -> prefs[KEY_FILTER_EXEMPT_APPS] = packages }
    }

    suspend fun getFilterExemptAppsSnapshot(): Set<String> =
        dataStore.data.first()[KEY_FILTER_EXEMPT_APPS] ?: emptySet()

    suspend fun setUseBuiltInHttpsRules(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_USE_BUILTIN_HTTPS_RULES] = enabled }
    }

    suspend fun getUseBuiltInHttpsRulesSnapshot(): Boolean =
        dataStore.data.first()[KEY_USE_BUILTIN_HTTPS_RULES] ?: true

    suspend fun setSelectedBrowsers(packages: Set<String>) {
        dataStore.edit { prefs -> prefs[KEY_SELECTED_BROWSERS] = packages }
    }

    fun getSelectedBrowsersSnapshot(): Set<String> = getSelectedBrowsersOrNullSnapshot() ?: emptySet()

    fun getSelectedBrowsersOrNullSnapshot(): Set<String>? {
        return try {
            runBlocking {
                dataStore.data.first()[KEY_SELECTED_BROWSERS]
            }
        } catch (_: Exception) {
            null
        }
    }

    suspend fun setCrashReportingEnabled(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_CRASH_REPORTING_ENABLED] = enabled }
    }

    suspend fun setDiagnosticLoggingEnabled(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_DIAGNOSTIC_LOGGING_ENABLED] = enabled }
    }

    suspend fun setHideFromRecents(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_HIDE_FROM_RECENTS] = enabled }
    }

    suspend fun setTrustedSsids(ssids: Set<String>) {
        dataStore.edit { it[KEY_TRUSTED_SSIDS] = ssids }
    }

    suspend fun toggleTrustedSsid(ssid: String) {
        dataStore.edit { prefs ->
            val current = prefs[KEY_TRUSTED_SSIDS] ?: emptySet()
            prefs[KEY_TRUSTED_SSIDS] = if (ssid in current) current - ssid else current + ssid
        }
    }

    suspend fun setPauseOnTrustedEnabled(enabled: Boolean) {
        dataStore.edit { it[KEY_PAUSE_ON_TRUSTED] = enabled }
    }

    suspend fun setUseSystemDnsOnTrustedEnabled(enabled: Boolean) {
        dataStore.edit { it[KEY_USE_SYSTEM_DNS_ON_TRUSTED] = enabled }
    }

    suspend fun getUseSystemDnsOnTrustedEnabledSnapshot(): Boolean =
        dataStore.data.map { it[KEY_USE_SYSTEM_DNS_ON_TRUSTED] ?: false }.first()

    suspend fun getTrustedSsidsSnapshot(): Set<String> =
        dataStore.data.map { it[KEY_TRUSTED_SSIDS] ?: emptySet() }.first()

    suspend fun getPauseOnTrustedEnabledSnapshot(): Boolean =
        dataStore.data.map { it[KEY_PAUSE_ON_TRUSTED] ?: false }.first()

    suspend fun setPausedByTrusted(value: Boolean, ssid: String = "") {
        dataStore.edit {
            it[KEY_PAUSED_BY_TRUSTED] = value
            it[KEY_PAUSED_TRUSTED_SSID] = if (value) ssid else ""
        }
    }

    suspend fun getPausedByTrustedSnapshot(): Boolean =
        dataStore.data.map { it[KEY_PAUSED_BY_TRUSTED] ?: false }.first()

    suspend fun setPauseState(
        untilMs: Long,
        untilWifiChange: Boolean,
        wifiNetworkId: Int,
        rootProxy: Boolean
    ) {
        dataStore.edit { prefs ->
            prefs[KEY_PAUSE_UNTIL_MS] = untilMs
            prefs[KEY_PAUSE_UNTIL_WIFI] = untilWifiChange
            prefs[KEY_PAUSE_WIFI_NETWORK_ID] = wifiNetworkId
            prefs[KEY_PAUSE_ROOT_PROXY] = rootProxy
        }
    }

    suspend fun clearPauseState() {
        dataStore.edit { prefs ->
            prefs.remove(KEY_PAUSE_UNTIL_MS)
            prefs.remove(KEY_PAUSE_UNTIL_WIFI)
            prefs.remove(KEY_PAUSE_WIFI_NETWORK_ID)
            prefs.remove(KEY_PAUSE_ROOT_PROXY)
        }
    }

    suspend fun getPauseUntilWifiChangeSnapshot(): Boolean =
        dataStore.data.map { it[KEY_PAUSE_UNTIL_WIFI] ?: false }.first()

    suspend fun getPauseWifiNetworkIdSnapshot(): Int =
        dataStore.data.map { it[KEY_PAUSE_WIFI_NETWORK_ID] ?: -1 }.first()

    suspend fun getPauseRootProxySnapshot(): Boolean =
        dataStore.data.map { it[KEY_PAUSE_ROOT_PROXY] ?: false }.first()

    suspend fun setVpnRevokedByAnotherApp(value: Boolean) {
        dataStore.edit { prefs ->
            prefs[KEY_VPN_REVOKED_BY_ANOTHER_APP] = value
        }
    }

    suspend fun setStabilityTipDismissed(value: Boolean) {
        dataStore.edit { prefs ->
            prefs[KEY_STABILITY_TIP_DISMISSED] = value
            if (value) {
                prefs[KEY_STABILITY_TIP_DISMISSED_AT] = System.currentTimeMillis()
            } else {
                prefs[KEY_STABILITY_TIP_DISMISSED_AT] = 0L
            }
        }
    }

    suspend fun recordStabilityTipDismissed(batteryIgnored: Boolean, alwaysOn: Boolean) {
        dataStore.edit { prefs ->
            prefs[KEY_STABILITY_TIP_DISMISSED_AT] = System.currentTimeMillis()
            prefs[KEY_STABILITY_TIP_LAST_BATTERY_IGNORED] = batteryIgnored
            prefs[KEY_STABILITY_TIP_LAST_ALWAYS_ON] = alwaysOn
            prefs[KEY_STABILITY_TIP_DISMISSED] = true
        }
    }

    suspend fun updateStabilityTipHardwareState(batteryIgnored: Boolean, alwaysOn: Boolean) {
        dataStore.edit { prefs ->
            val lastBattery = prefs[KEY_STABILITY_TIP_LAST_BATTERY_IGNORED]
            val lastAlwaysOn = prefs[KEY_STABILITY_TIP_LAST_ALWAYS_ON]

            if ((lastBattery == true && !batteryIgnored) || (lastAlwaysOn == true && !alwaysOn)) {
                prefs[KEY_STABILITY_TIP_DISMISSED_AT] = 0L
                prefs[KEY_STABILITY_TIP_DISMISSED] = false
            }

            prefs[KEY_STABILITY_TIP_LAST_BATTERY_IGNORED] = batteryIgnored
            prefs[KEY_STABILITY_TIP_LAST_ALWAYS_ON] = alwaysOn
        }
    }

    suspend fun dismissFeatureTip(tipId: String) {
        dataStore.edit { prefs ->
            val current = prefs[KEY_DISMISSED_FEATURE_TIPS] ?: emptySet()
            prefs[KEY_DISMISSED_FEATURE_TIPS] = current + tipId
        }
    }

    val preferredIPType: Flow<String> = dataStore.data.map { prefs ->
        prefs[KEY_PREFERRED_IP_TYPE] ?: PREFERRED_IP_AUTO
    }

    suspend fun getPreferredIPTypeSnapshot(): String = preferredIPType.first()

    suspend fun setPreferredIPType(type: String) {
        dataStore.edit { prefs ->
            prefs[KEY_PREFERRED_IP_TYPE] = type
        }
    }

    val hasRatedApp: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_HAS_RATED_APP] ?: false
    }

    val ratePromptLastDismissed: Flow<Long> = dataStore.data.map { prefs ->
        prefs[KEY_RATE_PROMPT_LAST_DISMISSED] ?: 0L
    }

    suspend fun setHasRatedApp(rated: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_HAS_RATED_APP] = rated }
    }

    suspend fun setRatePromptLastDismissed(timestamp: Long) {
        dataStore.edit { prefs -> prefs[KEY_RATE_PROMPT_LAST_DISMISSED] = timestamp }
    }

    val automationEnabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_AUTOMATION_ENABLED] ?: false
    }

    suspend fun getAutomationEnabledSnapshot(): Boolean = automationEnabled.first()

    suspend fun setAutomationEnabled(enabled: Boolean) {
        dataStore.edit { prefs ->
            prefs[KEY_AUTOMATION_ENABLED] = enabled
            if (enabled && prefs[KEY_AUTOMATION_TOKEN].isNullOrBlank()) {
                prefs[KEY_AUTOMATION_TOKEN] = generateAutomationToken()
            }
        }
    }

    val automationToken: Flow<String> = dataStore.data.map { prefs ->
        prefs[KEY_AUTOMATION_TOKEN] ?: ""
    }

    suspend fun getOrCreateAutomationToken(): String {
        val current = dataStore.data.map { it[KEY_AUTOMATION_TOKEN] }.first()
        if (!current.isNullOrBlank()) return current
        val created = generateAutomationToken()
        dataStore.edit { prefs -> prefs[KEY_AUTOMATION_TOKEN] = created }
        return created
    }

    suspend fun regenerateAutomationToken(): String {
        val created = generateAutomationToken()
        dataStore.edit { prefs -> prefs[KEY_AUTOMATION_TOKEN] = created }
        return created
    }

    private fun generateAutomationToken(): String {
        val bytes = ByteArray(24)
        java.security.SecureRandom().nextBytes(bytes)
        return bytes.joinToString("") { "%02x".format(it) }
    }

    suspend fun reset() {
        dataStore.edit { reset(it) }
    }
}
