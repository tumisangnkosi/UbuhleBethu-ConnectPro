package com.example.ubuhlebethumapp

import android.content.Intent
import android.os.Bundle
import android.view.View
import androidx.appcompat.app.AppCompatActivity
import androidx.fragment.app.Fragment
import com.example.ubuhlebethumapp.model.UserRole
import com.example.ubuhlebethumapp.network.ApiClient
import com.example.ubuhlebethumapp.network.TokenStore
import com.example.ubuhlebethumapp.ui.FieldWorkerFragment
import com.example.ubuhlebethumapp.ui.ManagementFragment
import com.example.ubuhlebethumapp.ui.OfficeQSFragment
import com.example.ubuhlebethumapp.ui.SiteManagerFragment

class MainActivity : AppCompatActivity() {

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_main)
        ApiClient.init(this)

        // Resolve the role: prefer the intent extra (fresh login), then fall back to persisted session.
        val roleName = intent.getStringExtra("USER_ROLE")
            ?: TokenStore.getRole(this)

        // If there's no role at all (cleared session), send back to login.
        if (roleName == null) {
            TokenStore.clearTokens(this)
            startActivity(Intent(this, LoginActivity::class.java).apply {
                flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
            })
            finish()
            return
        }

        val userRole = try {
            UserRole.valueOf(roleName)
        } catch (e: IllegalArgumentException) {
            // Unrecognised role name stored — log out for safety
            TokenStore.clearTokens(this)
            startActivity(Intent(this, LoginActivity::class.java).apply {
                flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
            })
            finish()
            return
        }

        // Load the initial fragment for this role.
        when (userRole) {
            UserRole.FIELD_WORKER  -> loadFragment(FieldWorkerFragment())
            UserRole.SITE_MANAGER  -> loadFragment(SiteManagerFragment())
            UserRole.OFFICE_QS     -> loadFragment(OfficeQSFragment())
            UserRole.SYSTEM_ADMIN  -> loadFragment(ManagementFragment())
        }
    }

    private fun loadFragment(fragment: Fragment): Boolean {
        supportFragmentManager.beginTransaction()
            .replace(R.id.fragmentContainer, fragment)
            .commit()
        return true
    }

    /** Clears the JWT + persisted role and returns to login. Call from any fragment's logout button. */
    fun performLogout() {
        TokenStore.clearTokens(this)
        startActivity(Intent(this, LoginActivity::class.java).apply {
            flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
        })
        finish()
    }
}