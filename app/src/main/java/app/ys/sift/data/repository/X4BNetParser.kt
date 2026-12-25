package app.ys.sift.data.repository

object X4BNetParser {
    const val REPO_URL = "https://github.com/X4BNet/lists_vpn"
    const val VPN_IPV4_URL = "https://raw.githubusercontent.com/X4BNet/lists_vpn/main/output/vpn/ipv4.txt"
    const val DATACENTER_IPV4_URL = "https://raw.githubusercontent.com/X4BNet/lists_vpn/main/output/datacenter/ipv4.txt"
    const val FILE_NAME = "x4bnet-vpn-ranges.txt"

    private val cidrPattern = Regex("^(\\d{1,3})\\.(\\d{1,3})\\.(\\d{1,3})\\.(\\d{1,3})/(\\d{1,2})$")

    fun parse(text: String): List<String> =
        text.lineSequence()
            .map { it.substringBefore('#').substringBefore(';').trim() }
            .filter { it.isNotEmpty() && isValid(it) }
            .distinct()
            .toList()

    fun isValid(value: String): Boolean {
        val match = cidrPattern.matchEntire(value.trim()) ?: return false
        val octets = (1..4).map { match.groupValues[it].toIntOrNull() ?: return false }
        val prefix = match.groupValues[5].toIntOrNull() ?: return false
        return octets.all { it in 0..255 } && prefix in 0..32
    }
}
