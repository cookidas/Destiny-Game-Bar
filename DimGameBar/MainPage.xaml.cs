using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Windows.Data.Json;
using Windows.Storage;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace DimGameBar
{
    public sealed partial class MainPage : Page
    {
        private readonly SolidColorBrush translatedHighlightBrush = new SolidColorBrush(Color.FromArgb(255, 0, 103, 192));
        private readonly TranslationService translator = new TranslationService();

        private bool started;
        private bool closed;
        private string domTranslatorScript;
        private string targetLanguage = "ko";
        private bool languageInitialized;
        private bool isTranslating;
        private bool isPageTranslated;
        private int translationGeneration;
        private CancellationTokenSource translationCts;

        public MainPage()
        {
            InitializeComponent();
            InitializeShortcuts();
            InitializeLanguageSelector();
        }

        private void InitializeShortcuts()
        {
            var settings = ApplicationData.Current.LocalSettings;
            for (var i = 0; i < ShortcutCatalog.Sites.Length; i++)
            {
                var site = ShortcutCatalog.Sites[i];
                var key = site.SettingsKey;
                var selected = settings.Values[key] is bool saved ? saved : ShortcutCatalog.IsDefaultSelected(i);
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
                    CancelPendingTranslation();
                    isTranslating = false;
                    isPageTranslated = false;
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
                core.Navigate(ShortcutCatalog.DimUrl);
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

        public void CancelPendingTranslation()
        {
            translationGeneration++;
            var cts = translationCts;
            translationCts = null;
            if (cts != null)
            {
                try { cts.Cancel(); } catch (ObjectDisposedException) { }
            }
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

            var core = Browser.CoreWebView2;
            if (core == null || (!isPageTranslated && !isTranslating))
                return;

            var wasTranslated = isPageTranslated;
            CancelPendingTranslation();
            isTranslating = false;
            isPageTranslated = false;
            UpdateTranslateButtonVisual();

            try
            {
                if (wasTranslated)
                    await core.ExecuteScriptAsync("window.__dgbRestoreBlocks && window.__dgbRestoreBlocks();");
                if (!closed)
                    await TranslateCurrentPageAsync(core);
            }
            catch (Exception ex)
            {
                if (!closed)
                    ShowStatus("Translate failed: " + ex.Message);
            }
        }

        private async void TranslatePage(object sender, RoutedEventArgs args)
        {
            var core = Browser.CoreWebView2;
            if (core == null || isTranslating)
                return;

            if (isPageTranslated)
            {
                try
                {
                    await core.ExecuteScriptAsync("window.__dgbRestoreBlocks && window.__dgbRestoreBlocks();");
                }
                catch
                {
                    // Ignore restore errors if page already navigated or WebView closed.
                }
                if (closed)
                    return;

                isPageTranslated = false;
                UpdateTranslateButtonVisual();
                StatusText.Visibility = Visibility.Collapsed;
                return;
            }

            await TranslateCurrentPageAsync(core);
        }

        private async Task TranslateCurrentPageAsync(CoreWebView2 core)
        {
            CancelPendingTranslation();
            var generation = translationGeneration;
            var cts = new CancellationTokenSource();
            translationCts = cts;
            isTranslating = true;
            UpdateTranslateButtonVisual();

            try
            {
                await core.ExecuteScriptAsync(domTranslatorScript);
                if (closed || generation != translationGeneration)
                    return;

                var rawResult = await core.ExecuteScriptAsync("window.__dgbExtractBlocks();");
                if (closed || generation != translationGeneration)
                    return;

                var jsonStr = JsonValue.Parse(rawResult).GetString();
                var sourceArray = JsonArray.Parse(jsonStr);
                if (sourceArray.Count == 0)
                    return;

                var sourceBlocks = new List<string>(sourceArray.Count);
                for (var i = 0; i < sourceArray.Count; i++)
                    sourceBlocks.Add(sourceArray[i].GetString());

                var translatedBlocks = await translator.TranslateBlocksAsync(sourceBlocks, targetLanguage, cts.Token);
                if (closed || generation != translationGeneration || cts.IsCancellationRequested)
                    return;

                var outArray = new JsonArray();
                for (var i = 0; i < translatedBlocks.Count; i++)
                    outArray.Add(JsonValue.CreateStringValue(translatedBlocks[i]));

                await core.ExecuteScriptAsync("window.__dgbApplyBlocks(" + outArray.Stringify() + ");");
                if (closed || generation != translationGeneration)
                    return;

                isPageTranslated = true;
                StatusText.Visibility = Visibility.Collapsed;
            }
            catch (OperationCanceledException)
            {
                // Translation cancelled due to navigation, language switch, or widget shutdown.
            }
            catch (Exception ex)
            {
                if (!closed && generation == translationGeneration)
                    ShowStatus("Translate failed: " + ex.Message);
            }
            finally
            {
                if (ReferenceEquals(translationCts, cts))
                    translationCts = null;
                cts.Dispose();

                if (generation == translationGeneration)
                {
                    isTranslating = false;
                    if (!closed)
                        UpdateTranslateButtonVisual();
                }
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

        private void OnNavigationStarting(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
        {
            if (!ShortcutCatalog.IsHttps(args.Uri))
            {
                args.Cancel = true;
                ShowStatus("HTTPS 웹 페이지만 열 수 있습니다.");
                return;
            }
            CancelPendingTranslation();
            isTranslating = false;
            isPageTranslated = false;
            UpdateTranslateButtonVisual();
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
            if (ShortcutCatalog.IsHttps(args.Uri))
                sender.Navigate(args.Uri);
            else
                ShowStatus("HTTPS 웹 페이지만 열 수 있습니다.");
        }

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
            if (ShortcutCatalog.IsHttps(address))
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
            CancelPendingTranslation();
            Browser.Close();
        }
    }
}
