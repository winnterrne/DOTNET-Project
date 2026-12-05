using DFGymCenter.API.Extensions;
using DFGymCenter.API.Hubs;
using DFGymCenter.API.Middlewares;
using DFGymCenter.API.Services;
using DFGymCenter.Application;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.Common.Options;
using DFGymCenter.Infrastructure;
using Microsoft.AspNetCore.Authentication;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// 1. Đăng ký cấu hình quy tắc nghiệp vụ & các tầng Clean Architecture vào IoC Container
var businessRules = new BusinessRuleOptions();
builder.Configuration.GetSection(BusinessRuleOptions.SectionName).Bind(businessRules);
builder.Services.AddSingleton(businessRules);

var geminiOptions = new GeminiOptions();
builder.Configuration.GetSection(GeminiOptions.SectionName).Bind(geminiOptions);
builder.Services.AddSingleton(geminiOptions);

builder.Services.AddHttpClient();
builder.Services.AddTransient(sp => sp.GetRequiredService<IHttpClientFactory>().CreateClient());
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddSignalR();
builder.Services.AddScoped<IRealtimeNotifier, SignalRRealtimeNotifier>();
// 2. Cấu hình JWT Authentication & Role-based Authorization
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = "Bearer";
        options.DefaultChallengeScheme = "Bearer";
    })
    .AddScheme<AuthenticationSchemeOptions, JwtAuthenticationHandler>("Bearer", null);

builder.Services.AddAuthorization();

// 3. Cấu hình Controllers & OpenAPI
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHostedService<WaitlistCutoffBackgroundService>();
builder.Services.AddHostedService<PtBookingTimeoutBackgroundService>();
builder.Services.AddHostedService<AutoCheckoutBackgroundService>();

// 4. Cấu hình CORS cho Frontend React (Vite / Next.js)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:5173", "http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var app = builder.Build();

// 5. Kích hoạt tự động tạo lại Database (28 bảng Fluent API) & Seed dữ liệu 1-A (Cứu hộ khi thầy xóa DB)
await app.InitialiseDatabaseAsync();

// 6. Cấu hình HTTP Request Pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseCors("AllowFrontend");

app.UseAuthentication();

// Middleware kiểm tra tài khoản LOCKED & xử lý ngoại lệ tập trung
app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseAuthorization();

app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");
app.Run();
