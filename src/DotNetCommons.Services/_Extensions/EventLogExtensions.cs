using System.Net;
using DotNetCommons.Services.EventLog;

namespace DotNetCommons.Services;

public static class EventLogExtensions
{
    public static void Info(this IEventLog log, string action, string message, string? user = null, IPAddress? ip = null,
        object? details = null, string? httpMethod = null) =>
        log.Log(EventLevel.Info, action, message, user, ip, details, httpMethod);

    public static void Warning(this IEventLog log, string action, string message, string? user = null, IPAddress? ip = null,
        object? details = null, string? httpMethod = null) =>
        log.Log(EventLevel.Warning, action, message, user, ip, details, httpMethod);

    public static void Error(this IEventLog log, string action, string message, string? user = null, IPAddress? ip = null,
        object? details = null, string? httpMethod = null) =>
        log.Log(EventLevel.Error, action, message, user, ip, details, httpMethod);

    public static void Critical(this IEventLog log, string action, string message, string? user = null, IPAddress? ip = null,
        object? details = null, string? httpMethod = null) =>
        log.Log(EventLevel.Critical, action, message, user, ip, details, httpMethod);
}
