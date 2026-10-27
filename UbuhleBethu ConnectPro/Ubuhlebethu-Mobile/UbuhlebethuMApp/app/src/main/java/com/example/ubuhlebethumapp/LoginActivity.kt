package com.example.ubuhlebethumapp

import android.annotation.SuppressLint
import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.Button
import android.widget.ProgressBar
import android.widget.TextView
import android.widget.Toast
import androidx.appcompat.app.AppCompatActivity
import androidx.biometric.BiometricManager
import androidx.biometric.BiometricPrompt
import androidx.core.content.ContextCompat
import androidx.lifecycle.lifecycleScope
import com.example.ubuhlebethumapp.model.LoginRequest
import com.example.ubuhlebethumapp.model.UserRole
import com.example.ubuhlebethumapp.network.ApiClient
import com.example.ubuhlebethumapp.network.TokenStore
import com.google.android.material.textfield.TextInputEditText
import kotlinx.coroutines.launch
import retrofit2.HttpException
import java.io.IOException

class LoginActivity : AppCompatActivity() {

    @SuppressLint("MissingInflatedId")
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_login)

        ApiClient.init(this)

        // 1. If a valid session with an active mobile role already exists, prompt for Biometrics before opening MainActivity
        val existingRole = TokenStore.getRole(this)
        val existingToken = TokenStore.getToken(this)
        val existingUsername = TokenStore.getUsername(this) ?: ""

        if (!existingRole.isNullOrBlank() && !existingToken.isNullOrBlank()) {
            val isValidRole = try {
                UserRole.valueOf(existingRole)
                true
            } catch (_: Exception) {
                false
            }

            if (isValidRole) {
                // Trigger Biometric Login for existing active session
                showBiometricPrompt(
                    onSuccess = {
                        navigateToMain(existingRole, existingUsername)
                    },
                    onError = { error ->
                        Toast.makeText(this, error, Toast.LENGTH_SHORT).show()
                    }
                )
            } else {
                TokenStore.clearTokens(this)
            }
        }

        val btnLogin          = findViewById<Button>(R.id.btnLogin)
        val btnBiometricLogin = findViewById<Button>(R.id.btnBiometricLogin) // Optional Biometric Button in activity_login.xml
        val etEmail           = findViewById<TextInputEditText>(R.id.etEmail)
        val etPassword        = findViewById<TextInputEditText>(R.id.etPassword)
        val progress          = findViewById<ProgressBar>(R.id.progressLogin)
        val tvError           = findViewById<TextView>(R.id.tvLoginError)

        // Handle manual Biometric button click (if present in layout)
        btnBiometricLogin?.setOnClickListener {
            if (!existingRole.isNullOrBlank() && !existingToken.isNullOrBlank()) {
                showBiometricPrompt(
                    onSuccess = { navigateToMain(existingRole, existingUsername) },
                    onError = { error -> Toast.makeText(this, error, Toast.LENGTH_SHORT).show() }
                )
            } else {
                Toast.makeText(this, "Please log in with password once to enable biometrics.", Toast.LENGTH_LONG).show()
            }
        }

        btnLogin.setOnClickListener {
            val username = etEmail.text.toString().trim()
            val password = etPassword.text.toString().trim()
            tvError.visibility = View.GONE

            if (username.isEmpty() || password.isEmpty()) {
                tvError.text = "Please enter your username and password."
                tvError.visibility = View.VISIBLE
                return@setOnClickListener
            }

            btnLogin.isEnabled = false
            progress.visibility = View.VISIBLE

            lifecycleScope.launch {
                try {
                    val response = ApiClient.authService(this@LoginActivity)
                        .login(LoginRequest(username = username, password = password))

                    // Determine role from server response — no spinner fallback
                    val serverRoles = response.roles.ifEmpty { listOfNotNull(response.role) }
                    val userRole = mapServerRoleToUserRole(serverRoles)

                    if (userRole == null) {
                        progress.visibility = View.GONE
                        btnLogin.isEnabled = true
                        tvError.text = "Your account has no mobile-compatible role assigned. Contact your administrator."
                        tvError.visibility = View.VISIBLE
                        return@launch
                    }

                    // Persist the session (token + role) so the user stays logged in
                    TokenStore.saveSession(
                        this@LoginActivity,
                        token        = response.token,
                        refreshToken = response.refreshToken ?: "",
                        role         = userRole.name,
                        username     = username
                    )

                    navigateToMain(userRole.name, username)

                } catch (e: HttpException) {
                    progress.visibility = View.GONE
                    btnLogin.isEnabled = true
                    tvError.text = when (e.code()) {
                        401  -> "Invalid username or password."
                        403  -> "Account exists but access is denied."
                        else -> "Login failed (${e.code()}). Please try again."
                    }
                    tvError.visibility = View.VISIBLE

                } catch (_: IOException) {
                    progress.visibility = View.GONE
                    btnLogin.isEnabled = true
                    tvError.text = "Cannot reach server. Check your internet connection."
                    tvError.visibility = View.VISIBLE
                }
            }
        }
    }

    /**
     * Triggers the Android Biometric Prompt (Face ID / Fingerprint)
     */
    private fun showBiometricPrompt(
        onSuccess: () -> Unit,
        onError: (String) -> Unit
    ) {
        val biometricManager = BiometricManager.from(this)

        when (biometricManager.canAuthenticate(BiometricManager.Authenticators.BIOMETRIC_STRONG or BiometricManager.Authenticators.BIOMETRIC_WEAK)) {
            BiometricManager.BIOMETRIC_SUCCESS -> {
                // Hardware is available and biometrics are enrolled
            }
            BiometricManager.BIOMETRIC_ERROR_NO_HARDWARE -> {
                onError("This device lacks biometric hardware.")
                return
            }
            BiometricManager.BIOMETRIC_ERROR_NONE_ENROLLED -> {
                onError("No Face ID or Fingerprint set up on this device.")
                return
            }
            else -> {
                onError("Biometric authentication unavailable.")
                return
            }
        }

        val executor = ContextCompat.getMainExecutor(this)

        val biometricPrompt = BiometricPrompt(this, executor,
            object : BiometricPrompt.AuthenticationCallback() {
                override fun onAuthenticationSucceeded(result: BiometricPrompt.AuthenticationResult) {
                    super.onAuthenticationSucceeded(result)
                    onSuccess()
                }

                override fun onAuthenticationError(errorCode: Int, errString: CharSequence) {
                    super.onAuthenticationError(errorCode, errString)
                    onError("Authentication canceled or error: $errString")
                }

                override fun onAuthenticationFailed() {
                    super.onAuthenticationFailed()
                    onError("Biometric not recognized. Please try again.")
                }
            })

        val promptInfo = BiometricPrompt.PromptInfo.Builder()
            .setTitle("BuildRight Security")
            .setSubtitle("Log in using Face ID or Fingerprint")
            .setNegativeButtonText("Use Password")
            .build()

        biometricPrompt.authenticate(promptInfo)
    }

    private fun navigateToMain(roleName: String, username: String) {
        startActivity(Intent(this, MainActivity::class.java).apply {
            putExtra("USER_ROLE", roleName)
            putExtra("USER_EMAIL", username)
            flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
        })
        finish()
    }

    /**
     * Maps the server-side role strings to mobile UserRole enum.
     * Only MobileWorkers/Field Workers and Site Managers are allowed on the mobile app.
     */
    private fun mapServerRoleToUserRole(serverRoles: List<String>): UserRole? = when {
        serverRoles.any { it == "SiteManager" || it == "Manager" }        -> UserRole.SITE_MANAGER
        serverRoles.any { it == "FieldWorker" || it == "MobileWorker" }   -> UserRole.FIELD_WORKER
        else                                                               -> null
    }
}