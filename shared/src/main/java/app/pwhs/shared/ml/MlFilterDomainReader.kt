package app.pwhs.shared.ml

import java.io.File

/**
 * Reads blocked domains from a compiled Sift .trie file for ML learning.
 * File layout matches tunnel/internal/trie: 16-byte header, then BFS nodes
 * [terminal:1][childCount:4][(labelLen:2)(label)(childOffset:4)]...
 * Labels are stored from TLD toward subdomain, so the path is reversed.
 */
object MlFilterDomainReader {
    private const val TRIE_MAGIC = 0x54524945
    private const val HEADER_SIZE = 16

    fun readDomains(file: File, limit: Int = 2_000): List<String> {
        if (!file.exists() || file.length() <= HEADER_SIZE || limit <= 0) return emptyList()
        return runCatching {
            val bytes = file.readBytes()
            val header = readInt(bytes, 0)
            if (header != TRIE_MAGIC) return@runCatching emptyList()
            val result = ArrayList<String>(minOf(limit, 512))
            walk(bytes, HEADER_SIZE, ArrayList(), result, limit, 0)
            result
        }.getOrDefault(emptyList())
    }

    private fun walk(
        bytes: ByteArray,
        offset: Int,
        labels: ArrayList<String>,
        out: MutableList<String>,
        limit: Int,
        depth: Int
    ) {
        if (out.size >= limit || depth > 32 || offset < 0 || offset + 5 > bytes.size) return
        var pos = offset
        val terminal = bytes[pos].toInt() != 0
        pos += 1
        val childCount = readInt(bytes, pos)
        pos += 4
        if (terminal && labels.isNotEmpty()) {
            out.add(labels.asReversed().joinToString("."))
            if (out.size >= limit) return
        }
        if (childCount < 0 || childCount > bytes.size) return
        repeat(childCount) {
            if (pos + 2 > bytes.size) return
            val labelLen = readShort(bytes, pos)
            pos += 2
            if (labelLen < 0 || pos + labelLen + 4 > bytes.size) return
            val label = String(bytes, pos, labelLen, Charsets.UTF_8)
            pos += labelLen
            val childOffset = readInt(bytes, pos)
            pos += 4
            labels.add(label)
            walk(bytes, childOffset, labels, out, limit, depth + 1)
            labels.removeAt(labels.lastIndex)
            if (out.size >= limit) return
        }
    }

    private fun readInt(bytes: ByteArray, offset: Int): Int =
        ((bytes[offset].toInt() and 0xFF) shl 24) or
            ((bytes[offset + 1].toInt() and 0xFF) shl 16) or
            ((bytes[offset + 2].toInt() and 0xFF) shl 8) or
            (bytes[offset + 3].toInt() and 0xFF)

    private fun readShort(bytes: ByteArray, offset: Int): Int =
        ((bytes[offset].toInt() and 0xFF) shl 8) or (bytes[offset + 1].toInt() and 0xFF)
}
