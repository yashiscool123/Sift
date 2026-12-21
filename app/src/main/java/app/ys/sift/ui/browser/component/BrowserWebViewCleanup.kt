package app.ys.sift.ui.browser.component

import android.view.ViewGroup
import android.webkit.WebView

internal fun disposeWebViewSafely(webView: WebView?) {
    if (webView == null) return
    runCatching {
        webView.stopLoading()
        webView.clearHistory()
        webView.clearFormData()
        webView.removeJavascriptInterface("__sift_video_bridge")
        webView.removeJavascriptInterface("siftPickerProxy")
        webView.removeJavascriptInterface("__siftLogger")
        (webView.parent as? ViewGroup)?.removeView(webView)
        webView.removeAllViews()
        webView.settings.javaScriptEnabled = false
        webView.destroy()
    }
}
