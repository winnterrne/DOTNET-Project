using DFGymCenter.Application.Services.Implementations;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace DFGymCenter.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IBranchService, BranchService>();
        services.AddScoped<IMembershipPlanService, MembershipPlanService>();
        services.AddScoped<IMembershipService, MembershipService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<ISystemSettingService, SystemSettingService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IGymRuleService, GymRuleService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IMemberCardService, MemberCardService>();
        services.AddScoped<ITrainerService, TrainerService>();
        services.AddScoped<IGymClassService, GymClassService>();
        services.AddScoped<IClassBookingService, ClassBookingService>();
        services.AddScoped<IClassAttendanceService, ClassAttendanceService>();
        services.AddScoped<IPersonalTrainerService, PersonalTrainerService>();
        services.AddScoped<IPTBookingService, PTBookingService>();
        services.AddScoped<IBackgroundJobService, BackgroundJobService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<INutritionService, NutritionService>();
        services.AddScoped<ICheckinService, CheckinService>();

        return services;
    }
}
