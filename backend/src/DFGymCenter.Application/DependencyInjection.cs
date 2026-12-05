using DFGymCenter.Application.Services.Implementations;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace DFGymCenter.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IBranchService, BranchService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IMemberCardService, MemberCardService>();
        services.AddScoped<ICheckinService, CheckinService>();
        services.AddScoped<ITrainerService, TrainerService>();
        services.AddScoped<IGymClassService, GymClassService>();
        services.AddScoped<IClassBookingService, ClassBookingService>();
        services.AddScoped<IPersonalTrainerService, PersonalTrainerService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<INutritionService, NutritionService>();
        services.AddScoped<INotificationService, NotificationService>();
        return services;
    }
}
