using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Api.Filters;
using NextGenBytes.ERP.Api.Hubs;
using NextGenBytes.ERP.Api.Middleware;
using NextGenBytes.ERP.Api;
using NextGenBytes.ERP.Application;
using NextGenBytes.ERP.Application.Common.Options;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

if (!builder.Environment.IsProduction() && !builder.Environment.IsEnvironment("Testing"))
{
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
}

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    if (builder.Configuration.GetValue<bool>("ReverseProxy:TrustAllProxies"))
    {
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    }
});

builder.Services.Configure<ModuleOptions>(
    builder.Configuration.GetSection(ModuleOptions.SectionName));
builder.Services.PostConfigure<ModuleOptions>(options =>
{
    if (TryGetBoolSetting(builder.Configuration, "ENABLE_PAYROLL", out var payroll))
        options.Payroll = payroll;
    if (TryGetBoolSetting(builder.Configuration, "ENABLE_INVENTORY", out var inventory))
        options.Inventory = inventory;
    if (TryGetBoolSetting(builder.Configuration, "ENABLE_DEFINITIONS", out var definitions))
        options.Definitions = definitions;
    if (TryGetBoolSetting(builder.Configuration, "ENABLE_SALES_ORDERS", out var salesOrders))
        options.SalesOrders = salesOrders;
    if (TryGetBoolSetting(builder.Configuration, "ENABLE_PURCHASES", out var purchases))
        options.Purchases = purchases;
    if (TryGetBoolSetting(builder.Configuration, "ENABLE_AUDIT_LOGS", out var auditLogs))
        options.AuditLogs = auditLogs;
    if (TryGetBoolSetting(builder.Configuration, "ENABLE_ADMINISTRATION", out var administration))
        options.Administration = administration;
    if (TryGetBoolSetting(builder.Configuration, "ENABLE_PRODUCTION", out var production))
        options.Production = production;
});

static bool TryGetBoolSetting(IConfiguration config, string key, out bool value)
{
    var raw = config[key];
    return bool.TryParse(raw, out value);
}
builder.Services.Configure<CompanyOptions>(
    builder.Configuration.GetSection(CompanyOptions.SectionName));

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddControllers(options =>
    {
        options.Filters.Add<FluentValidationFilter>();
        options.Filters.Add<EnvelopeResultFilter>();
    });

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});

builder.Services.AddSignalR();
builder.Services.AddSingleton<ILiveAttendanceNotifier, LiveAttendanceNotifier>();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
if ((allowedOrigins == null || allowedOrigins.Length == 0) && builder.Environment.IsProduction())
{
    throw new InvalidOperationException("FATAL: Cors:AllowedOrigins must be explicitly configured in Production.");
}
allowedOrigins ??= ["http://localhost:5173", "https://localhost:5173"];

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .WithHeaders("Authorization", "Content-Type", "X-Requested-With", "x-signalr-user-agent")
              .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
              .AllowCredentials();
    });
});

var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtSecret = jwtSection["Secret"];

if (string.IsNullOrWhiteSpace(jwtSecret) || Encoding.UTF8.GetByteCount(jwtSecret) < 32)
{
    throw new InvalidOperationException("FATAL: JWT Secret is missing or shorter than 32 bytes. Configure Jwt:Secret via environment variables or user secrets.");
}

if (!builder.Environment.IsDevelopment() && jwtSecret.Contains("REPLACE_IN_PRODUCTION", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("FATAL: JWT Secret cannot use the placeholder value outside Development.");
}

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing");
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSection["Issuer"],
        ValidAudience = jwtSection["Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
        ClockSkew = TimeSpan.FromMinutes(1)
    };
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments(LiveAttendanceHub.HubUrl))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        }
    };
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    var isTesting = builder.Environment.IsEnvironment("Testing");

    options.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.PermitLimit = isTesting ? 1000 : 20;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });

    options.AddFixedWindowLimiter("biometric-ops", limiter =>
    {
        limiter.PermitLimit = isTesting ? 1000 : 30;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

if (app.Environment.IsDevelopment())
{
    await DbInitializer.SeedDevelopmentDataAsync(app.Services);
}

app.UseResponseCompression();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapHub<LiveAttendanceHub>(LiveAttendanceHub.HubUrl).RequireAuthorization();
app.MapControllers();

app.Run();
