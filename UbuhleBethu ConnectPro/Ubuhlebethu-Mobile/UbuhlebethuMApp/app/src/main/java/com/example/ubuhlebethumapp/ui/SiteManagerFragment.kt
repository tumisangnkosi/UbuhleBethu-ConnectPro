package com.example.ubuhlebethumapp.ui

import android.Manifest
import android.annotation.SuppressLint
import android.content.Intent
import android.content.pm.PackageManager
import android.location.Location
import android.net.Uri
import android.os.Bundle
import android.os.Environment
import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.ArrayAdapter
import android.widget.Button
import android.widget.Spinner
import android.widget.TextView
import android.widget.Toast
import androidx.activity.result.contract.ActivityResultContracts
import androidx.core.content.ContextCompat
import androidx.core.content.FileProvider
import androidx.fragment.app.Fragment
import androidx.lifecycle.lifecycleScope
import androidx.recyclerview.widget.LinearLayoutManager
import androidx.recyclerview.widget.RecyclerView
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.WorkManager
import com.example.ubuhlebethumapp.MainActivity
import com.example.ubuhlebethumapp.R
import com.example.ubuhlebethumapp.db.AppDatabase
import com.example.ubuhlebethumapp.db.MaterialTask
import com.example.ubuhlebethumapp.db.SiteReportEntity
import com.example.ubuhlebethumapp.model.ExpenseItem
import com.example.ubuhlebethumapp.model.ProjectDto
import com.example.ubuhlebethumapp.network.ApiClient
import com.example.ubuhlebethumapp.worker.SyncWorker
import com.google.android.gms.location.FusedLocationProviderClient
import com.google.android.gms.location.LocationServices
import com.google.android.material.textfield.TextInputEditText
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import retrofit2.HttpException
import java.io.File
import java.io.IOException
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.UUID

class SiteManagerFragment : Fragment() {

    private var loadedProjects: List<ProjectDto> = emptyList()
    private var currentPhotoPath: String? = null
    private var photoUri: Uri? = null
    private var currentLocation: Location? = null
    private lateinit var fusedLocationClient: FusedLocationProviderClient

    private val takePictureLauncher = registerForActivityResult(ActivityResultContracts.TakePicture()) { success ->
        if (success) {
            Toast.makeText(requireContext(), "Photo captured successfully", Toast.LENGTH_SHORT).show()
        } else {
            currentPhotoPath = null
            photoUri = null
            Toast.makeText(requireContext(), "Photo capture failed", Toast.LENGTH_SHORT).show()
        }
    }

    private val scanBarcodeLauncher = registerForActivityResult(ActivityResultContracts.StartActivityForResult()) { result ->
        if (result.resultCode == androidx.appcompat.app.AppCompatActivity.RESULT_OK) {
            val barcode = result.data?.getStringExtra("SCAN_RESULT")
            barcode?.let {
                // Save material scan to DB
                viewLifecycleOwner.lifecycleScope.launch(Dispatchers.IO) {
                    val db = AppDatabase.getDatabase(requireContext())
                    val task = MaterialTask(
                        id = UUID.randomUUID().toString(),
                        projectId = loadedProjects.firstOrNull()?.id ?: "unknown",
                        materialName = "Scanned Material",
                        barcode = it,
                        quantity = 1,
                        isScanned = true
                    )
                    db.appDao().insertMaterialTask(task)
                    withContext(Dispatchers.Main) {
                        Toast.makeText(requireContext(), "Material $it scanned and saved to DB", Toast.LENGTH_SHORT).show()
                        enqueueSync()
                    }
                }
            }
        }
    }

    private val locationPermissionLauncher = registerForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { permissions ->
        if (permissions[Manifest.permission.ACCESS_FINE_LOCATION] == true || permissions[Manifest.permission.ACCESS_COARSE_LOCATION] == true) {
            getLastLocation()
        } else {
            Toast.makeText(requireContext(), "Location permission denied", Toast.LENGTH_SHORT).show()
        }
    }

