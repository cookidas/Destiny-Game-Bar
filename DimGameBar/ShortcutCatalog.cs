using System;

namespace DimGameBar
{
    internal readonly struct ShortcutSite
    {
        public string Name { get; }
        public string Url { get; }
        public string Icon { get; }
        public string SettingsKey => "Shortcut:" + Url;

        public ShortcutSite(string name, string url, string icon)
        {
            Name = name;
            Url = url;
            Icon = icon;
        }
    }

    internal static class ShortcutCatalog
    {
        public const string DimUrl = "https://app.destinyitemmanager.com/";
        public const int DefaultSelectedCount = 3;

        public static readonly ShortcutSite[] Sites =
        {
            new ShortcutSite("DIM", "https://app.destinyitemmanager.com/", "DimFavicon.png"),
            new ShortcutSite("Light.gg", "https://www.light.gg/", "LightGgFavicon.png"),
            new ShortcutSite("Destiny Report", "https://destiny.report/", "DestinyReportFavicon.png"),
            new ShortcutSite("D2ArmorPicker", "https://d2armorpicker.com/", "D2ArmorPickerFavicon.png"),
            new ShortcutSite("Raid Report", "https://raid.report/", "RaidReportFavicon.png"),
            new ShortcutSite("Bray.Tech", "https://bray.tech/", "BrayTechFavicon.png"),
            new ShortcutSite("Blueberries.gg", "https://www.blueberries.gg/", "BlueberriesFavicon.png"),
            new ShortcutSite("Engram.Blue", "https://engram.blue/", "EngramBlueFavicon.png"),
            new ShortcutSite("Guardian.Report", "https://guardian.report/", "GuardianReportFavicon.png"),
            new ShortcutSite("DestinyTracker", "https://destinytracker.com/", "DestinyTrackerFavicon.png"),
            new ShortcutSite("Godroll.tv", "https://godroll.tv/", "GodrollFavicon.png"),
            new ShortcutSite("D2RaidGuide", "https://d2raidguide.com/", "RaidGuideFavicon.png"),
            new ShortcutSite("Black Armory", "https://destiny-armory.destiny-vaultd2kr.workers.dev/", "BlackArmoryFavicon.png"),
            new ShortcutSite("Destiny Portal", "https://destiny-portal.destiny-vaultd2kr.workers.dev/", "DestinyPortalFavicon.png"),
            new ShortcutSite("Google", "https://www.google.com/", "GoogleFavicon.png"),
            new ShortcutSite("YouTube", "https://www.youtube.com/", "YouTubeFavicon.png"),
        };

        public static bool IsDefaultSelected(int index) => index >= 0 && index < DefaultSelectedCount;

        public static bool IsHttps(string address) =>
            Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
    }
}
