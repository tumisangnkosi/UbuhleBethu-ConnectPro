package com.example.ubuhlebethumapp

import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.Button
import android.widget.ProgressBar
import android.widget.TextView
import android.widget.Toast
import androidx.appcompat.app.AppCompatActivity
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

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_login)

        ApiClient.init(this)

        // If a valid session with an active mobile role already exists, skip straight to MainActivity
        val existingRole = TokenStore.getRole(this)
        val existingToken = TokenStore.getToken(this)
        if (!existingRole.isNullOrBlank() && !existingToken.isNullOrBlank()) {
            val isValidRole = try {
                UserRole.valueOf(existingRole)
                true
            } catch (e: Exception) {
                false
            }

            if (isValidRole) {
                navigateToMain(existingRole, TokenStore.getUsername(this) ?: "")
                return
            } else {
                TokenStore.clearTokens(this)
            }
        }

        val btnLogin    = findViewById<Button>(R.id.btnLogin)
        val etEmail     = findViewById<TextInputEditText>(R.id.etEmail)
        val etPassword  = findViewById<TextInputEditText>(R.id.etPassword)
        val progress    = findViewById<ProgressBar>(R.id.progressLogin)
        val tvError     = findViewById<TextView>(R.id.tvLoginError)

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

                } catch (e: IOException) {
                    progress.visibility = View.GONE
                    btnLogin.isEnabled = true
                    tvError.text = "Cannot reach server. Check your internet connection."
                    tvError.visibility = View.VISIBLE
                }
            }
        }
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