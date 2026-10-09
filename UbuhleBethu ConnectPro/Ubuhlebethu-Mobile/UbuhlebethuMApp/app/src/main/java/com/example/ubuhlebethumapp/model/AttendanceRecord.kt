package com.example.ubuhlebethumapp.model

data class AttendanceRecord(
    val workerName: String,
    val date: String,
    var isPresent: Boolean,
    val dailyRate: Double,
    var checkInTime: String = "Not Started",
    var checkOutTime: String = "Not Finished",
    val id: Int = 0
)