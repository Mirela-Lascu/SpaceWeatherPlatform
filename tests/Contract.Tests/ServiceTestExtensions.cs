using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Contract.Tests;

/// <summary>What the tests of every service need, to run it without a database and a broker.</summary>
internal static class ServiceTestExtensions
{
    /// <summary>The operations that the running service has, for example "GET /api/observations/kp-index".</summary>
    public static IEnumerable<string> OfferedOperations(this IServiceProvider services) =>
        services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .Cast<ControllerActionDescriptor>()
            .SelectMany(action => action.ActionConstraints!
                .OfType<HttpMethodActionConstraint>()
                .SelectMany(constraint => constraint.HttpMethods)
                .Select(method => $"{method} /{action.AttributeRouteInfo!.Template}"));

    /// <summary>RabbitMQ settings that are accepted at startup but never used.</summary>
    public static void UseNoRabbitMq(this IWebHostBuilder builder)
    {
        builder.UseSetting("RabbitMq:Host", "not-used");
        builder.UseSetting("RabbitMq:User", "not-used");
        builder.UseSetting("RabbitMq:Password", "not-used");
    }

    /// <summary>Removes our own workers, which need a database, a broker or NOAA, and stops the clock.</summary>
    public static void RemoveWorkersAndStopClock(this IServiceCollection services, string api, DateTimeOffset now)
    {
        var workers = services.Where(service =>
            service.ServiceType == typeof(IHostedService)
            && service.ImplementationType?.Assembly.GetName().Name is { } assembly
            && (assembly == api || assembly == "SpaceWeather.Messaging"));
        foreach (var worker in workers.ToList())
        {
            services.Remove(worker);
        }

        services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FixedClock(now)));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
