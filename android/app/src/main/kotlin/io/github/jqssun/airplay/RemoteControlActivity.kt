package io.github.jqssun.airplay

import android.content.Intent
import android.content.pm.ActivityInfo
import android.graphics.Color
import android.net.Uri
import android.os.Bundle
import android.view.View
import android.view.ViewGroup
import android.view.WindowManager
import android.webkit.JavascriptInterface
import android.webkit.SslErrorHandler
import android.webkit.WebChromeClient
import android.webkit.WebResourceRequest
import android.webkit.WebView
import android.webkit.WebViewClient
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.TextView
import androidx.activity.ComponentActivity
import androidx.activity.addCallback
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import java.net.Inet4Address
import java.net.InetAddress

class RemoteControlActivity : ComponentActivity() {
    private lateinit var urlInput: EditText
    private lateinit var webView: WebView
    private lateinit var landing: LinearLayout
    private var orientationLocked = false
    private var trustedHost: String? = null

    private val scanQr = registerForActivityResult(ScanContract()) { result ->
        result.contents?.let(::openPc)
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        buildViews()
        onBackPressedDispatcher.addCallback(this) {
            when {
                webView.url?.contains("/api/screen?") == true && webView.canGoBack() -> webView.goBack()
                orientationLocked -> webView.evaluateJavascript("document.getElementById('screenClose')?.click()", null)
                webView.visibility == View.VISIBLE -> {
                    if (webView.canGoBack()) webView.goBack() else finish()
                }
                else -> finish()
            }
        }

        val savedUrl = getSharedPreferences("airplaywin-control", MODE_PRIVATE).getString("pcUrl", null)
        if (!savedUrl.isNullOrBlank()) {
            urlInput.setText(savedUrl)
            openPc(savedUrl)
        }
    }

    private fun buildViews() {
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.rgb(12, 12, 12))
        }
        landing = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(24, 32, 24, 20)
            setBackgroundColor(Color.rgb(12, 12, 12))
        }
        val title = TextView(this).apply {
            text = getString(R.string.control_pc_title)
            textSize = 24f
            setTextColor(Color.WHITE)
        }
        val description = TextView(this).apply {
            text = getString(R.string.control_pc_scan_hint)
            textSize = 15f
            setTextColor(Color.LTGRAY)
            setPadding(0, 12, 0, 18)
        }
        urlInput = EditText(this).apply {
            hint = "http://192.168.1.20:8090"
            setSingleLine(true)
            setTextColor(Color.WHITE)
            setHintTextColor(Color.GRAY)
            inputType = android.text.InputType.TYPE_CLASS_TEXT or android.text.InputType.TYPE_TEXT_VARIATION_URI
        }
        val scanButton = Button(this).apply {
            text = getString(R.string.control_pc_scan)
            setOnClickListener {
                scanQr.launch(ScanOptions().setDesiredBarcodeFormats(ScanOptions.QR_CODE).setPrompt(getString(R.string.control_pc_scan_prompt)).setOrientationLocked(false))
            }
        }
        val openButton = Button(this).apply {
            text = getString(R.string.control_pc_open)
            setOnClickListener { openPc(urlInput.text.toString()) }
        }
        landing.addView(title)
        landing.addView(description)
        landing.addView(urlInput, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT))
        landing.addView(scanButton)
        landing.addView(openButton)

        webView = WebView(this).apply {
            visibility = View.GONE
            setBackgroundColor(Color.rgb(12, 12, 12))
            settings.javaScriptEnabled = true
            settings.domStorageEnabled = true
            settings.loadsImagesAutomatically = true
            settings.javaScriptCanOpenWindowsAutomatically = false
            settings.setSupportMultipleWindows(false)
            settings.mixedContentMode = android.webkit.WebSettings.MIXED_CONTENT_NEVER_ALLOW
            addJavascriptInterface(OrientationBridge(), "AirPlayWinAndroid")
            webChromeClient = WebChromeClient()
            webViewClient = object : WebViewClient() {
                override fun shouldOverrideUrlLoading(view: WebView, request: WebResourceRequest): Boolean {
                    val uri = request.url
                    if (uri.host == trustedHost && uri.scheme in listOf("http", "https")) return false
                    if (uri.scheme == "http" || uri.scheme == "https") {
                        runCatching { startActivity(Intent(Intent.ACTION_VIEW, uri)) }
                    }
                    return true
                }

                override fun onReceivedSslError(view: WebView, handler: SslErrorHandler, error: android.net.http.SslError) {
                    handler.cancel()
                }
            }
        }
        root.addView(landing, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT))
        root.addView(webView, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, 0, 1f))
        setContentView(root)
    }

    private fun openPc(raw: String) {
        val uri = runCatching { Uri.parse(raw.trim()) }.getOrNull() ?: return
        if (uri.scheme !in listOf("http", "https") || uri.host.isNullOrBlank() || !isPrivatePcHost(uri.host!!)) {
            urlInput.error = getString(R.string.control_pc_invalid_url)
            return
        }
        val url = uri.toString()
        trustedHost = uri.host
        urlInput.setText(url)
        getSharedPreferences("airplaywin-control", MODE_PRIVATE).edit().putString("pcUrl", url).apply()
        landing.visibility = View.GONE
        webView.visibility = View.VISIBLE
        webView.loadUrl(url)
    }

    private fun isPrivatePcHost(host: String): Boolean {
        if (host == "localhost" || host.endsWith(".local") || host.endsWith(".ts.net")) return true
        val address = runCatching { InetAddress.getByName(host) as? Inet4Address }.getOrNull() ?: return false
        val bytes = address.address.map { it.toInt() and 0xff }
        return bytes[0] == 10 || bytes[0] == 192 && bytes[1] == 168 ||
            bytes[0] == 172 && bytes[1] in 16..31 || bytes[0] == 100 && bytes[1] in 64..127
    }

    private fun setLandscape(locked: Boolean) {
        orientationLocked = locked
        requestedOrientation = if (locked) ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE else ActivityInfo.SCREEN_ORIENTATION_UNSPECIFIED
        val controller = WindowInsetsControllerCompat(window, window.decorView)
        if (locked) {
            WindowCompat.setDecorFitsSystemWindows(window, false)
            controller.hide(WindowInsetsCompat.Type.systemBars())
            controller.systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        } else {
            controller.show(WindowInsetsCompat.Type.systemBars())
            WindowCompat.setDecorFitsSystemWindows(window, true)
        }
    }

    override fun onDestroy() {
        setLandscape(false)
        webView.stopLoading()
        webView.destroy()
        super.onDestroy()
    }

    private inner class OrientationBridge {
        @JavascriptInterface fun setLandscape(locked: Boolean) = runOnUiThread { this@RemoteControlActivity.setLandscape(locked) }
    }
}
