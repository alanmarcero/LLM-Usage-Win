using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LlmUsageWin.Models;
using LlmUsageWin.Services;

namespace LlmUsageWin.Views;

public partial class TrayPopoverWindow : Window
{
    private readonly UsageProviders _providers;
    private readonly UpdateService _updateService;
    private readonly WindowManager _windowManager;
    private readonly Action _onQuit;
    private readonly Action _onCheckUpdates;

    private bool _renderPending;
    private DateTime _lastDeactivatedUtc = DateTime.MinValue;

    public bool WasJustDismissed => (DateTime.UtcNow - _lastDeactivatedUtc).TotalMilliseconds < 220;

    public TrayPopoverWindow(
        UsageProviders providers,
        UpdateService updateService,
        WindowManager windowManager,
        Action onCheckUpdates,
        Action onQuit)
    {
        InitializeComponent();
        _providers = providers;
        _updateService = updateService;
        _windowManager = windowManager;
        _onCheckUpdates = onCheckUpdates;
        _onQuit = onQuit;

        VersionLabel.Text = $"v{UpdateService.CurrentVersionString}";

        _providers.StateChanged += ScheduleRender;
        AppConfig.Shared.PropertyChanged += (_, _) => ScheduleRender();
        Deactivated += OnWindowDeactivated;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Hide();
        };

        Render();
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (PlatformsPopup.IsOpen || MorePopup.IsOpen)
            return;

