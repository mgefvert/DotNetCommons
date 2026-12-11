using System.Net;
using DotNetCommons.Commands;
using DotNetCommons.SqlData;

namespace commons.Commands;

[CommandAction(["lookup", "ip"], "Lookup an IP address in the country/city databases",
    [
        "Looks up one or more IP addresses (IPv4 or IPv6) in the imported IP databases and prints one line per address. The " +
            "databases must first be loaded with 'import ip'.",
        "List the addresses as arguments, or pass a standalone - to read them from standard input, one per line. Use -m|--mode to " +
            "select 'country' (the default) or 'city'; in city mode the result is shown as city, state, country.",
        "Requires -c|--connection, a mysql_config_editor login path. Read-only; nothing is written to the database."
    ])]
public class LookupIpCommand : CommandAction<LookupIpCommand.LookupIpArgs>
{
    public class LookupIpArgs : ConnectionArgs
    {
        [CommandLineOption('m', "mode", "country or city.")]
        public string? Mode { get; set; } = "country";

        [CommandLineRemaining]
        public List<string> IPs { get; set; } = [];

        [CommandLineStdIn]
        public bool ReadFromStdIn { get; set; }
    }

    private readonly ISqlDataService _service;

    public LookupIpCommand(ISqlDataService service)
    {
        _service = service;
    }

    public override async Task<int> ExecuteAsync(CancellationToken ct)
    {
        if (Args.ReadFromStdIn)
        {
            Args.IPs.AddRange(Console.In.ReadToEnd()
                .Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries));
        }

        foreach (var ip in Args.IPs)
        {
            var address = IPAddress.Parse(ip);
            switch (Args.Mode)
            {
                case "country":
                {
                    var location = await _service.LookupCountry(address);
                    Console.WriteLine($"{address} = {location?.Country}");
                    break;
                }

                case "city":
                {
                    var location = await _service.LookupCity(address);
                    Console.WriteLine($"{address} = {location?.City}, {location?.State}, {location?.Country}");
                    break;
                }
                default:
                    throw new Exception("Invalid mode given, 'city' or 'country' required");
            }
        }

        return 0;
    }
}