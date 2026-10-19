# UbuhleBethu ConnectPro — Complete End-to-End System Audit, Flow Analysis & Code Review

**Document Version:** 2.0 (Definitive Full-Stack Audit)  
**Date:** October 2026  
**Auditors:** Senior Software Architect, Application Security Engineer, Full-Stack Code Auditor  
**Repository:** `UbuhleBethu ConnectPro`  
**Scope:** Full repository review including Backend API (`UbuhlebethuConnectPro.Api`), MVC Web App (`UbuhleBethu-WebApp`), Domain Core (`UbuhlebethuConnectPro.Core`), Infrastructure Layer (`UbuhlebethuConnectPro.Infrastructure`), and Android Native Mobile App (`UbuhleBethu ConnectPro/Ubuhlebethu-Mobile/UbuhlebethuMApp`).

---

## Table of Contents

1. [Executive Summary & Highest-Risk Findings](#1-executive-summary--highest-risk-findings)
2. [Architecture & System-Flow Map](#2-architecture--system-flow-map)
3. [User-Role/Action Matrix](#3-user-roleaction-matrix)
4. [API & Integration Map](#4-api--integration-map)
5. [Web vs Mobile Parity Review](#5-web-vs-mobile-parity-review)
6. [Redundancy & Inconsistency Register](#6-redundancy--inconsistency-register)
7. [Backend-Bypass & Client-Side Secret Exposure Findings](#7-backend-bypass--client-side-secret-exposure-findings)
8. [UI Control Audit Table (Web & Mobile)](#8-ui-control-audit-table-web--mobile)
9. [Error-Handling & Error-Message Audit Matrix](#9-error-handling--error-message-audit-matrix)
10. [Prioritized Remediation Roadmap](#10-prioritized-remediation-roadmap)

---

## 1. Executive Summary & Highest-Risk Findings

### 1.1 System Overview
UbuhleBethu ConnectPro is an enterprise-grade construction management and quotation tracking ecosystem composed of:
1. **REST API Service (`UbuhlebethuConnectPro.Api`)**: Built on ASP.NET Core (.NET 10), providing REST endpoints secured via JWT Bearer authentication, backed by Entity Framework Core with a Neon Serverless PostgreSQL database.
2. **Web Frontend (`UbuhleBethu-WebApp`)**: An ASP.NET Core (.NET 10) MVC application utilizing Razor views, cookie authentication, and a typed `ConnectProApiClient` that bridges session cookies to API bearer tokens.
3. **Native Mobile App (`UbuhlebethuMApp`)**: An Android Kotlin application utilizing Retrofit 2, Room DB (SQLite), AndroidX CameraX with Google ML Kit Barcode Scanning, and WorkManager for offline synchronization.
4. **Domain & Data Layers (`Core` and `Infrastructure`)**: Clean architecture libraries managing entity state machines, repository interfaces, AI abstractions (Gemini, Groq, Nvidia), and database migrations.

### 1.2 Highest-Risk Findings Matrix

| Finding ID | Severity | Category | Summary | Impact |
|---|---|---|---|---|
| **SEC-001** | **Critical** | Secret Exposure | **Plaintext Production Credentials Committed**: Neon PostgreSQL connection string with password, JWT symmetric signing key, Google Gemini API key, Groq API key, Nvidia NIM key, Backblaze B2 S3 keys, and default admin seed passwords committed in `appsettings.json` and C# code. | Complete database compromise, unauthorized AI quota exhaustion, data exfiltration from object storage. |
| **SEC-002** | **Critical** | Broken Access Control / Privilege Escalation | **Zero Role Checks in `UserApiController`**: Endpoints decorated only with `[Authorize(AuthenticationSchemes = "Bearer")]`. Any authenticated client or worker can change any user's role to Admin, reset admin passwords to `"TempPassword123!"`, deactivate accounts, and enumerate all user records. | Immediate global takeover of any account, full administrative compromise. |
| **ARCH-001** | **Critical** | System Crash / Broken Route | **Manager Dashboard 404 Crash**: `ConnectProApiClient.GetDashboardStats()` invokes `GET api/manager/dashboard`, but the backend route in `DashboardApiController` is `GET api/dashboard/stats`. Triggering the Executive/Manager dashboard throws an unhandled `HttpRequestException`. | Executive and Manager portals crash completely on load. |
| **ARCH-002** | **Critical** | Entity Framework Crash | **Unmapped EF Entity Query in `DashboardApiController`**: Calling `POST /api/dashboard/jobs/{id}` runs `_dbContext.Set<Job>().FindAsync(id)`. `Job` is a DTO/ViewModel and is not a registered `DbSet` in `ApplicationDbContext`, throwing `InvalidOperationException` and HTTP 500. | All job update operations crash the API. |
| **ARCH-003** | **High** | Client-Backend Desynchronization | **Missing Endpoints & Controller Placement Drift for Mobile App**: Android `TaskService.kt` calls `api/v1/tasks` (no controller exists). `ExpenseService.kt` and `AiService.kt` call endpoints hosted only in the WebApp process (port 5000) rather than the API process (port 7031). Scanned barcode tasks are silently marked as synced without transmitting to the server. | Mobile task tracking is completely non-functional; offline sync silently purges data. |
| **SEC-003** | **High** | Insecure Direct Object Reference (IDOR) | **Missing Ownership Checks on Business Entities**: `AttendanceApiController.Approve()` has no role validation; `CheckOut()` allows checking out any user; `InvoiceApiController.GetInvoice()` allows viewing any customer's financial records; `PaymentsApiController.UploadProof()` accepts uploads for any invoice ID. | Cross-tenant data leaks and unauthorized state manipulation. |
| **SEC-004** | **High** | Stored Cross-Site Scripting (XSS) | **Raw String Interpolation in HTML Generation**: `InvoiceApiController.RenderInvoiceHtml()` directly concatenates unencoded user inputs (`quote.ClientName`, `quote.Reference`, `quote.ProjectDescription`) into raw HTML documents. | Execution of malicious JavaScript in client browsers during invoice downloads/previews. |
| **ARCH-004** | **High** | Auth Token Expiry & Silent Disconnect | **Missing Token Refresh Interceptor**: Access tokens expire in 15 minutes. While refresh tokens are saved in session/local storage, neither WebApp nor Mobile has an interceptor that triggers `POST api/v1/auth/refresh`. Every 15 minutes, all API calls fail with 401. | Severe operational disruption; users are abruptly disconnected and forms fail silently. |
| **SEC-005** | **Medium** | Insecure Network Transport & Overly Permissive CORS | **Hardcoded Insecure HTTP & Allow-All CORS**: `LocationApiController.cs:42` queries OpenWeather over plain unencrypted `http://` using a hardcoded API key. `Api/Program.cs:47` enables `AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()`. | Man-in-the-middle credential theft and Cross-Origin abuse. |

---

## 2. Architecture & System-Flow Map

### 2.1 High-Level End-to-End Architecture

```mermaid
graph TB
    subgraph Clients ["Client Layer"]
        Browser["Desktop/Mobile Web Browser<br/>(Bootstrap 5, Vanilla JS)"]
        AndroidApp["Android Native App (Kotlin)<br/>(Retrofit 2, Room DB, WorkManager, CameraX)"]
    end

    subgraph WebServer ["Web Presentation Layer (Port 5000 / IIS Express)"]
        WebApp["ASP.NET Core MVC WebApp"]
        CookieAuth["Cookie Authentication (.AspNetCore.Cookies)"]
        SessionStore["Distributed / Memory Session (JWT & Refresh Token)"]
        ApiClient["ConnectProApiClient (Typed HttpClient)"]
        JwtHandler["JwtHandler (Bearer Header Attachment)"]
        LocalAiServices["WebApp Duplicate AI Services<br/>(Gemini, Groq, Nvidia)"]
    end

    subgraph ApiServer ["Core REST API Layer (Port 7031 / Render)"]
        ApiGateway["ASP.NET Core Web API"]
        JwtBearer["JWT Bearer Authentication Handler"]
        RateLimiter["Rate Limiting Middleware (Auth Endpoint Only)"]
        ApiControllers["API Controllers<br/>(Auth, Quotes, Office, Invoices, SiteReports, Attendance, Users, Payments)"]
        DomainServices["Domain Services<br/>(QuotationService, SiteReportService, ProjectService)"]
        ApiAiServices["API AI Services (CompositeAIService)"]
    end

    subgraph DataLayer ["Data & External Services"]
        EFCore["Entity Framework Core 10"]
        NeonDB[("Neon Serverless PostgreSQL<br/>(ApplicationDbContext)")]
        LocalDisk[("Server Local Storage<br/>(wwwroot/uploads)")]
        OpenWeather["OpenWeather Geocoding API (HTTP)"]
        GeminiCloud["Google Gemini AI API"]
        GroqCloud["Groq Cloud API"]
        NvidiaCloud["Nvidia NIM API"]
        BackblazeB2["Backblaze B2 S3 (Configured, Unused)"]
    end

    Browser -->|HTTP/HTTPS + Cookies| WebApp
    WebApp --> CookieAuth
    WebApp --> SessionStore
    WebApp --> ApiClient
    ApiClient --> JwtHandler
    JwtHandler -->|HTTPS + JWT Bearer| ApiGateway

    AndroidApp -->|HTTPS + JWT Bearer| ApiGateway
    AndroidApp -.->|404 Dead Call: Expenses/Chat| WebApp

    ApiGateway --> JwtBearer
    JwtBearer --> RateLimiter
    RateLimiter --> ApiControllers
    ApiControllers --> DomainServices
    DomainServices --> EFCore
    EFCore --> NeonDB

    ApiControllers -->|Local I/O| LocalDisk
    ApiControllers -->|Plain HTTP| OpenWeather
    ApiAiServices -->|HTTPS| GeminiCloud
    ApiAiServices -->|HTTPS| GroqCloud
    ApiAiServices -->|HTTPS| NvidiaCloud
    LocalAiServices -->|HTTPS| GeminiCloud
```

### 2.2 Detailed Authentication & Session Bridge Flow

```mermaid
sequenceDiagram
    autonumber
    actor User as User / Browser
    participant WebApp as WebApp (AccountController)
    participant Client as ConnectProApiClient
    participant ApiAuth as Api (AuthApiController)
    participant DB as Neon PostgreSQL (AspNetUsers)

    User->>WebApp: POST /Account/Login (Username, Password)
    WebApp->>Client: LoginAsync(req)
    Client->>ApiAuth: POST /api/v1/auth/login
    ApiAuth->>DB: CheckPasswordSignInAsync(user, pass)
    DB-->>ApiAuth: Succeeded
    ApiAuth->>ApiAuth: Generate JWT (15 min) & Refresh Token (7 days)
    ApiAuth->>DB: SetAuthenticationTokenAsync(RefreshToken)
    ApiAuth-->>Client: { token, refreshToken, roles, userName }
    Client-->>WebApp: LoginResponse
    WebApp->>WebApp: Session.SetString("JwtToken", token)
    WebApp->>WebApp: Session.SetString("RefreshToken", refreshToken)
    WebApp->>WebApp: HttpContext.SignInAsync(CookieAuth)
    WebApp-->>User: Set-Cookie: .AspNetCore.Cookies; Redirect to Dashboard

    Note over User, ApiAuth: Subsequent API Calls via WebApp
    User->>WebApp: GET /Dashboard/PendingQuotes
    WebApp->>Client: GetPendingQuotesAsync()
    Client->>Client: JwtHandler extracts "JwtToken" from Session
    Client->>ApiAuth: GET /api/office/pending-quotes [Bearer Token]
    ApiAuth-->>Client: 200 OK + JSON
    Client-->>WebApp: List<QuoteDto>
    WebApp-->>User: Rendered HTML Razor View
```

### 2.3 Quotation Approval & Atomic Side-Effect Sequence

```mermaid
sequenceDiagram
    autonumber
    actor OfficeUser as Office Staff / QS
    participant WebApp as QuotationController
    participant ApiOffice as OfficeApiController
    participant Service as QuotationService
    participant DB as ApplicationDbContext

    OfficeUser->>WebApp: POST /Quotation/Approve/{id}
    WebApp->>ApiOffice: POST /api/office/approve/{id}
    ApiOffice->>Service: ApproveQuoteAtomicAsync(id, approvedBy)
    Service->>DB: BeginTransactionAsync()
    Service->>DB: Update QuoteRequest (Status = "Approved")
    Service->>DB: Create Invoice (Status = "Issued", DueDate = Now + 14d)
    Service->>DB: Create Project (Status = "Active", Progress = 0%)
    Service->>DB: Create Notification (For Client: "Quote approved")
    Service->>DB: CommitTransactionAsync()
    Service-->>ApiOffice: QuoteApprovalResult { Quote, Invoice, Project }
    ApiOffice-->>WebApp: 200 OK
    WebApp-->>OfficeUser: Redirect to Details with Success Banner
```

---

## 3. User-Role/Action Matrix

This matrix maps every supported user role across all interface layers, API handlers, database mutations, and system side effects.

| Role | User Action | UI Screen / Route | API Endpoint Called | Backend Controller & Method | Database Reads / Writes | Side Effects & Notifications | Affected Entities / Users |
|---|---|---|---|---|---|---|---|
| **Client** | Register account | `/Account/Register` | `POST /api/v1/auth/register` | `AuthApiController.Register` | **W**: `AspNetUsers`, `AspNetUserRoles` (Role: "Client") | Generates JWT & Refresh token | Client account created |
| **Client** | Submit quotation request | `/Quotation/Create` | `POST /api/quotes` | `QuotesApiController.SubmitQuote` | **W**: `QuoteRequests` (Status: "Submitted"), `Notifications` | Notifies Office role of pending review | Office Staff, System Queue |
| **Client** | Track quotation status | `/Quotation/Track` or `/Quotation/Details/{id}` | `GET /api/quotes/track` or `GET /api/quotes/{id}` | `QuotesApiController.TrackQuote` / `GetQuote` | **R**: `QuoteRequests`, `Invoices` | None | Client |
| **Client** | View active projects | `/Dashboard/ClientPortal` | `GET /api/dashboard/jobs` | `DashboardApiController.GetJobs` | **R**: `Projects`, `Invoices` | None | Client |
| **Client** | Download invoice HTML | `/Invoice/Download/{id}` | `GET /api/invoices/{id}/html` | `InvoiceApiController.GetInvoiceHtml` | **R**: `Invoices`, `QuoteRequests` | Direct HTML file download stream | Client |
| **Client** | Upload payment receipt | `/Quotation/Payment` (API: `api/v1/payments/proof`) | `POST /api/v1/payments/proof` | `PaymentsApiController.UploadProof` | **W**: `Invoices` (Status: "PendingVerification"), Writes file to `wwwroot/uploads` | Notifies Admin/Office to verify payment | Office Staff, Finance |
| **Office Staff / QS** | View pending quote queue | `/Dashboard/PendingQuotes` | `GET /api/office/pending-quotes` | `OfficeApiController.GetPendingQuotes` | **R**: `QuoteRequests` (Status: Submitted, UnderReview) | None | Office Staff |
| **Office Staff / QS** | Generate AI draft estimate | `/Quotation/Details/{id}` (`GenerateDraft`) | `POST /api/office/generate-draft/{id}` | `OfficeApiController.GenerateDraftEstimate` | **R/W**: `QuoteRequests` (Updates `EstimatedBudget`, `Status`="UnderReview") | Calls external Gemini/Groq/Nvidia APIs | Client, Office Staff |
| **Office Staff / QS** | Approve quote & spawn jobs | `/Quotation/Details/{id}` (`Approve`) | `POST /api/office/approve/{id}` | `OfficeApiController.ApproveQuote` | **W**: `QuoteRequests`, `Invoices`, `Projects`, `Notifications` in atomic EF transaction | Notifies Client; creates project record | Client, Site Manager, Field Workers |
| **Office Staff / QS** | Send invoice to client | `/Quotation/Details/{id}` (`GenerateInvoice`) | `POST /api/office/send-invoice/{id}` | `OfficeApiController.SendInvoice` | **R**: `QuoteRequests` | **Stub only**: Returns `Ok(new { message = "Stub" })` | Client (no email sent) |
| **Manager / Executive** | View business KPIs | `/Dashboard/Index` or `/Dashboard/Executive` | `GET /api/dashboard/stats` | `DashboardApiController.GetDashboardStats` | **R**: `Projects`, `Invoices`, `QuoteRequests` | **Crashes via WebApp** due to route mismatch | Manager |
| **Manager / Executive** | Generate AI analytical summary | `/Dashboard/AIReport` | Direct WebApp DI `IAIService.AskAsync` | `DashboardController.GenerateAIReport` | **R**: Aggregated project statistics | Calls Gemini/Groq LLMs; bypasses backend API | Executive |
| **Admin** | Enumerate all user accounts | `/Admin/Index` | `GET /api/users` | `UserApiController.GetUsers` | **R**: `AspNetUsers`, `AspNetUserRoles` | **Vulnerability**: Any authenticated user can access | All system users |
| **Admin** | Edit user role assignments | `/Admin/EditRoles/{id}` | `POST /api/users/{id}/roles` | `UserApiController.UpdateUserRoles` | **W**: `AspNetUserRoles` | **Vulnerability**: Unaudited privilege escalation | Target User |
| **Admin** | Lockout / Deactivate user | `/Admin/Details/{id}` (`Deactivate`) | `POST /api/users/{id}/deactivate` | `UserApiController.DeactivateUser` | **W**: `AspNetUsers.LockoutEnd` | **Vulnerability**: Bypasses audit logging | Target User |
| **Admin** | Reset user password to default | `/Admin/Details/{id}` (`ResetPassword`) | `POST /api/users/{id}/reset-password` | `UserApiController.ResetPassword` | **W**: `AspNetUsers.PasswordHash` | Generates temp password `"TempPassword123!"` | Target User |
| **Site Manager (Mobile)** | Submit site progress report | Mobile: `SiteManagerFragment` | `POST /api/v1/sitereports` | `SiteReportsApiController.Create` | **W**: `SiteReports`, `Projects.ProgressPercent`, writes image to disk | Updates overall project completion % | Office, Executive |
| **Site Manager (Mobile)** | Capture site cost / expense | Mobile: `SiteManagerFragment` | `POST /api/v1/expenses` | `ExpenseApiController.SubmitExpense` (WebApp) | **W**: Static in-memory `_expenses` list | **Defect**: Fails with 404 when pointing to API server | Finance, Site Team |
| **Site Manager (Mobile)** | Assign task to field worker | Mobile: `SiteManagerFragment` | `POST /api/v1/tasks` | *(No backend controller exists)* | **W**: Local SQLite `AssignedTaskEntity` only | **Defect**: Never syncs to backend; fails 404 | Field Worker (isolated) |
| **Field Worker (Mobile)** | Clock-in / Start Shift | Mobile: `FieldWorkerFragment` | `POST /api/v1/attendance/check-in` | `AttendanceApiController.CheckIn` | **W**: `AttendanceRecords` (GPS lat/long, CheckIn time) | Records timestamp & location | Site Manager |
| **Field Worker (Mobile)** | Clock-out / End Shift | Mobile: `FieldWorkerFragment` | `POST /api/v1/attendance/check-out` | `AttendanceApiController.CheckOut` | **W**: `AttendanceRecords` (CheckOut time) | **Vulnerability**: No user ID verification | Site Manager |
| **Field Worker (Mobile)** | Scan material barcode | Mobile: `ScannerActivity` | Local Room DB → `SyncWorker` | *(No backend endpoint exists)* | **W**: Local SQLite `MaterialTask` | **Defect**: SyncWorker marks task "SYNCED" and deletes it without API call | Inventory, Site Manager |

---

## 4. API & Integration Map

### 4.1 Backend REST API Routing Table

| HTTP Verb | Route Path | Controller & Action | Authentication Scheme | Required Roles | Data Stores / External Services | Status / Verification |
|---|---|---|---|---|---|---|
| `POST` | `/api/v1/auth/login` | `AuthApiController.Login` | Anonymous | None (Rate limited: 5/min) | EF Core: `AspNetUsers` | Confirmed Functional |
| `POST` | `/api/v1/auth/register` | `AuthApiController.Register` | Anonymous | None (Rate limited: 5/min) | EF Core: `AspNetUsers`, `AspNetUserRoles` | Confirmed Functional |
| `POST` | `/api/v1/auth/refresh` | `AuthApiController.Refresh` | Anonymous | None | EF Core: `AspNetUserTokens` | Confirmed Functional |
| `POST` | `/api/v1/auth/logout` | `AuthApiController.Logout` | JWT Bearer | Authenticated | EF Core: `AspNetUserTokens` | Confirmed Functional |
| `GET` | `/api/quotes` | `QuotesApiController.GetMyQuotes` | JWT Bearer | Authenticated | EF Core: `QuoteRequests` | Confirmed Functional |
| `GET` | `/api/quotes/client/{username}` | `QuotesApiController.GetQuotesByClient` | JWT Bearer | Admin, SystemAdmin, Office, Self | EF Core: `QuoteRequests` | Confirmed Functional |
| `GET` | `/api/quotes/{id:guid}` | `QuotesApiController.GetQuote` | JWT Bearer | Admin, Office, Manager, Executive, Owner | EF Core: `QuoteRequests` | Confirmed Functional |
| `POST` | `/api/quotes` | `QuotesApiController.SubmitQuote` | Anonymous / JWT | None | EF Core: `QuoteRequests`, `Notifications` | Confirmed Functional |
| `GET` | `/api/quotes/track` | `QuotesApiController.TrackQuote` | Anonymous | None | EF Core: `QuoteRequests` | Confirmed Functional |
| `GET` | `/api/office/pending-quotes` | `OfficeApiController.GetPendingQuotes` | JWT Bearer | Authenticated (No Role Check) | EF Core: `QuoteRequests` | Confirmed Functional |
| `GET` | `/api/office/preview/{id}` | `OfficeApiController.PreviewQuote` | JWT Bearer | Authenticated (No Role Check) | EF Core: `QuoteRequests` | Confirmed Functional |
| `POST` | `/api/office/generate-draft/{id}` | `OfficeApiController.GenerateDraftEstimate` | JWT Bearer | Authenticated (No Role Check) | EF Core: `QuoteRequests`, External: Gemini/Groq | Confirmed Functional |
| `POST` | `/api/office/approve/{id}` | `OfficeApiController.ApproveQuote` | JWT Bearer | Authenticated (No Role Check) | EF Core: `QuoteRequests`, `Invoices`, `Projects` | Confirmed Functional |
| `POST` | `/api/office/send-invoice/{id}` | `OfficeApiController.SendInvoice` | JWT Bearer | Authenticated (No Role Check) | None | **Stub Only** |
| `GET` | `/api/dashboard/stats` | `DashboardApiController.GetDashboardStats` | JWT Bearer | Authenticated | EF Core: `Projects`, `Invoices`, `QuoteRequests` | Confirmed (Mismatch with WebApp) |
| `GET` | `/api/dashboard/jobs` | `DashboardApiController.GetJobs` | JWT Bearer | Authenticated | EF Core: `Projects`, `Invoices` | Confirmed Functional |
| `POST` | `/api/dashboard/jobs/{id}` | `DashboardApiController.UpdateJob` | JWT Bearer | Authenticated | EF Core: `_dbContext.Set<Job>()` | **Runtime Crash (HTTP 500)** |
| `GET` | `/api/invoices/{id}` | `InvoiceApiController.GetInvoice` | JWT Bearer | Authenticated (No IDOR Check) | EF Core: `Invoices` | Vulnerable (IDOR) |
| `GET` | `/api/invoices/{id}/html` | `InvoiceApiController.GetInvoiceHtml` | JWT Bearer | Authenticated (No IDOR Check) | EF Core: `Invoices`, `QuoteRequests` | Vulnerable (IDOR & XSS) |
| `GET` | `/api/v1/projects` | `SiteReportsApiController.Projects` | JWT Bearer | MobileWorker, FieldWorker, Manager, Admin | EF Core: `Projects` | Confirmed Functional |
| `GET` | `/api/v1/sitereports/mine` | `SiteReportsApiController.Mine` | JWT Bearer | MobileWorker, FieldWorker, Manager, Admin | EF Core: `SiteReports` | Confirmed Functional |
| `POST` | `/api/v1/sitereports` | `SiteReportsApiController.Create` | JWT Bearer | MobileWorker, FieldWorker, Manager, Admin | EF Core: `SiteReports`, Local File System | Confirmed Functional |
| `POST` | `/api/v1/attendance/check-in` | `AttendanceApiController.CheckIn` | JWT Bearer | Authenticated | EF Core: `AttendanceRecords` | Confirmed Functional |
| `POST` | `/api/v1/attendance/check-out` | `AttendanceApiController.CheckOut` | JWT Bearer | Authenticated (No Ownership Check) | EF Core: `AttendanceRecords` | Vulnerable (BOLA/IDOR) |
| `GET` | `/api/v1/attendance` | `AttendanceApiController.ListForProject` | JWT Bearer | Authenticated | EF Core: `AttendanceRecords` | Confirmed Functional |
| `PUT` | `/api/v1/attendance/{id}/approval` | `AttendanceApiController.Approve` | JWT Bearer | Authenticated (No Role Check) | EF Core: `AttendanceRecords` | Vulnerable (Privilege Bypass) |
| `GET` | `/api/v1/location/fallback` | `LocationApiController.Fallback` | JWT Bearer | Authenticated | External: OpenWeather Geocoding API | Vulnerable (Insecure HTTP & Leaked Key) |
| `POST` | `/api/v1/payments/proof` | `PaymentsApiController.UploadProof` | JWT Bearer | Admin, Office, Client | EF Core: `Invoices`, Local File System | Confirmed Functional |
| `POST` | `/api/v1/payments/verify` | `PaymentsApiController.VerifyPayment` | JWT Bearer | Admin, Office | EF Core: `Invoices`, `QuoteRequests` | Confirmed Functional |
| `GET` | `/api/v1/payments/status/{invoiceId}` | `PaymentsApiController.GetStatus` | JWT Bearer | Admin, Office, Client | EF Core: `Invoices` | Confirmed Functional |
| `GET` | `/api/users` | `UserApiController.GetUsers` | JWT Bearer | Authenticated (Missing Admin Role) | EF Core: `AspNetUsers`, `AspNetUserRoles` | Vulnerable (User Enumeration) |
| `POST` | `/api/users/{id}/roles` | `UserApiController.UpdateUserRoles` | JWT Bearer | Authenticated (Missing Admin Role) | EF Core: `AspNetUserRoles` | **Critical (Privilege Escalation)** |
| `POST` | `/api/users/{id}/reset-password` | `UserApiController.ResetPassword` | JWT Bearer | Authenticated (Missing Admin Role) | EF Core: `AspNetUsers` | **Critical (Account Takeover)** |
| `POST` | `/api/users/{id}/deactivate` | `UserApiController.DeactivateUser` | JWT Bearer | Authenticated (Missing Admin Role) | EF Core: `AspNetUsers.LockoutEnd` | Vulnerable (Denial of Service) |

---

## 5. Web vs Mobile Parity Review

### 5.1 Parity Analysis Matrix

| Business Capability | Web Presentation (`UbuhleBethu-WebApp`) | Android Client (`UbuhlebethuMApp`) | Architectural & Parity Gap Assessment |
|---|---|---|---|
| **User Authentication** | Cookie Auth (`.AspNetCore.Cookies`) backed by Session-cached JWT Bearer. | Native JWT Bearer token stored in encrypted `SharedPreferences` (`TokenStore`). | **Discrepancy**: Neither client handles token expiration (15-min lifetime). Both experience silent 401 connection loss without triggering the refresh token. |
| **Quotation Creation** | Complete Razor form with CSRF protection, HTML Sanitizer, and client validation. | None. Mobile app has no UI for creating quotations. | **Expected**: Quotations are customer-facing web capabilities. |
| **Quotation Approval** | Full interactive screen (`Quotation/Details`) for Office and Admin roles. | Declared in `OfficeApiService.kt`, but no UI fragments wire quote approvals. | **Mobile Dead Code**: Retrofit interface exists, but mobile app restricts logins to `FieldWorker` and `SiteManager`. |
| **Site Progress Reporting** | Read-only viewing via Project dashboards. | Full capture UI: GPS location tagging, camera photo capture, progress percentage, offline queue. | **Mobile Superiority**: Mobile app is the primary data producer for site progress. |
| **Attendance & Time Tracking** | No direct time-clock UI; viewable only via admin/database queries. | Complete Shift Clock-In/Clock-Out with GPS geofencing, daily project roster, and approval. | **Mobile Exclusive**: WebApp has no attendance interface. |
| **Material Tracking & Barcode**| None. | ML Kit barcode camera scanner (`ScannerActivity`), SQLite persistence (`MaterialTask`). | **Complete Backend Disconnect**: Backend has no barcode/materials endpoint. Mobile worker fakes sync by discarding items. |
| **Task Assignment & Tracking** | Projects tracked at macro level; no granular worker task board. | UI to assign tasks to workers (`SiteManagerFragment`), worker task list (`FieldWorkerFragment`). | **Missing Backend Endpoint**: Mobile calls `api/v1/tasks` which does not exist anywhere in ASP.NET Core API. |
| **Cost & Expense Logging** | No expense logging interface in WebApp UI. | Site cost capture UI with auto-approval and offline sync. | **Cross-Host Split**: `ExpenseApiController` exists only in WebApp (port 5000), while mobile connects to API (port 7031). |
| **AI Cost Estimation** | Integrated in Quotation flow via `CompositeAIService` (Gemini -> Nvidia -> Groq -> Rule-based). | Hardcoded mock fallback in `SiteManagerFragment.kt:229`: returns `"R 42,500.00"` on error. | **Mocked Behavior**: Mobile never receives real AI responses because AI endpoints are hosted on the WebApp host. |

---

## 6. Redundancy & Inconsistency Register

### 6.1 Codebase Archaeology & Duplicate Logic Registry

```
+------------------------------------------------------------------------------------------------------------------+
| REDUNDANCY REGISTER: UBUHLEBETHU CONNECTPRO                                                                      |
+----------+--------------------+-----------------------------------------------------+----------------------------+
| ID       | Category           | Locations                                           | Risk & Impact              |
+----------+--------------------+-----------------------------------------------------+----------------------------+
| RED-001  | Duplicate Models   | - UbuhlebethuConnectPro.Core\Models\*.cs            | Schema Drift: Different    |
|          |                    | - UbuhleBethu-WebApp\Models\*.cs                    | namespaces for same domain |
|          |                    |                                                     | models (QuoteRequest, etc) |
+----------+--------------------+-----------------------------------------------------+----------------------------+
| RED-002  | Duplicate Services | - UbuhlebethuConnectPro.Core\Services\AI\*.cs       | Dual Maintenance: AI logic |
|          |                    | - UbuhleBethu-WebApp\Services\AI\*.cs               | duplicated in both layers  |
+----------+--------------------+-----------------------------------------------------+----------------------------+
| RED-003  | Duplicate Options  | - UbuhlebethuConnectPro.Core\Options\*.cs           | Inconsistent API key       |
|          |                    | - UbuhleBethu-WebApp\Options\*.cs                   | binding during startup     |
+----------+--------------------+-----------------------------------------------------+----------------------------+
| RED-004  | Duplicate Seeder   | - UbuhlebethuConnectPro.Api\Data\DbSeeder.cs        | Database lock contention   |
|          |                    | - UbuhleBethu-WebApp\Data\DbSeeder.cs               | on concurrent startup      |
+----------+--------------------+-----------------------------------------------------+----------------------------+
| RED-005  | Unused Middleware  | - UbuhlebethuConnectPro.Api\Middleware\             | Dead Code: Error handler   |
|          |                    |   GlobalExceptionMiddleware.cs                      | never registered in Api    |
+----------+--------------------+-----------------------------------------------------+----------------------------+
| RED-006  | Circular Project   | - UbuhlebethuConnectPro.Api\                        | Architecture Violation:    |
|          | Reference          |   UbuhlebethuConnectPro.Api.csproj (line 29)        | Api project references     |
|          |                    |   references UbuhleBethu-WebApp.csproj              | WebApp presentation project|
+----------+--------------------+-----------------------------------------------------+----------------------------+
```

### 6.2 Narrative Analysis of Inconsistencies
1. **Namespace Corruption**: Entities inside `UbuhlebethuConnectPro.Core\Models` declare `namespace UbuhlebethuConnectPro.WebApp.Models;`. This indicates that the domain model was copied directly from the web project into the core library without namespace refactoring.
2. **Circular Dependency**: `UbuhlebethuConnectPro.Api.csproj` contains `<ProjectReference Include="..\UbuhleBethu-WebApp\UbuhleBethu-WebApp.csproj" />`. A backend API must never reference a frontend presentation project. This violates Clean Architecture principles and risks circular compilation locks.
3. **Route Versioning Inconsistency**: Routes across controllers alternate arbitrarily between `/api/v1/{resource}` (`AuthApiController`, `SiteReportsApiController`, `PaymentsApiController`, `AttendanceApiController`) and unversioned `/api/{resource}` (`UserApiController`, `QuotesApiController`, `OfficeApiController`, `InvoiceApiController`, `DashboardApiController`).
4. **State Machine Bypass**: `QuotationStateMachine` was implemented in `UbuhlebethuConnectPro.Core\Services\QuotationStateMachine.cs` to enforce transition invariants (`Draft` -> `Submitted` -> `UnderReview` -> `InternallyApproved` -> `Approved` -> `Invoiced` -> `Closed`). However, `OfficeApiController.ApproveQuote` bypasses this machine completely and directly sets `quote.Status = "Approved"`, permitting invalid state transitions.

---

## 7. Backend-Bypass & Client-Side Secret Exposure Findings

### 7.1 Confirmed Client-Side Secret Exposure

> [!CAUTION]
> The following production secrets were identified in plaintext within the committed source repository. All credentials must be revoked and rotated immediately.

| Vulnerability ID | Secret Type | File Location | Line Number | Redacted Evidence | Exposure Risk |
|---|---|---|---|---|---|
| **SEC-001.1** | PostgreSQL DB Password | `UbuhlebethuConnectPro.Api/appsettings.json` | 3 | `Host=ep-dark-bird-b1kvlfcb...;Password=npg_rXyE...;` | Total database takeover, modification, or wipeout. |
| **SEC-001.2** | JWT Signing Symmetric Key | `UbuhlebethuConnectPro.Api/appsettings.json` | 6 | `"Key": "uGOiXoITACM6JxFkWwy8ySzwYLdPuFRmpBtVpQ...="` | Forgery of arbitrary administrative JWT tokens. |
| **SEC-001.3** | Google Gemini API Key | `UbuhlebethuConnectPro.Api/appsettings.json` | 13 | `"ApiKey": "AQ.Ab8RN6LmqYvRG2HjruonV3Box6eIzsA5...` | Quota exhaustion, unauthorized LLM consumption. |
| **SEC-001.4** | Groq Cloud API Key | `UbuhlebethuConnectPro.Api/appsettings.json` | 17 | `"ApiKey": "gsk_5QnprTQPsu5Tu9PcmXohWGdyb3FY...` | Quota exhaustion, unauthorized LLM consumption. |
| **SEC-001.5** | Nvidia NIM API Key | `UbuhlebethuConnectPro.Api/appsettings.json` | 21 | `"ApiKey": "nvapi-Fh0URYZOFBYvFpffVFxo5RkQ...` | Quota exhaustion, unauthorized LLM consumption. |
| **SEC-001.6** | Backblaze B2 S3 Keys | `UbuhlebethuConnectPro.Api/appsettings.json` | 28-29 | `"AccessKeyId": "ed1df983...", "SecretAccessKey": "00594fa..."` | Unauthorized read/write to cloud storage buckets. |
| **SEC-001.7** | OpenWeather API Key | `LocationApiController.cs` | 36 | `private const string ApiKey = "baca5aa239e51b5c1b146511...` | Hardcoded in source code, transmitted over plain HTTP. |
| **SEC-001.8** | Default User Passwords | `DbSeeder.cs` | 46, 57 | `"St10461617"`, `"Admin123!"` | Default seed passwords committed directly to git. |

### 7.2 Backend-Bypass Analysis

#### Bypass 1: AI Chatbot & Report Generation Bypasses API Gateway
- **Expected Flow**: Browser -> WebApp -> API Gateway (`/api/v1/ai/chat`) -> Validation/Rate Limiting/Audit -> LLM API.
- **Actual Flow**: Browser -> WebApp MVC Controller -> Directly instantiates `CompositeAIService` -> Calls Gemini/Groq APIs directly from WebApp.
- **Vulnerability**: Bypasses API authentication, rate limiting, and audit logging.

#### Bypass 2: Android Mock Fallback Silently Conceals 404 Failures
- **Expected Flow**: Android App -> API Gateway (`/api/v1/chat/ask`) -> Real AI estimation -> Android UI.
- **Actual Flow**: Android App -> Calls API Gateway -> Receives HTTP 404 (because endpoint is hosted only on WebApp port 5000) -> Catches `Exception` -> Displays hardcoded fake string: `"✨ Gemini: Estimated cost is R 42,500.00"`.
- **Impact**: Field personnel and site managers receive fake cost estimations without knowing the backend call failed.

#### Bypass 3: Offline Barcode Scanning Drops Data Without Cloud Persistence
- **Expected Flow**: Barcode Scanned -> Saved to SQLite `MaterialTask` -> `SyncWorker` transmits to `POST /api/v1/materials` -> Database updated.
- **Actual Flow**: Barcode Scanned -> Saved to SQLite -> `SyncWorker` reads queue -> Executes:
  ```kotlin
  // Here we would call an api endpoint to sync materials. But since it's missing let's just mark it as synced to clear the queue
  val updated = task.copy(status = "SYNCED")
  dao.insertMaterialTask(updated)
  dao.deleteSyncQueueItemByEntityId(task.id)
  ```
- **Impact**: Materials scanned on construction sites are permanently lost and purged from the sync queue.

---

## 8. UI Control Audit Table (Web & Mobile)

### 8.1 WebApp Razor Views Interactive Control Audit

| View / Template | Control / Element | Target Action / Link | Wired? | Handler Exists? | Backend Route | Validated? | Crash-Safe? | Status / Verdict |
|---|---|---|---|---|---|---|---|---|
| `_Layout.cshtml` | Topbar Search | `<input id="topbarSearch">` | ❌ No | ❌ No JS handler | None | ❌ | ✅ | **Dead Element**: Completely unfunctional search bar. |
| `_Layout.cshtml` | Notification Bell Dropdown | `<div id="notificationsBell">` | ✅ Yes | ✅ Fetch unread | `GET /api/notifications/unread/{user}` | ❌ | ⚠️ Silent | Swallows errors in empty `catch {}` block. |
| `_Layout.cshtml` | Notification Item Click | `<div onclick="handleNotificationClick(...)">` | ✅ Yes | ❌ `POST /Notifications/MarkRead` | None | ❌ | ❌ | **Broken Link**: Targets non-existent MVC route. |
| `Dashboard/Index.cshtml` | Settings Dropdown Links | `<a href="/Dashboard/PlaceholderAction?name=Settings">` | ⚠️ Yes | ✅ Controller returns placeholder view | None | N/A | ✅ | **Placeholder**: Displays mockup banner to end-user. |
| `Dashboard/Index.cshtml` | Quick Action: Export CSV | `<a href="/Dashboard/ExportPlaceholder?type=Jobs">` | ⚠️ Yes | ✅ Controller generates fake CSV | None | N/A | ✅ | **Placeholder**: Returns hardcoded mock CSV data. |
| `Dashboard/Chatbot.cshtml` | Send Message Form | `<form asp-action="PlaceholderAction">` | ⚠️ Yes | ✅ MVC Placeholder handler | None | ❌ | ✅ | **Placeholder**: Message input is routed to a dummy stub. |
| `Quotation/Create.cshtml` | Submit Quote Button | `<button type="submit">` | ✅ Yes | ✅ `QuotationController.Create` | `POST /api/quotes` | ✅ CSRF + Sanitizer | ✅ | Functional |
| `Quotation/Details.cshtml` | Make Payment Button | `<a href="/Dashboard/PlaceholderAction?name=Payment">` | ⚠️ Yes | ✅ MVC Placeholder handler | None | N/A | ✅ | **Placeholder**: Critical payment flow is a dummy stub. |
| `Quotation/Details.cshtml` | Mark as Paid Button | `<a href="/Dashboard/PlaceholderAction?name=MarkPaid">` | ⚠️ Yes | ✅ MVC Placeholder handler | None | N/A | ✅ | **Placeholder**: Invoice settlement is a dummy stub. |
| `Quotation/Details.cshtml` | Reject Quote Button | `<a href="/Dashboard/PlaceholderAction?name=Reject">` | ⚠️ Yes | ✅ MVC Placeholder handler | None | N/A | ✅ | **Placeholder**: Quotation rejection is a dummy stub. |
| `Office/PendingQuotes.cshtml` | Review Quote Button | `<a href="/Office/PreviewQuote/@quote.Id">` | ✅ Yes | ❌ No MVC Action | None | ❌ | ❌ | **Broken Link (HTTP 404)**: `OfficeController` lacks `PreviewQuote`. |
| `Office/PendingQuotes.cshtml` | Send Invoice Form | `<form action="/Office/SendInvoice/@quote.Id">` | ✅ Yes | ❌ No MVC Action | None | ❌ | ❌ | **Broken Link (HTTP 404)**: `OfficeController` lacks `SendInvoice`. |
| `Admin/Details.cshtml` | Reset Password Button | `<form asp-action="ResetPassword">` | ✅ Yes | ✅ `AdminController.ResetPassword` | `POST /api/users/{id}/reset-password` | ✅ CSRF | ✅ | Functional (Security flaw SEC-002 applies). |

### 8.2 Android Native Mobile App UI Control Audit

| Fragment / Activity | UI Control ID | User Action | Wired? | Backend API Target | Validated? | Crash-Safe? | Status / Verdict |
|---|---|---|---|---|---|---|---|
| `LoginActivity` | `btnLogin` | Tap Login Button | ✅ Yes | `POST /api/v1/auth/login` | ✅ Client-side null check | ✅ | Functional |
| `FieldWorkerFragment`| `btnStartShift` | Tap Start Shift | ✅ Yes | `POST /api/v1/attendance/check-in` | ✅ GPS check | ✅ | Functional |
| `FieldWorkerFragment`| `btnFinishShift`| Tap Finish Shift | ✅ Yes | `POST /api/v1/attendance/check-out` | ❌ No check | ✅ | Functional (IDOR risk) |
| `FieldWorkerFragment`| `btnScanBarcode` | Tap Scan Barcode | ✅ Yes | `ScannerActivity` -> SQLite `MaterialTask` | ✅ | ✅ | **Sync Discard**: Items dropped by `SyncWorker`. |
| `SiteManagerFragment` | `btnAssignTask` | Tap Assign Task | ✅ Yes | `POST /api/v1/tasks` | ❌ | ⚠️ Fails | **Broken (HTTP 404)**: Backend task endpoint missing. |
| `SiteManagerFragment` | `btnAskGemini` | Tap Ask AI | ✅ Yes | `POST /api/v1/chat/ask` | ❌ | ⚠️ Fake | **Fake UI**: Catches 404 and renders hardcoded string. |
| `SiteManagerFragment` | `btnCaptureExpense`| Tap Capture Cost | ✅ Yes | `POST /api/v1/expenses` | ✅ Basic validation | ⚠️ Fails | **Host Mismatch (HTTP 404)**: Hosted on WebApp port. |

---

## 9. Error-Handling & Error-Message Audit Matrix

| Layer / Component | File & Line Reference | Mechanism | Observed Behavior | Defect / Risk | User Experience Impact |
|---|---|---|---|---|---|
| **API Global** | `UbuhlebethuConnectPro.Api/Middleware/GlobalExceptionMiddleware.cs` | Custom Middleware | **Never registered in `Api/Program.cs`**. | Dead code; unhandled exceptions fall back to ASP.NET Core default developer exception page or raw 500. | API consumers receive raw stack traces or empty 500 error bodies. |
| **WebApp Global** | `UbuhleBethu-WebApp/Middleware/GlobalExceptionMiddleware.cs:49` | Custom Middleware | Catches `HttpRequestException` with 401 and issues `context.Response.Redirect("/Account/Login")`. | Masks backend token failures; redirects users without explaining that the API session expired. | User is kicked to login screen with no error message. |
| **WebApp ApiClient** | `UbuhleBethu-WebApp/ApiClient/ConnectProApiClient.cs:222` | Typed Client Call | `await response.Content.ReadFromJsonAsync<DashboardStatsDto>()` without verifying `response.IsSuccessStatusCode`. | Throws unhandled `HttpRequestException` when API returns 404. | Complete page crash (HTTP 500) on `/Dashboard/Index` or `/Dashboard/Executive`. |
| **Mobile Network** | `ApiClient.kt:57-75` | OkHttpClient Builder | Disables SSL certificate validation in DEBUG mode (`trustAllCerts`, `hostnameVerifier { _, _ -> true }`). | Insecure transport in dev builds; risk of developer forgetting to toggle flag for production. | Man-in-the-middle vulnerability on local networks. |
| **Mobile Token** | `ApiClient.kt:38-48` | Interceptor | Appends token to Authorization header, but lacks an `Authenticator` or 401 response interceptor. | When 15-minute token expires, requests fail with 401. App continues making calls every 10s. | App enters continuous 401 loop; background polling hammers server. |
| **Mobile Sync** | `SyncWorker.kt:77-82` | WorkManager | Catches exception and deletes pending queue records without checking server acknowledgment. | Silent data loss. | Scanned materials and offline work items disappear forever. |
| **MVC Views** | `QuotationController.cs:64` | Controller Action | Generic `catch (Exception ex) { ModelState.AddModelError("", "Error creating quote"); }`. | Swallows specific validation failure details from the API. | User is told "Error creating quote" with zero actionable guidance. |

---

## 10. Prioritized Remediation Roadmap

```mermaid
graph TD
    P0["Phase 0: Immediate Security Containment (Day 1)"]
    P1["Phase 1: Critical Architecture & Auth Repairs (Days 2-3)"]
    P2["Phase 2: Mobile Service Alignment & Sync Repair (Days 4-5)"]
    P3["Phase 3: Code Cleanup & Dead Control Wiring (Days 6-7)"]

    P0 -->|Containment Verified| P1
    P1 -->|Core Services Stable| P2
    P2 -->|Parity Established| P3
```

### Phase 0: Immediate Security Containment (Day 1)
1. **Revoke and Rotate All Exposed Secrets**:
   - Invalidate the compromised Neon DB password and generate new connection credentials.
   - Rotate the JWT Symmetric Key; invalidate existing user tokens.
   - Regenerate Gemini, Groq, Nvidia, Backblaze B2, and OpenWeather API keys.
   - Move all secrets into environment variables or Secret Manager (`dotnet user-secrets`).
2. **Lock Down `UserApiController` with Role Authorizations**:
   - Add `[Authorize(Roles = "Admin,SystemAdmin")]` to `UserApiController`.
   - Remove plaintext temporary password return from `ResetPassword` response.
3. **Restrict CORS in `Api/Program.cs`**:
   - Replace `AllowAnyOrigin()` with an explicit whitelist of allowed web origins and mobile user-agents.

### Phase 1: Critical Architecture & Auth Repairs (Days 2-3)
1. **Repair Broken Manager Dashboard Route**:
   - In `DashboardApiController.cs`, change route from `[Route("api/dashboard")]` to `[Route("api/manager/dashboard")]` or update `ConnectProApiClient.cs:218` to query `api/dashboard/stats`.
2. **Fix Entity Framework Crash in `DashboardApiController`**:
   - Replace `_dbContext.Set<Job>()` with proper querying against `_dbContext.Projects`.
3. **Implement Token Refresh Interceptors**:
   - In WebApp: Update `JwtHandler.cs` to detect HTTP 401, call `POST /api/v1/auth/refresh`, and replay the failed request.
   - In Android: Add an OkHttp `Authenticator` in `ApiClient.kt` that calls `AuthService.refreshToken()` and retries.
4. **Register `GlobalExceptionMiddleware` in API Pipeline**:
   - Add `app.UseMiddleware<GlobalExceptionMiddleware>();` in `UbuhlebethuConnectPro.Api/Program.cs`.

### Phase 2: Mobile Service Alignment & Sync Repair (Days 4-5)
1. **Migrate Missing Controllers into `UbuhlebethuConnectPro.Api`**:
   - Move `ExpenseApiController.cs` from WebApp to API. Replace static in-memory list with an EF Core `Expenses` entity and `DbSet`.
   - Implement `TasksApiController.cs` in the API to serve `TaskService.kt` (`GET /api/v1/tasks`, `POST /api/v1/tasks`, `PUT /api/v1/tasks/{id}/complete`).
   - Move `AiApiController.cs` to API project; implement `suggest-quote` and `chat/ask` endpoints.
2. **Fix `SyncWorker.kt` Silent Discard**:
   - Create a backend endpoint `POST /api/v1/materials/sync`.
   - Update `SyncWorker.kt` to transmit `pendingMaterials` to the new endpoint and only purge the SQLite queue upon receiving HTTP 200 OK.
3. **Enforce Ownership Checks (Fix IDOR)**:
   - In `AttendanceApiController.cs`, verify that the caller is in role `SiteManager` or `Admin` before allowing attendance approval.
   - In `InvoiceApiController.cs`, restrict invoice viewing to the quote creator or users with `Office`/`Admin` roles.

### Phase 3: Code Cleanup & Dead Control Wiring (Days 6-7)
1. **Eliminate Redundant Code & Break Circular Reference**:
   - Remove `<ProjectReference Include="..\UbuhleBethu-WebApp\..." />` from `UbuhlebethuConnectPro.Api.csproj`.
   - Consolidate domain models into `UbuhlebethuConnectPro.Core.Models` and delete duplicate model files from `UbuhleBethu-WebApp/Models`.
   - Remove duplicate AI services and options classes from WebApp.
2. **Wire or Remove UI Placeholders**:
   - In `Quotation/Details.cshtml` and `Dashboard/Index.cshtml`, replace dummy links to `/Dashboard/PlaceholderAction` with actual functional handlers or disable the controls with informative tooltips.
   - Wire `TopBarSearch` and `handleNotificationClick` to active endpoints.