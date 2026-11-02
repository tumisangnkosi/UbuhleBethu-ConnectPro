# UbuhleBethu ConnectPro — Enterprise Construction & Site Management Platform

[![Platform](https://img.shields.io/badge/Platform-.NET%2010%20%7C%20Android%20Kotlin-blue.svg)](#technology-stack)
[![Database](https://img.shields.io/badge/Database-PostgreSQL%20(Neon)-green.svg)](#database--infrastructure)
[![AI Providers](https://img.shields.io/badge/AI-Google%20Gemini%20%7C%20Groq%20%7C%20NVIDIA-purple.svg)](#multi-model-ai-assistant)
[![Build Status](https://img.shields.io/badge/Tests-15%20Passing%20(100%25)-brightgreen.svg)](#automated-testing--quality-assurance)

> **UbuhleBethu ConnectPro** is an end-to-end enterprise solution purpose-built for South African construction, quantity surveying (QS), and field site operations. It bridges the entire construction lifecycle: client quotation requests, automated and manual quantity surveying, client digital sign-offs, synchronized invoicing, GPS-tagged site logs, real-time job metrics, multi-model AI assistant reasoning, and role-governed administration.

---

## Table of Contents

1. [Executive Summary & Purpose](#executive-summary--purpose)
2. [High-Level Architecture](#high-level-architecture)
3. [System Applications & Repository Structure](#system-applications--repository-structure)
4. [User Roles & Security Model](#user-roles--security-model)
5. [Core Features & Business Workflows](#core-features--business-workflows)
   - [Quotation & Invoicing Lifecycle](#1-quotation--invoicing-lifecycle)
   - [Project Management & Cascade Deletion](#2-project-management--cascade-deletion)
   - [Administrative Control & User Governance](#3-administrative-control--user-governance)
   - [Multi-Model AI Assistant Dock](#4-multi-model-ai-assistant-dock)
   - [Field Operations & Mobile Sync](#5-field-operations--mobile-sync)
6. [Technology Stack](#technology-stack)
7. [Environment Configuration & Secrets](#environment-configuration--secrets)
8. [Step-by-Step Running Guide](#step-by-step-running-guide)
   - [Running the Backend REST API](#1-running-the-backend-rest-api)
   - [Running the ASP.NET Core WebApp](#2-running-the-aspnet-core-webapp)
   - [Running the Android Mobile App](#3-running-the-android-mobile-app)
   - [Accessing Swagger / OpenAPI Documentation](#4-accessing-swagger--openapi-documentation)
9. [Role-by-Role User Guides & Tasks](#role-by-role-user-guides--tasks)
10. [Automated Testing & Quality Assurance](#automated-testing--quality-assurance)
11. [Troubleshooting & FAQ](#troubleshooting--faq)

---

## Executive Summary & Purpose

In the South African construction industry, communication gaps between site teams, office quantity surveyors, corporate management, and clients frequently result in budget creep, unrecorded variations, delayed invoicing, and compliance failures (e.g., NHBRC standards). 

**UbuhleBethu ConnectPro** unifies all stakeholders into one centralized, auditable ecosystem:
- **Clients** submit architectural scopes, inspect estimates, electronically approve quotes, and track real-time project progress and invoices.
- **Quantity Surveyors & Office Staff** generate line-item estimates, verify NHBRC compliance, review variation orders, and dispatch quotes with live currency support.
- **Site Managers & Field Workers** report daily progress, upload GPS-verified photos, scan materials, and clock in/out on site via the companion Android application.
- **Managers & Executives** monitor executive KPIs, oversee portfolio budgets, review and sign off quotes in a modern review suite, and manage project lifecycles.
- **System Administrators** manage users, assign multi-role privileges, perform audited hard deletes, issue temporary password resets with forced password changes across both web and mobile, and maintain audit logs.

---

## High-Level Architecture

The platform follows a decoupled, clean enterprise architecture with separation of concerns:

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                             CLIENT LAYER                                    │
│  ┌────────────────────────────────────┐  ┌───────────────────────────────┐  │
│  │   UbuhleBethu WebApp (MVC)         │  │   UbuhlebethuMApp (Android)   │  │
│  │   - Razor Views + Bootstrap 5      │  │   - Kotlin, Jetpack, Coroutine│  │
│  │   - Interactive Dashboards         │  │   - Material 3, Biometrics/GPS│  │
│  │   - Shrinkable AI Dock (KaTeX/MD)  │  │   - Forced Reset Workflow     │  │
│  └──────────────────┬─────────────────┘  └───────────────┬───────────────┘  │
└─────────────────────┼────────────────────────────────────┼──────────────────┘
                      │ Cookie / Proxy                     │ Bearer JWT
                      ▼                                    ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                          GATEWAY / API LAYER                                │
│  ┌───────────────────────────────────────────────────────────────────────┐  │
│  │                UbuhlebethuConnectPro.Api (.NET 10)                    │  │
│  │   - ASP.NET Core Web API with Dual Bindings (HTTP 5025 / HTTPS 7031)  │  │
│  │   - JWT Bearer Authentication & Role Authorization Policies           │  │
│  │   - Swashbuckle OpenAPI 2.x Documentation (/swagger)                  │  │
│  │   - Fixed-Window Rate Limiting & Global Exception Handling Middleware │  │
│  │   - Serilog Structured Rolling Diagnostics Logging                    │  │
│  └──────────────────────────────────┬────────────────────────────────────┘  │
└─────────────────────────────────────┼───────────────────────────────────────┘
                                      │
                      ┌───────────────┴───────────────┐
                      ▼                               ▼
┌──────────────────────────────────────┐  ┌───────────────────────────────────┐
│     DOMAIN & BUSINESS LOGIC          │  │     EXTERNAL SERVICES & CLOUD     │
│  ┌────────────────────────────────┐  │  │  ┌─────────────────────────────┐  │
│  │ UbuhlebethuConnectPro.Core     │  │  │  │ PostgreSQL Neon Database    │  │
│  │  - Domain Models & Entities    │  │  │  │  - EF Core 10, Migrations   │  │
│  │  - Repository Interfaces       │  │  │  │  - Soft-delete Global Filter│  │
│  │  - AI Service Interfaces       │  │  │  └─────────────────────────────┘  │
│  └────────────────┬───────────────┘  │  │  ┌─────────────────────────────┐  │
│                   ▼                  │  │  │ S3 Storage (Backblaze B2)   │  │
│  ┌────────────────────────────────┐  │  │  │  - Progress photos & docs   │  │
│  │ UbuhlebethuConnectPro.Infrastr.│  │  │  └─────────────────────────────┘  │
│  │  - PostgreSQL Implementations  │  │  │  ┌─────────────────────────────┐  │
│  │  - Brevo SMTP Notifications    │  │  │  │ AI Multi-Engine Gateway     │  │
│  │  - Live Exchange Rate Service  │  │  │  │  - Google Gemini 3.8 Flash  │  │
│  │  - S3 Storage Provider         │  │  │  │  - Groq Qwen 3.8 / Nvidia   │  │
│  └────────────────────────────────┘  │  │  └─────────────────────────────┘  │
└──────────────────────────────────────┘  └───────────────────────────────────┘
```

---

## System Applications & Repository Structure

The repository is structured into distinct, self-contained sub-projects:

```
insy7315-2026-final-project-st10450570/
├── README.md                                    # Root repository documentation (this file)
└── UbuhleBethu ConnectPro/
    ├── Ubuhlebethu-Web/                         # Web and Backend .NET Solution
    │   ├── UbuhleBethuConnectPro.Web.slnx       # Solution entry point
    │   │
    │   ├── UbuhlebethuConnectPro.Api/           # Backend REST API
    │   │   ├── Controllers/Api/                 # 21 REST API Controllers (Auth, Jobs, Users, AI, etc.)
    │   │   ├── Middleware/                      # Global exception handler & rate limiter
    │   │   ├── Data/                            # DbSeeder & Activity Stores
    │   │   ├── Program.cs                       # Kestrel pipeline, Swagger & JWT configuration
    │   │   └── appsettings.json                 # Connection strings, JWT options, S3 & AI secrets
    │   │
    │   ├── UbuhleBethu-WebApp/                  # ASP.NET Core MVC Web Application
    │   │   ├── Controllers/                     # MVC Controllers (Dashboard, Admin, Manager, etc.)
    │   │   ├── ApiClient/                       # Strongly typed HTTP client with JWT forwarding
    │   │   ├── Filters/                         # DynamicRoleRefreshFilter, Security headers
    │   │   ├── Views/                           # Modern Razor Views & Components
    │   │   │   ├── Admin/                       # User management, Edit User & Roles, Delete, Audit
    │   │   │   ├── Manager/                     # ReviewQuotes, Financial KPIs
    │   │   │   ├── Dashboard/                   # Office & QS Dashboard, details, batch delete
    │   │   │   ├── ProjectManagement/           # Dedicated project deletion & lifecycle tab
    │   │   │   └── Shared/                      # Navigation, Layout, AI Dock, Notification Bell
    │   │   └── wwwroot/                         # CSS variables, JS helpers (export-pdf.js, etc.)
    │   │
    │   ├── UbuhlebethuConnectPro.Core/          # Domain models, Enums, Interfaces, AI abstractions
    │   ├── UbuhlebethuConnectPro.Infrastructure/# Repositories, S3 Provider, Brevo SMTP, Currency Feed
    │   └── UbuhlebethuConnectPro.Tests/         # Automated unit & integration tests (xUnit, Moq)
    │
    └── Ubuhlebethu-Mobile/                      # Native Android Application
        ├── README.md                            # Mobile app specific documentation
        └── UbuhlebethuMApp/
            ├── app/src/main/java/               # Kotlin codebase
            │   ├── LoginActivity.kt             # Authentication & forced password reset interceptor
            │   ├── ChangePasswordActivity.kt    # Mandatory password change modal on first login
            │   ├── MainActivity.kt              # Role-adaptive bottom navigation container
            │   ├── model/                       # Data models & API contracts
            │   └── ui/                          # Role-specific fragments (Worker, Manager, QS, Admin)
            └── build.gradle.kts                 # Modern Kotlin DSL build configuration
```

---

## User Roles & Security Model

The system enforces strict Role-Based Access Control (RBAC) backed by ASP.NET Core Identity. The table below outlines the core permissions and access boundaries:

| Role Name | Description | Key Capabilities |
| :--- | :--- | :--- |
| **`Admin`** / **`SystemAdmin`** | System & Security Administrator | Full user management (create, combined Edit User & Roles, account deactivation/reactivation, permanent hard delete with audit reason), password reset with forced first-login change, full audit log inspection/export, Swagger endpoint access. *(Project deletion and project lifecycle management are strictly reserved for Managers).* |
| **`Manager`** / **`Management`** | Project & Operational Management | Exclusive access to dedicated Project Management tab (single & master select-all project deletion for current and past projects), dedicated Manager Review Quotes workflow (KPI cards, avatar pills, inline line-item breakdown, sign-off), portfolio finance tracking, AI strategic insights. |
| **`Executive`** | Executive Leadership | Read-only executive dashboard access, company-wide revenue & progress KPIs, portfolio risk assessments. |
| **`Office`** | Quantity Surveyor / Office Administrator | Quotation queue processing, AI drafting of estimates, quotation approval & issuing, 1:1 synchronized invoice generation, material tracking, and job updates. |
| **`Client`** | External Customer / Property Owner | Client portal access, quote request submission, digital quote sign-off/acceptance, invoice inspection, payment receipt downloads, live ZAR/USD/EUR currency conversions. |
| **`SiteManager`** | Site Manager / Foreman | Construction site reporting, logging daily progress %, GPS-tagged photo evidence upload, material delivery inspection, petty cash/expense tracking, site team shift management. |
| **`FieldWorker`** | Field Technician / Artisan (Mobile) | Native mobile shift management: start/finish shift (clock-in/clock-out) with timestamp and location validation, safety notifications. |

---

## Core Features & Business Workflows

### 1. Quotation & Invoicing Lifecycle
1. **Quote Request**: A `Client` specifies the building type, location, estimated budget, and scope.
2. **Estimation & Pricing**: An `Office` QS reviews the request, calculates material/labor costs (optionally using the AI cost estimator), and formalizes the quote.
3. **Manager Review**: The `Manager` accesses `/Manager/ReviewQuotes` to review the quote queue against executive KPIs (Volume, Accepted, Rejected), examine line items, and sign off.
4. **Client Digital Acceptance**: The client reviews the approved quote in `/Client/ReviewQuote` and submits their digital sign-off.
5. **Invoice Synchronization**: Upon approval and signature, an official invoice is generated whose **amount strictly matches the approved quotation** (1:1 financial integrity).

### 2. Project Management & Cascade Deletion
- **Dedicated Tab (`/ProjectManagement`)**: Accessible strictly to **`Manager`** and **`Management`** roles. (Administrators manage user identity, security, and audit logs; project lifecycle and deletion authority is strictly held by Operations Management).
- **Status Segmentation**: Filter between **All**, **Current**, and **Past** projects (based on completion status or 100% progress).
- **Master Select-All & Bulk Delete**: Select all visible projects with one click or choose individual items; a prominent "Delete Selected (N)" action activates.
- **Single-Item Delete**: Dedicated row-level delete buttons with instant confirmation modals.
- **Audit Logging**: Every deletion requires a recorded justification reason saved into the audit logs.
- **Automatic Metric Recalculation**: Thanks to global database query filters, deleting projects immediately updates progress percentages, active job counts, invoiced totals, and outstanding order book balances across every dashboard in real time.

### 3. Administrative Control & User Governance
- **Unified User Editing**: Edit User Profile and Edit Roles are unified into one seamless, clean action.
- **User Hard Delete**: Admins can permanently hard-delete a user (excluding their own account) after entering an audit justification reason on a dedicated confirmation page.
- **Password Reset with Forced First-Login Change**: When an admin resets a user password, the system generates a temporary credential (`TempPassword1!`). On both the Web and Mobile applications, the user is intercepted upon login and forced to enter and confirm a new, strong password before accessing any system features.

### 4. Multi-Model AI Assistant Dock
- Embedded shrinkable AI assistant floating dock at the bottom of the dashboard.
- Features minimize/expand toggles, Markdown rendering, and aligned financial metrics (Budget, Status, Expense).
- Powered by a composite AI service routing queries between:
  - **Google Gemini 3.8 Flash**
  - **Groq Qwen 3.8**
  - **NVIDIA Nemotron 3**
- Capable of querying active database jobs, extracting site report summaries, and answering quantity surveying estimation inquiries.

### 5. Field Operations & Mobile Sync
- Native Kotlin Android application providing dedicated, role-adaptive interfaces.
- Field workers clock in/out with GPS verification.
- Site managers log material deliveries, upload inspection photos to S3 cloud storage, and submit daily logs.

---

## Technology Stack

### Backend & Web (.NET 10)
- **Framework**: ASP.NET Core 10 (Web API + MVC)
- **Language**: C# 13 / .NET 10 SDK
- **Database ORM**: Entity Framework Core 10 (`Npgsql.EntityFrameworkCore.PostgreSQL`)
- **Database Engine**: PostgreSQL (Hosted on Neon Cloud)
- **Authentication**: ASP.NET Core Identity + JWT Bearer Tokens (`System.IdentityModel.Tokens.Jwt`)
- **API Documentation**: Swashbuckle OpenAPI 2.x (`Swashbuckle.AspNetCore` 10.3)
- **Logging**: Serilog with Daily File Rolling and Console Sinks
- **PDF & Export**: jsPDF + AutoTable client-side export, server-side CSV streaming

### Mobile (Android)
- **Language**: Kotlin 2.0+
- **Minimum SDK**: API 25 (Android 7.1 Nougat)
- **Target / Compile SDK**: API 35 / 37
- **UI Architecture**: Single-Activity Architecture, Jetpack Navigation, Material Design 3, View Binding
- **Asynchrony**: Kotlin Coroutines + Flow

---

## Environment Configuration & Secrets

Configuration files are located in `UbuhlebethuConnectPro.Api/appsettings.json` and `UbuhleBethu-WebApp/appsettings.json`. For local development, sensitive values may be overridden in `appsettings.Local.json` (git-ignored) or environment variables:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=your-neon-host.aws.neon.tech;Database=neondb;Username=neondb_owner;Password=your_password;SslMode=Require;"
  },
  "Jwt": {
    "Key": "uGOiXoITACM6JxFkWwy8ySzwYLdPuFRmpBtVpQeynpixD6rZ/+8M0qqipg2AD6qY",
    "Issuer": "UbuhlebethuConnectPro",
    "Audience": "UbuhlebethuConnectPro.Clients",
    "ExpiryMinutes": 60
  },
  "Api": {
    "BaseUrl": "https://localhost:7031"
  },
  "Gemini": {
    "ApiKey": "YOUR_GEMINI_API_KEY",
    "Model": "gemini-3.8-flash"
  },
  "Groq": {
    "ApiKey": "YOUR_GROQ_API_KEY",
    "Model": "qwen/qwen3.8-27b"
  },
  "Nvidia": {
    "ApiKey": "YOUR_NVIDIA_API_KEY",
    "Model": "nvidia/nemotron-3-super-120b-a12b"
  },
  "Storage": {
    "Provider": "s3",
    "ServiceUrl": "https://s3.us-east-005.backblazeb2.com",
    "Bucket": "ubuhlebethu",
    "AccessKeyId": "YOUR_B2_KEY_ID",
    "SecretAccessKey": "YOUR_B2_SECRET"
  }
}
```

---

## Step-by-Step Running Guide

### 1. Running the Backend REST API
Open a terminal in the API project folder:
```powershell
cd "UbuhleBethu ConnectPro/Ubuhlebethu-Web/UbuhlebethuConnectPro.Api"
dotnet restore
dotnet run --launch-profile https
```
- **Listening Endpoints**: `https://localhost:7031` and `http://0.0.0.0:5025`.
- **Database Migrations & Seed**: Automatic on startup.

### 2. Running the ASP.NET Core WebApp
In a second terminal window:
```powershell
cd "UbuhleBethu ConnectPro/Ubuhlebethu-Web/UbuhleBethu-WebApp"
dotnet restore
dotnet run
```
- Open your browser at: **`https://localhost:7139`** (or `http://localhost:5138`).

### 3. Running the Android Mobile App
1. Open **Android Studio**.
2. Select **Open an Existing Project** and choose `UbuhleBethu ConnectPro/Ubuhlebethu-Mobile/UbuhlebethuMApp`.
3. Allow Gradle to sync dependencies.
4. Select an Android Virtual Device (AVD running API 28+) or connect a physical phone via USB.
5. Click **Run 'app'** (`Shift + F10`).

### 4. Accessing Swagger / OpenAPI Documentation
Swagger UI is active and accessible via either:
- **API Server Direct**: `https://localhost:7031/swagger` (or `http://localhost:5025/swagger`)
- **WebApp Proxy**: `https://localhost:7139/swagger` (automatically forwards to API documentation)

---

## Role-by-Role User Guides & Tasks

### Default Demo Credentials
The database automatically seeds test accounts on the first run:

| Role | Username / Email | Password | Home URL |
| :--- | :--- | :--- | :--- |
| **System Admin** | `admin` (`admin@ubuhlebethu.co.za`) | `St10461617` (or `Admin123!`) | `/Admin/Index` |
| **Manager** | `manager` (`manager@ubuhlebethu.co.za`) | `St10461617` (or `Manager123!`) | `/Dashboard/Management` |
| **Office / QS** | `office` (`office@ubuhlebethu.co.za`) | `St10461617` (or `Office123!`) | `/Dashboard/Index` |
| **Client** | `client` (`client@ubuhlebethu.co.za`) | `St10461617` (or `Client123!`) | `/Dashboard/ClientPortal` |
| **Site Manager** | `site` (`sitemanager@ubuhlebethu.co.za`) | `St10461617` (or `SitePass2026`) | `/Dashboard/Index` |

---

## Automated Testing & Quality Assurance

The solution includes an extensive suite of automated integration and unit tests under `UbuhlebethuConnectPro.Tests`:
- **Identity & IDOR Tests**: Asserts that unauthorized clients cannot inspect or tamper with another client's quotation or invoice.
- **Admin Privilege Tests**: Validates role mutation safeguards and user hard delete constraints.
- **Swagger Generation Tests**: Confirms OpenAPI document compilation, unique schemaId resolution, and root route redirects.
- **Currency Service Tests**: Tests live exchange rate retrieval, API key fallback modes, and case-insensitive currency codes.

To execute the test suite:
```powershell
dotnet test "UbuhleBethu ConnectPro/Ubuhlebethu-Web/UbuhlebethuConnectPro.Tests/UbuhlebethuConnectPro.Tests.csproj" -c Release
```
**Results**: `Passed: 15, Failed: 0, Skipped: 0 (100% Success)`.

---

## Troubleshooting & FAQ

1. **Swagger returns 404 or connection refused?**
   - Ensure the API project is running on `https://localhost:7031` or `http://localhost:5025`. The WebApp automatically proxies `/swagger` requests to this address.
2. **"The user must change their password on first login"?**
   - If an admin reset the user's password, the account is flagged for mandatory password change. Enter the temporary password (`TempPassword1!`), and you will be automatically prompted to set a new password.
3. **Project metrics are not updating after deleting projects?**
   - Project deletion uses EF Core soft delete query filters. Ensure your database connection is active and refresh the dashboard; all progress %, order book values, and counts auto-adjust immediately.

---

*UbuhleBethu ConnectPro &copy; 2026. Developed for INSY7315 Final Project.*
