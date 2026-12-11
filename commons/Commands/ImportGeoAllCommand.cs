using DotNetCommons.Commands;

namespace commons.Commands;

[CommandAction(["import", "geo", "all"], "Import all geographic data",
    [
        "Runs all of the geographic data imports in sequence: area codes, countries and zip codes. This is the same as running 'import " +
            "geo areacodes', 'import geo countries' and 'import geo zip' individually.",
        "Downloads external datasets and updates the geo tables in the MySQL database selected by the required -c|--connection login " +
            "path. Rows are inserted, updated or removed so that the tables match the downloaded data."
    ])]
public class ImportGeoAllCommand : CommandAction<ConnectionArgs>
{
    public override int Execute()
    {
        Registry.Schedule<ImportGeoAreaCodesCommand, ConnectionArgs>(CommandActionRegistry.MediumPriority, true, Args);
        Registry.Schedule<ImportGeoCountriesCommand, ConnectionArgs>(CommandActionRegistry.MediumPriority, true, Args);
        Registry.Schedule<ImportGeoZipCommand,       ConnectionArgs>(CommandActionRegistry.MediumPriority, true, Args);

        return 0;
    }
}