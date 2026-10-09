package com.example.ubuhlebethumapp.network

import android.content.Context
import androidx.security.crypto.EncryptedSharedPreferences
import androidx.security.crypto.MasterKey

/**
 * Encrypted token storage. Uses EncryptedSharedPreferences so the JWT isn't readable
 * on a rooted device or via adb backup.
 */
object TokenStore {
    private const val PREFS_NAME = "ubuhlebethu_secure_prefs"
    private const val KEY_TOKEN = "jwt_token"
    private const val KEY_REFRESH = "refresh_token"
    private const val KEY_ROLE = "user_role"
    private const val KEY_USERNAME = "user_name"

    private fun prefs(context: Context) =
        EncryptedSharedPreferences.create(
            context.applicationContext,
            PREFS_NAME,
            MasterKey.Builder(context.applicationContext)
                .setKeyScheme(MasterKey.KeyScheme.AES256_GCM)
                .build(),
            EncryptedSharedPreferences.PrefKeyEncryptionScheme.AES256_SIV,
            EncryptedSharedPreferences.PrefValueEncryptionScheme.AES256_GCM
        )

    fun saveTokens(context: Context, token: String, refreshToken: String) {
        prefs(context).edit()
            .putString(KEY_TOKEN, token)
            .putString(KEY_REFRESH, refreshToken)
            .apply()
    }

    fun saveSession(context: Context, token: String, refreshToken: String, role: String, username: String) {
        prefs(context).edit()
            .putString(KEY_TOKEN, token)
            .putString(KEY_REFRESH, refreshToken)
            .putString(KEY_ROLE, role)
            .putString(KEY_USERNAME, username)
            .apply()
    }

    fun getToken(context: Context): String? =
        prefs(context).getString(KEY_TOKEN, null)

    fun getRefreshToken(context: Context): String? =
        prefs(context).getString(KEY_REFRESH, null)

    /** Returns the persisted UserRole name (e.g. "FIELD_WORKER"), or null if not set. */
    fun getRole(context: Context): String? =
        prefs(context).getString(KEY_ROLE, null)

    fun getUsername(context: Context): String? =
        prefs(context).getString(KEY_USERNAME, null)

    fun clearTokens(context: Context) {
        prefs(context).edit()
            .remove(KEY_TOKEN)
            .remove(KEY_REFRESH)
            .remove(KEY_ROLE)
            .remove(KEY_USERNAME)
            .apply()
    }
}