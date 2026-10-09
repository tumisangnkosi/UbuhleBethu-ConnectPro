using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.Core.Models.DTOs;
using UbuhlebethuConnectPro.WebApp.Models.DTOs;

namespace UbuhlebethuConnectPro.WebApp.ApiClient
{
    public class ConnectProApiClient : IConnectProApiClient
    {
        private readonly HttpClient _httpClient;

        public ConnectProApiClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<LoginResponse?> LoginAsync(LoginRequest request)
        {
            var response = await _httpClient.PostAsJsonAsync("api/v1/auth/login", request);
            if ((int)response.StatusCode == 423) 
            {
                throw new InvalidOperationException("LockedOut");
            }
            if (!response.IsSuccessStatusCode) return null;
            return (await response.Content.ReadFromJsonAsync<LoginResponse>());
        }

        public async Task<RefreshResponse> RefreshAsync(RefreshRequest request)
        {
            var response = await _httpClient.PostAsJsonAsync("api/v1/auth/refresh", request);
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<RefreshResponse>())!;
        }

        public async Task<List<QuoteDto>> GetQuotesAsync()
        {
            var response = await _httpClient.GetAsync("api/quotes");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<List<QuoteDto>>())!;
        }

        public async Task<QuoteDto?> GetQuoteAsync(Guid id)
        {
            var response = await _httpClient.GetAsync($"api/quotes/{id}");
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound || response.StatusCode == System.Net.HttpStatusCode.Forbidden) return null;
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return await response.Content.ReadFromJsonAsync<QuoteDto>();
        }

        public async Task<QuoteDto> CreateQuoteAsync(QuoteDtoForCreation quoteDto)
        {
            var response = await _httpClient.PostAsJsonAsync("api/quotes", quoteDto);
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<QuoteDto>())!;
        }

        public async Task<List<QuoteDto>> GetPendingQuotesAsync()
        {
            var response = await _httpClient.GetAsync("api/office/pending-quotes");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<List<QuoteDto>>())!;
        }

        public async Task<QuoteDto> GenerateDraftEstimateAsync(Guid id)
        {
            var response = await _httpClient.PostAsJsonAsync($"api/office/generate-draft/{id}", new { });
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<QuoteDto>())!;
        }

        public async Task<QuoteDto> ApproveQuoteAsync(Guid id)
        {
            var response = await _httpClient.PostAsJsonAsync($"api/office/approve/{id}", new { });
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<QuoteDto>())!;
        }

        public async Task<string> SendInvoiceAsync(Guid id)
        {
            var response = await _httpClient.PostAsJsonAsync($"api/office/send-invoice/{id}", new { });
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<string>())!;
        }

        public async Task<List<UserDto>> GetUsersAsync(string? search = null, string? role = null, int page = 1, int pageSize = 20)
        {
            var response = await _httpClient.GetAsync($"api/users?search={search ?? ""}&role={role ?? ""}&page={page}&pageSize={pageSize}");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<List<UserDto>>())!;
        }

        public async Task<UserDto> GetUserAsync(string id)
        {
            var response = await _httpClient.GetAsync($"api/users/{id}");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<UserDto>())!;
        }

        public async Task<UserDto> CreateUserAsync(CreateUserRequest request)
        {
            var response = await _httpClient.PostAsJsonAsync($"api/users", request);
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<UserDto>())!;
        }

        public async Task<UserDto> UpdateUserAsync(string id, UpdateUserRequest request)
        {
            var response = await _httpClient.PutAsJsonAsync($"api/users/{id}", request);
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<UserDto>())!;
        }

        public async Task<string> ResetPasswordAsync(string id, ResetPasswordRequest request)
        {
            var response = await _httpClient.PostAsJsonAsync($"api/users/{id}/reset-password", request);
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            var res = await response.Content.ReadFromJsonAsync<MessageResponse>();
            return res?.Message ?? "TempPassword123!";
        }

        public async Task ChangePasswordAsync(string id, ChangePasswordRequest request)
        {
            var response = await _httpClient.PostAsJsonAsync($"api/users/{id}/change-password", request);
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
        }

        public async Task DeactivateUserAsync(string id, DeactivateRequest request)
        {
            var response = await _httpClient.PostAsJsonAsync($"api/users/{id}/deactivate", request);
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
        }

        public async Task ReactivateUserAsync(string id, ReactivateRequest request)
        {
            var response = await _httpClient.PostAsJsonAsync($"api/users/{id}/reactivate", request);
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
        }

        public async Task<AuditLogsListDto> GetAuditLogsAsync(string? q = null, int page = 1, int pageSize = 20)
        {
            var response = await _httpClient.GetAsync($"api/audit?q={q ?? ""}&page={page}&pageSize={pageSize}");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<AuditLogsListDto>())!;
        }

        public async Task<AuditLogsListDto> GetAuditLogsByUserIdAsync(string userId, int page = 1, int pageSize = 20)
        {
            var response = await _httpClient.GetAsync($"api/audit/user/{userId}?page={page}&pageSize={pageSize}");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<AuditLogsListDto>())!;
        }

        public async Task<FileContentResult> ExportAuditLogsAsync(string? q = null)
        {
            var response = await _httpClient.GetAsync($"api/audit/export?q={q ?? ""}");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            var bytes = await response.Content.ReadAsByteArrayAsync();
            return new FileContentResult(bytes, "text/csv")
            {
                FileDownloadName = string.IsNullOrWhiteSpace(q)
                    ? "auditlogs.csv"
                    : $"auditlogs_filtered_{System.Net.WebUtility.UrlEncode(q)}.csv"
            };
        }

        public async Task<InvoiceDto> GetInvoice(Guid id)
        {
            var response = await _httpClient.GetAsync($"api/invoices/{id}");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<InvoiceDto>())!;
        }

        public async Task<FileContentResult> GetInvoiceHtml(Guid id)
        {
            var response = await _httpClient.GetAsync($"api/invoices/{id}/html");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            var bytes = await response.Content.ReadAsByteArrayAsync();
            return new FileContentResult(bytes, "text/html")
            {
                FileDownloadName = $"invoice_{id}.html"
            };
        }

        public async Task<ManagerDashboardViewModel> GetDashboardStats()
        {
            var response = await _httpClient.GetAsync("api/manager/dashboard");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<ManagerDashboardViewModel>())!;
        }

        public async Task<List<string>> GetUserRolesAsync(string id)
        {
            var response = await _httpClient.GetAsync($"api/users/{id}/roles");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            var jsonDoc = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            var currentRoles = jsonDoc.GetProperty("currentRoles").EnumerateArray().Select(x => x.GetString()!).ToList();
            return currentRoles;
        }

        public async Task UpdateUserRolesAsync(string id, UpdateUserRolesRequest request)
        {
            var response = await _httpClient.PostAsJsonAsync($"api/users/{id}/roles", request);
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
        }

        public async Task<List<UbuhlebethuConnectPro.WebApp.Models.Job>> GetJobsAsync()
        {
            var response = await _httpClient.GetAsync("api/dashboard/jobs");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<List<UbuhlebethuConnectPro.WebApp.Models.Job>>())!;
        }

        public async Task<List<UbuhlebethuConnectPro.WebApp.Models.QuoteRequest>> GetClientQuotesAsync(string username, DateTime? from, DateTime? to, string? status)
        {
            var url = $"api/quotes/client/{username}?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&status={status}";
            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<List<UbuhlebethuConnectPro.WebApp.Models.QuoteRequest>>())!;
        }

        public async Task<List<NotificationDto>> GetUnreadNotificationsAsync(string username)
        {
            var response = await _httpClient.GetAsync($"api/notifications/unread/{username}");
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
            return (await response.Content.ReadFromJsonAsync<List<NotificationDto>>())!;
        }

        public async Task MarkNotificationReadAsync(Guid id)
        {
            var response = await _httpClient.PostAsJsonAsync($"api/notifications/{id}/read", new { });
            if (!response.IsSuccessStatusCode) { var err = await response.Content.ReadAsStringAsync(); throw new Exception(err); }
        }
    }
}

