package com.example.ubuhlebethumapp.ui

import android.Manifest
import android.annotation.SuppressLint
import android.app.DatePickerDialog
import android.content.pm.PackageManager
import android.location.Location
import android.net.Uri
import android.os.Bundle
import android.os.Environment
import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.AdapterView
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
import com.example.ubuhlebethumapp.db.AssignedTaskEntity
import com.example.ubuhlebethumapp.db.SiteReportEntity
import com.example.ubuhlebethumapp.db.SyncQueueEntity
import com.example.ubuhlebethumapp.model.AssignedTaskDto
import com.example.ubuhlebethumapp.model.AttendanceRecord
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
import okhttp3.MediaType.Companion.toMediaTypeOrNull
import okhttp3.MultipartBody
import okhttp3.RequestBody
import okhttp3.RequestBody.Companion.asRequestBody
import okhttp3.RequestBody.Companion.toRequestBody
import java.io.File
import java.io.IOException
import java.text.SimpleDateFormat
import java.util.Calendar
import java.util.Date
import java.util.Locale
import java.util.UUID

class SiteManagerFragment : Fragment(), RefreshableData {

    private var loadedProjects: List<ProjectDto> = emptyList()
    private var selectedProjectId: String? = null
    private var currentPhotoPath: String? = null
    private var photoUri: Uri? = null
    private var currentLocation: Location? = null
    private lateinit var fusedLocationClient: FusedLocationProviderClient

    private lateinit var rvTrackTasks: RecyclerView
    private lateinit var rvAttendance: RecyclerView
    private lateinit var rvExpenses: RecyclerView
    private lateinit var tvAttendanceSelectedDate: TextView

    private var selectedAttendanceDate: String = SimpleDateFormat("yyyy-MM-dd", Locale.getDefault()).format(Date())
    private var allExpensesList = mutableListOf<ExpenseItem>()