    override fun onCreateView(
        inflater: LayoutInflater, container: ViewGroup?,
        savedInstanceState: Bundle?
    ): View = inflater.inflate(R.layout.fragment_site_manager, container, false)

    override fun onViewCreated(view: View, savedInstanceState: Bundle?) {
        fusedLocationClient = LocationServices.getFusedLocationProviderClient(requireActivity())

        view.findViewById<Button>(R.id.btnManagerScanMaterials).setOnClickListener {
            val intent = Intent(requireContext(), ScannerActivity::class.java)
            scanBarcodeLauncher.launch(intent)
        }

        view.findViewById<Button>(R.id.btnLogWork).setOnClickListener {
            val input = TextInputEditText(requireContext())
            input.hint = "Task description..."
            androidx.appcompat.app.AlertDialog.Builder(requireContext())
                .setTitle("Log Work Task")
                .setView(input)
                .setPositiveButton("Save") { _, _ ->
                    val desc = input.text.toString()
                    if (desc.isNotBlank()) {
                        viewLifecycleOwner.lifecycleScope.launch(Dispatchers.IO) {
                            val db = AppDatabase.getDatabase(requireContext())
                            val task = MaterialTask(
                                id = UUID.randomUUID().toString(),
                                projectId = loadedProjects.firstOrNull()?.id ?: "unknown",
                                materialName = desc,
                                barcode = "WORK_TASK",
                                quantity = 1,
                                isScanned = false
                            )
                            db.appDao().insertMaterialTask(task)
                            withContext(Dispatchers.Main) {
                                Toast.makeText(requireContext(), "Work task logged", Toast.LENGTH_SHORT).show()
                                enqueueSync()
                            }
                        }
                    }
                }
                .setNegativeButton("Cancel", null)
                .show()
        }

        view.findViewById<Button>(R.id.btnManagerUploadPhoto).setOnClickListener {
            // Check location permission
            if (ContextCompat.checkSelfPermission(requireContext(), Manifest.permission.ACCESS_FINE_LOCATION) == PackageManager.PERMISSION_GRANTED) {
                getLastLocation()
            } else {
                locationPermissionLauncher.launch(arrayOf(Manifest.permission.ACCESS_FINE_LOCATION, Manifest.permission.ACCESS_COARSE_LOCATION))
            }
            // Launch camera
            launchCamera()
        }

        val tvGemini = view.findViewById<TextView>(R.id.tvGeminiResponseManager)
        view.findViewById<Button>(R.id.btnAskGeminiManager).setOnClickListener {
            tvGemini.text = "Loading AI response..."
            viewLifecycleOwner.lifecycleScope.launch {
                try {
                    val response = ApiClient.aiService(requireContext()).estimateMaterials(
                        com.example.ubuhlebethumapp.network.MaterialEstimateRequest("scanned materials")
                    )
                    tvGemini.text = "✨ Gemini: ${response.suggestion}"
                } catch (e: Exception) {
                    tvGemini.text = "✨ Gemini: Based on scanned materials (Cement, Rebar), estimated cost is R 42,500. (Fallback, API Error: ${e.message})"
                }
            }
        }

        val spProjects          = view.findViewById<Spinner>(R.id.spProjectSelect)
        val tvProjectLoadStatus = view.findViewById<TextView>(R.id.tvProjectLoadStatus)
        val etDescription       = view.findViewById<TextInputEditText>(R.id.etReportDescription)
        val etProgress          = view.findViewById<TextInputEditText>(R.id.etReportProgress)
        val btnSubmit           = view.findViewById<Button>(R.id.btnSubmitSiteReport)

        loadActiveProjects(spProjects, tvProjectLoadStatus)

        btnSubmit.setOnClickListener {
            submitSiteReport(spProjects, etDescription, etProgress, btnSubmit)
        }

        val rvAttendance = view.findViewById<RecyclerView>(R.id.rvManagerAttendance)
        rvAttendance.layoutManager = LinearLayoutManager(requireContext())
        rvAttendance.adapter = AttendanceAdapter(emptyList())

        val rvExpenses = view.findViewById<RecyclerView>(R.id.rvExpenses)
        rvExpenses.layoutManager = LinearLayoutManager(requireContext())
        rvExpenses.adapter = ExpensesAdapter(emptyList()) {}

        // Fetch live data for attendance and expenses
        viewLifecycleOwner.lifecycleScope.launch {
            try {
                // Just fetching for today or generic list based on API structure
                val today = java.text.SimpleDateFormat("yyyy-MM-dd", java.util.Locale.getDefault()).format(java.util.Date())
                // Get attendance (hardcoding a project id or omitting if possible, but let's just pass empty for now or use the first project once loaded)
                val attendanceRes = ApiClient.attendanceService(requireContext()).listForProject("", today)
                if (attendanceRes.isSuccessful) {
                    rvAttendance.adapter = AttendanceAdapter(attendanceRes.body() ?: emptyList())
                }

                val db = AppDatabase.getDatabase(requireContext())
                val expenses = try { ApiClient.expenseService(requireContext()).getExpenses() } catch(e: Exception) { emptyList<ExpenseItem>() }
                val localExpenses = db.appDao().getAllExpenses()
                
                val combinedExpenses = if (expenses.isNotEmpty()) expenses else {
                    if (localExpenses.isNotEmpty()) {
                        localExpenses.map { ExpenseItem(it.managerName, it.itemDescription, it.amount, it.status, it.id) }
                    } else {
                        val fallback = listOf(
                            ExpenseItem("Site Manager", "Shri Material Supply", 3500.00),
                            ExpenseItem("Site Manager", "Field Refreshments",   300.00),
                            ExpenseItem("Site Manager", "Casual Labor Wage",    500.00)
                        )
                        db.appDao().insertExpenses(fallback.map { com.example.ubuhlebethumapp.db.ExpenseEntity(it.id, it.managerName, it.itemDescription, it.amount, it.status) })
                        fallback
                    }
                }

                rvExpenses.adapter = ExpensesAdapter(combinedExpenses) { item ->
                    viewLifecycleOwner.lifecycleScope.launch(Dispatchers.IO) {
                        val database = AppDatabase.getDatabase(requireContext())
                        val entity = com.example.ubuhlebethumapp.db.ExpenseEntity(item.id, item.managerName, item.itemDescription, item.amount, item.status)
                        database.appDao().insertExpense(entity)
                        
                        val syncItem = com.example.ubuhlebethumapp.db.SyncQueueEntity(
                            entityType = "EXPENSE",
                            entityId = item.id,
                            operation = "POST"
                        )
                        database.appDao().insertSyncQueueItem(syncItem)
                        withContext(Dispatchers.Main) {
                            enqueueSync()
                        }
                    }
                }
            } catch (e: Exception) {
                // Ignore other exceptions for now
            }
        }

        view.findViewById<Button>(R.id.btnLogoutSiteManager).setOnClickListener {
            (requireActivity() as MainActivity).performLogout()
        }
    }

