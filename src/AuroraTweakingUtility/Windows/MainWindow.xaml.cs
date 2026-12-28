using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AuroraTweaks.Core.Engine;
using AuroraTweaks.Core.Insights;
using AuroraTweaks.Core.Models;
using AuroraTweakingUtility.Data;
using AuroraTweakingUtility.Interop;
using AuroraTweakingUtility.Models;
using AuroraTweakingUtility.Services;
using AuroraTweakingUtility.Views;

namespace AuroraTweakingUtility.Windows;

public partial class MainWindow : Window
{
    private readonly Dictionary<string, FrameworkElement> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RadioButton> _navButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _toastTimer;
    private readonly SystemMonitor _monitor = new();
    private readonly TweakService _tweaks;
    private FrameworkElement? _currentPage;
    private QuickSetupView? _quick;
    private HomeView? _home;
    private CleaningView? _cleaning;
    private string _currentKey = string.Empty;

    public MainWindow()
    {
        _tweaks = App.Tweaks;
        InitializeComponent();
        SourceInitialized += (_, _) => DwmHelper.ApplyWindowAttributes(this);

        // Keep the first window inside the working area on smaller displays.
        var workArea = SystemParameters.WorkArea;
        Width = Math.Min(Width, Math.Max(MinWidth, workArea.Width - 48));
        Height = Math.Min(Height, Math.Max(MinHeight, workArea.Height - 48));

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3800) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            HideToast();
        };

        foreach (var button in new[] { NavHome, NavQuick, NavGeneral, NavDebloat, NavCleaning, NavNetwork, NavAdvanced, NavPerformance, NavSettings })
        {
            _navButtons[(string)button.Tag] = button;
            button.Checked += OnNavChecked;
        }

        DetailOverlay.ApplyRequested += OnDetailApplyRequested;
        UninstallerOverlay.Dialogs = Dialog;
        _tweaks.StateChanged += OnTweakStateChanged;
        AuroraShared.Loc.Changed += OnLanguageChanged;
        ApplyLanguageTexts();
        UpdateEditionBar();

        Loaded += OnLoaded;
        Closed += (_, _) =>
        {
            _monitor.Stop();
            _tweaks.StateChanged -= OnTweakStateChanged;
            AuroraShared.Loc.Changed -= OnLanguageChanged;
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyLanguageTexts();
        UpdateEditionBar();
        NavHome.IsChecked = true;
        Dispatcher.BeginInvoke(new Action(() => UpdateNavHighlight(false)), DispatcherPriority.Loaded);
        _monitor.Start();
        Motion.FadeSlideIn(ShellGrid, 0, 10, 300);
        _ = LoadInitialAsync();
    }

    private async Task LoadInitialAsync()
    {
        try
        {
            if (!_tweaks.StatesLoaded)
            {
                await _tweaks.LoadStatesAsync();
            }
        }
        catch
        {
            // A broken revert folder must not stop the app. Cards stay off.
        }

        RefreshViews();
        if (_home is not null)
        {
            await _home.RefreshBackupsAsync();
        }
        if (_quick is not null && _tweaks.StatesLoaded)
        {
            _quick.RefreshFromCards();
        }
    }

    private void OnTweakStateChanged()
    {
        _home?.RefreshStats();
        _quick?.RefreshFromCards();
        UpdateEditionBar();
    }

    private void RefreshViews()
    {
        _home?.RefreshStats();
        _quick?.RefreshFromCards();
        UpdateEditionBar();
    }

    // ------------------------------------------------------------------ edition bar + language

    private void UpdateEditionBar()
    {
        if (EditionBar is null)
        {
            return;
        }

        if (!AppEdition.HasProgressBar)
        {
            EditionBar.Visibility = Visibility.Collapsed;
            return;
        }

        EditionBar.Visibility = Visibility.Visible;
        var applied = _tweaks.AppliedCount;
        var limit = _tweaks.Limit;
        ProgressText.Text = AppEdition.IsFree
            ? AuroraShared.Loc.F("edition.freeProgress", "{0}/{1} free tweaks applied", applied, limit)
            : AuroraShared.Loc.F("edition.progress", "{0}/{1} tweaks applied", applied, limit);
        LimitNote.Visibility = AppEdition.IsFree ? Visibility.Visible : Visibility.Collapsed;
        if (AppEdition.IsFree)
        {
            LimitNote.Text = AuroraShared.Loc.T("edition.freePermanent", "Your first 10 tweaks are yours for good. You cannot swap them for others.");
        }
        UpdateProgressFill();
    }

    private void UpdateProgressFill()
    {
        if (ProgressTrack is null || ProgressFill is null || ProgressTrack.ActualWidth <= 0)
        {
            return;
        }

        var fraction = Math.Clamp((double)_tweaks.AppliedCount / Math.Max(1, _tweaks.Limit), 0, 1);
        ProgressFill.Width = ProgressTrack.ActualWidth * fraction;
    }

    private void OnProgressTrackSizeChanged(object sender, SizeChangedEventArgs e) => UpdateProgressFill();

    private void ApplyLanguageTexts()
    {
        foreach (var pair in _navButtons)
        {
            if (FindFirstText(pair.Value) is { } text)
            {
                text.Text = AuroraShared.Loc.T("nav." + pair.Key, text.Text);
            }
        }

        SectionOptimizations.Text = AuroraShared.Loc.T("section.optimizations", "Optimizations");
        SectionMonitoring.Text = AuroraShared.Loc.T("section.monitoring", "Monitoring");
        SectionApp.Text = AuroraShared.Loc.T("section.app", "App");
    }

    private static TextBlock? FindFirstText(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is TextBlock block)
            {
                return block;
            }
            if (FindFirstText(child) is { } nested)
            {
                return nested;
            }
        }
        return null;
    }

    private void OnLanguageChanged()
    {
        ApplyLanguageTexts();
        var key = string.IsNullOrEmpty(_currentKey) ? "home" : _currentKey;
        if (DetailOverlay.IsOpen)
        {
            DetailOverlay.Close();
        }
        if (_currentPage is not null)
        {
            PageHost.Children.Remove(_currentPage);
        }
        _currentPage = null;
        _pages.Clear();
        _quick = null;
        _home = null;
        _cleaning = null;
        _currentKey = string.Empty;
        Navigate(key);
        UpdateNavHighlight(false);
        UpdateEditionBar();
    }

    // ------------------------------------------------------------------ navigation

    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string key })
        {
            Navigate(key);
            UpdateNavHighlight(true);
        }
    }

    private void Navigate(string key)
    {
        if (string.Equals(_currentKey, key, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var page = GetOrCreatePage(key);
        _currentKey = key;

        if (_currentPage is not null)
        {
            _currentPage.BeginAnimation(OpacityProperty, null);
            _currentPage.Visibility = Visibility.Collapsed;
        }

        _currentPage = page;
        if (page is HomeView homeView)
        {
            homeView.RefreshStats();
            _ = homeView.RefreshBackupsAsync();
        }
        else if (page is QuickSetupView quick)
        {
            if (!_pages.ContainsKey("quick-shown"))
            {
                _pages["quick-shown"] = quick;
                quick.ResetScroll();
                _ = quick.RescanAsync();
            }
            else
            {
                quick.RefreshFromCards();
            }
        }

        if (!PageHost.Children.Contains(page))
        {
            PageHost.Children.Add(page);
        }

        page.Visibility = Visibility.Visible;
        page.BeginAnimation(OpacityProperty, null);
        page.Opacity = 1;
    }

    private FrameworkElement GetOrCreatePage(string key)
    {
        if (_pages.TryGetValue(key, out var existing))
        {
            return existing;
        }

        FrameworkElement page;
        if (key.Equals("home", StringComparison.OrdinalIgnoreCase))
        {
            _home = new HomeView(_monitor, _tweaks);
            _home.NavigateRequested += NavigateFromHome;
            _home.RestorePointRequested += OnRestorePointRequested;
            _home.AppliedTweaksRequested += OnAppliedTweaksRequested;
            _home.BackupsRequested += OnBackupsRequested;
            page = _home;
        }
        else if (key.Equals("quick", StringComparison.OrdinalIgnoreCase))
        {
            _quick = new QuickSetupView(_tweaks);
            _quick.ToggleRequested += OnCardToggle;
            _quick.CardActivated += DetailOverlay.Open;
            _quick.OptimizeRequested += OnQuickOptimizeRequested;
            _quick.RescanRequested += OnQuickRescan;
            page = _quick;
        }
        else if (key.Equals("cleaning", StringComparison.OrdinalIgnoreCase))
        {
            _cleaning = new CleaningView();
            _cleaning.Dialogs = Dialog;
            _cleaning.UninstallerRequested += () => UninstallerOverlay.Open();
            _cleaning.NotifyRequested += ShowToast;
            page = _cleaning;
        }
        else if (key.Equals("performance", StringComparison.OrdinalIgnoreCase))
        {
            page = new PerformanceView(_monitor);
        }
        else if (key.Equals("settings", StringComparison.OrdinalIgnoreCase))
        {
            page = new SettingsView();
        }
        else
        {
            var data = TweakCatalog.Pages.FirstOrDefault(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                ?? TweakCatalog.Pages[0];
            var view = new CategoryView(data);
            view.CardActivated += DetailOverlay.Open;
            view.ToggleRequested += OnCardToggle;
            view.OptimizeAppsRequested += () => _ = RunOptimizeFlowAsync(OptimizationBundles.Apps, null);
            page = view;
        }

        _pages[key] = page;
        return page;
    }

    private void NavigateFromHome(string key)
    {
        if (_navButtons.TryGetValue(key, out var button))
        {
            if (button.IsChecked == true)
            {
                Navigate(key);
                UpdateNavHighlight(true);
            }
            else
            {
                button.IsChecked = true;
            }
        }
    }

    private void UpdateNavHighlight(bool animate)
    {
        var current = _navButtons.Values.FirstOrDefault(b => b.IsChecked == true);
        if (current is null || NavPanel.Parent is not UIElement host)
        {
            return;
        }

        var y = current.TranslatePoint(new Point(0, 0), host).Y;
        if (double.IsNaN(y) || y < 0)
        {
            return;
        }

        if (!animate)
        {
            NavHighlightTransform.BeginAnimation(TranslateTransform.YProperty, null);
            NavHighlightTransform.Y = y;
            return;
        }

        NavHighlightTransform.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(y, TimeSpan.FromMilliseconds(250)) { EasingFunction = Motion.Ease });
    }

    // ------------------------------------------------------------------ tweak toggles

    private async void OnCardToggle(TweakCard card)
    {
        try
        {
            await ToggleCardAsync(card);
        }
        catch (Exception ex)
        {
            ShowToast("Something went wrong: " + ShortLine(ex.Message));
            CrashReporter.WriteHandled("Toggle", ex);
        }
    }

    private async Task ToggleCardAsync(TweakCard card)
    {
        if (card.IsBusy || card.IsLocked)
        {
            return;
        }

        if (card.IsOn)
        {
            await RunCardChangeAsync(card, false, null);
            return;
        }

        if (card.IsPowerPlanGroup)
        {
            var index = await ChoosePowerPresetAsync(card);
            if (index is null)
            {
                return;
            }
            await RunCardChangeAsync(card, true, index);
            return;
        }

        if (card.HasRisk)
        {
            var ok = await ConfirmRiskAsync(card);
            if (!ok)
            {
                return;
            }
        }

        await RunCardChangeAsync(card, true, null);
    }

    private async void OnDetailApplyRequested(TweakCard card, int? presetIndex)
    {
        if (card.IsBusy || card.IsLocked)
        {
            return;
        }

        if (card.IsPowerPlanGroup)
        {
            var index = presetIndex ?? card.SelectedPresetIndex;
            if (card.IsOn && index == card.SelectedPresetIndex)
            {
                ShowToast($"{card.Presets[index].Label} is already the active power plan.");
                return;
            }
            await RunCardChangeAsync(card, true, index);
            return;
        }

        if (card.IsOn)
        {
            await RunCardChangeAsync(card, false, null);
            return;
        }

        if (card.HasRisk)
        {
            var ok = await ConfirmRiskAsync(card);
            if (!ok)
            {
                return;
            }
        }

        await RunCardChangeAsync(card, true, null);
    }

    private async Task<bool> RunCardChangeAsync(TweakCard card, bool on, int? presetIndex)
    {
        card.IsBusy = true;
        try
        {
            var result = await _tweaks.SetAsync(card, on, presetIndex);
            if (result.Success)
            {
                ShowToast(FormatResult(card, on, result.Message));
            }
            else
            {
                ShowToast($"{card.Title}: {ShortLine(result.Message)}");
            }
            RefreshViews();
            if (on && result.Success && card.RequiresReboot)
            {
                await PromptRestartAsync([card]);
            }
            return result.Success;
        }
        finally
        {
            card.IsBusy = false;
        }
    }

    private async Task<bool> ConfirmRiskAsync(TweakCard card)
    {
        return await Dialog.ConfirmAsync(new ConfirmRequest
        {
            Title = card.RiskWarningTitle,
            Intro = card.IsRisky
                ? $"{card.Title} can break or change things you may rely on."
                : $"{card.Title} changes how Windows behaves.",
            Message = card.RiskNote ?? "This tweak changes Windows behavior.",
            IconKey = "lock",
            Danger = card.IsRisky,
            ConfirmLabel = card.IsRisky ? "Apply anyway" : "Apply",
            CancelLabel = "Cancel",
            FootNote = "You can undo it from the same switch at any time.",
        });
    }

    private async Task<int?> ChoosePowerPresetAsync(TweakCard card)
    {
        var options = new List<ChooseOption>();
        for (var i = 0; i < card.Presets.Count; i++)
        {
            var preset = card.Presets[i];
            options.Add(new ChooseOption
            {
                Title = preset.Label,
                Badge = preset.Badge ?? string.Empty,
                Description = preset.Hint ?? string.Empty,
                Footnote = card.IsOn && card.SelectedPresetIndex == i ? "Current" : string.Empty,
            });
        }

        return await Dialog.ChooseAsync(new ChooseRequest
        {
            Title = "Power plan",
            Intro = "Choose which plan Aurora switches to. Your current Windows plan is backed up first, so you can switch back at any time.",
            IconKey = "power",
            Options = options,
            CancelLabel = "Cancel",
        });
    }

    // ------------------------------------------------------------------ quick setup / optimize apps

    private void OnQuickRescan()
    {
        if (_quick is not null)
        {
            _ = _quick.RescanAsync();
        }
    }

    private async void OnQuickOptimizeRequested(OptimizationPlan plan, DetectedComponent? component)
    {
        await RunOptimizeFlowAsync(plan, component);
    }

    private async Task RunOptimizeFlowAsync(OptimizationPlan plan, DetectedComponent? component)
    {
        if (Dialog.IsProgressRunning || Dialog.IsOpen)
        {
            return;
        }

        var vendor = component?.Vendor;

        int AddedKeys(OptimizeTier tier)
        {
            var keys = OptimizationBundles.KeysFor(plan, tier, vendor);
            if (tier == OptimizeTier.Safe)
            {
                return keys.Count;
            }
            var previous = OptimizationBundles.KeysFor(plan, (OptimizeTier)((int)tier - 1), vendor);
            return keys.Except(previous, StringComparer.OrdinalIgnoreCase).Count();
        }

        ChooseOption MakeOption(OptimizeTier tier, string name, string summary, string warning, bool danger)
        {
            var keys = OptimizationBundles.KeysFor(plan, tier, vendor);
            var cards = _tweaks.CardsForKeys(keys);
            var on = cards.Count(c => c.IsOn);
            var added = AddedKeys(tier);
            var text = summary + $" Adds {added} tweak{(added == 1 ? string.Empty : "s")}.";
            if (on > 0 && cards.Count > 0)
            {
                text += $" {on} already on.";
            }
            return new ChooseOption
            {
                Title = name,
                Description = text,
                Warning = warning,
                IsDanger = danger && !string.IsNullOrWhiteSpace(warning),
            };
        }

        var options = new List<ChooseOption>
        {
            MakeOption(OptimizeTier.Safe, plan.SafeName, plan.SafeSummary, string.Empty, false),
            MakeOption(OptimizeTier.Moderate, plan.ModerateName, plan.ModerateSummary, plan.ModerateWarning ?? string.Empty, false),
            MakeOption(OptimizeTier.Maximum, plan.MaximumName, plan.MaximumSummary, plan.MaxWarning, true),
        };

        var title = component is not null
            ? $"Optimize {plan.Title}"
            : plan.Id == "apps" ? "Optimize apps" : $"Optimize {plan.Title}";
        var iconKey = component?.Icon ?? (plan.Id == "qol" ? "qol" : "spark");

        var choice = await Dialog.ChooseAsync(new ChooseRequest
        {
            Title = title,
            Intro = "Choose a tier. Aurora applies the tweaks one by one and lists every one below with a switch, so you can turn any of them off again.",
            IconKey = iconKey,
            Options = options,
            CancelLabel = "Cancel",
        });
        if (choice is null)
        {
            return;
        }

        var chosen = (OptimizeTier)choice.Value;
        var chosenCards = _tweaks.CardsForKeys(OptimizationBundles.KeysFor(plan, chosen, vendor));
        if (chosenCards.Count == 0)
        {
            ShowToast("No tweaks in that tier apply to this PC.");
            return;
        }

        BulkOutcome? outcome = null;
        var error = await Dialog.RunProgressAsync(
            $"Applying {plan.Title}",
            $"Installing the {TierLabel(plan, chosen)} set: {chosenCards.Count} tweaks… Cancel stops after the current tweak.",
            "spark",
            async (progress, ct) =>
            {
                outcome = await _tweaks.ApplyManyAsync(chosenCards, progress, ct);
            });

        if (error is not null)
        {
            var cancelled = error is OperationCanceledException;
            ShowToast(cancelled ? $"{plan.Title}: cancelled." : $"{plan.Title}: {ShortLine(error.Message)}");
            RefreshViews();
            return;
        }
        if (outcome is null)
        {
            return;
        }

        if (!plan.Id.Equals("apps", StringComparison.OrdinalIgnoreCase))
        {
            _quick?.SetAppliedTier(plan.Id, chosen);
        }
        RefreshViews();
        ShowToast(BuildBulkToast(plan, chosen, outcome));
        if (outcome.Applied > 0 || outcome.AlreadyOn > 0)
        {
            await PromptRestartAsync(chosenCards);
        }
    }

    private static string TierLabel(OptimizationPlan plan, OptimizeTier tier) => tier switch
    {

        OptimizeTier.Safe => plan.SafeName,
        OptimizeTier.Moderate => plan.ModerateName,
        _ => plan.MaximumName,
    };

    private static string BuildBulkToast(OptimizationPlan plan, OptimizeTier tier, BulkOutcome outcome)
    {
        var text = outcome.Cancelled
            ? $"{plan.Title}: cancelled. {outcome.Applied} applied"
            : $"{plan.Title}: {TierLabel(plan, tier)} set done. {outcome.Applied} applied";
        if (outcome.AlreadyOn > 0) text += $", {outcome.AlreadyOn} already on";
        if (outcome.Skipped > 0) text += $", {outcome.Skipped} not for this PC";
        if (outcome.Failed > 0) text += $", {outcome.Failed} failed";
        text += ".";
        if (outcome.Failed > 0 && outcome.Errors.Count > 0)
        {
            text += " " + ShortLine(outcome.Errors[0]);
        }
        if (!string.IsNullOrWhiteSpace(outcome.Note))
        {
            text += " " + outcome.Note;
        }
        return text;
    }

    // ------------------------------------------------------------------ restore point

    private async void OnRestorePointRequested()
    {
        if (Dialog.IsProgressRunning)
        {
            return;
        }

        RestorePointResult? result = null;
        var error = await Dialog.RunProgressAsync(
            "Creating a restore point",
            "Windows is saving a System Restore point. This can take a moment.",
            "backup",
            async (_, ct) =>
            {
                result = await _tweaks.CreateRestorePointAsync(ct);
            });

        if (error is not null)
        {
            ShowToast(error is OperationCanceledException ? "Restore point cancelled." : "Restore point failed: " + ShortLine(error.Message));
            if (_home is not null)
            {
                await _home.RefreshBackupsAsync();
            }
            return;
        }

        if (result is null)
        {
            return;
        }

        if (result.Success)
        {
            ShowToast("Restore point created. Windows System Protection lists it as \"Aurora Tweaks\".");
        }
        else if (result.UsedFallback)
        {
            ShowToast(result.Message);
        }
        else
        {
            ShowToast("Restore point failed: " + ShortLine(result.Message));
        }

        if (_home is not null)
        {
            await _home.RefreshBackupsAsync();
        }
    }

    // ------------------------------------------------------------------ home lists

    private void OnAppliedTweaksRequested()
    {
        Records.Open(
            "Applied tweaks",
            "Every tweak that is switched on right now. Restore any of them to undo it.",
            "sliders",
            "No tweaks applied yet.",
            BuildAppliedRows);
    }

    private IReadOnlyList<OverlayRow> BuildAppliedRows()
    {
        var rows = new List<OverlayRow>();
        foreach (var card in _tweaks.AppliedCards())
        {
            var item = card;
            var subtitle = string.IsNullOrWhiteSpace(item.CategoryName) ? "Applied" : item.CategoryName;
            if (item.RequiresReboot)
            {
                subtitle += " · Restart needed";
            }
            rows.Add(new OverlayRow
            {
                Title = item.Title,
                Subtitle = subtitle,
                IconKey = item.Icon,
                ActionLabel = "Restore",
                Action = () => RestoreFromOverlayAsync(item),
            });
        }
        return rows;
    }

    private async Task RestoreFromOverlayAsync(TweakCard card)
    {
        if (card.IsBusy || card.IsLocked)
        {
            return;
        }
        await RunCardChangeAsync(card, false, null);
    }

    private async void OnBackupsRequested()
    {
        var backups = await _tweaks.GetBackupsAsync();
        Records.Open(
            "Backups",
            "Restore points and registry backups made by Aurora, newest first.",
            "backup",
            "No backups yet.",
            () => backups.Select(entry => new OverlayRow
            {
                Title = entry.Name,
                Subtitle = entry.Kind,
                IconKey = "backup",
            }).ToList());
    }

    // ------------------------------------------------------------------ restart prompt

    private async Task PromptRestartAsync(IEnumerable<TweakCard> cards)
    {
        var pending = cards.Where(c => c.IsOn && c.RequiresReboot).ToList();
        if (pending.Count == 0)
        {
            return;
        }

        var message = pending.Count == 1
            ? $"\"{pending[0].Title}\" needs a restart to take effect."
            : $"{pending.Count} tweaks need a restart to take effect.";
        var ok = await Dialog.ConfirmAsync(new ConfirmRequest
        {
            Title = "Restart your PC?",
            Intro = "You are done applying tweaks. Some of them work only after a restart.",
            Message = message,
            IconKey = "refresh",
            ConfirmLabel = "Restart now",
            CancelLabel = "Later",
            FootNote = "Choose Later to restart yourself. Your tweaks stay applied.",
        });
        if (!ok)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 3 /c \"Aurora Tweaks: restarting to finish your tweaks.\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            ShowToast("Restarting your PC…");
        }
        catch (Exception ex)
        {
            ShowToast("Restart failed: " + ShortLine(ex.Message));
        }
    }

    private static string FormatResult(TweakCard card, bool on, string message)
    {
        var fallback = card.IsPowerPlanGroup ? string.Empty : on ? $"{card.Title} applied." : $"{card.Title} reverted.";
        if (string.IsNullOrWhiteSpace(message))
        {
            return fallback;
        }
        if (message.Contains("restore point limit", StringComparison.OrdinalIgnoreCase))
        {
            return $"{fallback} {RestorePointService.DailyLimitMessage}".Trim();
        }
        return message;
    }

    private static string ShortLine(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "unknown error";
        }
        var line = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? text;
        return line.Length > 180 ? line[..180] + "…" : line.Trim();
    }

    // ------------------------------------------------------------------ toast + window chrome

    private void ShowToast(string message)
    {
        _toastTimer.Stop();
        ToastText.Text = message;
        Toast.Visibility = Visibility.Visible;

        Toast.BeginAnimation(OpacityProperty, null);
        Toast.Opacity = 0;
        ToastTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        ToastTranslate.Y = 10;

        var ease = Motion.Ease;
        var duration = Motion.Normal;
        Toast.BeginAnimation(OpacityProperty, new DoubleAnimation(1, duration) { EasingFunction = ease });
        ToastTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
        _toastTimer.Start();
    }

    private void HideToast()
    {
        var ease = Motion.Ease;
        var duration = TimeSpan.FromMilliseconds(190);
        var fade = new DoubleAnimation(0, duration) { EasingFunction = ease };
        fade.Completed += (_, _) =>
        {
            if (!_toastTimer.IsEnabled)
            {
                Toast.Visibility = Visibility.Collapsed;
            }
        };
        Toast.BeginAnimation(OpacityProperty, fade);
        ToastTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, duration) { EasingFunction = ease });
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (MaximizeGlyph is null)
        {
            return;
        }

        MaximizeGlyph.Data = (Geometry)FindResource(WindowState == WindowState.Maximized ? "IconRestore" : "IconMaximize");
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        if (Dialog.IsOpen)
        {
            Dialog.Close();
            e.Handled = true;
        }
        else if (Records.IsOpen)
        {
            Records.Close();
            e.Handled = true;
        }
        else if (UninstallerOverlay.IsOpen)
        {
            UninstallerOverlay.Close();
            e.Handled = true;
        }
        else if (DetailOverlay.IsOpen)
        {
            DetailOverlay.Close();
            e.Handled = true;
        }
    }
}
