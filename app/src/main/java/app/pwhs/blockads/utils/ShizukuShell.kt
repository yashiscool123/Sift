package app.pwhs.blockads.utils

import android.content.pm.PackageManager
import timber.log.Timber
import java.io.File

/**
 * Optional Shizuku / ADB shell bridge used when root (su) is not available.
 * Uses reflection so devices without Shizuku installed are unaffected.
 */
object ShizukuShell {
    private val classNames = listOf("rikka.shizuku.Shizuku", "moe.shizuku.api.Shizuku")
    private val stringArrayClass: Class<*> = Array<String>::class.java

    private fun shizukuClass(): Class<*>? =
        classNames.firstNotNullOfOrNull { runCatching { Class.forName(it) }.getOrNull() }

    fun isBinderAlive(): Boolean {
        val cls = shizukuClass() ?: return false
        return runCatching {
            cls.getMethod("pingBinder").invoke(null) as? Boolean ?: false
        }.getOrDefault(false)
    }

    fun isPermissionGranted(): Boolean {
        val cls = shizukuClass() ?: return false
        return runCatching {
            val result = cls.getMethod("checkSelfPermission").invoke(null) as? Int ?: -1
            result == PackageManager.PERMISSION_GRANTED
        }.getOrDefault(false)
    }

    fun isAvailable(): Boolean = isBinderAlive() && isPermissionGranted()

    /** Execute shell commands through Shizuku's shell process (UID 2000 by default). */
    fun exec(commands: List<String>): RootShell.Result? {
        if (!isAvailable()) return null
        val cls = shizukuClass() ?: return null
        return runCatching {
            val method = cls.getMethod("newProcess", stringArrayClass, stringArrayClass, File::class.java)
            val script = commands.joinToString("\n")
            val process = method.invoke(
                null,
                arrayOf("sh", "-c", script),
                null,
                null
            ) as? Process ?: return null
            val out = process.inputStream.bufferedReader().use { it.readLines() }
            val err = process.errorStream.bufferedReader().use { it.readLines() }
            val code = process.waitFor()
            object : RootShell.Result {
                override val isSuccess: Boolean = code == 0
                override val out: List<String> = out
                override val err: List<String> = err
            }
        }.onFailure { Timber.w(it, "Shizuku exec failed") }.getOrNull()
    }
}

/** [RootShell] backed by Shizuku for non-root ADB/shell setups. */
object ShizukuRootShell : RootShell {
    private class Handle : RootShell.Handle {
        override val isRoot: Boolean = true
        override fun close() = Unit
    }

    override fun exec(vararg commands: String): RootShell.Result =
        ShizukuShell.exec(commands.toList()) ?: object : RootShell.Result {
            override val isSuccess: Boolean = false
            override val out: List<String> = emptyList()
            override val err: List<String> = listOf("Shizuku unavailable")
        }

    override fun cachedShell(): RootShell.Handle? = if (ShizukuShell.isAvailable()) Handle() else null
    override fun mainShell(): RootShell.Handle = Handle()
    override fun isAppGrantedRoot(): Boolean? = ShizukuShell.isAvailable()
}
