package com.example.ubuhlebethumapp.model

import java.util.UUID

data class ExpenseItem(
    val managerName: String,
    val itemDescription: String,
    val amount: Double,
    var status: String = "PENDING",
    var id: String = UUID.randomUUID().toString(),
    val projectId: String = ""
)
