package com.example.ubuhlebethumapp.network

import com.example.ubuhlebethumapp.model.LoginRequest
import com.example.ubuhlebethumapp.model.LoginResponse
import retrofit2.http.Body
import retrofit2.http.POST

interface AuthService {
    @POST("api/v1/auth/login")
    suspend fun login(@Body request: LoginRequest): LoginResponse
}