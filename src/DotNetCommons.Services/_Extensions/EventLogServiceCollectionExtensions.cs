using System.Data.Common;
using DotNetCommons.Services.EventLog;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace DotNetCommons.Services;

public static class EventLogServiceCollectionExtensions
{
    /// <summary>
    /// Register <see cref="IEventLog"/> backed by <see cref="MySqlEventLogStore"/>, e.g.
    /// <c>services.AddEventLog(new EventLogOptions { AppName = "billing" }, () => new MySqlConnection(cs))</c>.
    /// The container owns and disposes the writer, which flushes the buffer; dispose the provider on shutdown
    /// (ASP.NET does this; in console apps use <c>await using</c>).
    /// </summary>
    public static IServiceCollection AddEventLog(this IServiceCollection services, EventLogOptions options,
        Func<DbConnection> connectionFactory)
    {
        return services.AddEventLog(options, _ => new MySqlEventLogStore(connectionFactory));
    }

    public static IServiceCollection AddEventLog(this IServiceCollection services, EventLogOptions options,
        Func<IServiceProvider, IEventLogStore> storeFactory)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IEventLog>(sp => new EventLogWriter(
            storeFactory(sp),
            options,
            sp.GetRequiredService<ILogger<EventLogWriter>>(),
            sp.GetRequiredService<TimeProvider>()));
        return services;
    }
}
