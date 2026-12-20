package app.pwhs.shared.utils

import java.io.ByteArrayOutputStream

/**
 * Pure Kotlin Base64 decoder that works on Android API 21+ and on the JVM.
 * Accepts standard and URL-safe alphabets, ignores whitespace, and allows missing padding.
 */
object Base64Compat {

    fun decode(input: String): ByteArray {
        val out = ByteArrayOutputStream(input.length * 3 / 4)
        var buffer = 0
        var bits = 0
        var seen = 0
        for (ch in input) {
            if (ch.isWhitespace() || ch == '=') continue
            val value = when (ch) {
                in 'A'..'Z' -> ch - 'A'
                in 'a'..'z' -> ch - 'a' + 26
                in '0'..'9' -> ch - '0' + 52
                '+', '-' -> 62
                '/', '_' -> 63
                else -> throw IllegalArgumentException("Invalid Base64 character: $ch")
            }
            buffer = (buffer shl 6) or value
            bits += 6
            seen++
            if (bits >= 8) {
                bits -= 8
                out.write((buffer shr bits) and 0xFF)
            }
        }
        require(seen % 4 != 1) { "Invalid Base64 length" }
        return out.toByteArray()
    }
}
