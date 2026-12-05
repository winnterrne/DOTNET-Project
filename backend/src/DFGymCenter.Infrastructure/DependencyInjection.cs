using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.BackgroundJobs;
using DFGymCenter.Infrastructure.Persistence.Context;
using DFGymCenter.Infrastructure.Persistence.Seed;
using DFGymCenter.Infrastructure.Repositories;
using DFGymCenter.Infrastructure.Services.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DFGymCenter.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5433;Database=DFGymCenterDb;Username=postgres;Password=postgres";

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString, b => b.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<AppDbContextInitialiser>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<INotificationService, NotificationService>();

        // Đăng ký Unit of Work và Repositories từ tầng Domain
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IMemberRepository, MemberRepository>();
        services.AddScoped<IMemberCardRepository, MemberCardRepository>();
        services.AddScoped<ITrainerRepository, TrainerRepository>();
        services.AddScoped<ITrainerAvailabilityRepository, TrainerAvailabilityRepository>();
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<IBranchRepository, BranchRepository>();
        services.AddScoped<IMembershipPlanRepository, MembershipPlanRepository>();
        services.AddScoped<IMembershipRepository, MembershipRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IWaitlistRepository, WaitlistRepository>();
        services.AddScoped<IGymClassRepository, GymClassRepository>();
        services.AddScoped<IClassSessionRepository, ClassSessionRepository>();
        services.AddScoped<IWaitlistEntryRepository, WaitlistEntryRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<ICheckinRepository, CheckinRepository>();
        services.AddScoped<IEquipmentRepository, EquipmentRepository>();
        services.AddScoped<IEquipmentIssueRepository, EquipmentIssueRepository>();
        services.AddScoped<IFreezeRequestRepository, FreezeRequestRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();

        // Repositories bổ sung
        services.AddScoped<ISystemSettingRepository, SystemSettingRepository>();
        services.AddScoped<INutritionPlanRepository, NutritionPlanRepository>();
        services.AddScoped<IBodyMeasurementRepository, BodyMeasurementRepository>();
        services.AddScoped<IMetricTypeRepository, MetricTypeRepository>();
        services.AddScoped<IMeasurementValueRepository, MeasurementValueRepository>();
        services.AddScoped<IGymRuleRepository, GymRuleRepository>();

        // Payment Strategies & Gateway (VNPay & ZaloPay Sandbox)
        services.AddScoped<IPaymentStrategy, CardPaymentStrategy>();
        services.AddScoped<IPaymentStrategy, WalletPaymentStrategy>();
        services.AddScoped<IPaymentGatewayService, PaymentGatewayService>();

        services.AddSingleton<IGymMaintenanceRunner, GymMaintenanceRunner>();

        // Đăng ký Background Jobs (IHostedService)
        services.AddHostedService<WaitlistCutoffBackgroundService>();
        services.AddHostedService<BookingReminderBackgroundService>();
        services.AddHostedService<WeeklySessionGeneratorBackgroundService>();
        services.AddHostedService<AutoCheckoutBackgroundService>();

        return services;
    }
}
