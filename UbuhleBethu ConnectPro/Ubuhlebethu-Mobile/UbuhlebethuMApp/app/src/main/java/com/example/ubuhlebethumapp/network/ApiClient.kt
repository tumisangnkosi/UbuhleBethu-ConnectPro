package com.example.ubuhlebethumapp.network

import android.content.Context
import com.example.ubuhlebethumapp.BuildConfig
import okhttp3.Interceptor
import okhttp3.OkHttpClient
import okhttp3.logging.HttpLoggingInterceptor
import retrofit2.Retrofit
import retrofit2.converter.gson.GsonConverterFactory
import java.util.concurrent.TimeUnit

/**
 * Singleton Retrofit holder. Base URL comes from BuildConfig so builds point at
 * the web-hosted Render API server (https://connectproapi.onrender.com/).
 */
object ApiClient {

    @Volatile private var retrofit: Retrofit? = null
    @Volatile private var appContext: Context? = null

    fun init(context: Context) {
        appContext = context.applicationContext
    }

    private fun retrofit(context: Context): Retrofit {
        retrofit?.let { return it }
        synchronized(this) {
            retrofit?.let { return it }

            val logging = HttpLoggingInterceptor().apply {
                level = if (BuildConfig.DEBUG) {
                    HttpLoggingInterceptor.Level.BODY
                } else {
                    HttpLoggingInterceptor.Level.NONE
                }
            }

            val authInterceptor = Interceptor { chain ->
                val token = TokenStore.getToken(context)
                val request = if (!token.isNullOrBlank()) {
                    chain.request().newBuilder()
                        .addHeader("Authorization", "Bearer $token")
                        .build()
                } else {
                    chain.request()
                }
                chain.proceed(request)
            }

            val client = OkHttpClient.Builder()
                .addInterceptor(authInterceptor)
                .addInterceptor(logging)
                .connectTimeout(30, TimeUnit.SECONDS)
                .readTimeout(30, TimeUnit.SECONDS)
                .writeTimeout(30, TimeUnit.SECONDS)
                .build()

            val built = Retrofit.Builder()
                .baseUrl(BuildConfig.BASE_URL)   // must end with "/"
                .client(client)
                .addConverterFactory(GsonConverterFactory.create())
                .build()

            retrofit = built
            return built
        }
    }

    fun authService(context: Context): AuthService =
        retrofit(context).create(AuthService::class.java)

    fun siteReportService(context: Context): SiteReportService =
        retrofit(context).create(SiteReportService::class.java)

    fun officeService(context: Context): OfficeApiService =
        retrofit(context).create(OfficeApiService::class.java)

    fun attendanceService(context: Context): AttendanceService =
        retrofit(context).create(AttendanceService::class.java)
        
    fun aiService(context: Context): AiService =
        retrofit(context).create(AiService::class.java)

    fun expenseService(context: Context): ExpenseService =
        retrofit(context).create(ExpenseService::class.java)
        
    fun adminService(context: Context): AdminService =
        retrofit(context).create(AdminService::class.java)
}