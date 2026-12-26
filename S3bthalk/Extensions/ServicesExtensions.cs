using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.DTOs.Auth;
using S3bthalkServiceLayer.Services;

namespace S3bthalk.Extensions
{
    // Central place for the application's scoped data, service and options registrations.
    public static class ServicesExtensions
    {
        /// <summary>
        /// Registers the DbContext, JWT settings and the services implemented so far.
        /// Registrations are added one service at a time as each service is implemented.
        /// </summary>
        /// <param name="services">The service collection to register into.</param>
        /// <param name="configuration">Application configuration (source of the Jwt section).</param>
        /// <param name="builder">The web application builder (source of the connection string).</param>
        /// <returns>The same service collection, for chaining.</returns>
        /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
        /// <exception cref="InvalidOperationException">The <c>ConnectionStrings:S3bthalkDB</c> setting is missing.</exception>
        public static IServiceCollection AddS3bthalkServices(this IServiceCollection services,
            IConfiguration configuration,
            WebApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configuration);
            ArgumentNullException.ThrowIfNull(builder);

            var connectionString = builder.Configuration["ConnectionStrings:S3bthalkDB"]
                ?? throw new InvalidOperationException("ConnectionStrings:S3bthalkDB is missing from configuration.");

            services.AddDbContext<S3bthalkDbContext>(opts => opts.UseSqlServer(connectionString));
            services.Configure<JwtSettings>(configuration.GetSection("Jwt"));

            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<TokenService>();
            services.AddScoped<IStudentService, StudentServices>();
            services.AddScoped<ICourseService, CourseService>();
            services.AddScoped<IAuditService, AuditService>();
            services.AddScoped<ILessonService, LessonService>();
            services.AddScoped<IPrepaidCodeService, PrepaidCodeService>();
            services.AddScoped<IStaffService, StaffService>();

            // Dummy gateway for development: reachable only via PaymentsDevController, which 404s
            // outside Development. For production, bind the real provider (Paymob/Kashier/Fawry)
            // implementation to IExternalPaymentGateway instead — callers stay unchanged.
            services.AddScoped<IExternalPaymentGateway, FakePaymentGateway>();
            services.AddScoped<IPaymentService, PaymentService>();
            services.AddScoped<ILookupService, LookupService>();

            return services;
        }

        public static IServiceCollection AddForcedAuthorization(this IServiceCollection services)
        {
            var requireAuthPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();

            services.AddAuthorizationBuilder()
                .SetFallbackPolicy(requireAuthPolicy);

            return services;
        }
    }
}