        _lastDeactivatedUtc = DateTime.UtcNow;
        Hide();
    }

    public void RefreshNow()
    {
        Render();
    }

    private void ScheduleRender()
    {
        if (!IsVisible || _renderPending) return;
        _renderPending = true;
        Dispatcher.BeginInvoke(async () =>
        {
            await Task.Delay(80);
            _renderPending = false;
            if (IsVisible) Render();
        });
    }

    private void Render()
    {
        var p = ThemeHelper.CurrentPalette();
        OuterCard.Background = p.WindowBackground;
        OuterCard.BorderBrush = p.BorderBrush;
        HeaderBorder.Background = p.HeaderBackground;
        HeaderDivider.Background = p.DividerBrush;
        FooterDivider.Background = p.DividerBrush;
        FooterBorder.Background = p.HeaderBackground;

        VersionLabel.Foreground = p.TextSecondary;
        RefreshAllButton.Background = Brushes.Transparent;
        RefreshAllButton.Foreground = _providers.IsAnyRefreshing ? p.DividerBrush : p.TextSecondary;
        RefreshAllButton.IsEnabled = !_providers.IsAnyRefreshing;

        ModelPricesButton.Foreground = p.TextSecondary;
        PlatformsButton.Foreground = p.TextSecondary;
        MoreButton.Foreground = p.TextSecondary;
        QuitButton.Foreground = p.TextSecondary;

        PlatformsPopupBorder.Background = p.CardBackground;
        PlatformsPopupBorder.BorderBrush = p.BorderBrush;
        MorePopupBorder.Background = p.CardBackground;
        MorePopupBorder.BorderBrush = p.BorderBrush;

        RenderProviderChips(p);
        RenderSections(p);
    }

    private void RenderProviderChips(ThemePalette p)
    {
        ProviderChipsPanel.Children.Clear();
        foreach (var svc in _providers.VisibleServices)
        {
            var isSelected = _providers.SelectedTrayProviderId == svc.Provider.Id;
            var display = _providers.TrayDisplayFor(svc);

            var chipContent = new StackPanel { Orientation = Orientation.Horizontal };
            chipContent.Children.Add(new TextBlock
            {
                Text = svc.Provider.BadgeGlyph,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = isSelected ? p.AccentBrush : p.TextSecondary,
                Margin = new Thickness(0, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            chipContent.Children.Add(new TextBlock
            {
                Text = display,
                FontSize = 11,
                FontFamily = new FontFamily("Cascadia Mono, Segoe UI"),
                FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = p.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            var chip = new Button
            {
                Content = chipContent,
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(4, 0, 0, 0),
                Background = isSelected ? p.AccentFillBrush : p.SubtleFill,
                BorderBrush = isSelected ? p.AccentBrush : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = $"Show {svc.Provider.DisplayName} in the system tray"
            };
            chip.Click += (_, _) =>
            {
                _providers.SelectedTrayProviderId = svc.Provider.Id;
                Render();
            };
            ProviderChipsPanel.Children.Add(chip);
        }
    }

    private void RenderSections(ThemePalette p)
    {
        SectionsPanel.Children.Clear();
        var visible = _providers.VisibleServices;

        for (int i = 0; i < visible.Count; i++)
        {
            if (i > 0)
            {
                SectionsPanel.Children.Add(new Border
                {
                    Height = 1,
                    Background = p.DividerBrush,
                    Margin = new Thickness(16, 0, 16, 0)
                });
            }
            SectionsPanel.Children.Add(BuildProviderSection(visible[i], p));
        }
    }

    private UIElement BuildProviderSection(UsageService service, ThemePalette p)
    {
        var panel = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };
        panel.Children.Add(BuildProviderHeader(service, p));

        if (service.Provider.Id == UsageProvider.Cursor.Id)
        {
            panel.Children.Add(BuildMetricPickerRow(
                UsageProviders.CursorMetricOptions,
                _providers.CursorTrayMetricId,
                "Other Models",
                "Choose which Cursor metric shows in the system tray",
                id => { _providers.SetCursorTrayMetric(id); Render(); },
                p));
        }

        if (service.Provider.Id == UsageProvider.Gemini.Id)
        {
            panel.Children.Add(BuildMetricPickerRow(
                UsageProviders.GeminiMetricOptionsFor(service.UsageData),
                _providers.GeminiTrayMetricId,
                "Session",
                "Choose which Gemini usage shows in the system tray",
                id => { _providers.SetGeminiTrayMetric(id); Render(); },
                p));
            AddGeminiRows(panel, service, p);
        }
        else
        {
            if (service.Provider.Id != UsageProvider.Cursor.Id
                && (service.Provider.Id != UsageProvider.Codex.Id || service.UsageData.HasDailyLimit))
            {
                var isUnavailable = service.UsageData.IsPrimarySessionUnavailable(service.Provider);
                panel.Children.Add(BuildUsageRow(
                    service.Provider.PrimaryLabel,
                    service.UsageData.Percentage,
                    service.DailyResetCountdown,
                    isUnavailable,
                    null,
                    null,
                    p));
            }

            if (service.Provider.SecondaryLabel is string secLabel)
            {
                panel.Children.Add(BuildUsageRow(
                    secLabel,
                    service.UsageData.WeeklyPercentage,
                    service.WeeklyResetCountdown,
                    false,
                    null,
                    null,
                    p));
            }

            if (service.UsageData.SonnetWeeklyPercentage is not null)
            {
                panel.Children.Add(BuildUsageRow(
                    service.UsageData.SonnetWeeklyLabel ?? "Weekly (Sonnet)",
                    service.UsageData.SonnetWeeklyPercentage,
                    service.SonnetWeeklyResetCountdown,
                    false,
                    null,
                    null,
                    p));
            }

            if (service.UsageData.DesignDailyPercentage is not null)
            {
                panel.Children.Add(BuildUsageRow(
                    service.UsageData.DesignDailyLabel ?? "Session (Claude / GPT)",
                    service.UsageData.DesignDailyPercentage,
                    service.DesignDailyResetCountdown,
                    service.UsageData.IsDesignSessionUnavailable,
                    null,
                    null,
                    p));
            }

            if (service.UsageData.DesignWeeklyPercentage is not null)
            {
                panel.Children.Add(BuildUsageRow(
                    service.UsageData.DesignWeeklyLabel ?? "Weekly (Design)",
                    service.UsageData.DesignWeeklyPercentage,
                    service.DesignWeeklyResetCountdown,
                    false,
                    null,
                    null,
                    p));
            }
        }

        // Redeemable Resets
        if (service.UsageData.AvailableResets is int resetsCount)
        {
            panel.Children.Add(BuildResetsRow(resetsCount, service, p));
            foreach (var reset in service.UsageData.Resets)
                panel.Children.Add(BuildResetDetailRow(reset, p));
        }

        // Codex Monthly Credits
        if (service.UsageData.CreditsUsed is double cUsed && service.UsageData.CreditsLimit is double cLimit)
        {
            panel.Children.Add(BuildCreditsRow(cUsed, cLimit, p));
        }

        // Cursor On-demand Spend
        if (service.UsageData.OnDemandUsedDollars is double onDemand)
        {
            panel.Children.Add(BuildOnDemandRow(onDemand, p));
        }

        // Claude Extra Usage Spend
        if (service.UsageData.ExtraUsageUsedDollars is double eUsed && service.UsageData.ExtraUsageLimitDollars is double eLimit)
        {
            panel.Children.Add(BuildExtraUsageRow(eUsed, eLimit, p));
        }

        // Error / Status Banner
        if (!string.IsNullOrEmpty(service.UsageData.ErrorMessage))
        {
            var errBox = new Border
            {
                Background = p.WarningFillBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 8, 0, 0),
                Child = new TextBlock
                {
                    Text = "⚠ " + service.UsageData.ErrorMessage,
                    Foreground = p.WarningTextBrush,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap
                }
            };
            panel.Children.Add(errBox);
        }

        return panel;
    }

    private UIElement BuildProviderHeader(UsageService service, ThemePalette p)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var badge = new Border
        {
            Background = p.SubtleFill,
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = service.Provider.BadgeGlyph,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = p.AccentBrush
            }
        };
        Grid.SetColumn(badge, 0);
        grid.Children.Add(badge);

        var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var topRow = new StackPanel { Orientation = Orientation.Horizontal };
        topRow.Children.Add(new TextBlock
        {
            Text = service.Provider.DisplayName,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center
        });

        if (!string.IsNullOrEmpty(service.UsageData.PlanName))
        {
            topRow.Children.Add(new Border
            {
                Background = p.SubtleFill,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = service.UsageData.PlanName,
                    FontSize = 10,
                    FontWeight = FontWeights.Medium,
                    Foreground = p.TextSecondary
                }
            });
        }
        titleStack.Children.Add(topRow);

        if (!string.IsNullOrEmpty(service.UsageData.Email))
        {
            titleStack.Children.Add(new TextBlock
            {
                Text = service.UsageData.Email,
                FontSize = 10.5,
                Foreground = p.TextSecondary,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }
        Grid.SetColumn(titleStack, 1);
        grid.Children.Add(titleStack);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        if (service.UsageData.LastUpdated is DateTimeOffset updated)
        {
            var isStale = RelativeTime.IsStale(updated);
            actions.Children.Add(new TextBlock
            {
                Text = RelativeTime.Format(updated),
                FontSize = 10.5,
                Foreground = isStale ? p.WarningTextBrush : p.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });
        }

        // Open in browser or embedded usage window
        var openBtn = CreateSmallIconButton("↗", $"Open {service.Provider.DisplayName}", p, () =>
        {
            Hide();
            if (service.IsUsingCliLogin)
                WindowManager.OpenExternalUrl(service.Provider.UsageUri.AbsoluteUri);
            else
                _windowManager.OpenUsageWindow(service.Provider, service);
        });
        actions.Children.Add(openBtn);

        if (!service.IsUsingCliLogin && service.UsageData.IsLoggedIn)
        {
            actions.Children.Add(CreateSmallIconButton("↪", $"Log out of {service.Provider.DisplayName}", p, async () =>
            {
                await service.LogoutAsync();
                Render();
            }));
        }
        else if (!service.IsUsingCliLogin && !service.UsageData.IsLoggedIn)
        {
            actions.Children.Add(CreateSmallIconButton("👤", $"Log in to {service.Provider.DisplayName}", p, () =>
            {
                Hide();
                _windowManager.OpenUsageWindow(service.Provider, service);
            }));
        }

        Grid.SetColumn(actions, 2);
        grid.Children.Add(actions);

        return grid;
    }

    private void AddGeminiRows(StackPanel panel, UsageService service, ThemePalette p)
    {
        if (service.UsageData.HasDailyLimit)
        {
            panel.Children.Add(BuildUsageRow(
                service.Provider.PrimaryLabel,
                service.UsageData.Percentage,
                service.DailyResetCountdown,
                service.UsageData.IsPrimarySessionUnavailable(service.Provider),
                null,
                service.UsageData.GeminiSharedDescription,
                p));
        }

        if (service.Provider.SecondaryLabel is string secLabel && service.UsageData.WeeklyPercentage is not null)
        {
            panel.Children.Add(BuildUsageRow(
                secLabel,
                service.UsageData.WeeklyPercentage,
                service.WeeklyResetCountdown,
                false,
                null,
                service.UsageData.GeminiSharedDescription,
                p));
        }

        foreach (var row in service.UsageData.GeminiExtraRows)
        {
            panel.Children.Add(BuildUsageRow(
                row.Label,
                row.Percentage,
                service.ExtraRowCountdown(row),
                row.IsUnavailable,
                null,
                row.HelpText,
                p));
        }

        if (service.UsageData.DesignDailyPercentage is not null || service.UsageData.DesignDailyLabel is not null)
        {
            panel.Children.Add(BuildUsageRow(
                service.UsageData.DesignDailyLabel ?? "Session (Claude / GPT)",
                service.UsageData.DesignDailyPercentage,
                service.DesignDailyResetCountdown,
                service.UsageData.IsDesignSessionUnavailable,
                null,
                service.UsageData.GeminiThirdPartyDescription,
                p));
        }

        if (service.UsageData.GeminiClaudeGptWeeklyPercentage is int cgWeekly)
        {
            panel.Children.Add(BuildUsageRow(
                service.UsageData.GeminiClaudeGptWeeklyLabel,
                cgWeekly,
                service.GeminiClaudeGptWeeklyResetCountdown,
                false,
                null,
                service.UsageData.GeminiThirdPartyDescription,
                p));
        }
    }

    private UIElement BuildMetricPickerRow(
        IReadOnlyList<(string Id, string Label)> options,
        string selectedId,
        string fallbackLabel,
        string help,
        Action<string> onSelect,
        ThemePalette p)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        grid.Children.Add(new TextBlock
        {
            Text = "Tray icon",
            FontSize = 12,
            Foreground = p.TextSecondary,
            VerticalAlignment = VerticalAlignment.Center
        });

        var currentLabel = options.FirstOrDefault(o => o.Id == selectedId).Label ?? fallbackLabel;
        var pickerPopup = new Popup
        {
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true
        };

        var pickerBtn = new Button
        {
            Content = $"{currentLabel} ▾",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(10, 3, 10, 3),
            Background = p.CardBackground,
            Foreground = p.TextPrimary,
            BorderBrush = p.BorderBrush,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = help
        };
        pickerPopup.PlacementTarget = pickerBtn;

        var menuPanel = new StackPanel();
        foreach (var (id, label) in options)
        {
            var isChosen = id == selectedId;
            var itemBtn = CreatePopupMenuItem((isChosen ? "✓ " : "   ") + label, p, () =>
            {
                pickerPopup.IsOpen = false;
                onSelect(id);
            });
            menuPanel.Children.Add(itemBtn);
        }
        pickerPopup.Child = new Border
        {
            Background = p.CardBackground,
            BorderBrush = p.BorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4),
            MinWidth = 160,
            Child = menuPanel
        };

        pickerBtn.Click += (_, _) => pickerPopup.IsOpen = !pickerPopup.IsOpen;
        Grid.SetColumn(pickerBtn, 1);
        grid.Children.Add(pickerBtn);
        grid.Children.Add(pickerPopup);
        return grid;
    }

    private UIElement BuildUsageRow(
        string title,
        int? percentage,
        string? resetTime,
        bool isUnavailable,
        string? unavailableHelp,
        string? activeHelp,
        ThemePalette p)
    {
        var config = AppConfig.Shared;
        var stack = new StackPanel
        {
            Margin = new Thickness(0, 0, 0, 9),
            Opacity = isUnavailable ? 0.55 : 1.0
        };

        var tooltip = isUnavailable ? (unavailableHelp ?? "Unavailable: weekly limit reached") : activeHelp;
        if (!string.IsNullOrEmpty(tooltip))
            stack.ToolTip = tooltip;

        var header = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12.5,
            Foreground = isUnavailable ? p.TextSecondary : p.TextPrimary,
            Margin = new Thickness(0, 0, 6, 0)
        });
        if (!string.IsNullOrEmpty(resetTime))
        {
            left.Children.Add(new TextBlock
            {
                Text = $"resets in {resetTime}",
                FontSize = 11,
                Foreground = p.TextSecondary,
                VerticalAlignment = VerticalAlignment.Bottom
            });
        }
        Grid.SetColumn(left, 0);
        header.Children.Add(left);

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (!isUnavailable && percentage is int pctHigh && pctHigh >= config.RedThreshold)
        {
            right.Children.Add(new TextBlock
            {
                Text = "▲",
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0),
                ToolTip = "Usage is high"
            });
        }

        var valueText = percentage is int pctVal ? $"{pctVal}%" : (isUnavailable ? "Disabled" : "--");
        Brush valueColor = isUnavailable
            ? p.TextSecondary
            : (percentage is not null ? new SolidColorBrush(config.ColorForPercentage(percentage)) : p.TextSecondary);

        right.Children.Add(new TextBlock
        {
            Text = valueText,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            FontFamily = new FontFamily("Cascadia Mono, Segoe UI"),
            Foreground = valueColor
        });
        Grid.SetColumn(right, 1);
        header.Children.Add(right);

        stack.Children.Add(header);

        if (percentage is int barPct)
            stack.Children.Add(BuildProgressBar(barPct, isUnavailable, config, p));

        return stack;
    }

    private static UIElement BuildProgressBar(int percentage, bool isUnavailable, AppConfig config, ThemePalette p)
    {
        const double fullWidth = 346.0;
        var clamped = Math.Clamp(percentage, 0, 100);
        var fillWidth = Math.Max(8.0, fullWidth * clamped / 100.0);

        Brush fillBrush;
        if (isUnavailable)
        {
            fillBrush = new SolidColorBrush(Color.FromArgb(0x70, 0x94, 0xA3, 0xB8));
        }
        else
        {
            var (start, end) = config.GradientColorsFor(clamped);
            fillBrush = new LinearGradientBrush(start, end, 0);
        }

        var track = new Border
        {
            Height = 8,
            CornerRadius = new CornerRadius(4),
            Background = p.ProgressTrackBrush,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = new Border
            {
                Height = 8,
                Width = fillWidth,
                CornerRadius = new CornerRadius(4),
                Background = fillBrush,
                HorizontalAlignment = HorizontalAlignment.Left
            }
        };
        return track;
    }

    private UIElement BuildResetsRow(int resets, UsageService service, ThemePalette p)
    {
        var grid = new Grid { Margin = new Thickness(0, 2, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock { Text = "Resets", FontSize = 12.5, Foreground = p.TextPrimary, Margin = new Thickness(0, 0, 6, 0) });
        left.Children.Add(new TextBlock
        {
            Text = resets.ToString(),
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            FontFamily = new FontFamily("Cascadia Mono, Segoe UI"),
            Foreground = p.TextPrimary
        });
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        if (resets > 0)
        {
            var btn = new Button
            {
                Content = "Open Reset UI",
                FontSize = 11,
                Padding = new Thickness(8, 2, 8, 2),
                Background = p.CardBackground,
                Foreground = p.TextPrimary,
                BorderBrush = p.BorderBrush,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            btn.Click += (_, _) =>
            {
                Hide();
                _windowManager.OpenUsageWindow(service.Provider, service);
            };
            Grid.SetColumn(btn, 1);
            grid.Children.Add(btn);
        }

        return grid;
    }

    private static UIElement BuildResetDetailRow(UsageReset reset, ThemePalette p)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        grid.Children.Add(new TextBlock
        {
            Text = reset.Title ?? "Reset",
            FontSize = 11.5,
            Foreground = p.TextPrimary
        });
        if (!string.IsNullOrEmpty(reset.Expires))
        {
            var exp = new TextBlock
            {
                Text = $"Expires {reset.Expires}",
                FontSize = 11.5,
                Foreground = p.TextSecondary
            };
            Grid.SetColumn(exp, 1);
            grid.Children.Add(exp);
        }
        return grid;
    }

    private UIElement BuildCreditsRow(double used, double limit, ThemePalette p)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 2, 0, 6) };
        stack.Children.Add(BuildUsageRow("Credits", CreditUsage.Percentage(used, limit), null, false, null, null, p));
        stack.Children.Add(new TextBlock { Text = CreditUsage.Summary(used, limit), FontSize = 11.5, Foreground = p.TextPrimary });
        stack.Children.Add(new TextBlock { Text = CreditUsage.EstimatedSpend(used), FontSize = 11.5, Foreground = p.TextSecondary, Margin = new Thickness(0, 1, 0, 0) });
        return stack;
    }

    private static UIElement BuildOnDemandRow(double usedDollars, ThemePalette p)
    {
        var grid = new Grid { Margin = new Thickness(0, 2, 0, 6) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        grid.Children.Add(new TextBlock { Text = "On-demand", FontSize = 12.5, Foreground = p.TextPrimary });
        var val = new TextBlock
        {
            Text = OnDemandUsage.Format(usedDollars),
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            FontFamily = new FontFamily("Cascadia Mono, Segoe UI"),
            Foreground = p.TextPrimary
        };
        Grid.SetColumn(val, 1);
        grid.Children.Add(val);
        return grid;
    }

    private UIElement BuildExtraUsageRow(double used, double limit, ThemePalette p)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 2, 0, 6) };
        stack.Children.Add(BuildUsageRow("Extra usage", CreditUsage.Percentage(used, limit), null, false, null, null, p));
        stack.Children.Add(new TextBlock
        {
            Text = $"{OnDemandUsage.Format(used)} spent of {OnDemandUsage.Format(limit)} monthly limit",
            FontSize = 11.5,
            Foreground = p.TextSecondary
        });
        return stack;
    }

    private static Button CreateSmallIconButton(string glyph, string tooltip, ThemePalette p, Action onClick)
    {
        var btn = new Button
        {
            Content = glyph,
            Width = 24,
            Height = 22,
            FontSize = 11.5,
            Background = Brushes.Transparent,
            Foreground = p.TextSecondary,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Margin = new Thickness(2, 0, 0, 0)
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Button CreatePopupMenuItem(string label, ThemePalette p, Action onClick, bool isEnabled = true)
    {
        var btn = new Button
        {
            Content = label,
            FontSize = 12,
            Padding = new Thickness(10, 6, 10, 6),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = Brushes.Transparent,
            Foreground = isEnabled ? p.TextPrimary : p.TextSecondary,
            Opacity = isEnabled ? 1.0 : 0.45,
            BorderThickness = new Thickness(0),
            IsEnabled = isEnabled,
            Cursor = isEnabled ? Cursors.Hand : Cursors.Arrow
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private bool CanLogOutFromMenu(UsageService svc)
    {
        if (!svc.Provider.ReadsClaudeCodeLogin && !svc.Provider.ReadsGeminiLogin)
            return true;
        return !svc.IsUsingCliLogin || svc.UsageData.IsLoggedIn;
    }

    private void OnRefreshAllClick(object sender, RoutedEventArgs e)
    {
        _providers.RefreshAll();
        Render();
    }

    private void OnModelPricesClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _windowManager.ShowModelPriceCheatSheet();
    }

    private void OnPlatformsClick(object sender, RoutedEventArgs e)
    {
        MorePopup.IsOpen = false;
        var p = ThemeHelper.CurrentPalette();
        PlatformsPopupPanel.Children.Clear();

        foreach (var svc in _providers.Services)
        {
            var isVis = _providers.IsVisible(svc.Provider.Id);
            var isLastVisible = isVis && _providers.VisibleServices.Count == 1;
            var cb = new CheckBox
            {
                Content = svc.Provider.DisplayName,
                IsChecked = isVis,
                IsEnabled = !isLastVisible,
                Foreground = p.TextPrimary,
                FontSize = 12,
                Margin = new Thickness(2, 4, 2, 4)
            };
            cb.Checked += (_, _) => { _providers.SetProviderVisible(true, svc.Provider.Id); Render(); };
            cb.Unchecked += (_, _) => { _providers.SetProviderVisible(false, svc.Provider.Id); Render(); };
            PlatformsPopupPanel.Children.Add(cb);
        }

        PlatformsPopup.IsOpen = !PlatformsPopup.IsOpen;
    }

    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        PlatformsPopup.IsOpen = false;
        var p = ThemeHelper.CurrentPalette();
        MorePopupPanel.Children.Clear();

        void AddDivider() => MorePopupPanel.Children.Add(new Border
        {
            Height = 1,
            Background = p.DividerBrush,
            Margin = new Thickness(6, 4, 6, 4)
        });

        MorePopupPanel.Children.Add(CreatePopupMenuItem("Model Price Cheat Sheet…", p, () =>
        {
            MorePopup.IsOpen = false;
            Hide();
            _windowManager.ShowModelPriceCheatSheet();
        }));
        AddDivider();

        MorePopupPanel.Children.Add(CreatePopupMenuItem("Settings…", p, () =>
        {
            MorePopup.IsOpen = false;
            Hide();
            _windowManager.ShowSettings();
        }));
        MorePopupPanel.Children.Add(CreatePopupMenuItem("Check for Updates…", p, () =>
        {
            MorePopup.IsOpen = false;
            Hide();
            _onCheckUpdates();
        }));
        AddDivider();

        MorePopupPanel.Children.Add(CreatePopupMenuItem("Show Debug Info", p, () =>
        {
            MorePopup.IsOpen = false;
            Hide();
            _windowManager.ShowDebugInfo(_providers.CombinedDebugInfo);
        }));
        MorePopupPanel.Children.Add(CreatePopupMenuItem("Copy Debug Info", p, () =>
        {
            MorePopup.IsOpen = false;
            try { Clipboard.SetText(_providers.CombinedDebugInfo); } catch { }
        }));
        MorePopupPanel.Children.Add(CreatePopupMenuItem("Clear Cache", p, async () =>
        {
            MorePopup.IsOpen = false;
            await _providers.ClearAllCachesAsync();
            Render();
        }));
        AddDivider();

        foreach (var svc in _providers.Services)
        {
            var canLogOut = CanLogOutFromMenu(svc);
            MorePopupPanel.Children.Add(CreatePopupMenuItem($"Log Out of {svc.Provider.DisplayName}", p, async () =>
            {
                MorePopup.IsOpen = false;
                await svc.LogoutAsync();
                Render();
            }, canLogOut));
        }

        var canLogOutAny = _providers.Services.Any(CanLogOutFromMenu);
        MorePopupPanel.Children.Add(CreatePopupMenuItem("Log Out of All Platforms", p, async () =>
        {
            MorePopup.IsOpen = false;
            await _providers.LogoutAllAsync();
            Render();
        }, canLogOutAny));

        AddDivider();
        MorePopupPanel.Children.Add(CreatePopupMenuItem($"About v{UpdateService.CurrentVersionString}", p, () =>
        {
            MorePopup.IsOpen = false;
            Hide();
            _windowManager.ShowAbout();
        }));

        MorePopup.IsOpen = !MorePopup.IsOpen;
    }

    private void OnQuitClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _onQuit();
    }
}
