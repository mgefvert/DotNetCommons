namespace DotNetCommons.Services.EventLog;

/// <summary>
/// Severity of a business event. Stored as <c>logs.level</c> (tinyint), so the numeric values are part of the schema
/// and must not change. Errors and worse are <c>level &gt;= 3</c>.
/// </summary>
public enum EventLevel : byte
{
    Info = 1,
    Warning = 2,
    Error = 3,
    Critical = 4
}
