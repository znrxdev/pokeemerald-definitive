using Emerald.Content;

internal static class NativeCampaignPlaytest
{
    private const string Prefix = "--native-campaign-proof=";

    public static string? Read(string[] args, InstalledNativeCampaign? installation)
    {
        var option = args.SingleOrDefault(argument => argument.StartsWith(Prefix, StringComparison.Ordinal));
        if (option is null) return null;
        string phase = option[Prefix.Length..];
        var root = new DirectoryInfo(Path.GetTempPath()).Parent;
        string? evidence = args.SingleOrDefault(argument => argument.StartsWith("--evidence-dir=", StringComparison.Ordinal))?[15..];
        bool oldale = phase is "oldale-rival" or "oldale-visit" or "oldale-reload" or "oldale-services" or "oldale-services-reload"
            or "oldale-tour" or "oldale-tour-reload";
        bool rustboro = phase is "rustboro-services" or "rustboro-services-reload";
        bool dynamoService = phase is "dynamo-route-fishing" or "dynamo-port-fishing" or "mauville-clinic"
            or "dynamo-secondary" or "dynamo-secondary-reload" or "dynamo-itemfinder" or "dynamo-day-care-compatibility" or "dynamo-acro-tricks";
        bool coast = phase.StartsWith("pokenav-trainer-", StringComparison.Ordinal) || phase is "dynamo-gym" or "dynamo-gym-reload" or "dynamo-rival" or "dynamo-rival-reload" or "dynamo-field" or "dynamo-field-reload" or "dewford-dock" or "dewford-badge" or "fishing-local" or "dewford-clinic" or "dewford-hall" or "dewford-house" or "dewford-offline-interiors" or "rustboro-original-interiors" or "dewford-trend" or "dewford-trend-reload" or "dewford-music" or "aqua-music" or "slateport-shipyard" or "slateport-museum" or "slateport-museum-reload" or "slateport-voyage" or "slateport-potion" or "pokenav" or "pokenav-reload" or "pokenav-contacts" or "roxanne-before" or "roxanne-receive" or "roxanne-after" or "devon-letter-reward" or "granite-bike" or "granite-bike-reload" or "granite-floor" or "granite-floor-reload" or "granite-rock-locked" or "granite-rock-authorized";
        string required = coast || dynamoService ? "legacy-route104" : rustboro ? "campaign-rustborosupplycoop" : oldale ? "campaign-oldaletown" : "forge-creekside-composition";
        if (!oldale && !rustboro && !coast && !dynamoService && phase is not ("write" or "read") || root is null || !root.Name.StartsWith("EmeraldTesting-", StringComparison.Ordinal) ||
            args.Contains("--developer-mode", StringComparer.Ordinal) || ForgeLaunch.Requested(args) ||
            !args.Contains("--save-dir=" + Path.Combine(root.FullName, "saves"), StringComparer.OrdinalIgnoreCase) ||
            !args.Contains("--preferences-dir=" + Path.Combine(root.FullName, "preferences"), StringComparer.OrdinalIgnoreCase) ||
            evidence is null || !Path.GetFullPath(evidence).StartsWith(root.FullName + Path.DirectorySeparatorChar + "run-",
                StringComparison.OrdinalIgnoreCase) ||
            installation?.Packages.Any(package => package.Project.Id == required) != true)
            throw new InvalidOperationException($"Native campaign proof requires the private launcher and package '{required}'.");
        return phase;
    }
}
