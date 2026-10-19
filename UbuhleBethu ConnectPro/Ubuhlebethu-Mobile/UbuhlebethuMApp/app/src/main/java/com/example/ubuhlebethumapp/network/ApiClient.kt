package com.example.ubuhlebethumapp.network

import android.content.Context
import com.example.ubuhlebethumapp.BuildConfig
import com.google.gson.Gson
import okhttp3.Authenticator
import okhttp3.Interceptor
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import okhttp3.Response
import okhttp3.Route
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
    private val refreshLock = Any()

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
                        .header("Authorization", "Bearer $token")
                        .build()
                } else {
                    chain.request()
                }
                chain.proceed(request)
            }

            // Authenticator to handle 401 Unauthorized responses and refresh tokens
            val tokenAuthenticator = Authenticator { _, response ->
                // Avoid infinite refresh loops: if request was already retried or was to auth endpoints, bail out
                val path = response.request.url.encodedPath
                if (path.contains("/auth/login") || path.contains("/auth/refresh")) {
                    return@Authenticator null
                }
                if (responseCount(response) >= 2) {
                    return@Authenticator null
                }

                synchronized(refreshLock) {
                    val currentToken = TokenStore.getToken(context)
                    val currentRefreshToken = TokenStore.getRefreshToken(context)

                    if (currentRefreshToken.isNullOrBlank() || currentToken.isNullOrBlank()) {
                        TokenStore.clearTokens(context)
                        return@Authenticator null
                    }

                    // Check if another concurrent thread already refreshed the token
                    val requestAuthHeader = response.request.header("Authorization")
                    if (requestAuthHeader != null && requestAuthHeader != "Bearer $currentToken") {
                        // Token was already refreshed by another call, retry with new token
                        return@Authenticator response.request.newBuilder()
                            .header("Authorization", "Bearer $currentToken")
                            .build()
                    }

                    // Perform synchronous refresh call directly via raw HTTP to prevent re-entrant interceptors
                    val refreshPayload = Gson().toJson(RefreshRequest(token = currentToken, refreshToken = currentRefreshToken))
                    val refreshRequest = Request.Builder()
                        .url(BuildConfig.BASE_URL.trimEnd('/') + "/api/v1/auth/refresh")
                        .post(refreshPayload.toRequestBody("application/json; charset=utf-8".toMediaType()))
                        .build()

                    try {
                        val baseClient = getDirectHttpClient()
                        val refreshResponse = baseClient.newCall(refreshRequest).execute()

                        if (refreshResponse.isSuccessful) {
                            val bodyString = refreshResponse.body?.string()
                            val refreshed = Gson().fromJson(bodyString, RefreshResponse::class.java)

                            if (refreshed != null && refreshed.token.isNotBlank()) {
                                TokenStore.saveTokens(
                                    context,
                                    refreshed.token,
                                    refreshed.refreshToken.ifBlank { currentRefreshToken }
                                )

                                return@Authenticator response.request.newBuilder()
                                    .header("Authorization", "Bearer ${refreshed.token}")
                                    .build()
                            }
                        }

                        // Refresh failed or unauthorized - clear tokens
                        TokenStore.clearTokens(context)
                        return@Authenticator null
                    } catch (e: Exception) {
                        return@Authenticator null
                    }
                }
            }

            val builder = OkHttpClient.Builder()
                .addInterceptor(authInterceptor)
                .authenticator(tokenAuthenticator)
                .addInterceptor(logging)
                .connectTimeout(30, TimeUnit.SECONDS)
                .readTimeout(30, TimeUnit.SECONDS)
                .writeTimeout(30, TimeUnit.SECONDS)

            // Configure SSL for local development (ASP.NET Core dev certs on localhost)
            configureSslForLocalhost(builder)

            val client = builder.build()

            val built = Retrofit.Builder()
                .baseUrl(BuildConfig.BASE_URL)   // must end with "/"
                .client(client)
                .addConverterFactory(GsonConverterFactory.create())
                .build()

            retrofit = built
            return built
        }
    }

    private fun responseCount(response: Response): Int {
        var result = 1
        var prior = response.priorResponse
        while (prior != null) {
            result++
            prior = prior.priorResponse
        }
        return result
    }

    private fun getDirectHttpClient(): OkHttpClient {
        val b = OkHttpClient.Builder()
            .connectTimeout(15, TimeUnit.SECONDS)
            .readTimeout(15, TimeUnit.SECONDS)
        configureSslForLocalhost(b)
        return b.build()
    }

    /**
     * Configures SSL to trust self-signed certificates ONLY for localhost development.
     * This is safe for local development with ASP.NET Core dev certificates.
     * Does NOT disable certificate validation for production URLs.
     */
    private fun configureSslForLocalhost(builder: OkHttpClient.Builder) {
        if (BuildConfig.DEBUG) {
            try {
                val trustAllCerts = arrayOf<javax.net.ssl.TrustManager>(
                    object : javax.net.ssl.X509TrustManager {
                        override fun checkClientTrusted(chain: Array<out java.security.cert.X509Certificate>?, authType: String?) {}
                        override fun checkServerTrusted(chain: Array<out java.security.cert.X509Certificate>?, authType: String?) {}
                        override fun getAcceptedIssuers(): Array<java.security.cert.X509Certificate> = arrayOf()
                    }
                )
                val sslContext = javax.net.ssl.SSLContext.getInstance("SSL")
                sslContext.init(null, trustAllCerts, java.security.SecureRandom())

                // Only bypass certificate validation for localhost/emulator addresses
                builder.sslSocketFactory(sslContext.socketFactory, trustAllCerts[0] as javax.net.ssl.X509TrustManager)
                builder.hostnameVerifier { hostname, session ->
                    // Allow localhost, 10.0.2.2 (Android emulator localhost), and 127.0.0.1
                    hostname == "localhost" || hostname == "10.0.2.2" || hostname == "127.0.0.1" || hostname == "::1"
                }
            } catch (e: Exception) {
                // Ignore SSL configuration errors in debug
            }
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

    fun taskService(context: Context): TaskService =
        retrofit(context).create(TaskService::class.java)

    fun userService(context: Context): UserService =
        retrofit(context).create(UserService::class.java)

    fun locationService(context: Context): LocationService =
        retrofit(context).create(LocationService::class.java)

    fun materialsService(context: Context): MaterialsService =
        retrofit(context).create(MaterialsService::class.java)
}