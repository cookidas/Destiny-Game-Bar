#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../DimGameBar'

function Find-RoslynCsc {
    $vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path -LiteralPath $vswhere) {
        $found = & $vswhere -latest -products * -find 'MSBuild\**\Roslyn\csc.exe' | Select-Object -First 1
        if ($found -and (Test-Path -LiteralPath $found)) { return $found }
    }
    $msbuild = (Get-Command MSBuild.exe -ErrorAction SilentlyContinue).Source
    if ($msbuild) {
        $candidate = Join-Path (Split-Path $msbuild -Parent) 'Roslyn\csc.exe'
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    throw 'Roslyn csc.exe를 찾을 수 없습니다. Visual Studio 빌드 도구가 필요합니다.'
}

$csc = Find-RoslynCsc
$catalogPath = (Resolve-Path (Join-Path $project 'ShortcutCatalog.cs')).Path
$mainPageSource = Get-Content (Join-Path $project 'MainPage.xaml.cs') -Raw -Encoding UTF8
$methodsStart = $mainPageSource.IndexOf('        private void InitializeShortcuts()')
$methodsEnd = $mainPageSource.IndexOf('        private async void OnLoaded')
if ($methodsStart -lt 0 -or $methodsEnd -le $methodsStart) {
    throw 'MainPage.xaml.cs에서 InitializeShortcuts 메서드를 찾을 수 없습니다.'
}
$initMethods = $mainPageSource.Substring($methodsStart, $methodsEnd - $methodsStart)

$harnessSource = @"
using System;
using System.Collections.Generic;
using System.Linq;

namespace DimGameBar
{
    public enum Visibility { Visible, Collapsed }
    public enum Orientation { Horizontal }
    public enum VerticalAlignment { Center }
    public class RoutedEventArgs : EventArgs { }
    public delegate void RoutedEventHandler(object sender, RoutedEventArgs e);
    public class Style { }
    public class Button
    {
        public Style Style; public object Tag, Content; public Visibility Visibility;
        public event RoutedEventHandler Click;
        public void InvokeClick() { Click?.Invoke(this, new RoutedEventArgs()); }
    }
    public class StackPanel { public Orientation Orientation; public double Spacing; public List<object> Children = new List<object>(); }
    public class TextBlock { public string Text; public VerticalAlignment VerticalAlignment; }
    public class Image { public BitmapImage Source; public double Width, Height; }
    public class BitmapImage { public Uri Uri; public BitmapImage(Uri uri) { Uri = uri; } }
    public class CheckBox
    {
        public object Content; private bool? value;
        public bool? IsChecked
        {
            get { return value; }
            set
            {
                if (this.value == value) return;
                this.value = value;
                if (value == true) Checked?.Invoke(this, new RoutedEventArgs());
                else Unchecked?.Invoke(this, new RoutedEventArgs());
            }
        }
        public event RoutedEventHandler Checked, Unchecked;
    }
    public static class ToolTipService { public static void SetToolTip(object target, string value) { } }
    public static class AutomationProperties { public static void SetName(object target, string value) { } }
    public class Values : Dictionary<string, object>
    {
        public new object this[string key]
        {
            get { object v; return TryGetValue(key, out v) ? v : null; }
            set { base[key] = value; }
        }
    }
    public class Settings { public Values Values = new Values(); }
    public class ApplicationData { public static ApplicationData Current = new ApplicationData(); public Settings LocalSettings = new Settings(); }

    public class ShortcutHarness
    {
        public Dictionary<string, object> Resources = new Dictionary<string, object> { { "ToolbarButton", new Style() } };
        public StackPanel ShortcutBar = new StackPanel(), ShortcutOptions = new StackPanel();
        private void OpenShortcut(object sender, RoutedEventArgs e) { }
        public ShortcutHarness() { InitializeShortcuts(); }
$initMethods
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }

