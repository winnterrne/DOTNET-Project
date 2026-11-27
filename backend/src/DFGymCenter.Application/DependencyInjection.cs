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

        return services;
    }
}