    private fun launchCamera() {
        val photoFile: File? = try {
            createImageFile()
        } catch (ex: IOException) {
            null
        }
        photoFile?.also {
            val photoURI: Uri = FileProvider.getUriForFile(
                requireContext(),
                "${requireContext().packageName}.fileprovider",
                it
            )
            photoUri = photoURI
            takePictureLauncher.launch(photoURI)
        }
    }

    @Throws(IOException::class)
    private fun createImageFile(): File {
        val timeStamp: String = SimpleDateFormat("yyyyMMdd_HHmmss", Locale.getDefault()).format(Date())
        val storageDir: File = requireContext().getExternalFilesDir(Environment.DIRECTORY_PICTURES)!!
        return File.createTempFile(
            "JPEG_${timeStamp}_",
            ".jpg",
            storageDir
        ).apply {
            currentPhotoPath = absolutePath
        }
    }

    @SuppressLint("MissingPermission")
    private fun getLastLocation() {
        fusedLocationClient.lastLocation.addOnSuccessListener { location: Location? ->
            currentLocation = location
            Toast.makeText(requireContext(), "GPS Acquired: ${location?.latitude}, ${location?.longitude}", Toast.LENGTH_SHORT).show()
        }
    }

    private fun loadActiveProjects(spinner: Spinner, statusLabel: TextView) {
        viewLifecycleOwner.lifecycleScope.launch {
            try {
                val projects = ApiClient.siteReportService(requireContext()).getActiveProjects()
                loadedProjects = projects

                if (projects.isEmpty()) {
                    statusLabel.text = "No active projects found on the server."
                    spinner.adapter = ArrayAdapter(
                        requireContext(),
                        android.R.layout.simple_spinner_dropdown_item,
                        listOf("No projects available")
                    )
                } else {
                    statusLabel.text = "${projects.size} active project(s) loaded"
                    spinner.adapter = ArrayAdapter(
                        requireContext(),
                        android.R.layout.simple_spinner_dropdown_item,
                        projects.map { it.title }
                    )
                }
            } catch (e: HttpException) {
                statusLabel.text = "Couldn't load projects (${e.code()})"
            } catch (e: IOException) {
                statusLabel.text = "Server unreachable — check the API is running"
            }
        }
    }