        public static int Main()
        {
            var names = new[] { "DIM", "Light.gg", "Destiny Report", "D2ArmorPicker", "Raid Report", "Bray.Tech", "Blueberries.gg", "Engram.Blue", "Guardian.Report", "DestinyTracker", "Godroll.tv", "D2RaidGuide", "Black Armory", "Destiny Portal", "Google", "YouTube" };
            var page = new ShortcutHarness();
            Check(ShortcutCatalog.Sites.Length == names.Length, "Catalog count mismatch");
            Check(page.ShortcutBar.Children.Count == names.Length && page.ShortcutOptions.Children.Count == names.Length, "Missing shortcut or checkbox");
            for (int i = 0; i < names.Length; i++)
            {
                var option = (CheckBox)page.ShortcutOptions.Children[i];
                var row = (StackPanel)option.Content;
                Check(((TextBlock)row.Children[1]).Text == names[i], "Menu order or label changed");
                Check(row.Children[0] is Image && ((Button)page.ShortcutBar.Children[i]).Content is Image, "Favicon missing");
                Check(option.IsChecked == (i < 3), "Default selection changed");
                Check(ShortcutCatalog.IsHttps(ShortcutCatalog.Sites[i].Url), "Shortcut URL must be HTTPS");
            }
            Check(!ShortcutCatalog.IsHttps("http://example.com/"), "HTTP must be rejected");
            Check(!ShortcutCatalog.IsHttps("javascript:alert(1)"), "javascript: must be rejected");
            Check(!ShortcutCatalog.IsHttps("file:///C:/Windows"), "file: must be rejected");

            ((CheckBox)page.ShortcutOptions.Children[9]).IsChecked = true;
            ((CheckBox)page.ShortcutOptions.Children[10]).IsChecked = true;
            ((CheckBox)page.ShortcutOptions.Children[11]).IsChecked = true;
            ((CheckBox)page.ShortcutOptions.Children[12]).IsChecked = true;
            ((CheckBox)page.ShortcutOptions.Children[13]).IsChecked = true;
            Check((string)((Button)page.ShortcutBar.Children[10]).Tag == "https://godroll.tv/", "Godroll URL changed");
            Check(((Button)page.ShortcutBar.Children[10]).Visibility == Visibility.Visible, "Godroll icon not shown");
            Check(ApplicationData.Current.LocalSettings.Values["Shortcut:https://godroll.tv/"] is bool && (bool)ApplicationData.Current.LocalSettings.Values["Shortcut:https://godroll.tv/"], "Godroll setting not saved");
            Check((string)((Button)page.ShortcutBar.Children[11]).Tag == "https://d2raidguide.com/", "D2RaidGuide URL changed");
            Check(((Button)page.ShortcutBar.Children[11]).Visibility == Visibility.Visible, "D2RaidGuide icon not shown");
            Check(ApplicationData.Current.LocalSettings.Values["Shortcut:https://d2raidguide.com/"] is bool && (bool)ApplicationData.Current.LocalSettings.Values["Shortcut:https://d2raidguide.com/"], "D2RaidGuide setting not saved");
            Check((string)((Button)page.ShortcutBar.Children[12]).Tag == "https://destiny-armory.destiny-vaultd2kr.workers.dev/", "Black Armory URL changed");
            Check(((Button)page.ShortcutBar.Children[12]).Visibility == Visibility.Visible, "Black Armory icon not shown");
            Check(ApplicationData.Current.LocalSettings.Values["Shortcut:https://destiny-armory.destiny-vaultd2kr.workers.dev/"] is bool && (bool)ApplicationData.Current.LocalSettings.Values["Shortcut:https://destiny-armory.destiny-vaultd2kr.workers.dev/"], "Black Armory setting not saved");
            Check((string)((Button)page.ShortcutBar.Children[13]).Tag == "https://destiny-portal.destiny-vaultd2kr.workers.dev/", "Destiny Portal URL changed");
            Check(((Button)page.ShortcutBar.Children[13]).Visibility == Visibility.Visible, "Destiny Portal icon not shown");
            Check(ApplicationData.Current.LocalSettings.Values["Shortcut:https://destiny-portal.destiny-vaultd2kr.workers.dev/"] is bool && (bool)ApplicationData.Current.LocalSettings.Values["Shortcut:https://destiny-portal.destiny-vaultd2kr.workers.dev/"], "Destiny Portal setting not saved");
            ((CheckBox)page.ShortcutOptions.Children[0]).IsChecked = false;
            Check(((Button)page.ShortcutBar.Children[9]).Visibility == Visibility.Visible, "Check did not show selected icon");
            Check(((Button)page.ShortcutBar.Children[0]).Visibility == Visibility.Collapsed, "Uncheck did not hide selected icon");

            var reopened = new ShortcutHarness();
            Check(((CheckBox)reopened.ShortcutOptions.Children[9]).IsChecked == true && ((CheckBox)reopened.ShortcutOptions.Children[0]).IsChecked == false, "Selections not restored");
            Check(((CheckBox)reopened.ShortcutOptions.Children[10]).IsChecked == true, "Godroll selection not restored");
            Check(((CheckBox)reopened.ShortcutOptions.Children[11]).IsChecked == true, "D2RaidGuide selection not restored");
            Check(((CheckBox)reopened.ShortcutOptions.Children[12]).IsChecked == true, "Black Armory selection not restored");
            Check(((CheckBox)reopened.ShortcutOptions.Children[13]).IsChecked == true, "Destiny Portal selection not restored");
            Check(((CheckBox)reopened.ShortcutOptions.Children[1]).IsChecked == true, "Other selection changed");

            foreach (CheckBox option in reopened.ShortcutOptions.Children) option.IsChecked = false;
            Check(new ShortcutHarness().ShortcutBar.Children.Cast<Button>().All(b => b.Visibility == Visibility.Collapsed), "Empty selection not preserved");
            foreach (CheckBox option in reopened.ShortcutOptions.Children) option.IsChecked = true;
            Check(new ShortcutHarness().ShortcutBar.Children.Cast<Button>().All(b => b.Visibility == Visibility.Visible), "All selections not preserved");
            return 0;
        }
    }
}
"@

