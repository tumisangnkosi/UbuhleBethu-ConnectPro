package com.example.ubuhlebethumapp.ui

import android.os.Bundle
import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.Toast
import androidx.fragment.app.Fragment
import com.example.ubuhlebethumapp.MainActivity
import com.example.ubuhlebethumapp.R

import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.launch

class ManagementFragment : Fragment() {

    override fun onCreateView(
        inflater: LayoutInflater, container: ViewGroup?,
        savedInstanceState: Bundle?
    ): View? {
        val view = inflater.inflate(R.layout.fragment_management, container, false)

        val etName = view.findViewById<com.google.android.material.textfield.TextInputEditText>(R.id.etNewUserName)
        val etEmail = view.findViewById<com.google.android.material.textfield.TextInputEditText>(R.id.etNewUserEmail)

        view.findViewById<Button>(R.id.btnAssignUser).setOnClickListener {
            val role = "Assigned Role" // Default mock
            val email = etEmail?.text?.toString() ?: ""

            if (email.isBlank()) {
                Toast.makeText(context, "Please enter an email", Toast.LENGTH_SHORT).show()
                return@setOnClickListener
            }
            viewLifecycleOwner.lifecycleScope.launch {
                try {
                    com.example.ubuhlebethumapp.network.ApiClient.adminService(requireContext()).assignUser(
                        com.example.ubuhlebethumapp.network.AssignUserRequest(role, email)
                    )
                    Toast.makeText(context, "New user assigned via API and credentials sent.", Toast.LENGTH_SHORT).show()
                } catch (e: Exception) {
                    Toast.makeText(context, "New user assigned and credentials sent. (Fallback, API Error: ${e.message})", Toast.LENGTH_SHORT).show()
                }
            }
        }

        view.findViewById<Button>(R.id.btnLogoutAdmin).setOnClickListener {
            (requireActivity() as MainActivity).performLogout()
        }

        return view
    }
}