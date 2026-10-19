using Serilog;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Identity;
using UbuhlebethuConnectPro.Core.Models;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using UbuhlebethuConnectPro.WebApp.Data;
using UbuhlebethuConnectPro.Core.Options;
using UbuhlebethuConnectPro.Core.Repositories;
using UbuhlebethuConnectPro.WebApp.Security;
using UbuhlebethuConnectPro.Core.Services;
using UbuhlebethuConnectPro.Core.Services.AI;
using UbuhlebethuConnectPro.Infrastructure.Services;
using UbuhlebethuConnectPro.Api.Middleware;



// Bootstrap Serilog
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/ubuhlebethu-api-.txt", rollingInterval: RollingInterval.Day)
    .CreateBootstrapLogger();

try
{
    Log.Information("Starting UbuhlebethuConnectPro API...");
    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File("logs/api-.txt", rollingInterval: RollingInterval.Day));

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(
            "http://localhost:5000",
            "https://localhost:5001",
            "http://localhost:5025",
            "https://localhost:7031",
            "http://localhost:5138",
            "https://localhost:7139",
            "https://ubuhlebethu-connectpro.onrender.com",
            "https://ubuhlebethuconnectpro.onrender.com"
        )
        .SetIsOriginAllowed(origin =>
        {
            if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
            {
                return uri.Host == "localhost" || uri.Host.EndsWith("onrender.com", StringComparison.OrdinalIgnoreCase);
            }
            return false;
        })
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials();
    });
});

// Rate Limiting
builder.Services.AddRateLimiter(options => {
    options.AddFixedWindowLimiter("auth", opt => {
        opt.PermitLimit = 5;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 0;
    });
});

// Configure EF Core
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found."));
    options.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
});

builder.Services.AddIdentityCore<ApplicationUser>(options => {
    options.Password.RequireNonAlphanumeric = false;
})
    .AddRoles<IdentityRole>()
    .AddSignInManager<SignInManager<ApplicationUser>>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// Repositories & Services
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IQuotationRepository, QuotationRepository>();
builder.Services.AddScoped<IInvoiceRepository, InvoiceRepository>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
            builder.Services.AddScoped<IProjectRepository, ProjectRepository>();
builder.Services.AddScoped<ISiteReportRepository, SiteReportRepository>();
builder.Services.AddScoped<ISiteReportService, SiteReportService>();
// Phase 3 DI
builder.Services.AddScoped<IInvoiceFactory, StandardInvoiceFactory>();
builder.Services.AddScoped<INotificationObserver, DbNotificationObserver>();
    builder.Services.AddScoped<IQuotationService>(provider => 
    {
        var service = new QuotationService(
            provider.GetRequiredService<IQuotationRepository>(),
            provider.GetRequiredService<IInvoiceRepository>(),
            provider.GetRequiredService<IInvoiceFactory>(),
            provider.GetRequiredService<IProjectRepository>()
        );
        service.AttachObserver(provider.GetRequiredService<INotificationObserver>());
        return service;
    });
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.Configure<UbuhlebethuConnectPro.Core.Options.GeminiOptions>(builder.Configuration.GetSection(UbuhlebethuConnectPro.Core.Options.GeminiOptions.Section));
builder.Services.Configure<UbuhlebethuConnectPro.Core.Options.GroqOptions>(builder.Configuration.GetSection(UbuhlebethuConnectPro.Core.Options.GroqOptions.Section));
builder.Services.Configure<UbuhlebethuConnectPro.Core.Options.NvidiaOptions>(builder.Configuration.GetSection(UbuhlebethuConnectPro.Core.Options.NvidiaOptions.Section));
builder.Services.AddHttpClient<UbuhlebethuConnectPro.Core.Services.AI.GeminiAIService>();
builder.Services.AddHttpClient<UbuhlebethuConnectPro.Core.Services.AI.GroqAIService>();
builder.Services.AddHttpClient<UbuhlebethuConnectPro.Core.Services.AI.NvidiaAIService>();
builder.Services.AddScoped<UbuhlebethuConnectPro.Core.Services.AI.IAIService, UbuhlebethuConnectPro.Core.Services.AI.CompositeAIService>();

// JWT Auth
var jwtKey = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("JWT Key not found in configuration.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };
    });

// Enforce HTTPS
if (!builder.Environment.IsDevelopment())
{
    builder.Services.AddHsts(options =>
    {
        options.Preload = true;
        options.IncludeSubDomains = true;
        options.MaxAge = TimeSpan.FromDays(365);
    });
}

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseCors();

app.UseRateLimiter();
// Automatically apply EF Migrations
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<UbuhlebethuConnectPro.WebApp.Data.ApplicationDbContext>();
    try
    {
        dbContext.Database.Migrate();
        Log.Information("Database migrations applied successfully.");
        await UbuhlebethuConnectPro.Api.Data.DbSeeder.SeedRolesAndUsersAsync(scope.ServiceProvider);
    }
    catch (Exception ex)
    {
        Log.Error(ex, "An error occurred while applying database migrations.");
    }
}

    app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
}
catch (Exception ex) when (ex.GetType().Name is not "StopTheHostException" and not "HostAbortedException")
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}