$temp = Join-Path ([IO.Path]::GetTempPath()) ('DestinyShortcutTest-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp -Force | Out-Null
try {
    $harnessPath = Join-Path $temp 'ShortcutHarness.cs'
    $exePath = Join-Path $temp 'ShortcutHarness.exe'
    [IO.File]::WriteAllText($harnessPath, $harnessSource, (New-Object Text.UTF8Encoding($false)))
    & $csc /nologo /langversion:7.3 /target:exe "/out:$exePath" $catalogPath $harnessPath
    if ($LASTEXITCODE -ne 0) { throw 'Shortcut test harness compilation failed' }
    & $exePath
    if ($LASTEXITCODE -ne 0) { throw 'Shortcut test harness execution failed' }
} finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
}

[xml]$xml = Get-Content (Join-Path $project 'MainPage.xaml') -Raw -Encoding UTF8
[xml]$proj = Get-Content (Join-Path $project 'DimGameBar.csproj') -Raw -Encoding UTF8
$items = @($proj.SelectNodes("//*[local-name()='Content']") | ForEach-Object Include)
$catalogSource = Get-Content $catalogPath -Raw -Encoding UTF8
foreach ($match in [regex]::Matches($catalogSource, '"([A-Za-z0-9]+Favicon\.png)"')) {
    $path = 'Assets\' + $match.Groups[1].Value
    if ($items -notcontains $path -or !(Test-Path (Join-Path $project $path))) { throw "Favicon not packaged: $path" }
    $bytes = [IO.File]::ReadAllBytes((Join-Path $project $path))
    if ([BitConverter]::ToString($bytes[0..7]) -ne '89-50-4E-47-0D-0A-1A-0A') { throw "Invalid PNG: $path" }
}
Write-Output 'PASS: 16 ordered shortcuts, HTTPS guard, toggle/persistence, packaged PNGs, UTF-8 XAML XML (PS 5.1/Roslyn C# 7.3)'