    private val takePictureLauncher = registerForActivityResult(ActivityResultContracts.TakePicture()) { success ->
        if (success) {
            Toast.makeText(requireContext(), "Photo captured successfully", Toast.LENGTH_SHORT).show()
        } else {
            currentPhotoPath = null
            photoUri = null
            Toast.makeText(requireContext(), "Photo capture failed", Toast.LENGTH_SHORT).show()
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

        val spProjects          = view.findViewById<Spinner>(R.id.spProjectSelect)
        val tvProjectLoadStatus = view.findViewById<TextView>(R.id.tvProjectLoadStatus)
        val etDescription       = view.findViewById<TextInputEditText>(R.id.etReportDescription)
        val etProgress          = view.findViewById<TextInputEditText>(R.id.etReportProgress)
        val btnSubmit           = view.findViewById<Button>(R.id.btnSubmitSiteReport)

        val spWorkerSelect      = view.findViewById<Spinner>(R.id.spWorkerSelect)
        val etAssignTaskTitle   = view.findViewById<TextInputEditText>(R.id.etAssignTaskTitle)
        val btnAssignTask       = view.findViewById<Button>(R.id.btnAssignTask)
        rvTrackTasks            = view.findViewById(R.id.rvManagerTrackTasks)

        rvAttendance            = view.findViewById(R.id.rvManagerAttendance)
        rvExpenses              = view.findViewById(R.id.rvExpenses)
        tvAttendanceSelectedDate = view.findViewById(R.id.tvAttendanceSelectedDate)
        val btnSelectAttendanceDate = view.findViewById<Button>(R.id.btnSelectAttendanceDate)

        rvTrackTasks.layoutManager = LinearLayoutManager(requireContext())
        rvTrackTasks.adapter = TasksAdapter(emptyList()) {}

        rvAttendance.layoutManager = LinearLayoutManager(requireContext())
        rvAttendance.adapter = AttendanceAdapter(emptyList())

        rvExpenses.layoutManager = LinearLayoutManager(requireContext())

        tvAttendanceSelectedDate.text = "Selected Date: $selectedAttendanceDate"

        loadActiveProjects(spProjects, tvProjectLoadStatus)
        loadFieldWorkers(spWorkerSelect)
        loadTrackTasks()
        loadExpenses()

        spProjects.onItemSelectedListener = object : AdapterView.OnItemSelectedListener {
            override fun onItemSelected(parent: AdapterView<*>?, view: View?, position: Int, id: Long) {
                if (loadedProjects.isNotEmpty() && position in loadedProjects.indices) {
                    selectedProjectId = loadedProjects[position].id
                    filterExpensesBySelectedProject()
                    loadAttendanceForDate(selectedAttendanceDate)
                }
            }
            override fun onNothingSelected(parent: AdapterView<*>?) {}
        }

        btnSelectAttendanceDate.setOnClickListener {
            val calendar = Calendar.getInstance()
            val datePickerDialog = DatePickerDialog(
                requireContext(),
                { _, year, month, dayOfMonth ->
                    val cal = Calendar.getInstance()
                    cal.set(year, month, dayOfMonth)
                    selectedAttendanceDate = SimpleDateFormat("yyyy-MM-dd", Locale.getDefault()).format(cal.time)
                    tvAttendanceSelectedDate.text = "Selected Date: $selectedAttendanceDate"
                    loadAttendanceForDate(selectedAttendanceDate)
                },
                calendar.get(Calendar.YEAR),
                calendar.get(Calendar.MONTH),
                calendar.get(Calendar.DAY_OF_MONTH)
            )
            datePickerDialog.show()
        }

        btnAssignTask.setOnClickListener {
            val workerName = spWorkerSelect.selectedItem?.toString() ?: "Field Worker"
            val taskTitle = etAssignTaskTitle.text.toString().trim()

            if (taskTitle.isEmpty()) {
                Toast.makeText(requireContext(), "Please enter a task description", Toast.LENGTH_SHORT).show()
                return@setOnClickListener
            }

            val projectId = selectedProjectId ?: "proj1"

            val newTask = AssignedTaskEntity(
                id = UUID.randomUUID().toString(),
                projectId = projectId,
                taskTitle = taskTitle,
                assignedWorker = workerName,
                isCompleted = false
            )

            lifecycleScope.launch(Dispatchers.IO) {
                val ctx = context ?: return@launch
                val db = AppDatabase.getDatabase(ctx)
                db.appDao().insertAssignedTask(newTask)

                try {
                    ApiClient.taskService(ctx).assignTask(
                        AssignedTaskDto(newTask.id, newTask.projectId, newTask.taskTitle, newTask.assignedWorker, false)
                    )
                } catch (e: Exception) {}

                withContext(Dispatchers.Main) {
                    if (!isAdded) return@withContext
                    etAssignTaskTitle.setText("")
                    Toast.makeText(ctx, "Task assigned to $workerName!", Toast.LENGTH_SHORT).show()
                    loadTrackTasks()
                    enqueueSync()
                }
            }
        }

        btnSubmit.setOnClickListener {
            submitSiteReport(spProjects, etDescription, etProgress, btnSubmit)
        }

        view.findViewById<Button>(R.id.btnManagerUploadPhoto).setOnClickListener {
            if (ContextCompat.checkSelfPermission(requireContext(), Manifest.permission.ACCESS_FINE_LOCATION) == PackageManager.PERMISSION_GRANTED) {
                getLastLocation()
            } else {
                locationPermissionLauncher.launch(arrayOf(Manifest.permission.ACCESS_FINE_LOCATION, Manifest.permission.ACCESS_COARSE_LOCATION))
            }
            launchCamera()
        }

        val tvGemini = view.findViewById<TextView>(R.id.tvGeminiResponseManager)
        view.findViewById<Button>(R.id.btnAskGeminiManager).setOnClickListener {
            tvGemini.text = "Loading AI response..."
            lifecycleScope.launch {
                val ctx = context ?: return@launch
                try {
                    val response = ApiClient.aiService(ctx).askChatbot(
                        com.example.ubuhlebethumapp.network.ChatAskRequest("Provide a material cost breakdown and estimate for the active construction project.")
                    )
                    val resultText = response.answer ?: response.suggestion
                    if (!resultText.isNullOrBlank()) {
                        tvGemini.text = "✨ Gemini: $resultText"
                    } else {
                        tvGemini.text = "⚠️ AI estimate service temporarily unavailable. Please verify network or try again."
                    }
                } catch (e: Exception) {
                    tvGemini.text = "⚠️ AI estimate service temporarily unavailable. Please verify network or try again."
                }
            }
        }

        val etExpenseTitle  = view.findViewById<TextInputEditText>(R.id.etExpenseTitle)
        val etExpenseAmount = view.findViewById<TextInputEditText>(R.id.etExpenseAmount)
        val btnCaptureExpense = view.findViewById<Button>(R.id.btnCaptureExpense)

        btnCaptureExpense.setOnClickListener {
            val title = etExpenseTitle.text.toString().trim()
            val amountStr = etExpenseAmount.text.toString().trim()
            val amount = amountStr.toDoubleOrNull()

            if (title.isEmpty()) {
                Toast.makeText(requireContext(), "Please enter a cost description", Toast.LENGTH_SHORT).show()
                return@setOnClickListener
            }
            if (amount == null || amount <= 0) {
                Toast.makeText(requireContext(), "Please enter a valid cost amount", Toast.LENGTH_SHORT).show()
                return@setOnClickListener
            }

            val currentProjId = selectedProjectId ?: "proj1"

            val newExpense = ExpenseItem(
                managerName = "Site Manager",
                itemDescription = title,
                amount = amount,
                status = "APPROVED", // Auto-approved since Site Manager created it
                id = UUID.randomUUID().toString(),
                projectId = currentProjId
            )

            lifecycleScope.launch(Dispatchers.IO) {
                val ctx = context ?: return@launch
                val database = AppDatabase.getDatabase(ctx)
                val entity = com.example.ubuhlebethumapp.db.ExpenseEntity(
                    newExpense.id ?: UUID.randomUUID().toString(),
                    newExpense.managerName ?: "Site Manager",
                    newExpense.itemDescription ?: "",
                    newExpense.amount,
                    newExpense.status ?: "APPROVED",
                    newExpense.projectId ?: ""
                )
                database.appDao().insertExpense(entity)

                val syncItem = SyncQueueEntity(
                    entityType = "EXPENSE",
                    entityId = entity.id,
                    operation = "POST"
                )
                database.appDao().insertSyncQueueItem(syncItem)

                withContext(Dispatchers.Main) {
                    if (!isAdded) return@withContext
                    etExpenseTitle.setText("")
                    etExpenseAmount.setText("")
                    Toast.makeText(ctx, "Site cost captured (Auto-Approved)!", Toast.LENGTH_SHORT).show()
                    allExpensesList.add(0, newExpense)
                    filterExpensesBySelectedProject()
                    enqueueSync()
                }
            }
        }

        view.findViewById<Button>(R.id.btnLogoutSiteManager).setOnClickListener {
            (requireActivity() as MainActivity).performLogout()
        }
    }

    private fun loadExpenses() {
        lifecycleScope.launch {
            val ctx = context ?: return@launch
            try {
                val db = AppDatabase.getDatabase(ctx)
                val apiExpenses = try { ApiClient.expenseService(ctx).getExpenses() } catch(e: Exception) { emptyList<ExpenseItem>() }
                val localExpenses = db.appDao().getAllExpenses()

                val combined = if (apiExpenses.isNotEmpty()) {
                    apiExpenses
                } else {
                    localExpenses.map { ExpenseItem(it.managerName, it.itemDescription, it.amount, it.status, it.id, it.projectId) }
                }

                allExpensesList = combined.toMutableList()
                filterExpensesBySelectedProject()
            } catch (e: Exception) {}
        }
    }

    private fun filterExpensesBySelectedProject() {
        if (!isAdded || view == null || !::rvExpenses.isInitialized) return

        val filtered = if (selectedProjectId != null) {
            allExpensesList.filter { 
                it.projectId == selectedProjectId || it.projectId.isNullOrEmpty() 
            }
        } else {
            allExpensesList
        }

        val existingAdapter = rvExpenses.adapter as? ExpensesAdapter
        if (existingAdapter != null) {
            existingAdapter.updateList(filtered)
        } else {
            rvExpenses.adapter = ExpensesAdapter(filtered) { item ->
                lifecycleScope.launch(Dispatchers.IO) {
                    val ctx = context ?: return@launch
                    val database = AppDatabase.getDatabase(ctx)
                    val entity = com.example.ubuhlebethumapp.db.ExpenseEntity(
                        item.id ?: UUID.randomUUID().toString(),
                        item.managerName ?: "Site Manager",
                        item.itemDescription ?: "",
                        item.amount,
                        item.status ?: "PENDING",
                        item.projectId ?: ""
                    )
                    database.appDao().insertExpense(entity)

                    val syncItem = SyncQueueEntity(
                        entityType = "EXPENSE",
                        entityId = entity.id,
                        operation = "POST"
                    )
                    database.appDao().insertSyncQueueItem(syncItem)
                    withContext(Dispatchers.Main) {
                        enqueueSync()
                    }
                }
            }
        }
    }

    private fun loadAttendanceForDate(dateString: String) {
        lifecycleScope.launch {
            val ctx = context ?: return@launch
            try {
                val projId = selectedProjectId ?: ""
                val attendanceRes = ApiClient.attendanceService(ctx).listForProject(projId, dateString)
                val serverRecords = if (attendanceRes.isSuccessful) attendanceRes.body() ?: emptyList() else emptyList()

                val fieldWorkers = try { ApiClient.userService(ctx).getUsers("FieldWorker") } catch (e: Exception) { emptyList() }

                val finalAttendanceList = mutableListOf<AttendanceRecord>()

                if (fieldWorkers.isNotEmpty()) {
                    for (worker in fieldWorkers) {
                        val record = serverRecords.find {
                            val wName = it.workerName ?: ""
                            val uName = worker.userName ?: ""
                            val email = worker.email ?: ""
                            (wName.isNotBlank() && uName.isNotBlank() && wName.equals(uName, ignoreCase = true)) ||
                            (wName.isNotBlank() && email.isNotBlank() && wName.equals(email, ignoreCase = true))
                        }
                        if (record != null) {
                            finalAttendanceList.add(record)
                        } else {
                            finalAttendanceList.add(
                                AttendanceRecord(
                                    workerName = (worker.userName?.ifBlank { worker.email }) ?: worker.email ?: "Worker",
                                    date = dateString,
                                    isPresent = false
                                )
                            )
                        }
                    }
                } else {
                    finalAttendanceList.addAll(serverRecords)
                }

                if (!isAdded || view == null || !::rvAttendance.isInitialized) return@launch
                val existing = rvAttendance.adapter as? AttendanceAdapter
                if (existing != null) {
                    existing.updateList(finalAttendanceList)
                } else {
                    rvAttendance.adapter = AttendanceAdapter(finalAttendanceList)
                }
            } catch (e: Exception) {
                if (isAdded && ::rvAttendance.isInitialized) {
                    (rvAttendance.adapter as? AttendanceAdapter)?.updateList(emptyList())
                        ?: run { rvAttendance.adapter = AttendanceAdapter(emptyList()) }
                }
            }
        }
    }

    override fun refreshData() {
        if (!isAdded || view == null || !::rvExpenses.isInitialized || !::rvTrackTasks.isInitialized || !::rvAttendance.isInitialized) return
        lifecycleScope.launch {
            val spProjects = view?.findViewById<Spinner>(R.id.spProjectSelect)
            val tvProjectLoadStatus = view?.findViewById<TextView>(R.id.tvProjectLoadStatus)
            val spWorkerSelect = view?.findViewById<Spinner>(R.id.spWorkerSelect)

            if (spProjects != null && tvProjectLoadStatus != null) {
                loadActiveProjects(spProjects, tvProjectLoadStatus)
            }
            if (spWorkerSelect != null) {
                loadFieldWorkers(spWorkerSelect)
            }
            loadTrackTasks()
            loadExpenses()
            loadAttendanceForDate(selectedAttendanceDate)
            enqueueSync()
        }
    }

    private fun loadFieldWorkers(spinner: Spinner) {
        lifecycleScope.launch {
            val ctx = context ?: return@launch
            try {
                val previousSelectionIndex = spinner.selectedItemPosition
                val users = ApiClient.userService(ctx).getUsers("FieldWorker")
                val workerNames = users.map { (it.userName?.ifBlank { it.email }) ?: it.email ?: "Worker" }
                val displayList = if (workerNames.isNotEmpty()) workerNames else listOf("No field workers registered")
                
                spinner.adapter = ArrayAdapter(
                    ctx,
                    android.R.layout.simple_spinner_dropdown_item,
                    displayList
                )

                if (previousSelectionIndex in displayList.indices) {
                    spinner.setSelection(previousSelectionIndex, false)
                }
            } catch (e: Exception) {
                if (isAdded && spinner.adapter == null) {
                    spinner.adapter = ArrayAdapter(
                        ctx,
                        android.R.layout.simple_spinner_dropdown_item,
                        listOf("No field workers found")
                    )
                }
            }
        }
    }

    private fun loadTrackTasks() {
        lifecycleScope.launch(Dispatchers.IO) {
            val ctx = context ?: return@launch
            val db = AppDatabase.getDatabase(ctx)
            val tasks = db.appDao().getAllAssignedTasks()
            withContext(Dispatchers.Main) {
                if (!isAdded || view == null || !::rvTrackTasks.isInitialized) return@withContext
                val existing = rvTrackTasks.adapter as? TasksAdapter
                if (existing != null) {
                    existing.updateList(tasks)
                } else {
                    rvTrackTasks.adapter = TasksAdapter(tasks) { updated ->
                        lifecycleScope.launch(Dispatchers.IO) {
                            val innerCtx = context ?: return@launch
                            AppDatabase.getDatabase(innerCtx).appDao().insertAssignedTask(updated)
                        }
                    }
                }
            }
        }
    }

    private fun launchCamera() {
        try {
            val ctx = context ?: return
            val photoFile: File? = createImageFile()
            if (photoFile != null) {
                val photoURI: Uri = FileProvider.getUriForFile(
                    ctx,
                    "${ctx.packageName}.fileprovider",
                    photoFile
                )
                photoUri = photoURI
                takePictureLauncher.launch(photoURI)
            }
        } catch (ex: Exception) {
            currentPhotoPath = null
            photoUri = null
            Toast.makeText(context, "Camera unavailable on this device", Toast.LENGTH_SHORT).show()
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
        val ctx = context ?: return
        fusedLocationClient.lastLocation.addOnSuccessListener { location: Location? ->
            if (location != null) {
                currentLocation = location
                Toast.makeText(ctx, "GPS Acquired: ${String.format(Locale.getDefault(), "%.4f", location.latitude)}, ${String.format(Locale.getDefault(), "%.4f", location.longitude)}", Toast.LENGTH_SHORT).show()
            } else {
                fetchFallbackLocationFromApi()
            }
        }.addOnFailureListener {
            fetchFallbackLocationFromApi()
        }
    }

    private fun fetchFallbackLocationFromApi() {
        viewLifecycleOwner.lifecycleScope.launch {
            val ctx = context ?: return@launch
            try {
                val response = ApiClient.locationService(ctx).getFallbackLocation()
                val loc = Location("API").apply {
                    latitude = response.latitude
                    longitude = response.longitude
                }
                currentLocation = loc
                Toast.makeText(ctx, "GPS Acquired: ${String.format(Locale.getDefault(), "%.4f", response.latitude)}, ${String.format(Locale.getDefault(), "%.4f", response.longitude)}", Toast.LENGTH_SHORT).show()
            } catch (e: Exception) {
                Toast.makeText(ctx, "Location acquisition failed", Toast.LENGTH_SHORT).show()
            }
        }
    }

    private fun loadActiveProjects(spinner: Spinner, statusLabel: TextView) {
        lifecycleScope.launch {
            val ctx = context ?: return@launch
            try {
                val previousSelectedId = selectedProjectId
                val previousSelectionIndex = spinner.selectedItemPosition
                val projects = ApiClient.siteReportService(ctx).getActiveProjects()
                loadedProjects = projects

                if (!isAdded || view == null) return@launch
                if (projects.isEmpty()) {
                    statusLabel.text = "No active projects found on the server."
                    spinner.adapter = ArrayAdapter(
                        ctx,
                        android.R.layout.simple_spinner_dropdown_item,
                        listOf("No projects available")
                    )
                } else {
                    statusLabel.text = "${projects.size} active project(s) loaded"
                    val titles = projects.map { it.title }

                    spinner.adapter = ArrayAdapter(
                        ctx,
                        android.R.layout.simple_spinner_dropdown_item,
                        titles
                    )

                    val restoredIndex = projects.indexOfFirst { it.id == previousSelectedId }
                    if (restoredIndex != -1) {
                        spinner.setSelection(restoredIndex, false)
                    } else if (previousSelectionIndex in projects.indices) {
                        spinner.setSelection(previousSelectionIndex, false)
                    }
                }
            } catch (e: HttpException) {
                if (isAdded) statusLabel.text = "Couldn't load projects (${e.code()})"
            } catch (e: IOException) {
                if (isAdded) statusLabel.text = "Server unreachable — check the API is running"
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

        btnSubmit.isEnabled = false
        val capturedPhotoPath = currentPhotoPath
        val capturedLocation = currentLocation

        lifecycleScope.launch(Dispatchers.IO) {
            val ctx = context ?: return@launch
            val db = AppDatabase.getDatabase(ctx)

            // 1. Save locally first for offline resilience
            db.appDao().insertSiteReport(reportEntity)
            val syncItem = SyncQueueEntity(
                entityType = "SITE_REPORT",
                entityId = reportEntity.id,
                operation = "POST"
            )
            db.appDao().insertSyncQueueItem(syncItem)

            // 2. Attempt immediate online upload to the API
            var onlineSuccess = false
            try {
                val textPlain = "text/plain".toMediaTypeOrNull()
                val optionalFields = HashMap<String, RequestBody>()
                capturedLocation?.latitude?.let {
                    optionalFields["Latitude"] = it.toString().toRequestBody(textPlain)
                }
                capturedLocation?.longitude?.let {
                    optionalFields["Longitude"] = it.toString().toRequestBody(textPlain)
                }

                var photoPart: MultipartBody.Part? = null
                if (!capturedPhotoPath.isNullOrEmpty()) {
                    val file = File(capturedPhotoPath)
                    if (file.exists()) {
                        val requestFile = file.asRequestBody("image/*".toMediaTypeOrNull())
                        photoPart = MultipartBody.Part.createFormData("Photo", file.name, requestFile)
                    }
                }

                ApiClient.siteReportService(ctx).submitSiteReport(
                    projectId = reportEntity.projectId.toRequestBody(textPlain),
                    description = reportEntity.description.toRequestBody(textPlain),
                    progressPercent = reportEntity.progressPercent.toString().toRequestBody(textPlain),
                    optionalFields = optionalFields,
                    photo = photoPart
                )

                // Mark synced in local database
                db.appDao().insertSiteReport(reportEntity.copy(status = "SYNCED"))
                db.appDao().deleteSyncQueueItemByEntityId(reportEntity.id)
                onlineSuccess = true
            } catch (e: Exception) {
                // If direct network send fails, delegate to WorkManager background retry
                enqueueSync()
            }

            withContext(Dispatchers.Main) {
                if (!isAdded) return@withContext
                btnSubmit.isEnabled = true
                if (onlineSuccess) {
                    Toast.makeText(ctx, "✅ Progress ($progress%) and site report submitted directly!", Toast.LENGTH_SHORT).show()
                } else {
                    Toast.makeText(ctx, "📡 Saved offline (Network unreachable). Will sync automatically when connection restores.", Toast.LENGTH_LONG).show()
                }
                etDescription.setText("")
                etProgress.setText("")
                currentPhotoPath = null
                photoUri = null
                currentLocation = null

                if (onlineSuccess) {
                    val tvStatus = view?.findViewById<TextView>(R.id.tvProjectLoadStatus)
                    if (tvStatus != null) {
                        loadActiveProjects(spinner, tvStatus)
                    }
                }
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
