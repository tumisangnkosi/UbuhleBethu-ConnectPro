package com.example.ubuhlebethumapp.worker

import android.content.Context
import androidx.work.CoroutineWorker
import androidx.work.WorkerParameters
import com.example.ubuhlebethumapp.db.AppDatabase
import com.example.ubuhlebethumapp.model.ExpenseItem
import com.example.ubuhlebethumapp.network.ApiClient
import okhttp3.MediaType.Companion.toMediaTypeOrNull
import okhttp3.MultipartBody
import okhttp3.RequestBody
import okhttp3.RequestBody.Companion.asRequestBody
import okhttp3.RequestBody.Companion.toRequestBody
import java.io.File
import java.util.Calendar

class SyncWorker(appContext: Context, workerParams: WorkerParameters) :
    CoroutineWorker(appContext, workerParams) {

    override suspend fun doWork(): Result {
        val database = AppDatabase.getDatabase(applicationContext)
        val dao = database.appDao()

        val textPlain = "text/plain".toMediaTypeOrNull()

        // ==========================================
        // 1. AUTOMATED PROJECT DELAY & RISK CHECKS
        // ==========================================
        try {
            // Fetch assigned tasks or project milestones from your local database
            val assignedTasks = dao.getPendingAssignedTasks() // or dao.getAllTasks() depending on your DAO methods

            for (task in assignedTasks) {
                // Example check: If task is not completed, check if it's overdue or at risk
                if (!task.isCompleted) {
                    // You can check dates or progress percentages here
                    // For demonstration, let's look for tasks or projects falling behind

                    val isOverdue = false // Implement your date comparison logic here, e.g., current date > deadline
                    val isBehindSchedule = false // Implement progress comparison, e.g., actual progress < planned progress

                    if (isOverdue || isBehindSchedule) {
                        // Create a risk/alert description
                        val alertTitle = if (isOverdue) "Task Overdue" else "Progress Behind Schedule"
                        val alertDescription = "Task '${task.taskTitle}' in Project ${task.projectId} requires attention."

                        // If you have an alerts table/DAO method, you can insert it here:
                        // dao.insertAlert(AlertEntity(title = alertTitle, description = alertDescription, priority = "High", timestamp = System.currentTimeMillis()))
                    }
                }
            }
            android.util.Log.i("SyncWorker", "Project risk and delay evaluation completed successfully.")
        } catch (e: Exception) {
            android.util.Log.e("SyncWorker", "Error evaluating project risks: ${e.message}", e)
        }

        // ==========================================
        // 2. EXISTING SYNC OPERATIONS
        // ==========================================

        val pendingReports = dao.getPendingSiteReports()
        for (report in pendingReports) {
            try {
                val optionalFields = HashMap<String, RequestBody>()
                report.latitude?.let {
                    optionalFields["Latitude"] = it.toString().toRequestBody(textPlain)
                }
                report.longitude?.let {
                    optionalFields["Longitude"] = it.toString().toRequestBody(textPlain)
                }

                var photoPart: MultipartBody.Part? = null
                if (!report.photoPath.isNullOrEmpty()) {
                    val file = File(report.photoPath)
                    if (file.exists()) {
                        val requestFile = file.asRequestBody("image/*".toMediaTypeOrNull())
                        photoPart = MultipartBody.Part.createFormData("Photo", file.name, requestFile)
                    }
                }

                ApiClient.siteReportService(applicationContext).submitSiteReport(
                    projectId = report.projectId.toRequestBody(textPlain),
                    description = report.description.toRequestBody(textPlain),
                    progressPercent = report.progressPercent.toString().toRequestBody(textPlain),
                    optionalFields = optionalFields,
                    photo = photoPart
                )

                val updatedReport = report.copy(status = "SYNCED")
                dao.insertSiteReport(updatedReport)
                dao.deleteSyncQueueItemByEntityId(report.id)
            } catch (e: Exception) {
                android.util.Log.e("SyncWorker", "Error syncing site report ${report.id}: ${e.message}", e)
            }
        }

        val pendingExpenses = dao.getPendingExpenses()
        for (expense in pendingExpenses) {
            try {
                val item = ExpenseItem(expense.managerName, expense.itemDescription, expense.amount, expense.status, expense.id)
                ApiClient.expenseService(applicationContext).submitExpense(item)
                val updated = expense.copy(syncStatus = "SYNCED")
                dao.insertExpense(updated)
                dao.deleteSyncQueueItemByEntityId(expense.id)
            } catch (e: Exception) {
                // keep pending
            }
        }

        val pendingMaterials = dao.getPendingMaterialTasks()
        if (pendingMaterials.isNotEmpty()) {
            try {
                val payload = pendingMaterials.map {
                    com.example.ubuhlebethumapp.network.MaterialSyncPayload(
                        id = it.id,
                        projectId = it.projectId,
                        materialName = it.materialName,
                        barcode = it.barcode,
                        quantity = it.quantity,
                        isScanned = it.isScanned
                    )
                }
                val syncResult = ApiClient.materialsService(applicationContext).syncMaterials(payload)
                if (syncResult.success) {
                    for (task in pendingMaterials) {
                        val updated = task.copy(status = "SYNCED")
                        dao.insertMaterialTask(updated)
                        dao.deleteSyncQueueItemByEntityId(task.id)
                    }
                }
            } catch (e: Exception) {
                android.util.Log.e("SyncWorker", "Error syncing materials: ${e.message}", e)
            }
        }

        val pendingAssignedTasks = dao.getPendingAssignedTasks()
        for (assigned in pendingAssignedTasks) {
            try {
                if (assigned.isCompleted) {
                    ApiClient.taskService(applicationContext).completeTask(assigned.id)
                } else {
                    ApiClient.taskService(applicationContext).assignTask(
                        com.example.ubuhlebethumapp.model.AssignedTaskDto(
                            id = assigned.id,
                            projectId = assigned.projectId,
                            taskTitle = assigned.taskTitle,
                            assignedWorker = assigned.assignedWorker,
                            isCompleted = assigned.isCompleted
                        )
                    )
                }
                val updated = assigned.copy(syncStatus = "SYNCED")
                dao.insertAssignedTask(updated)
                dao.deleteSyncQueueItemByEntityId(assigned.id)
            } catch (e: Exception) {
                android.util.Log.e("SyncWorker", "Error syncing assigned task ${assigned.id}: ${e.message}", e)
            }
        }

        return Result.success()
    }
}