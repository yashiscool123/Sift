package app.ys.sift.ui.domainrules.data

import androidx.annotation.StringRes
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Analytics
import androidx.compose.material.icons.filled.Block
import androidx.compose.material.icons.filled.CloudDownload
import androidx.compose.material.icons.filled.CurrencyBitcoin
import androidx.compose.material.icons.filled.Devices
import androidx.compose.material.icons.filled.Dns
import androidx.compose.material.icons.filled.NotificationsActive
import androidx.compose.material.icons.filled.PublicOff
import androidx.compose.material.icons.filled.SyncDisabled
import androidx.compose.material.icons.filled.VisibilityOff
import androidx.compose.material.icons.filled.Wifi
import androidx.compose.ui.graphics.vector.ImageVector
import app.ys.sift.R

data class PresetRuleSpec(
    val type: String,
    val param: String,
    val policy: String,
    val option: String = ""
) {
    val rawDisplay: String
        get() = if (option.isNotEmpty()) "$type, $param, $policy, $option" else "$type, $param, $policy"
}

enum class RulePreset(
    @StringRes val labelRes: Int,
    val icon: ImageVector,
    val isAllowPreset: Boolean,
    val rules: List<PresetRuleSpec>
) {
    BLOCK_QUIC(
        labelRes = R.string.rule_preset_block_quic,
        icon = Icons.Default.Block,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("AND", "((NETWORK,UDP),(DST-PORT,443))", "REJECT-DROP")
        )
    ),
    BLOCK_STUN(
        labelRes = R.string.rule_preset_block_stun,
        icon = Icons.Default.VisibilityOff,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("AND", "((NETWORK,UDP),(DST-PORT,3478/19302-19309))", "REJECT-DROP")
        )
    ),
    BLOCK_DOT(
        labelRes = R.string.rule_preset_block_dot,
        icon = Icons.Default.Dns,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("DST-PORT", "853", "REJECT")
        )
    ),
    BLOCK_LOOPBACK(
        labelRes = R.string.rule_preset_block_loopback,
        icon = Icons.Default.SyncDisabled,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("IP-CIDR", "127.0.0.0/8", "REJECT", "no-resolve"),
            PresetRuleSpec("IP-CIDR", "0.0.0.0/32", "REJECT", "no-resolve"),
            PresetRuleSpec("IP-CIDR6", "::1/128", "REJECT", "no-resolve"),
            PresetRuleSpec("IP-CIDR6", "::/128", "REJECT", "no-resolve")
        )
    ),
    BLOCK_DOH(
        labelRes = R.string.rule_preset_block_doh,
        icon = Icons.Default.Dns,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("HOST", "dns.google", "REJECT"),
            PresetRuleSpec("HOST", "cloudflare-dns.com", "REJECT"),
            PresetRuleSpec("HOST", "mozilla.cloudflare-dns.com", "REJECT"),
            PresetRuleSpec("HOST", "dns.quad9.net", "REJECT"),
            PresetRuleSpec("HOST", "dns.nextdns.io", "REJECT")
        )
    ),
    BLOCK_TELEMETRY(
        labelRes = R.string.rule_preset_block_telemetry,
        icon = Icons.Default.Analytics,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("HOST-KEYWORD", "telemetry", "REJECT"),
            PresetRuleSpec("HOST-KEYWORD", "adservice", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "doubleclick.net", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "googlesyndication.com", "REJECT")
        )
    ),
    BLOCK_SOCIAL_TRACKERS(
        labelRes = R.string.rule_preset_block_social_trackers,
        icon = Icons.Default.PublicOff,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("HOST-SUFFIX", "pixel.facebook.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "an.facebook.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "analytics.tiktok.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "ads-twitter.com", "REJECT")
        )
    ),
    BLOCK_OEM_TELEMETRY(
        labelRes = R.string.rule_preset_block_oem_telemetry,
        icon = Icons.Default.Devices,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("HOST-SUFFIX", "samsungcloudsolution.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "tracking.miui.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "metrics.icloud.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "events.data.microsoft.com", "REJECT")
        )
    ),
    BLOCK_CRYPTO_MINERS(
        labelRes = R.string.rule_preset_block_crypto_miners,
        icon = Icons.Default.CurrencyBitcoin,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("HOST-KEYWORD", "coinhive", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "cryptoloot.pro", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "minero.cc", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "webminepool.com", "REJECT")
        )
    ),
    BLOCK_VIDEO_STREAMING_ADS(
        labelRes = R.string.rule_preset_block_video_ads,
        icon = Icons.Default.VisibilityOff,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("HOST-SUFFIX", "ads.youtube.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "googleads.g.doubleclick.net", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "pubads.g.doubleclick.net", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "static.doubleclick.net", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "ads.twitch.tv", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "video-ads.twitch.tv", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "ads.spotify.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "adeventtracker.spotify.com", "REJECT")
        )
    ),
    BLOCK_EXTRA_AD_NETWORKS(
        labelRes = R.string.rule_preset_block_ad_networks,
        icon = Icons.Default.Block,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("HOST-SUFFIX", "adnxs.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "taboola.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "outbrain.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "criteo.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "popads.net", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "propellerads.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "mgid.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "revcontent.com", "REJECT")
        )
    ),
    BLOCK_MOBILE_APP_ADS(
        labelRes = R.string.rule_preset_block_app_ads,
        icon = Icons.Default.Devices,
        isAllowPreset = false,
        rules = listOf(
            PresetRuleSpec("HOST-SUFFIX", "applovin.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "unityads.unity3d.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "adcolony.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "vungle.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "inmobi.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "startapp.com", "REJECT"),
            PresetRuleSpec("HOST-SUFFIX", "chartboost.com", "REJECT")
        )
    ),
    ALLOW_LAN(
        labelRes = R.string.rule_preset_allow_lan,
        icon = Icons.Default.Wifi,
        isAllowPreset = true,
        rules = listOf(
            PresetRuleSpec("GEOSITE", "private", "DIRECT"),
            PresetRuleSpec("GEOIP", "LAN", "DIRECT", "no-resolve")
        )
    ),
    ALLOW_SYSTEM_PUSH(
        labelRes = R.string.rule_preset_allow_system_push,
        icon = Icons.Default.NotificationsActive,
        isAllowPreset = true,
        rules = listOf(
            PresetRuleSpec("GEOSITE", "apple", "DIRECT"),
            PresetRuleSpec("GEOSITE", "microsoft", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "mtalk.google.com", "DIRECT")
        )
    ),
    ALLOW_BITTORRENT(
        labelRes = R.string.rule_preset_allow_bittorrent,
        icon = Icons.Default.CloudDownload,
        isAllowPreset = true,
        rules = listOf(
            PresetRuleSpec("GEOSITE", "category-public-tracker", "DIRECT"),
            PresetRuleSpec("GEOSITE", "category-pt", "DIRECT"),
            PresetRuleSpec(
                "PROCESS-NAME-REGEX",
                "(?i)^(qbittorrent|transmission.*|deluge.*|aria2c|motrix|utorrent|bitcomet)(\\.exe)?$",
                "DIRECT"
            )
        )
    ),
    ALLOW_STREAMING_SERVICES(
        labelRes = R.string.rule_preset_allow_streaming,
        icon = Icons.Default.CloudDownload,
        isAllowPreset = true,
        rules = listOf(
            PresetRuleSpec("HOST-SUFFIX", "youtube.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "googlevideo.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "netflix.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "nflxvideo.net", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "spotify.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "scdn.co", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "twitch.tv", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "ttvnw.net", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "primevideo.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "disneyplus.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "hulu.com", "DIRECT")
        )
    ),
    ALLOW_BANKING_PAYMENTS(
        labelRes = R.string.rule_preset_allow_banking,
        icon = Icons.Default.Wifi,
        isAllowPreset = true,
        rules = listOf(
            PresetRuleSpec("HOST-SUFFIX", "paypal.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "stripe.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "visa.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "mastercard.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "americanexpress.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "bankofamerica.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "chase.com", "DIRECT")
        )
    ),
    ALLOW_WORK_VIDEO_MEETINGS(
        labelRes = R.string.rule_preset_allow_meetings,
        icon = Icons.Default.NotificationsActive,
        isAllowPreset = true,
        rules = listOf(
            PresetRuleSpec("HOST-SUFFIX", "zoom.us", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "teams.microsoft.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "meet.google.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "webex.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "slack.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "dropbox.com", "DIRECT")
        )
    ),
    ALLOW_OS_APP_UPDATES(
        labelRes = R.string.rule_preset_allow_updates,
        icon = Icons.Default.SyncDisabled,
        isAllowPreset = true,
        rules = listOf(
            PresetRuleSpec("HOST-SUFFIX", "windowsupdate.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "update.microsoft.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "play.googleapis.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "swcdn.apple.com", "DIRECT"),
            PresetRuleSpec("HOST-SUFFIX", "updates.cdn-apple.com", "DIRECT")
        )
    )
}
