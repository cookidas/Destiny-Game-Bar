using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Windows.Data.Json;
using Windows.Storage;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace DimGameBar
{
    public sealed partial class MainPage : Page
    {
        private const string DimUrl = "https://app.destinyitemmanager.com/";
        private static readonly (string Name, string Url, string Icon)[] ShortcutSites =
        {
            ("DIM", "https://app.destinyitemmanager.com/", "DimFavicon.png"),
            ("Light.gg", "https://www.light.gg/", "LightGgFavicon.png"),
            ("Destiny Report", "https://destiny.report/", "DestinyReportFavicon.png"),
            ("D2ArmorPicker", "https://d2armorpicker.com/", "D2ArmorPickerFavicon.png"),
            ("Raid Report", "https://raid.report/", "RaidReportFavicon.png"),
            ("Bray.Tech", "https://bray.tech/", "BrayTechFavicon.png"),
            ("Blueberries.gg", "https://www.blueberries.gg/", "BlueberriesFavicon.png"),
            ("Engram.Blue", "https://engram.blue/", "EngramBlueFavicon.png"),
            ("Guardian.Report", "https://guardian.report/", "GuardianReportFavicon.png"),
            ("DestinyTracker", "https://destinytracker.com/", "DestinyTrackerFavicon.png"),
            ("Godroll.tv", "https://godroll.tv/", "GodrollFavicon.png"),
            ("D2RaidGuide", "https://d2raidguide.com/", "RaidGuideFavicon.png"),
            ("Google", "https://www.google.com/", "GoogleFavicon.png"),
            ("YouTube", "https://www.youtube.com/", "YouTubeFavicon.png"),
        };
        private bool started;
        private bool closed;

        // Korean Destiny 2 terminology glossary (applied only when target language is "ko")
        private static readonly (Regex Pattern, string Replacement)[] DestinyKoPreGlossary =
        {
            (new Regex(@"\bSalvation['’]s Edge\b", RegexOptions.IgnoreCase), "구원의 경계"),
            (new Regex(@"\bThe Desert Perpetual\b", RegexOptions.IgnoreCase), "영원의 사막"),
            (new Regex(@"\bDesert Perpetual\b", RegexOptions.IgnoreCase), "영원의 사막"),
            (new Regex(@"\bRoot of Nightmares\b", RegexOptions.IgnoreCase), "악몽의 뿌리"),
            (new Regex(@"\bCrota['’]s End\b", RegexOptions.IgnoreCase), "크로타의 최후"),
            (new Regex(@"\bKing['’]s Fall\b", RegexOptions.IgnoreCase), "왕의 몰락"),
            (new Regex(@"\bVow of the Disciple\b", RegexOptions.IgnoreCase), "신도의 서약"),
            (new Regex(@"\bVault of Glass\b", RegexOptions.IgnoreCase), "유리 금고"),
            (new Regex(@"\bDeep Stone Crypt\b", RegexOptions.IgnoreCase), "딥 스톤 무덤"),
            (new Regex(@"\bGarden of Salvation\b", RegexOptions.IgnoreCase), "구원의 정원"),
            (new Regex(@"\bLast Wish\b", RegexOptions.IgnoreCase), "마지막 소원"),
            (new Regex(@"\bVesper['’]s Host\b", RegexOptions.IgnoreCase), "베스퍼의 주인"),
            (new Regex(@"\bSundered Doctrine\b", RegexOptions.IgnoreCase), "분열된 교리"),
            (new Regex(@"\bWarlord['’]s Ruin\b", RegexOptions.IgnoreCase), "전쟁군주의 폐허"),
            (new Regex(@"\bGhosts of the Deep\b", RegexOptions.IgnoreCase), "심연의 유령"),
            (new Regex(@"\bSpire of the Watcher\b", RegexOptions.IgnoreCase), "감시자의 첨탑"),
            (new Regex(@"\bGrasp of Avarice\b", RegexOptions.IgnoreCase), "탐욕의 손아귀"),
            (new Regex(@"\bPit of Heresy\b", RegexOptions.IgnoreCase), "이단의 구덩이"),
            (new Regex(@"\bShattered Throne\b", RegexOptions.IgnoreCase), "조각난 왕관"),
            (new Regex(@"\bDamage [Pp]hase\b", RegexOptions.IgnoreCase), "딜 페이즈"),
            (new Regex(@"\bDPS [Pp]hase\b", RegexOptions.IgnoreCase), "딜 페이즈"),
            (new Regex(@"\bWipe [Mm]echanic\b", RegexOptions.IgnoreCase), "전멸 기믹"),
            (new Regex(@"\bAdd [Cc]lear\b", RegexOptions.IgnoreCase), "잡몹 처리"),
            (new Regex(@"\bAd [Cc]lear\b", RegexOptions.IgnoreCase), "잡몹 처리"),
            (new Regex(@"\bFireteams?\b", RegexOptions.IgnoreCase), "화력팀"),
            (new Regex(@"\bTormentors?\b", RegexOptions.IgnoreCase), "고문자"),
            (new Regex(@"\bSubjugators?\b", RegexOptions.IgnoreCase), "예속자"),
            (new Regex(@"\bThe Witness\b", RegexOptions.IgnoreCase), "목격자"),
            (new Regex(@"\bOverload\b", RegexOptions.IgnoreCase), "과부하"),
            (new Regex(@"\bUnstoppable\b", RegexOptions.IgnoreCase), "저지 불가"),
            (new Regex(@"\bEnrage\b", RegexOptions.IgnoreCase), "광폭화"),
            (new Regex(@"\bEncounters?\b", RegexOptions.IgnoreCase), "인카운터"),
            (new Regex(@"\bTriumphs?\b", RegexOptions.IgnoreCase), "업적"),
            (new Regex(@"\bCallouts?\b", RegexOptions.IgnoreCase), "브리핑"),
        };

        private static readonly (Regex Pattern, string Replacement)[] DestinyKoPostFixes =
        {
            (new Regex(@"만남\s*(\d+)"), "인카운터 $1"),
            (new Regex(@"고문관"), "고문자"),
            (new Regex(@"화재\s*팀"), "화력팀"),
            (new Regex(@"클리어\s*추가"), "잡몹 처리"),
            (new Regex(@"추가\s*클리어"), "잡몹 처리"),
            (new Regex(@"오라클\s*주문"), "신탁 순서"),
        };

        private static readonly HttpClient TranslateClient = CreateTranslateClient();
        private static readonly Dictionary<string, string> TranslationCache = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly SolidColorBrush translatedHighlightBrush = new SolidColorBrush(Color.FromArgb(255, 0, 103, 192));

        private string domTranslatorScript;
        private string targetLanguage = "ko";
        private bool languageInitialized;
        private bool isTranslating;
        private bool isPageTranslated;

        public MainPage()
        {
            InitializeComponent();
            InitializeShortcuts();
            InitializeLanguageSelector();
        }

        private static HttpClient CreateTranslateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");
            return client;
        }

        private void InitializeShortcuts()
        {
            var settings = ApplicationData.Current.LocalSettings;
            for (var i = 0; i < ShortcutSites.Length; i++)
            {
                var site = ShortcutSites[i];
                var key = "Shortcut:" + site.Url;
                var selected = settings.Values[key] is bool saved ? saved : i < 3;
                var button = new Button
                {
                    Style = (Style)Resources["ToolbarButton"],
                    Tag = site.Url,
                    Content = CreateShortcutIcon(site.Icon),
                    Visibility = selected ? Visibility.Visible : Visibility.Collapsed,
                };
                button.Click += OpenShortcut;
                ToolTipService.SetToolTip(button, site.Name);
                AutomationProperties.SetName(button, site.Name + " 열기");
                ShortcutBar.Children.Add(button);

                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                row.Children.Add(CreateShortcutIcon(site.Icon));
                row.Children.Add(new TextBlock { Text = site.Name, VerticalAlignment = VerticalAlignment.Center });
                var option = new CheckBox { Content = row, IsChecked = selected };
                AutomationProperties.SetName(option, site.Name);
                RoutedEventHandler changed = (s, e) =>
                {
                    var enabled = option.IsChecked == true;
                    button.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
                    settings.Values[key] = enabled;
                };
                option.Checked += changed;
                option.Unchecked += changed;
                ShortcutOptions.Children.Add(option);
            }
        }

        private static Image CreateShortcutIcon(string fileName) => new Image
        {
            Source = new BitmapImage(new Uri("ms-appx:///Assets/" + fileName)),
            Width = 24,
            Height = 24,
        };

        private async void OnLoaded(object sender, RoutedEventArgs args)
        {
            if (started)
                return;
            started = true;

            try
            {
                // Offload WebView2 rendering onto Windows WARP so 99% gaming GPU loads do not stall scrolling or dragging.
                Environment.SetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS", "--use-angle=warp");
                await Browser.EnsureCoreWebView2Async();
                if (closed)
                    return;

                var core = Browser.CoreWebView2;
                core.HistoryChanged += (s, e) => UpdateNavigation();
                core.NavigationStarting += OnNavigationStarting;
                core.NavigationCompleted += OnNavigationCompleted;
                core.NewWindowRequested += OnNewWindowRequested;
                core.ProcessFailed += (s, e) =>
                {
                    BackButton.IsEnabled = ForwardButton.IsEnabled = ReloadButton.IsEnabled = TranslateButton.IsEnabled = false;
                    ShowStatus("웹뷰가 중단됐습니다. 위젯을 닫고 다시 열어 주세요.");
                };
                core.Settings.IsStatusBarEnabled = false;

                var file = await StorageFile.GetFileFromApplicationUriAsync(new Uri("ms-appx:///DragBridge.js"));
                var script = await FileIO.ReadTextAsync(file);
                var transFile = await StorageFile.GetFileFromApplicationUriAsync(new Uri("ms-appx:///DomTranslator.js"));
                domTranslatorScript = await FileIO.ReadTextAsync(transFile);
                if (closed)
                    return;

                // Never inject the input shim into Bungie or identity-provider login pages.
                await core.AddScriptToExecuteOnDocumentCreatedAsync(
                    "if (window === window.top && location.origin === 'https://app.destinyitemmanager.com') {\n" +
                    script + "\n}");
                if (closed)
                    return;

                ReloadButton.IsEnabled = true;
                TranslateButton.IsEnabled = true;
                core.Navigate(DimUrl);
            }
            catch (Exception error)
            {
                if (!closed)
                    ShowStatus($"WebView2 초기화 실패 (0x{error.HResult:X8}). WebView2 Runtime 설치를 확인한 뒤 위젯을 다시 열어 주세요.");
            }
        }

        private void InitializeLanguageSelector()
        {
            var saved = ApplicationData.Current.LocalSettings.Values["TranslateLanguage"] as string;
            var defaultLang = string.IsNullOrEmpty(saved) ? "ko" : saved;
            var selectedIndex = 1; // 한국어 (Korean)
            for (var i = 0; i < LanguageSelector.Items.Count; i++)
            {
                if (LanguageSelector.Items[i] is ComboBoxItem item &&
                    string.Equals(item.Tag as string, defaultLang, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIndex = i;
                    targetLanguage = item.Tag as string;
                    break;
                }
            }
            LanguageSelector.SelectedIndex = selectedIndex;
            languageInitialized = true;
        }

        private async void OnLanguageChanged(object sender, SelectionChangedEventArgs args)
        {
            if (!languageInitialized)
                return;

            var item = LanguageSelector.SelectedItem as ComboBoxItem;
            var tag = item?.Tag as string;
            if (string.IsNullOrEmpty(tag) || tag == targetLanguage)
                return;

            targetLanguage = tag;
            ApplicationData.Current.LocalSettings.Values["TranslateLanguage"] = targetLanguage;

            // If currently viewing a translated page, restore and immediately re-translate in the new language.
            var core = Browser.CoreWebView2;
            if (core != null && isPageTranslated && !isTranslating)
            {
                await core.ExecuteScriptAsync("window.__dgbRestoreBlocks && window.__dgbRestoreBlocks();");
                isPageTranslated = false;
                UpdateTranslateButtonVisual();
                await TranslateCurrentPageAsync(core);
            }
        }

        private async void TranslatePage(object sender, RoutedEventArgs args)
        {
            var core = Browser.CoreWebView2;
            if (core == null || isTranslating)
                return;

            if (isPageTranslated)
            {
                await core.ExecuteScriptAsync("window.__dgbRestoreBlocks && window.__dgbRestoreBlocks();");
                isPageTranslated = false;
                UpdateTranslateButtonVisual();
                StatusText.Visibility = Visibility.Collapsed;
                return;
            }

            await TranslateCurrentPageAsync(core);
        }

        private async Task TranslateCurrentPageAsync(CoreWebView2 core)
        {
            isTranslating = true;
            UpdateTranslateButtonVisual();

            try
            {
                await core.ExecuteScriptAsync(domTranslatorScript);
                if (closed)
                    return;

                var rawResult = await core.ExecuteScriptAsync("window.__dgbExtractBlocks();");
                if (closed)
                    return;

                var jsonStr = JsonValue.Parse(rawResult).GetString();
                var sourceArray = JsonArray.Parse(jsonStr);
                if (sourceArray.Count == 0)
                    return;

                var lang = targetLanguage;
                var useKoGlossary = string.Equals(lang, "ko", StringComparison.OrdinalIgnoreCase);

                var toTranslate = new List<string>();
                var pendingSet = new HashSet<string>(StringComparer.Ordinal);
                var preparedList = new List<string>(sourceArray.Count);

                for (var i = 0; i < sourceArray.Count; i++)
                {
                    var orig = sourceArray[i].GetString();
                    var prepared = useKoGlossary ? ApplyKoPreGlossary(orig) : orig;
                    preparedList.Add(prepared);

                    var cacheKey = lang + "\0" + prepared;
                    if (!TranslationCache.ContainsKey(cacheKey) && pendingSet.Add(prepared))
                        toTranslate.Add(prepared);
                }

                if (toTranslate.Count > 0)
                    await TranslateBlocksInBatchesAsync(toTranslate, lang, useKoGlossary);
                if (closed)
                    return;

                var outArray = new JsonArray();
                for (var i = 0; i < preparedList.Count; i++)
                {
                    var key = lang + "\0" + preparedList[i];
                    var translated = TranslationCache.TryGetValue(key, out var cached) ? cached : preparedList[i];
                    outArray.Add(JsonValue.CreateStringValue(translated));
                }

                await core.ExecuteScriptAsync("window.__dgbApplyBlocks(" + outArray.Stringify() + ");");
                isPageTranslated = true;
            }
            catch (Exception ex)
            {
                if (!closed)
                    ShowStatus("Translate failed: " + ex.Message);
            }
            finally
            {
                isTranslating = false;
                if (!closed)
                    UpdateTranslateButtonVisual();
            }
        }

        private void UpdateTranslateButtonVisual()
        {
            TranslateButton.IsEnabled = !isTranslating && Browser.CoreWebView2 != null;
            TranslateIcon.Visibility = isTranslating ? Visibility.Collapsed : Visibility.Visible;
            TranslateProgress.Visibility = isTranslating ? Visibility.Visible : Visibility.Collapsed;
            TranslateProgress.IsActive = isTranslating;

            if (isPageTranslated)
                TranslateButton.Background = translatedHighlightBrush;
            else
                TranslateButton.ClearValue(Control.BackgroundProperty);
        }

        private static string ApplyKoPreGlossary(string markup)
        {
            if (string.IsNullOrEmpty(markup))
                return markup;

            var parts = Regex.Split(markup, "(</?[gv]\\d+>)");
            for (var i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0 || parts[i][0] == '<')
                    continue;
                var seg = parts[i];
                for (var j = 0; j < DestinyKoPreGlossary.Length; j++)
                    seg = DestinyKoPreGlossary[j].Pattern.Replace(seg, DestinyKoPreGlossary[j].Replacement);
                parts[i] = seg;
            }
            return string.Concat(parts);
        }

        private static string ApplyKoPostFixes(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            var result = text;
            for (var i = 0; i < DestinyKoPostFixes.Length; i++)
                result = DestinyKoPostFixes[i].Pattern.Replace(result, DestinyKoPostFixes[i].Replacement);
            return result;
        }

        private static async Task TranslateBlocksInBatchesAsync(List<string> items, string lang, bool useKoGlossary)
        {
            var batch = new List<string>();
            var charCount = 0;

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (batch.Count > 0 && (charCount + item.Length > 3200 || batch.Count >= 24))
                {
                    await TranslateBatchPostAsync(batch, lang, useKoGlossary);
                    batch.Clear();
                    charCount = 0;
                }
                batch.Add(item);
                charCount += item.Length;
            }

            if (batch.Count > 0)
                await TranslateBatchPostAsync(batch, lang, useKoGlossary);
        }

        private static async Task TranslateBatchPostAsync(List<string> batch, string lang, bool useKoGlossary)
        {
            try
            {
                var results = await CallChromeTranslatePostAsync(batch, lang);
                if (results.Count == batch.Count)
                {
                    for (var i = 0; i < batch.Count; i++)
                    {
                        var final = useKoGlossary ? ApplyKoPostFixes(results[i]) : results[i];
                        TranslationCache[lang + "\0" + batch[i]] = final;
                    }
                    return;
                }
            }
            catch
            {
                // Fall back to gtx endpoint per item if batch POST fails.
            }

            for (var i = 0; i < batch.Count; i++)
            {
                var translated = await CallGtxSingleAsync(batch[i], lang);
                var final = useKoGlossary ? ApplyKoPostFixes(translated) : translated;
                TranslationCache[lang + "\0" + batch[i]] = final;
            }
        }

        private static async Task<List<string>> CallChromeTranslatePostAsync(List<string> batch, string lang)
        {
            var url = "https://translate.googleapis.com/translate_a/t?client=dict-chrome-ex&sl=auto&tl=" +
                      Uri.EscapeDataString(lang);
            var form = new StringBuilder();
            for (var i = 0; i < batch.Count; i++)
            {
                if (i > 0) form.Append('&');
                form.Append("q=").Append(Uri.EscapeDataString(batch[i]));
            }

            using (var content = new StringContent(form.ToString(), Encoding.UTF8, "application/x-www-form-urlencoded"))
            using (var response = await TranslateClient.PostAsync(url, content))
            {
                response.EnsureSuccessStatusCode();
                var body = await response.Content.ReadAsStringAsync();
                var root = JsonArray.Parse(body);
                var results = new List<string>(batch.Count);

                if (batch.Count == 1 && root.Count == 2 &&
                    root[0].ValueType == JsonValueType.String && root[1].ValueType == JsonValueType.String)
                {
                    results.Add(root[0].GetString());
                    return results;
                }

                for (var i = 0; i < root.Count; i++)
                {
                    var item = root[i];
                    if (item.ValueType == JsonValueType.Array)
                    {
                        var pair = item.GetArray();
                        results.Add(pair.Count > 0 && pair[0].ValueType == JsonValueType.String ? pair[0].GetString() : "");
                    }
                    else if (item.ValueType == JsonValueType.String)
                    {
                        results.Add(item.GetString());
                    }
                }
                return results;
            }
        }

        private static async Task<string> CallGtxSingleAsync(string text, string lang)
        {
            var url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=" +
                      Uri.EscapeDataString(lang) + "&dt=t&q=" + Uri.EscapeDataString(text);
            using (var response = await TranslateClient.GetAsync(url))
            {
                response.EnsureSuccessStatusCode();
                var body = await response.Content.ReadAsStringAsync();
                var root = JsonArray.Parse(body);
                var segments = root[0].GetArray();
                var sb = new StringBuilder();
                for (var i = 0; i < segments.Count; i++)
                {
                    var seg = segments[i].GetArray();
                    if (seg.Count > 0 && seg[0].ValueType == JsonValueType.String)
                        sb.Append(seg[0].GetString());
                }
                return sb.ToString();
            }
        }

        private void OnNavigationStarting(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
        {
            if (!IsHttps(args.Uri))
            {
                args.Cancel = true;
                ShowStatus("HTTPS 웹 페이지만 열 수 있습니다.");
                return;
            }
            StatusText.Visibility = Visibility.Collapsed;
        }

        private void OnNavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            UpdateNavigation();
            isPageTranslated = false;
            UpdateTranslateButtonVisual();
            if (!args.IsSuccess && args.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                ShowStatus($"페이지를 불러오지 못했습니다 ({args.WebErrorStatus}). 새로고침을 눌러 다시 시도하세요.");
        }

        private void OnNewWindowRequested(CoreWebView2 sender, CoreWebView2NewWindowRequestedEventArgs args)
        {
            args.Handled = true;
            // shortcut: one browsing surface; add a transient child WebView if an OAuth provider requires window.opener.
            if (IsHttps(args.Uri))
                sender.Navigate(args.Uri);
            else
                ShowStatus("HTTPS 웹 페이지만 열 수 있습니다.");
        }

        private static bool IsHttps(string address) =>
            Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

        private void UpdateNavigation()
        {
            BackButton.IsEnabled = Browser.CoreWebView2?.CanGoBack == true;
            ForwardButton.IsEnabled = Browser.CoreWebView2?.CanGoForward == true;
        }

        private void GoBack(object sender, RoutedEventArgs args)
        {
            if (Browser.CoreWebView2?.CanGoBack == true)
                Browser.CoreWebView2.GoBack();
        }

        private void GoForward(object sender, RoutedEventArgs args)
        {
            if (Browser.CoreWebView2?.CanGoForward == true)
                Browser.CoreWebView2.GoForward();
        }

        private void Reload(object sender, RoutedEventArgs args) => Browser.CoreWebView2?.Reload();

        private void OpenShortcut(object sender, RoutedEventArgs args)
        {
            var address = (sender as Button)?.Tag as string;
            if (IsHttps(address))
                Browser.CoreWebView2?.Navigate(address);
        }

        private void ShowStatus(string message)
        {
            StatusText.Text = message;
            StatusText.Visibility = Visibility.Visible;
        }

        public void Close()
        {
            if (closed)
                return;
            closed = true;
            Browser.Close();
        }
    }
}
