# DotNetCommons

DotNetCommons is a suite of utility libraries for .NET. It extends the standard library with reusable helpers, and
adds a few focused integration packages for EF Core, ASP.NET Core, Blazor and the console.

## Packages

| Package | Depends on | Purpose |
|---|---|---|
| **DotNetCommons** | BCL only | Core: extension methods, results/errors, collections, temporal and holidays, check digits, numerics, security, synchronization, `CssClassList`. |
| **[DotNetCommons.Text](src/DotNetCommons.Text/README.md)** | Core | Parsing, matching and text formats, including Markdown data, CSV, fixed-width records, tokenization, and expression evaluation. |
| **DotNetCommons.Console** | Core, Text, Microsoft.Extensions.Logging.Console | Attributed command actions and command-line parsing, a compact console log formatter, console UI helpers (menus, colours, progress bar, Ctrl-Break), process spawning, clock jobs. |
| **DotNetCommons.EF** | Core, EF Core | Entity Framework Core patterns: CRUD operations, partial updates (patching), data seeding. |
| **DotNetCommons.Web** | Core, Text, ASP.NET Core | HTML element model and parser, tag helpers, paginator, middleware (request logging, IP banning). |
| **DotNetCommons.Blazor** | Core, ASP.NET Core | Blazor form inputs and components. |
| **DotNetCommons.Services** | Core, EF Core (job queue) | Low-dependency reusable services: email (SMTP/debug), SMS (Spirius/debug), database-backed job queue. |
| **DotNetCommons.SqlData** | Core, EF, Dapper | Reference SQL data (MySQL): geographic area codes, countries, ZIP codes and IP geolocation lookup. |
| **DotNetCommons.WinForms** | Windows only | Windows Forms controls/extensions, Win32 wrappers, bitmap utilities. Legacy. |
| **DotNetCommons.PlaywrightTesting** | Console, Playwright | A custom Playwright test runner and page helpers. Under review, see its `TODO.md`. |

The `commons` project is a maintenance CLI (geo/IP data import, password generation). It isn't a library.

## Core features (DotNetCommons)

### Extension methods
* **Strings**: case conversion, sub-item extraction, masking, parsing, and general manipulation.
* **Collections**: batching, extraction, cardinality checks, random ordering (`RandomOrder()`), tree walking, and more.
* **DateTime/DateOnly**: period starts/ends, ages, Unix time, ISO-8601 formatting.
* **Misc**: files, hashing, HTTP client, IP addresses, reflection, URIs, `TimeProvider`.

### Collections
* **Grid<TRow, TCol, TData>**: a sparse 2D grid that can render to CSV, HTML or Markdown.
* **CircularBuffer<T>**: an efficient fixed-size buffer.

### Temporal and holidays
* **Holiday calculation**: built-in Swedish and US holidays, with extensible rules for Easter-based, nth-day and relative holidays.
* **DateRange**, **FakeTimeProvider**, **TimeChangeWaiter**.

### Numerics and check digits
* **Check digits**: Luhn and ABA.
* **Roman numerals**, **Federated48Key** composite keys, LCG randomizer.

### Security
* Password hashing and generation, AES-GCM encryption (`CryptV2`), TOTP, CRC32, filename/input sanitization.

## Getting started

DotNetCommons targets .NET 10.0. Reference only the packages you need:

```powershell
dotnet add package DotNetCommons
dotnet add package DotNetCommons.Text
```

### Clock jobs in a Generic Host

Register one `ClockJobRunner` and let an application-owned hosted service enable automatic checks and await shutdown.
Register jobs on the runner before enabling the scheduler. The host's shutdown token bounds the adapter's wait.
The runner passes a separate cooperative cancellation token to each active job.

```csharp
using DotNetCommons.ClockJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSingleton(services =>
{
    var runner = new ClockJobRunner(services.GetRequiredService<ILogger<ClockJobRunner>>(), services,
        services.GetService<TimeProvider>() ?? TimeProvider.System)
    {
        SchedulerEnabled = false
    };

    // Register jobs here with runner.AddJob(...).
    return runner;
});
builder.Services.AddHostedService<ClockJobHostedService>();
await builder.Build().RunAsync();

sealed class ClockJobHostedService(ClockJobRunner runner) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        runner.SchedulerEnabled = true;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => runner.StopAll(cancellationToken);
}
```

## License

This project is licensed under the MIT License. See the [LICENSE](LICENSE) file for details.
