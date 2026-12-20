package app.pwhs.blockadstv.utils

import android.content.Context
import android.content.Intent
import androidx.core.net.toUri
import timber.log.Timber

/** Links shown in the Android TV Settings > About section. */
object TvSupportLinks {
    const val SOURCE_URL = "https://github.com/yashiscool123/Sift"
    const val WEBSITE_URL = "https://github.com/yashiscool123/sift"
    const val PRIVACY_URL = "https://github.com/yashiscool123/Sift/blob/main/PrivacyPolicy.md"
    const val LICENSE_URL = "https://github.com/yashiscool123/Sift/blob/main/LICENSE"
    const val CONTACT_EMAIL = "yashiscool@gmail.com"

    fun openUrl(context: Context, url: String) {
        try {
            context.startActivity(
                Intent(Intent.ACTION_VIEW, url.toUri()).apply {
                    addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                }
            )
        } catch (e: Exception) {
            Timber.e(e, "Failed to open $url")
        }
    }

    fun openEmail(context: Context) {
        try {
            context.startActivity(
                Intent(Intent.ACTION_SENDTO, "mailto:$CONTACT_EMAIL".toUri()).apply {
                    addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                }
            )
        } catch (e: Exception) {
            Timber.e(e, "Failed to open email")
        }
    }
}
