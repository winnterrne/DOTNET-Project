using DFGymCenter.Application.Services.Implementations;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace DFGymCenter.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IBranchService, BranchService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IMemberCardService, MemberCardService>();
        services.AddScoped<IGymClassService, GymClassService>();
        services.AddScoped<IClassBookingService, ClassBookingService>();
        services.AddScoped<IPTBookingService, PTBookingService>();
        services.AddScoped<IBackgroundJobService, BackgroundJobService>();

        return services;
    }
}
