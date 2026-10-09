package com.example.ubuhlebethumapp.network

import retrofit2.http.Body
import retrofit2.http.POST

interface AiService {
    @POST("api/v1/ai/estimate-materials")
    suspend fun estimateMaterials(@Body request: MaterialEstimateRequest): AiResponse

    @POST("api/v1/ai/suggest-quote")
    suspend fun suggestQuote(@Body request: QuoteSuggestionRequest): AiResponse
}

data class MaterialEstimateRequest(val materials: String)
data class QuoteSuggestionRequest(val context: String)
data class AiResponse(val suggestion: String)
