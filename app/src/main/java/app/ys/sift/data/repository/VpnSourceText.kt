package app.ys.sift.data.repository

import java.util.Locale

internal object VpnSourceText {
    private val tags = Regex("<[^>]+>")
    private val spaces = Regex("\\s+")
    private val numberPattern = Regex("(\\d+(?:\\.\\d+)?)")
    private val decimalEntity = Regex("&#(\\d+);")
    private val hexEntity = Regex("&#x([0-9a-fA-F]+);")

    fun decodeHtml(value: String): String = value
        .replace("&amp;", "&")
        .replace("&quot;", "\"")
        .replace("&#039;", "'")
        .replace("&#39;", "'")
        .replace("&apos;", "'")
        .replace("&lt;", "<")
        .replace("&gt;", ">")
        .replace("&nbsp;", " ")
        .replace(decimalEntity) { match ->
            match.groupValues[1].toIntOrNull()?.let { runCatching { it.toChar().toString() }.getOrDefault("") } ?: ""
        }
        .replace(hexEntity) { match ->
            match.groupValues[1].toIntOrNull(16)?.let { runCatching { it.toChar().toString() }.getOrDefault("") } ?: ""
        }

    fun cleanText(value: String): String =
        spaces.replace(tags.replace(decodeHtml(value), " "), " ").trim()

    fun trimNumber(value: Double): String =
        if (value == value.toLong().toDouble()) {
            value.toLong().toString()
        } else {
            String.format(Locale.US, "%.2f", value).trimEnd('0').trimEnd('.')
        }

    fun parseNumber(value: String): Double? =
        numberPattern.find(value)?.groupValues?.getOrNull(1)?.toDoubleOrNull()

    fun parseMillis(value: String): Long? = parseNumber(value)?.toLong()

    fun countryCodeForName(name: String): String = countryCodes[name.trim().lowercase()].orEmpty()

    private val countryCodes = mapOf(
        "albania" to "AL",
        "australia" to "AU",
        "austria" to "AT",
        "bangladesh" to "BD",
        "belarus" to "BY",
        "belgium" to "BE",
        "brazil" to "BR",
        "bulgaria" to "BG",
        "canada" to "CA",
        "costa rica" to "CR",
        "croatia" to "HR",
        "czech republic" to "CZ",
        "czechia" to "CZ",
        "ecuador" to "EC",
        "egypt" to "EG",
        "finland" to "FI",
        "france" to "FR",
        "georgia" to "GE",
        "germany" to "DE",
        "grenada" to "GD",
        "hong kong" to "HK",
        "hong kong sar china" to "HK",
        "hungary" to "HU",
        "india" to "IN",
        "indonesia" to "ID",
        "ireland" to "IE",
        "italy" to "IT",
        "japan" to "JP",
        "latvia" to "LV",
        "lithuania" to "LT",
        "moldova" to "MD",
        "moldova, republic of" to "MD",
        "myanmar" to "MM",
        "netherlands" to "NL",
        "new zealand" to "NZ",
        "peru" to "PE",
        "philippines" to "PH",
        "poland" to "PL",
        "portugal" to "PT",
        "romania" to "RO",
        "russia" to "RU",
        "russian federation" to "RU",
        "singapore" to "SG",
        "south africa" to "ZA",
        "south korea" to "KR",
        "korea" to "KR",
        "spain" to "ES",
        "sri lanka" to "LK",
        "taiwan" to "TW",
        "thailand" to "TH",
        "uk" to "GB",
        "ukraine" to "UA",
        "united kingdom" to "GB",
        "united states" to "US",
        "united states of america" to "US",
        "usa" to "US",
        "vietnam" to "VN"
    )
}
