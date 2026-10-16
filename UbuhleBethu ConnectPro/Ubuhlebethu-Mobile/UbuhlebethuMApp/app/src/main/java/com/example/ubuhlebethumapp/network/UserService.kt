package com.example.ubuhlebethumapp.network

import retrofit2.http.GET
import retrofit2.http.Query

interface UserService {
    @GET("api/users")
    suspend fun getUsers(@Query("role") role: String? = null): List<UserDto>
}

data class UserDto(
    val id: String,
    val userName: String,
    val email: String,
    val roles: List<String> = emptyList()
)
