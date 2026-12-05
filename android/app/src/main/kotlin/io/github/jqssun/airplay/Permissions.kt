package io.github.jqssun.airplay

import android.Manifest
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.core.content.ContextCompat

const val ACCESS_LOCAL_NETWORK_PERMISSION = "android.permission.ACCESS_LOCAL_NETWORK"
private const val ANDROID_API_LOCAL_NETWORK_PERMISSION = Build.VERSION_CODES.BAKLAVA + 1

fun Context.hasLocalNetwork() = Build.VERSION.SDK_INT < ANDROID_API_LOCAL_NETWORK_PERMISSION ||
    ContextCompat.checkSelfPermission(this, ACCESS_LOCAL_NETWORK_PERMISSION) == PackageManager.PERMISSION_GRANTED

fun Context.appSettingsIntent() =
    Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", packageName, null))
