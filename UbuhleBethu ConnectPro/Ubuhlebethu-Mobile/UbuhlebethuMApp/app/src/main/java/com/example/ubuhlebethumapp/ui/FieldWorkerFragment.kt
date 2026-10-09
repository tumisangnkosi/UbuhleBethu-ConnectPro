package com.example.ubuhlebethumapp.ui

import android.content.Context
import android.os.Bundle
import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.AdapterView
import android.widget.ArrayAdapter
import android.widget.Button
import android.widget.Spinner
import android.widget.TextView
import android.widget.Toast
import androidx.fragment.app.Fragment
import androidx.lifecycle.lifecycleScope
import androidx.recyclerview.widget.LinearLayoutManager
import androidx.recyclerview.widget.RecyclerView
import com.example.ubuhlebethumapp.MainActivity
import com.example.ubuhlebethumapp.R
import com.example.ubuhlebethumapp.model.AttendanceRecord
import com.example.ubuhlebethumapp.model.ProjectDto
import com.example.ubuhlebethumapp.network.ApiClient
import com.example.ubuhlebethumapp.network.CheckInRequest
import com.example.ubuhlebethumapp.network.CheckOutRequest
import com.google.android.material.textfield.TextInputEditText
import kotlinx.coroutines.launch
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

class FieldWorkerFragment : Fragment() {

    private lateinit var etName: TextInputEditText
    private lateinit var tvStatus: TextView
    private lateinit var btnStart: Button
    private lateinit var btnFinish: Button
    private lateinit var rvAttendance: RecyclerView
    private lateinit var spProjectSelect: Spinner
    private lateinit var tvProjectLoadStatus: TextView

    private var loadedProjects: List<ProjectDto> = emptyList()
    private var activeAttendanceId: Int = -1
    private var selectedProjectId: String? = null

    private val prefs by lazy {
        requireContext().getSharedPreferences("field_worker_prefs", Context.MODE_PRIVATE)
    }

    override fun onCreateView(
        inflater: LayoutInflater, container: ViewGroup?,
        savedInstanceState: Bundle?
    ): View = inflater.inflate(R.layout.fragment_field_worker, container, false)

    override fun onViewCreated(view: View, savedInstanceState: Bundle?) {
        etName       = view.findViewById(R.id.etWorkerNameInput)
        tvStatus     = view.findViewById(R.id.tvShiftStatus)
        btnStart     = view.findViewById(R.id.btnStartShift)
        btnFinish    = view.findViewById(R.id.btnFinishShift)
        rvAttendance = view.findViewById(R.id.rvAttendance)
        spProjectSelect = view.findViewById(R.id.spFieldProjectSelect)
        tvProjectLoadStatus = view.findViewById(R.id.tvProjectLoadStatus)

        rvAttendance.layoutManager = LinearLayoutManager(requireContext())
        rvAttendance.adapter = AttendanceAdapter(emptyList())

        // Pre-fill name from stored username (from login); fallback to last saved name
        val storedUsername = com.example.ubuhlebethumapp.network.TokenStore.getUsername(requireContext())
        val savedName = prefs.getString(KEY_NAME, storedUsername ?: "")
        etName.setText(savedName)

        activeAttendanceId = prefs.getInt(KEY_ATTENDANCE_ID, -1)

        setShiftState(onShift = prefs.getBoolean(KEY_ON_SHIFT, false))

        loadActiveProjects()

        spProjectSelect.onItemSelectedListener = object : AdapterView.OnItemSelectedListener {
            override fun onItemSelected(parent: AdapterView<*>?, view: View?, position: Int, id: Long) {
                if (loadedProjects.isNotEmpty()) {
                    selectedProjectId = loadedProjects[position].id
                    refreshList()
                }
            }
            override fun onNothingSelected(parent: AdapterView<*>?) {}
        }

        btnStart.setOnClickListener {
            val name = etName.text.toString().trim()
            if (name.isEmpty()) {
                Toast.makeText(requireContext(), "Please enter your name", Toast.LENGTH_SHORT).show()
                return@setOnClickListener
            }
            if (selectedProjectId == null) {
                Toast.makeText(requireContext(), "Please select a project", Toast.LENGTH_SHORT).show()
                return@setOnClickListener
            }

            prefs.edit().putString(KEY_NAME, name).apply()

            viewLifecycleOwner.lifecycleScope.launch {
                try {
                    val req = CheckInRequest(selectedProjectId!!, null, null)
                    val res = ApiClient.attendanceService(requireContext()).checkIn(req)
                    if (res.isSuccessful && res.body() != null) {
                        val attendance = res.body()!!
                        activeAttendanceId = attendance.id
                        val checkIn = attendance.checkInTime
                        prefs.edit()
                            .putBoolean(KEY_ON_SHIFT, true)
                            .putString(KEY_CHECK_IN, checkIn)
                            .putInt(KEY_ATTENDANCE_ID, activeAttendanceId)
                            .apply()

                        tvStatus.text = "Checked in at $checkIn"
                        setShiftState(onShift = true)
                        refreshList()
                        Toast.makeText(requireContext(), "Shift started", Toast.LENGTH_SHORT).show()
                    } else {
                        Toast.makeText(requireContext(), "Check-in failed: ${res.code()}", Toast.LENGTH_SHORT).show()
                    }
                } catch (e: Exception) {
                    Toast.makeText(requireContext(), "Check-in error: ${e.message}", Toast.LENGTH_SHORT).show()
                }
            }
        }

        btnFinish.setOnClickListener {
            if (activeAttendanceId == -1) {
                Toast.makeText(requireContext(), "No active shift to finish", Toast.LENGTH_SHORT).show()
                return@setOnClickListener
            }

            viewLifecycleOwner.lifecycleScope.launch {
                try {
                    val req = CheckOutRequest(activeAttendanceId)
                    val res = ApiClient.attendanceService(requireContext()).checkOut(req)
                    if (res.isSuccessful && res.body() != null) {
                        val attendance = res.body()!!
                        val checkOut = attendance.checkOutTime

                        prefs.edit()
                            .putBoolean(KEY_ON_SHIFT, false)
                            .remove(KEY_CHECK_IN)
                            .remove(KEY_ATTENDANCE_ID)
                            .apply()

                        activeAttendanceId = -1
                        tvStatus.text = "Shift completed at $checkOut"
                        setShiftState(onShift = false)
                        refreshList()
                        Toast.makeText(requireContext(), "Job finished. Shift closed.", Toast.LENGTH_SHORT).show()
                    } else {
                        Toast.makeText(requireContext(), "Check-out failed: ${res.code()}", Toast.LENGTH_SHORT).show()
                    }
                } catch (e: Exception) {
                    Toast.makeText(requireContext(), "Check-out error: ${e.message}", Toast.LENGTH_SHORT).show()
                }
            }
        }

        view.findViewById<Button>(R.id.btnLogoutFieldWorker).setOnClickListener {
            (requireActivity() as MainActivity).performLogout()
        }
    }

