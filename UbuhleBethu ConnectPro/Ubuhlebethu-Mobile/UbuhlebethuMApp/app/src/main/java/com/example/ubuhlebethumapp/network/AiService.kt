package com.example.ubuhlebethumapp.network

import retrofit2.http.Body
import retrofit2.http.POST

interface AiService {
    @POST("api/v1/chat/ask")
    suspend fun askChatbot(@Body request: ChatAskRequest): ChatAskResponse

    @POST("api/v1/ai/estimate-materials")
    suspend fun estimateMaterials(@Body request: MaterialEstimateRequest): AiResponse

    @POST("api/v1/ai/suggest-quote")
    suspend fun suggestQuote(@Body request: QuoteSuggestionRequest): AiResponse
}

data class ChatAskRequest(val Question: String)
data class ChatAskResponse(val answer: String?, val suggestion: String? = null)

data class MaterialEstimateRequest(val materials: String)
data class QuoteSuggestionRequest(val context: String)
data class AiResponse(val suggestion: String)
