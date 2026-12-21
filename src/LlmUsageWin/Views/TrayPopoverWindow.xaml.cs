using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using LlmUsageWin.Models;
using LlmUsageWin.Resources;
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
    private bool _isMetricPickerOpen;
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
        // Render rebuilds the provider cards, which would destroy an open metric picker.
        if (!IsVisible || _renderPending || _isMetricPickerOpen) return;
        _renderPending = true;
        Dispatcher.BeginInvoke(async () =>
        {
            await Task.Delay(80);
            _renderPending = false;
            if (IsVisible && !_isMetricPickerOpen) Render();
        });
    }

    private void Render()
    {
        _isMetricPickerOpen = false; // Rebuilding the cards replaces any picker.
        var p = ThemeHelper.CurrentPalette();
        ThemeHelper.ApplyToResources(Resources, p);

        OuterCard.Background = p.WindowBackground;
        OuterCard.BorderBrush = p.WindowBorder;
        HeaderBorder.Background = p.HeaderBackground;
        HeaderDivider.Background = p.DividerBrush;
        FooterDivider.Background = p.DividerBrush;
        FooterBorder.Background = p.HeaderBackground;

        AppEmblemBadge.Background = p.AccentFillBrush;
        AppEmblemHost.Content = Icons.CreateFilledIcon(Icons.BrandGemini, p.AccentBrush, 12);
        AppTitleText.Foreground = p.TextPrimary;
        VersionPill.Background = p.SubtleFill;
        VersionLabel.Foreground = p.TextSecondary;

        ChipTrayBorder.Background = p.WindowBackground;
        ChipTrayBorder.BorderBrush = p.BorderBrush;

        RefreshAllButton.Content = Icons.CreateStrokeIcon(Icons.Refresh, _providers.IsAnyRefreshing ? p.TextTertiary : p.TextSecondary, 14, 1.9);
        RefreshAllButton.IsEnabled = !_providers.IsAnyRefreshing;

        ModelPricesButton.Content = CreateIconText(Icons.DollarCircle, "Model Prices", p.TextSecondary, 13, 12);
        PlatformsButton.Content = CreatePlatformsLabel(p.TextSecondary);
        MoreButton.Content = Icons.CreateStrokeIcon(Icons.MoreDots, p.TextSecondary, 15, 2.2);
        QuitButton.Content = Icons.CreateStrokeIcon(Icons.Power, p.TextSecondary, 13.5, 1.9);

        PlatformsPopupBorder.Background = p.ElevatedSurface;
        PlatformsPopupBorder.BorderBrush = p.WindowBorder;
        MorePopupBorder.Background = p.ElevatedSurface;
        MorePopupBorder.BorderBrush = p.WindowBorder;

        RenderProviderChips(p);
        RenderSections(p);
    }

    private static StackPanel CreateIconText(Geometry icon, string label, Brush brush, double iconSize, double fontSize)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(Icons.CreateStrokeIcon(icon, brush, iconSize, 1.8));
        sp.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = fontSize,
            FontWeight = FontWeights.Medium,
            Foreground = brush,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        return sp;
    }

    private static StackPanel CreatePlatformsLabel(Brush brush)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(Icons.CreateStrokeIcon(Icons.Sliders, brush, 12.5, 1.8));
        sp.Children.Add(new TextBlock
        {
            Text = "Platforms",
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            Foreground = brush,
            Margin = new Thickness(5, 0, 3, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        sp.Children.Add(Icons.CreateStrokeIcon(Icons.ChevronDown, brush, 11, 2.0));
        return sp;
    }

    private void RenderProviderChips(ThemePalette p)
    {
        ProviderChipsGrid.Children.Clear();
        var visible = _providers.VisibleServices;
        ProviderChipsGrid.Columns = Math.Max(1, visible.Count);

        foreach (var svc in visible)
        {
            var isSelected = _providers.SelectedTrayProviderId == svc.Provider.Id;
            var brand = ThemeHelper.BrandFor(svc.Provider.Id, p.IsDark);
            var display = _providers.TrayDisplayFor(svc);
            var numPct = _providers.TrayNumericPercentageFor(svc);

            var chipStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            chipStack.Children.Add(Icons.CreateProviderIcon(
                svc.Provider.Id,
                isSelected ? brand.Accent : p.TextSecondary,
                12));

            Brush valueBrush = numPct is int pct
                ? new SolidColorBrush(AppConfig.Shared.AdaptiveColorForPercentage(pct, p.IsDark))
                : (isSelected ? p.TextPrimary : p.TextSecondary);

            chipStack.Children.Add(new TextBlock
            {
                Text = display,
                FontSize = 11.5,
                FontFamily = (FontFamily)FindResource("Font.Mono"),
                FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Medium,
                Foreground = valueBrush,
                Margin = new Thickness(5, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });

            var chip = new Button
            {
                Style = (Style)FindResource("FluentChipButton"),
                Content = chipStack,
                Padding = new Thickness(6, 5, 6, 5),
                Margin = new Thickness(2, 0, 2, 0),
                Background = isSelected ? brand.SoftFill : Brushes.Transparent,
                BorderBrush = isSelected ? brand.SoftBorder : Brushes.Transparent,
                ToolTip = $"Show {svc.Provider.DisplayName} ({display}) in the system tray"
            };
            chip.Click += (_, _) =>
            {
                _providers.SelectedTrayProviderId = svc.Provider.Id;
                Render();
            };
            ProviderChipsGrid.Children.Add(chip);
        }
    }

    private void RenderSections(ThemePalette p)
    {
        SectionsPanel.Children.Clear();
        var visible = _providers.VisibleServices;

        for (int i = 0; i < visible.Count; i++)
        {
            var card = BuildProviderCard(visible[i], p);
            if (i < visible.Count - 1)
                card.Margin = new Thickness(0, 0, 0, 10);
            SectionsPanel.Children.Add(card);
        }
    }

    private Border BuildProviderCard(UsageService service, ThemePalette p)
    {
        var brand = ThemeHelper.BrandFor(service.Provider.Id, p.IsDark);
        var inner = new StackPanel { Margin = new Thickness(14, 12, 14, 12) };

        inner.Children.Add(BuildProviderHeader(service, brand, p));

        var metricOptions = UsageProviders.MetricOptionsFor(service.Provider.Id, service.UsageData);
        inner.Children.Add(BuildMetricPickerRow(
            metricOptions,
            _providers.TrayMetricIdFor(service.Provider.Id),
            metricOptions[0].Label,
            $"Choose which {service.Provider.DisplayName} usage shows in the system tray",
            id => { _providers.SetTrayMetric(service.Provider.Id, id); Render(); },
            p));

        if (service.Provider.Id == UsageProvider.Gemini.Id)
        {
            AddGeminiRows(inner, service, p);
        }
        else
        {
            if (service.Provider.Id != UsageProvider.Cursor.Id
                && (service.Provider.Id != UsageProvider.Codex.Id || service.UsageData.HasDailyLimit))
            {
                var isUnavailable = service.UsageData.IsPrimarySessionUnavailable(service.Provider);
                inner.Children.Add(BuildUsageRow(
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
                inner.Children.Add(BuildUsageRow(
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
                inner.Children.Add(BuildUsageRow(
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
                inner.Children.Add(BuildUsageRow(
                    service.UsageData.DesignDailyLabel ?? "Session (Opus / Sonnet)",
                    service.UsageData.DesignDailyPercentage,
                    service.DesignDailyResetCountdown,
                    service.UsageData.IsDesignSessionUnavailable,
                    null,
                    null,
                    p));
            }

            if (service.UsageData.DesignWeeklyPercentage is not null)
            {
                inner.Children.Add(BuildUsageRow(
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
            inner.Children.Add(BuildResetsBlock(resetsCount, service, p));
        }

        // Codex Monthly Credits
        if (service.UsageData.CreditsUsed is double cUsed && service.UsageData.CreditsLimit is double cLimit)
        {
            inner.Children.Add(BuildCreditsRow(cUsed, cLimit, p));
        }

        // Cursor On-demand Spend
        if (service.UsageData.OnDemandUsedDollars is double onDemand)
        {
            inner.Children.Add(BuildOnDemandRow(onDemand, p));
        }

        // Claude Extra Usage Spend
        if (service.UsageData.ExtraUsageUsedDollars is double eUsed && service.UsageData.ExtraUsageLimitDollars is double eLimit)
        {
            inner.Children.Add(BuildExtraUsageRow(eUsed, eLimit, p));
        }

        // Status / Error Callout with optional inline Sign In CTA
        if (!string.IsNullOrEmpty(service.UsageData.ErrorMessage))
        {
            inner.Children.Add(BuildErrorBanner(service, p));
        }

        // Inset floating brand pill accent bar (avoids rounded corner clipping artifacts)
        var cardGrid = new Grid();
        cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var accentBar = new Border
        {
            Width = 3,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 12),
            Background = brand.Accent,
            CornerRadius = new CornerRadius(1.5),
            Opacity = service.UsageData.IsLoggedIn || service.UsageData.Percentage is not null || service.UsageData.WeeklyPercentage is not null ? 0.9 : 0.35
        };
        Grid.SetColumn(accentBar, 0);
        cardGrid.Children.Add(accentBar);

        inner.Margin = new Thickness(11, 12, 14, 12);
        Grid.SetColumn(inner, 1);
        cardGrid.Children.Add(inner);

        return new Border
        {
            Background = p.CardBackground,
            BorderBrush = p.BorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11),
            Child = cardGrid
        };
    }

    private UIElement BuildProviderHeader(UsageService service, ProviderBrandStyle brand, ThemePalette p)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconTile = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            Background = brand.SoftFill,
            BorderBrush = brand.SoftBorder,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Icons.CreateProviderIcon(service.Provider.Id, brand.Accent, 14)
        };
        Grid.SetColumn(iconTile, 0);
        grid.Children.Add(iconTile);

        var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var topRow = new StackPanel { Orientation = Orientation.Horizontal };
        topRow.Children.Add(new TextBlock
        {
            Text = service.Provider.DisplayName,
            FontFamily = (FontFamily)FindResource("Font.Display"),
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center
        });

        if (!string.IsNullOrEmpty(service.UsageData.PlanName))
        {
            topRow.Children.Add(new Border
            {
                Background = brand.SoftFill,
                BorderBrush = brand.SoftBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 1, 6, 1.5),
                Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = service.UsageData.PlanName,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = brand.Accent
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
                Foreground = p.TextTertiary,
                Margin = new Thickness(0, 1, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }
        Grid.SetColumn(titleStack, 1);
        grid.Children.Add(titleStack);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        if (service.UsageData.LastUpdated is DateTimeOffset updated)
        {
            var isStale = RelativeTime.IsStale(updated);
            var pillContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            pillContent.Children.Add(new Ellipse
            {
                Width = 5,
                Height = 5,
                Fill = isStale ? p.WarningBrush : p.SuccessBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            });
            pillContent.Children.Add(new TextBlock
            {
                Text = RelativeTime.Format(updated),
                FontSize = 10,
                FontWeight = FontWeights.Medium,
                Foreground = isStale ? p.WarningBrush : p.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            });

            actions.Children.Add(new Border
            {
                Background = isStale ? p.WarningFillBrush : p.SubtleFill,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(6, 2, 7, 2),
                Margin = new Thickness(0, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = pillContent
            });
        }

        actions.Children.Add(CreateCardActionButton(Icons.ExternalLink, $"Open {service.Provider.DisplayName}", p, () =>
        {
            Hide();
            if (service.IsUsingCliLogin)
                WindowManager.OpenExternalUrl(service.Provider.UsageUri.AbsoluteUri);
            else
                _windowManager.OpenUsageWindow(service.Provider, service);
        }));

        if (!service.IsUsingCliLogin && service.UsageData.IsLoggedIn)
        {
            actions.Children.Add(CreateCardActionButton(Icons.LogOut, $"Log out of {service.Provider.DisplayName}", p, async () =>
            {
                await service.LogoutAsync();
                Render();
            }));
        }
        else if (!service.IsUsingCliLogin && !service.UsageData.IsLoggedIn)
        {
            actions.Children.Add(CreateCardActionButton(Icons.User, $"Log in to {service.Provider.DisplayName}", p, () =>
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
                service.UsageData.DesignDailyLabel ?? "Session (Opus / Sonnet)",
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
        var strip = new Border
        {
            Background = p.SubtleFill,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(9, 5, 6, 5),
            Margin = new Thickness(0, 0, 0, 10)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        grid.Children.Add(new TextBlock
        {
            Text = "Tray badge metric",
            FontSize = 11.5,
            Foreground = p.TextSecondary,
            VerticalAlignment = VerticalAlignment.Center
        });

        var currentLabel = options.FirstOrDefault(o => o.Id == selectedId).Label ?? fallbackLabel;
        var pickerPopup = new Popup
        {
            Placement = PlacementMode.Bottom,
            VerticalOffset = 4,
            StaysOpen = false,
            AllowsTransparency = true
        };

        var btnContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        btnContent.Children.Add(new TextBlock
        {
            Text = currentLabel,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.TextPrimary,
            Margin = new Thickness(0, 0, 5, 0)
        });
        btnContent.Children.Add(Icons.CreateStrokeIcon(Icons.ChevronDown, p.TextSecondary, 11, 2.0));

        var pickerBtn = new Button
        {
            Style = (Style)FindResource("FluentPillButton"),
            Content = btnContent,
            Padding = new Thickness(9, 3, 7, 3),
            Background = p.CardBackground,
            BorderBrush = p.BorderBrush,
            ToolTip = help
        };
        pickerPopup.PlacementTarget = pickerBtn;

        var menuPanel = new StackPanel();
        foreach (var (id, label) in options)
        {
            var isChosen = id == selectedId;
            menuPanel.Children.Add(CreateCheckMenuItem(label, isChosen, p, () =>
            {
                pickerPopup.IsOpen = false;
                onSelect(id);
            }));
        }

        var popupCard = new Border
        {
            Background = p.ElevatedSurface,
            BorderBrush = p.WindowBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(6),
            Padding = new Thickness(4),
            MinWidth = 176,
            Child = menuPanel
        };
        popupCard.Effect = new System.Windows.Media.Effects.DropShadowEffect
        {
            BlurRadius = 16,
            ShadowDepth = 4,
            Opacity = 0.38,
            Color = Colors.Black
        };
        pickerPopup.Child = popupCard;

        pickerPopup.Opened += (_, _) => _isMetricPickerOpen = true;
        pickerPopup.Closed += (_, _) =>
        {
            _isMetricPickerOpen = false;
            ScheduleRender();
        };
        pickerBtn.Click += (_, _) => pickerPopup.IsOpen = !pickerPopup.IsOpen;
        Grid.SetColumn(pickerBtn, 1);
        grid.Children.Add(pickerBtn);
        grid.Children.Add(pickerPopup);
        strip.Child = grid;
        return strip;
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
            Margin = new Thickness(0, 0, 0, 10),
            Opacity = isUnavailable ? 0.52 : 1.0
        };

        var tooltip = isUnavailable ? (unavailableHelp ?? "Unavailable: weekly limit reached") : activeHelp;
        if (!string.IsNullOrEmpty(tooltip))
            stack.ToolTip = tooltip;

        var header = new Grid { Margin = new Thickness(0, 0, 0, 5) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            Foreground = isUnavailable ? p.TextSecondary : p.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center
        });

        if (!string.IsNullOrEmpty(resetTime))
        {
            var resetPill = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(7, 0, 0, 0)
            };
            resetPill.Children.Add(Icons.CreateStrokeIcon(Icons.Clock, p.TextTertiary, 10, 1.9));
            resetPill.Children.Add(new TextBlock
            {
                Text = resetTime,
                FontSize = 10.5,
                Foreground = p.TextTertiary,
                Margin = new Thickness(3, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            left.Children.Add(resetPill);
        }
        Grid.SetColumn(left, 0);
        header.Children.Add(left);

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (!isUnavailable && percentage is int pctHigh && pctHigh >= config.RedThreshold)
        {
            var warnIcon = Icons.CreateStrokeIcon(Icons.AlertTriangle, p.DangerBrush, 12.5, 2.0);
            if (warnIcon is FrameworkElement fe)
            {
                fe.Margin = new Thickness(0, 0, 5, 0);
                fe.ToolTip = "Usage is high";
            }
            right.Children.Add(warnIcon);
        }

        var valueText = percentage is int pctVal ? $"{pctVal}%" : (isUnavailable ? "Disabled" : "--");
        Brush valueColor = isUnavailable
            ? p.TextSecondary
            : (percentage is not null
                ? new SolidColorBrush(config.AdaptiveColorForPercentage(percentage, p.IsDark))
                : p.TextTertiary);

        right.Children.Add(new TextBlock
        {
            Text = valueText,
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            FontFamily = (FontFamily)FindResource("Font.Mono"),
            Foreground = valueColor,
            VerticalAlignment = VerticalAlignment.Center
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
        const double barHeight = 7.0;
        var clamped = Math.Clamp(percentage, 0, 100);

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

        var root = new Grid { Height = barHeight };

        // Full-width responsive track
        root.Children.Add(new Border
        {
            Height = barHeight,
            CornerRadius = new CornerRadius(barHeight / 2.0),
            Background = p.ProgressTrackBrush
        });

        // Responsive proportional fill bar with guaranteed minimum nub width
        var fillGrid = new Grid { Height = barHeight };
        fillGrid.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(Math.Max(0.001, clamped), GridUnitType.Star),
            MinWidth = clamped == 0 ? 6.0 : 8.0
        });
        fillGrid.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(Math.Max(0.0, 100 - clamped), GridUnitType.Star)
        });

        var fillBar = new Border
        {
            Height = barHeight,
            CornerRadius = new CornerRadius(barHeight / 2.0),
            Background = fillBrush
        };
        Grid.SetColumn(fillBar, 0);
        fillGrid.Children.Add(fillBar);
        root.Children.Add(fillGrid);

        // Responsive threshold tick markers aligned to exact YellowThreshold% and RedThreshold%
        var y = Math.Clamp(config.YellowThreshold, 1, 98);
        var r = Math.Clamp(config.RedThreshold, y + 1, 99);
        var tickGrid = new Grid { Height = barHeight, IsHitTestVisible = false };
        tickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(y, GridUnitType.Star) });
        tickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(r - y, GridUnitType.Star) });
        tickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - r, GridUnitType.Star) });

        var yTick = new Border { Width = 1, Height = barHeight, Background = p.ThresholdTickBrush, HorizontalAlignment = HorizontalAlignment.Right };
        Grid.SetColumn(yTick, 0);
        tickGrid.Children.Add(yTick);

        var rTick = new Border { Width = 1, Height = barHeight, Background = p.ThresholdTickBrush, HorizontalAlignment = HorizontalAlignment.Right };
        Grid.SetColumn(rTick, 1);
        tickGrid.Children.Add(rTick);

        root.Children.Add(tickGrid);
        return root;
    }

    private UIElement BuildResetsBlock(int resets, UsageService service, ThemePalette p)
    {
        var container = new Border
        {
            Background = p.SubtleFill,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 2, 0, 8)
        };

        var stack = new StackPanel();
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock
        {
            Text = "Available resets",
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            Foreground = p.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center
        });
        left.Children.Add(new Border
        {
            Background = resets > 0 ? p.AccentFillBrush : p.SubtleFill,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(7, 1, 7, 1),
            Margin = new Thickness(7, 0, 0, 0),
            Child = new TextBlock
            {
                Text = resets.ToString(),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                FontFamily = (FontFamily)FindResource("Font.Mono"),
                Foreground = resets > 0 ? p.AccentBrush : p.TextSecondary
            }
        });
        Grid.SetColumn(left, 0);
        header.Children.Add(left);

        if (resets > 0)
        {
            var btn = new Button
            {
                Style = (Style)FindResource("FluentPillButton"),
                Content = "Open Reset UI",
                FontSize = 11,
                Padding = new Thickness(9, 3, 9, 3),
                Background = p.CardBackground
            };
            btn.Click += (_, _) =>
            {
                Hide();
                _windowManager.OpenUsageWindow(service.Provider, service);
            };
            Grid.SetColumn(btn, 1);
            header.Children.Add(btn);
        }

        stack.Children.Add(header);

        foreach (var reset in service.UsageData.Resets)
        {
            var row = new Grid { Margin = new Thickness(0, 5, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock { Text = reset.Title ?? "Reset", FontSize = 11, Foreground = p.TextSecondary });
            if (!string.IsNullOrEmpty(reset.Expires))
            {
                var exp = new TextBlock { Text = $"Expires {reset.Expires}", FontSize = 11, Foreground = p.TextTertiary };
                Grid.SetColumn(exp, 1);
                row.Children.Add(exp);
            }
            stack.Children.Add(row);
        }

        container.Child = stack;
        return container;
    }

    private UIElement BuildCreditsRow(double used, double limit, ThemePalette p)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 2, 0, 6) };
        stack.Children.Add(BuildUsageRow("Credits", CreditUsage.Percentage(used, limit), null, false, null, null, p));
        stack.Children.Add(new TextBlock
        {
            Text = $"{CreditUsage.Summary(used, limit)}  ·  {CreditUsage.EstimatedSpend(used)}",
            FontSize = 11,
            Foreground = p.TextSecondary,
            Margin = new Thickness(0, -4, 0, 0),
            TextWrapping = TextWrapping.Wrap
        });
        return stack;
    }

    private UIElement BuildOnDemandRow(double usedDollars, ThemePalette p)
    {
        var tile = new Border
        {
            Background = p.SubtleFill,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 2, 0, 4)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        grid.Children.Add(new TextBlock
        {
            Text = "On-demand spend",
            FontSize = 12,
            Foreground = p.TextSecondary,
            VerticalAlignment = VerticalAlignment.Center
        });
        var val = new TextBlock
        {
            Text = OnDemandUsage.Format(usedDollars),
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            FontFamily = (FontFamily)FindResource("Font.Mono"),
            Foreground = p.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(val, 1);
        grid.Children.Add(val);
        tile.Child = grid;
        return tile;
    }

    private UIElement BuildExtraUsageRow(double used, double limit, ThemePalette p)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 2, 0, 6) };
        stack.Children.Add(BuildUsageRow("Extra usage", CreditUsage.Percentage(used, limit), null, false, null, null, p));
        stack.Children.Add(new TextBlock
        {
            Text = $"{OnDemandUsage.Format(used)} spent of {OnDemandUsage.Format(limit)} monthly limit",
            FontSize = 11,
            Foreground = p.TextSecondary,
            Margin = new Thickness(0, -4, 0, 0)
        });
        return stack;
    }

    private UIElement BuildErrorBanner(UsageService service, ThemePalette p)
    {
        var canInlineSignIn = !service.IsUsingCliLogin && !service.UsageData.IsLoggedIn && !service.Provider.ReadsGeminiLogin;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = Icons.CreateStrokeIcon(Icons.AlertTriangle, p.WarningBrush, 13, 1.9);
        if (icon is FrameworkElement fe)
        {
            fe.VerticalAlignment = VerticalAlignment.Top;
            fe.Margin = new Thickness(0, 1, 8, 0);
        }
        Grid.SetColumn(icon, 0);
        grid.Children.Add(icon);

        var msg = new TextBlock
        {
            Text = service.UsageData.ErrorMessage,
            Foreground = p.WarningBrush,
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(msg, 1);
        grid.Children.Add(msg);

        if (canInlineSignIn)
        {
            var signInBtn = new Button
            {
                Style = (Style)FindResource("FluentPillButton"),
                Content = "Sign in",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(9, 3, 9, 3),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Background = p.CardBackground
            };
            signInBtn.Click += (_, _) =>
            {
                Hide();
                _windowManager.OpenUsageWindow(service.Provider, service);
            };
            Grid.SetColumn(signInBtn, 2);
            grid.Children.Add(signInBtn);
        }

        return new Border
        {
            Background = p.WarningFillBrush,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 4, 0, 0),
            Child = grid
        };
    }

    private Button CreateCardActionButton(Geometry icon, string tooltip, ThemePalette p, Action onClick)
    {
        var btn = new Button
        {
            Style = (Style)FindResource("FluentIconButton"),
            Content = Icons.CreateStrokeIcon(icon, p.TextSecondary, 13, 1.85),
            Width = 26,
            Height = 26,
            ToolTip = tooltip,
            Margin = new Thickness(2, 0, 0, 0)
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Button CreatePopupMenuItem(string label, Geometry? icon, ThemePalette p, Action onClick, bool isEnabled = true)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (icon is not null)
        {
            var ic = Icons.CreateStrokeIcon(icon, p.TextSecondary, 13.5, 1.8);
            if (ic is FrameworkElement fe) fe.Margin = new Thickness(0, 0, 10, 0);
            row.Children.Add(ic);
        }
        row.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = p.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center
        });

        var btn = new Button
        {
            Style = (Style)FindResource("FluentMenuItem"),
            Content = row,
            IsEnabled = isEnabled
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Button CreateCheckMenuItem(string label, bool isChecked, ThemePalette p, Action onClick)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        if (isChecked)
        {
            var chk = Icons.CreateStrokeIcon(Icons.Check, p.AccentBrush, 12, 2.2);
            Grid.SetColumn(chk, 0);
            row.Children.Add(chk);
        }

        var text = new TextBlock
        {
            Text = label,
            FontSize = 12,
            FontWeight = isChecked ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = isChecked ? p.AccentBrush : p.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(text, 1);
        row.Children.Add(text);

        var btn = new Button
        {
            Style = (Style)FindResource("FluentMenuItem"),
            Content = row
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

        PlatformsPopupPanel.Children.Add(new TextBlock
        {
            Text = "VISIBLE PLATFORMS",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = p.TextTertiary,
            Margin = new Thickness(2, 0, 0, 8)
        });

        foreach (var svc in _providers.Services)
        {
            var isVis = _providers.IsVisible(svc.Provider.Id);
            var isLastVisible = isVis && _providers.VisibleServices.Count == 1;
            var brand = ThemeHelper.BrandFor(svc.Provider.Id, p.IsDark);

            var labelRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            labelRow.Children.Add(Icons.CreateProviderIcon(svc.Provider.Id, brand.Accent, 13));
            labelRow.Children.Add(new TextBlock
            {
                Text = svc.Provider.DisplayName,
                FontSize = 12.5,
                Foreground = p.TextPrimary,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });

            var toggle = new CheckBox
            {
                Style = (Style)FindResource("FluentToggleSwitch"),
                Content = labelRow,
                IsChecked = isVis,
                IsEnabled = !isLastVisible,
                Margin = new Thickness(2, 5, 2, 5)
            };
            toggle.Checked += (_, _) => { _providers.SetProviderVisible(true, svc.Provider.Id); Render(); };
            toggle.Unchecked += (_, _) => { _providers.SetProviderVisible(false, svc.Provider.Id); Render(); };
            PlatformsPopupPanel.Children.Add(toggle);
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
            Margin = new Thickness(8, 4, 8, 4)
        });

        MorePopupPanel.Children.Add(CreatePopupMenuItem("Model Price Cheat Sheet…", Icons.DollarCircle, p, () =>
        {
            MorePopup.IsOpen = false;
            Hide();
            _windowManager.ShowModelPriceCheatSheet();
        }));
        AddDivider();

        MorePopupPanel.Children.Add(CreatePopupMenuItem("Settings…", Icons.Settings, p, () =>
        {
            MorePopup.IsOpen = false;
            Hide();
            _windowManager.ShowSettings();
        }));
        MorePopupPanel.Children.Add(CreatePopupMenuItem("Check for Updates…", Icons.Download, p, () =>
        {
            MorePopup.IsOpen = false;
            Hide();
            _onCheckUpdates();
        }));
        AddDivider();

        MorePopupPanel.Children.Add(CreatePopupMenuItem("Show Debug Info", Icons.Bug, p, () =>
        {
            MorePopup.IsOpen = false;
            Hide();
            _windowManager.ShowDebugInfo(_providers.CombinedDebugInfo);
        }));
        MorePopupPanel.Children.Add(CreatePopupMenuItem("Copy Debug Info", Icons.Copy, p, () =>
        {
            MorePopup.IsOpen = false;
            try { Clipboard.SetText(_providers.CombinedDebugInfo); } catch { }
        }));
        MorePopupPanel.Children.Add(CreatePopupMenuItem("Clear Cache", Icons.Trash, p, async () =>
        {
            MorePopup.IsOpen = false;
            await _providers.ClearAllCachesAsync();
            Render();
        }));
        AddDivider();

        foreach (var svc in _providers.Services)
        {
            var canLogOut = CanLogOutFromMenu(svc);
            MorePopupPanel.Children.Add(CreatePopupMenuItem($"Log Out of {svc.Provider.DisplayName}", Icons.LogOut, p, async () =>
            {
                MorePopup.IsOpen = false;
                await svc.LogoutAsync();
                Render();
            }, canLogOut));
        }

        var canLogOutAny = _providers.Services.Any(CanLogOutFromMenu);
        MorePopupPanel.Children.Add(CreatePopupMenuItem("Log Out of All Platforms", Icons.LogOut, p, async () =>
        {
            MorePopup.IsOpen = false;
            await _providers.LogoutAllAsync();
            Render();
        }, canLogOutAny));

        AddDivider();
        MorePopupPanel.Children.Add(CreatePopupMenuItem($"About v{UpdateService.CurrentVersionString}", Icons.Info, p, () =>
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
