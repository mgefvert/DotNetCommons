using System.Globalization;
using CsvHelper.Configuration;
using DotNetCommons.Commands;
using DotNetCommons.EF.ObjectManagement;
using DotNetCommons.SqlData;
using DotNetCommons.SqlData.Entities;

namespace commons.Commands;

[CommandAction(["import", "geo", "areacodes"], "Download and import NANP area codes",
    [
        "Downloads the NANP (North American Numbering Plan) area code report from reports.nanpa.com and synchronizes the area code " +
            "table in the database with it.",
        "The download is cached in the current directory (areacodes.cache) and reused for the rest of the same day. Existing rows " +
            "are inserted, updated or removed to match the downloaded data. Requires -c|--connection, a mysql_config_editor login path."
    ])]
public class ImportGeoAreaCodesCommand : CommandAction<ConnectionArgs>
{
    private readonly SqlDataContext _context;
    private static readonly Uri Url = new("https://reports.nanpa.com/public/npa_report.csv");

    public class AreaCodeClassMap : ClassMap<DbGeoAreaCode>
    {
        public AreaCodeClassMap()
        {
            Map(m => m.Id).Ignore();

            Map(m => m.Code).Name("NPA_ID");
            Map(m => m.Country).Name("COUNTRY");
            Map(m => m.State).Name("LOCATION");

            // Computed property – no matching CSV column
            Map(m => m.IsValid).Ignore();
        }
    }

    public ImportGeoAreaCodesCommand(SqlDataContext context)
    {
        _context = context;
    }

    public override int Execute()
    {
        var data = Helper.DownloadOrCacheString("areacodes", Url);

        // Filter away "File Date" header
        var lines = data.Split("\n").ToList();
        lines.RemoveAt(0);
        data = string.Join("\n", lines);

        using var reader = new StringReader(data);
        using var csv    = Helper.GetCsvReader<AreaCodeClassMap>(reader, CultureInfo.InvariantCulture, true, ",");

        var records = csv.GetRecords<DbGeoAreaCode>().Where(x => x.IsValid).ToList();
        var existing = _context.GeoAreaCodes.ToList();

        new Patch(context: _context).Update(PatchMode.AllowAll, x => x.Code!, existing, records);
        var n = _context.SaveChanges();
        Console.WriteLine($"areacodes: saved {n} updated rows");

        return 0;
    }
}