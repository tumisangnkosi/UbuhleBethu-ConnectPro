package com.example.ubuhlebethumapp.network

import com.example.ubuhlebethumapp.db.MaterialTask
import retrofit2.http.Body
import retrofit2.http.GET
import retrofit2.http.POST
import retrofit2.http.Query

interface MaterialsService {

    @GET("api/v1/materials")
    suspend fun getMaterials(@Query("projectId") projectId: String? = null): List<MaterialSyncPayload>

    @POST("api/v1/materials/sync")
    suspend fun syncMaterials(@Body items: List<MaterialSyncPayload>): MaterialSyncResponse
}

data class MaterialSyncPayload(
    val id: String,
    val projectId: String,
    val materialName: String,
    val barcode: String,
    val quantity: Int,
    val isScanned: Boolean
)

data class MaterialSyncResponse(
    val success: Boolean,
    val count: Int,
    val message: String? = null
)

fun MaterialTask.toSyncPayload(): MaterialSyncPayload =
    MaterialSyncPayload(
        id = this.id,
        projectId = this.projectId,
        materialName = this.materialName,
        barcode = this.barcode,
        quantity = this.quantity,
        isScanned = this.isScanned
    )
