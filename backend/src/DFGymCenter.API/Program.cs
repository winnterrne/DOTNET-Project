using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using DFGymCenter.API.BackgroundJobs;
using DFGymCenter.API.Extensions;
using DFGymCenter.API.Filters;
using DFGymCenter.API.Hubs;
using DFGymCenter.API.Middlewares;
using DFGymCenter.API.Services;
using DFGymCenter.Application;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.Common.Options;
using DFGymCenter.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Scalar.AspNetCore;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// 1. Đăng ký cấu hình quy tắc nghiệp vụ & các tầng Clean Architecture vào IoC Container
var businessRules = new BusinessRuleOptions();
builder.Configuration.GetSection(BusinessRuleOptions.SectionName).Bind(businessRules);
builder.Services.AddSingleton(businessRules);

var geminiOptions = new GeminiOptions();
builder.Configuration.GetSection(GeminiOptions.SectionName).Bind(geminiOptions);
builder.Services.AddSingleton(geminiOptions);

var paymentSecurityOptions = new PaymentSecurityOptions();
builder.Configuration.GetSection(PaymentSecurityOptions.SectionName).Bind(paymentSecurityOptions);
builder.Services.AddSingleton(paymentSecurityOptions);

builder.Services.AddHttpClient();
builder.Services.AddTransient(sp => sp.GetRequiredService<IHttpClientFactory>().CreateClient());
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddHostedService<GymMaintenanceHostedService>();
builder.Services.AddHostedService<PtBookingTimeoutBackgroundService>();

// 2. Cấu hình JWT Authentication & Role-based Authorization
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = "Bearer";
        options.DefaultChallengeScheme = "Bearer";
    })
    .AddScheme<AuthenticationSchemeOptions, JwtAuthenticationHandler>("Bearer", null);

builder.Services.AddAuthorization();

// 3. Cấu hình Controllers, FluentValidation Filter, SignalR & OpenAPI
builder.Services.AddScoped<ValidationActionFilter>();
builder.Services.AddControllers(options => options.Filters.AddService<ValidationActionFilter>())
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new NullableUtcDateTimeJsonConverter());
    });
builder.Services.AddSignalR();
builder.Services.AddScoped<IRealtimeNotifier, SignalRRealtimeNotifier>();
builder.Services.AddOpenApi();

// 4. Cấu hình CORS cho Frontend React (Vite / Next.js)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            policy.SetIsOriginAllowed(origin =>
                    Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
                    (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || uri.Host == "127.0.0.1"))
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
        else
        {
            var configuredOrigins = (builder.Configuration["CORS_ALLOWED_ORIGINS"] ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            policy.SetIsOriginAllowed(origin =>
                {
                    if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                        return false;

                    if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || uri.Host == "127.0.0.1")
                        return true;

                    return configuredOrigins.Any(o =>
                        string.Equals(o.TrimEnd('/'), origin.TrimEnd('/'), StringComparison.OrdinalIgnoreCase));
                })
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    });
});

var app = builder.Build();

// 5. Kích hoạt tự động kiểm tra PostgreSQL Migration & Seed dữ liệu chuẩn
await app.InitialiseDatabaseAsync();

// 6. Cấu hình HTTP Request Pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

var runningInContainer = string.Equals(
    Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"),
    "true",
    StringComparison.OrdinalIgnoreCase);
var aspnetUrls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? string.Empty;
var hasHttpsBinding = aspnetUrls
    .Split(';', StringSplitOptions.RemoveEmptyEntries)
    .Any(u => u.Trim().StartsWith("https://", StringComparison.OrdinalIgnoreCase));

if (!app.Environment.IsDevelopment() && !runningInContainer && hasHttpsBinding)
{
    app.UseHttpsRedirection();
}

app.UseCors("AllowFrontend");

app.UseAuthentication();

// Middleware kiểm tra tài khoản LOCKED & xử lý ngoại lệ tập trung
app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseAuthorization();

app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");

app.Run();

internal sealed class UtcDateTimeJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var raw = reader.GetString();
        if (string.IsNullOrWhiteSpace(raw))
            return default;

        if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
            && (raw.EndsWith('Z') || raw.Contains('+') || (raw.Contains('T') && raw.IndexOf('-', raw.IndexOf('T')) > 0)))
        {
            return dto.UtcDateTime;
        }

        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt))
        {
            return dt.Kind switch
            {
                DateTimeKind.Utc => dt,
                DateTimeKind.Local => dt.ToUniversalTime(),
                _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
            };
        }

        return reader.GetDateTime();
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
        writer.WriteStringValue(utc.ToString("O", CultureInfo.InvariantCulture));
    }
}

internal sealed class NullableUtcDateTimeJsonConverter : JsonConverter<DateTime?>
{
    private static readonly UtcDateTimeJsonConverter Inner = new();

    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;
        return Inner.Read(ref reader, typeof(DateTime), options);
    }

    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (!value.HasValue)
        {
            writer.WriteNullValue();
            return;
        }
        Inner.Write(writer, value.Value, options);
    }
}
