package app.pwhs.blockads.utils

import android.content.Context
import android.os.Build
import android.util.Log
import app.pwhs.blockads.BuildConfig
import timber.log.Timber
import java.io.File
import java.net.HttpURLConnection
import java.net.URL
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

/**
 * Anonymous crash reporting through GitHub Issues.
 * When the user opts in, an uncaught crash is saved locally and posted to
 * github.com/yashiscool123/Sift with the stack trace and recent app logs.
 * Automatic posting needs a GitHub token in BuildConfig.GITHUB_ISSUES_TOKEN.
 */
object CrashIssueReporter {
    private const val PREFS = "sift_crash_issue_prefs"
    private const val KEY_ENABLED = "enabled"
    private const val REPO = "yashiscool123/Sift"
    private const val ISSUES_API = "https://api.github.com/repos/$REPO/issues"
    private const val CRASH_DIR = "crash_reports"
    private const val MAX_LOG_CHARS = 12_000

    @Volatile private var appContext: Context? = null
    @Volatile private var installed = false
    @Volatile private var previousHandler: Thread.UncaughtExceptionHandler? = null

    fun setEnabled(context: Context, enabled: Boolean) {
        val app = context.applicationContext
        appContext = app
        app.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            .edit().putBoolean(KEY_ENABLED, enabled).apply()
        if (enabled) {
            install(app)
            Thread {
                runCatching { flushPending(app) }
            }.start()
        } else {
            uninstall()
        }
    }

    private fun isEnabled(context: Context): Boolean =
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getBoolean(KEY_ENABLED, false)

    private fun install(context: Context) {
        if (installed) return
        val current = Thread.getDefaultUncaughtExceptionHandler()
        if (current === handler) {
            installed = true
            return
        }
        previousHandler = current
        Thread.setDefaultUncaughtExceptionHandler(handler)
        installed = true
    }

    private fun uninstall() {
        if (!installed) return
        val prev = previousHandler
        val current = Thread.getDefaultUncaughtExceptionHandler()
        if (current === handler) {
            Thread.setDefaultUncaughtExceptionHandler(prev)
        }
        installed = false
    }

    private val handler: Thread.UncaughtExceptionHandler = Thread.UncaughtExceptionHandler { thread, throwable ->
        try {
            val context = appContext
            if (context != null && isEnabled(context)) {
                val report = buildReport(context, thread, throwable)
                val file = saveReport(context, report)
                val token = BuildConfig.GITHUB_ISSUES_TOKEN.trim()
                if (token.isNotEmpty() && uploadCrash(token, throwable, report)) {
                    file.delete()
                }
            }
        } catch (t: Throwable) {
            Log.e("CrashIssueReporter", "Failed to record crash report", t)
        } finally {
            val prev = previousHandler
            if (prev != null) {
                prev.uncaughtException(thread, throwable)
            } else {
                android.os.Process.killProcess(android.os.Process.myPid())
                Runtime.getRuntime().halt(10)
            }
        }
    }

    private fun buildReport(context: Context, thread: Thread, throwable: Throwable): String = buildString {
        val time = SimpleDateFormat("yyyy-MM-dd HH:mm:ss.SSS", Locale.US).format(Date())
        appendLine("Time: $time")
        appendLine("App: Sift ${BuildConfig.VERSION_NAME} (${BuildConfig.VERSION_CODE})")
        appendLine("Android: ${Build.VERSION.RELEASE} (API ${Build.VERSION.SDK_INT})")
        appendLine("Device: ${Build.MANUFACTURER} ${Build.MODEL}")
        appendLine("Thread: ${thread.name}")
        appendLine()
        appendLine("Stack trace:")
        appendLine(throwable.stackTraceToString())
        appendLine()
        appendLine("Recent logs:")
        appendLine(readRecentLogs(context))
    }

    private fun readRecentLogs(context: Context): String {
        return runCatching {
            val dir = FileLoggingTree.logDir(context)
            val file = File(dir, FileLoggingTree.LOG_FILE_NAME)
            if (!file.exists()) return@runCatching "No local logs."
            val lines = file.readLines().takeLast(200)
            val text = lines.joinToString("\n")
            if (text.length > MAX_LOG_CHARS) text.takeLast(MAX_LOG_CHARS) else text
        }.getOrDefault("Could not read local logs.")
    }

    private fun saveReport(context: Context, report: String): File {
        val dir = File(context.filesDir, CRASH_DIR).apply { mkdirs() }
        val stamp = SimpleDateFormat("yyyyMMdd-HHmmss", Locale.US).format(Date())
        val file = File(dir, "crash-$stamp-${System.nanoTime()}.log")
        file.writeText(report)
        return file
    }

    private fun flushPending(context: Context) {
        val token = BuildConfig.GITHUB_ISSUES_TOKEN.trim()
        if (token.isEmpty()) return
        val dir = File(context.filesDir, CRASH_DIR)
        val files = dir.listFiles()?.filter { it.isFile && it.name.endsWith(".log") }.orEmpty()
        for (file in files.sortedBy { it.lastModified() }) {
            val report = runCatching { file.readText() }.getOrNull() ?: continue
            if (uploadRaw(token, "Sift crash report", report)) file.delete()
        }
    }

    private fun uploadCrash(token: String, throwable: Throwable, report: String): Boolean {
        val title = "[Crash] ${throwable.javaClass.simpleName}: ${throwable.message ?: "Unhandled exception"}"
        return uploadRaw(token, title.take(120), report)
    }

    private fun uploadRaw(token: String, title: String, report: String): Boolean {
        var connection: HttpURLConnection? = null
        return try {
            connection = (URL(ISSUES_API).openConnection() as HttpURLConnection).apply {
                requestMethod = "POST"
                connectTimeout = 8_000
                readTimeout = 8_000
                doOutput = true
                setRequestProperty("Authorization", "Bearer $token")
                setRequestProperty("Accept", "application/vnd.github+json")
                setRequestProperty("Content-Type", "application/json")
                setRequestProperty("User-Agent", "Sift-Android")
            }
            val body = buildString {
                append("{\"title\":\"")
                append(jsonEscape(title))
                append("\",\"body\":\"")
                append(jsonEscape("### Anonymous Crash Report\n\n```text\n$report\n```"))
                append("\"}")
            }
            connection.outputStream.use { it.write(body.toByteArray(Charsets.UTF_8)) }
            val code = connection.responseCode
            if (code in 200..299) {
                Timber.i("Crash report sent to GitHub issues.")
                true
            } else {
                Timber.w("GitHub issue upload failed with HTTP $code")
                false
            }
        } catch (e: Exception) {
            Timber.w(e, "GitHub issue upload failed")
            false
        } finally {
            connection?.disconnect()
        }
    }

    private fun jsonEscape(value: String): String = buildString(value.length + 32) {
        for (c in value) {
            when (c) {
                '\\' -> append("\\\\")
                '"' -> append("\\\"")
                '\n' -> append("\\n")
                '\r' -> append("\\r")
                '\t' -> append("\\t")
                else -> if (c < ' ') append("\\u%04x".format(c.code)) else append(c)
            }
        }
    }
}
