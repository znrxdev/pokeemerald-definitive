using Emerald.Application;
using Emerald.Core;

public partial class TraversalHost
{
    private void ShowDeveloperFollowerCoverage()
    {
        var catalog = _followerArtCatalog ??= new();
        var entries = catalog.AvailableAppearances().Select(appearance =>
        {
            string name = Enum.IsDefined(appearance.Species) ? SpeciesCatalog.Get(appearance.Species).Name
                : SpeciesCatalog.TryGetMetadata((ushort)appearance.Species, out var metadata) ? metadata.Name
                : DeveloperText.SpeciesNumber(appearance.Species);
            string color = appearance.Shiny switch
            {
                true => DeveloperText.Shiny,
                false => DeveloperText.Regular,
                null => DeveloperText.UnknownShiny
            };
            string gender = appearance.Gender?.ToString() ?? DeveloperText.AnyGender;
            string details = DeveloperText.FollowerForm(appearance.Form, appearance.Variant);
            return new DeveloperMenuEntry($"{name} · {color} · {gender}", details, null, details);
        }).OrderBy(entry => entry.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Details, StringComparer.OrdinalIgnoreCase).ToArray();
        _developerFieldMenu!.ShowEntries(DeveloperText.FollowerCoverage, entries, ShowDeveloperFollowers,
            DeveloperText.NoFollowerGraphics, filterable: true);
    }
}
