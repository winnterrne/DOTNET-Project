using DFGymCenter.Infrastructure.Configuration;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace DFGymCenter.UnitTests;

public class DeploymentConfigTests
{
    private static IConfiguration BuildConfig(string? corsOrigins = null, string? frontendUrl = null, string? paymentReturnUrl = null)
    {
        var mock = new Mock<IConfiguration>();
        mock.Setup(c => c["CORS_ALLOWED_ORIGINS"]).Returns(corsOrigins);
        mock.Setup(c => c["FRONTEND_URL"]).Returns(frontendUrl);
        mock.Setup(c => c["PAYMENT_RETURN_URL"]).Returns(paymentReturnUrl);
        return mock.Object;
    }

    [Fact]
    public void CorsOriginValidator_AllowsWildcardAndExactOrigins_BlocksOthers()
    {
        var config = BuildConfig(
            corsOrigins: "https://deltaforcegymcenter.vercel.app, https://*.vercel.app",
            frontendUrl: "https://custom.gym.vn");

        Assert.True(CorsOriginValidator.IsOriginAllowed("http://localhost:5173", config, isDevelopment: false));
        Assert.True(CorsOriginValidator.IsOriginAllowed("https://deltaforcegymcenter.vercel.app", config, isDevelopment: false));
        Assert.True(CorsOriginValidator.IsOriginAllowed("https://deltaforcegymcenter-git-nhan.vercel.app", config, isDevelopment: false));
        Assert.True(CorsOriginValidator.IsOriginAllowed("https://custom.gym.vn", config, isDevelopment: false));

        Assert.False(CorsOriginValidator.IsOriginAllowed("https://evilvercel.app", config, isDevelopment: false));
        Assert.False(CorsOriginValidator.IsOriginAllowed("http://deltaforcegymcenter.vercel.app", config, isDevelopment: false));
        Assert.False(CorsOriginValidator.IsOriginAllowed("https://attacker.com", config, isDevelopment: false));
    }

    [Fact]
    public void CorsOriginValidator_ResolveSafeFrontendOrigin_ExtractsFromRefererAndRejectsUntrusted()
    {
        var config = BuildConfig(corsOrigins: "https://deltaforcegymcenter.vercel.app");

        var safe = CorsOriginValidator.ResolveSafeFrontendOrigin(
            originHeader: null,
            refererHeader: "https://deltaforcegymcenter.vercel.app/member/memberships?tab=buy",
            configuration: config,
            isDevelopment: false);
        Assert.Equal("https://deltaforcegymcenter.vercel.app", safe);

        var unsafeOrigin = CorsOriginValidator.ResolveSafeFrontendOrigin(
            originHeader: "https://evil.example.com",
            refererHeader: null,
            configuration: config,
            isDevelopment: false);
        Assert.Null(unsafeOrigin);
    }

    [Fact]
    public void PaymentReturnUrlResolver_PrioritizesValidatedOriginThenOverridesThenFrontendUrl()
    {
        var config = BuildConfig(frontendUrl: "https://deltaforcegymcenter.vercel.app/");

        Assert.Equal(
            "https://preview.vercel.app/payment-return",
            PaymentReturnUrlResolver.Resolve(
                "https://preview.vercel.app/payment-return",
                PaymentReturnUrlResolver.DefaultLocalReturnUrl,
                config));

        Assert.Equal(
            "http://localhost:5174/payment-return",
            PaymentReturnUrlResolver.Resolve(
                null,
                "http://localhost:5174/payment-return",
                config));

        Assert.Equal(
            "https://deltaforcegymcenter.vercel.app/payment-return",
            PaymentReturnUrlResolver.Resolve(
                null,
                PaymentReturnUrlResolver.DefaultLocalReturnUrl,
                config));
    }

    [Fact]
    public void PostgresConnectionStringResolver_NormalizesNeonPostgresUri()
    {
        var normalized = PostgresConnectionStringResolver.NormalizeConnectionString(
            "postgresql://neondb_owner:secret_pass@ep-cool-leaf-pooler.us-east-2.aws.neon.tech/neondb?sslmode=require&channel_binding=require");

        Assert.Contains("Host=ep-cool-leaf-pooler.us-east-2.aws.neon.tech", normalized);
        Assert.Contains("Database=neondb", normalized);
        Assert.Contains("Username=neondb_owner", normalized);
        Assert.Contains("SSL Mode=Require", normalized);
        Assert.Contains("Channel Binding=Require", normalized);
        Assert.False(PostgresConnectionStringResolver.IsLocalHost(normalized));
        Assert.True(PostgresConnectionStringResolver.IsLocalHost("Host=localhost;Port=5433;Database=DFGymCenterDb;Username=postgres;Password=postgres"));
    }
}