    private fun loadActiveProjects() {
        viewLifecycleOwner.lifecycleScope.launch {
            try {
                val projects = ApiClient.siteReportService(requireContext()).getActiveProjects()
                loadedProjects = projects

                if (projects.isEmpty()) {
                    tvProjectLoadStatus.text = "No active projects."
                    spProjectSelect.adapter = ArrayAdapter(
                        requireContext(),
                        android.R.layout.simple_spinner_dropdown_item,
                        listOf("No projects available")
                    )
                } else {
                    tvProjectLoadStatus.text = "Select a project to check in"
                    spProjectSelect.adapter = ArrayAdapter(
                        requireContext(),
                        android.R.layout.simple_spinner_dropdown_item,
                        projects.map { it.title }
                    )
                }
            } catch (e: Exception) {
                tvProjectLoadStatus.text = "Couldn't load projects"
            }
        }
    }

    private fun refreshList() {
        if (selectedProjectId == null) return
        val today = SimpleDateFormat("yyyy-MM-dd", Locale.getDefault()).format(Date())
        viewLifecycleOwner.lifecycleScope.launch {
            try {
                val res = ApiClient.attendanceService(requireContext()).listForProject(selectedProjectId!!, today)
                if (res.isSuccessful) {
                    val list = res.body() ?: emptyList()
                    rvAttendance.adapter = AttendanceAdapter(list)
                }
            } catch (e: Exception) {
                // Ignore silent errors on refresh
            }
        }
    }

    private fun setShiftState(onShift: Boolean) {
        btnStart.isEnabled  = !onShift
        btnFinish.isEnabled = onShift
        etName.isEnabled    = !onShift
        if (!onShift) {
            tvStatus.text = "Not currently on shift"
        } else {
            val checkIn = prefs.getString(KEY_CHECK_IN, "Unknown")
            tvStatus.text = "Checked in at $checkIn"
        }
    }

    companion object {
        private const val KEY_NAME     = "worker_name"
        private const val KEY_ON_SHIFT = "on_shift"
        private const val KEY_CHECK_IN = "check_in_time"
        private const val KEY_ATTENDANCE_ID = "attendance_id"
    }
}