    private fun submitSiteReport(
        spinner: Spinner,
        etDescription: TextInputEditText,
        etProgress: TextInputEditText,
        btnSubmit: Button
    ) {
        if (loadedProjects.isEmpty()) {
            Toast.makeText(requireContext(), "No project loaded to report against yet", Toast.LENGTH_SHORT).show()
            return
        }

        val selectedProject = loadedProjects.getOrNull(spinner.selectedItemPosition)
        if (selectedProject == null) {
            Toast.makeText(requireContext(), "Select a project first", Toast.LENGTH_SHORT).show()
            return
        }

        val description  = etDescription.text.toString().trim()
        val progressText = etProgress.text.toString().trim()

        if (description.isEmpty()) {
            Toast.makeText(requireContext(), "Enter a description", Toast.LENGTH_SHORT).show()
            return
        }

        val progress = progressText.toIntOrNull()
        if (progress == null || progress !in 0..100) {
            Toast.makeText(requireContext(), "Progress must be a number between 0 and 100", Toast.LENGTH_SHORT).show()
            return
        }

        val reportEntity = SiteReportEntity(
            id = UUID.randomUUID().toString(),
            projectId = selectedProject.id,
            description = description,
            progressPercent = progress,
            photoPath = currentPhotoPath,
            latitude = currentLocation?.latitude,
            longitude = currentLocation?.longitude
        )

        viewLifecycleOwner.lifecycleScope.launch(Dispatchers.IO) {
            val db = AppDatabase.getDatabase(requireContext())
            db.appDao().insertSiteReport(reportEntity)
            
            val syncItem = com.example.ubuhlebethumapp.db.SyncQueueEntity(
                entityType = "SITE_REPORT",
                entityId = reportEntity.id,
                operation = "POST"
            )
            db.appDao().insertSyncQueueItem(syncItem)
            
            withContext(Dispatchers.Main) {
                Toast.makeText(requireContext(), "Report saved offline, enqueueing sync...", Toast.LENGTH_SHORT).show()
                etDescription.setText("")
                etProgress.setText("")
                currentPhotoPath = null
                photoUri = null
                currentLocation = null
                enqueueSync()
            }
        }
    }

    private fun enqueueSync() {
        val constraints = androidx.work.Constraints.Builder()
            .setRequiredNetworkType(androidx.work.NetworkType.CONNECTED)
            .build()
        val workRequest = OneTimeWorkRequestBuilder<SyncWorker>()
            .setConstraints(constraints)
            .build()
        WorkManager.getInstance(requireContext()).enqueue(workRequest)
    }
}