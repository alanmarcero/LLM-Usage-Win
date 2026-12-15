using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LlmUsageWin.Models;
using LlmUsageWin.Resources;
using LlmUsageWin.Services;

namespace LlmUsageWin.Views;

public partial class ModelPriceCheatSheetWindow : Window
{
    private readonly ModelPriceCheatSheetPreferences _preferences = new();
    private readonly Dictionary<string, (ModelPriceSortColumn Column, bool Ascending)> _groupSorts = new(StringComparer.Ordinal);
    private string _selectedPlatform = "all";

    public ModelPriceCheatSheetWindow()
    {
        InitializeComponent();
        ThemeHelper.ApplyWindowChrome(this);
        AppConfig.Shared.PropertyChanged += OnConfigChanged;
        Closed += (_, _) => AppConfig.Shared.PropertyChanged -= OnConfigChanged;
        ApplyThemeAndRebuild();
    }

    private void OnConfigChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppConfig.ThemeMode))
            Dispatcher.BeginInvoke(() =>
            {
                ThemeHelper.ApplyWindowChrome(this);
                ApplyThemeAndRebuild();
            });
    }

    public void ApplyThemeAndRebuild()
    {
        var p = ThemeHelper.CurrentPalette();
        ThemeHelper.ApplyToResources(Resources, p);

        Background = p.WindowBackground;
        HeaderBar.Background = p.HeaderBackground;
        FooterBar.Background = p.HeaderBackground;
        DividerTop.Background = p.DividerBrush;
        DividerBottom.Background = p.DividerBrush;

        TitleIconBadge.Background = p.AccentFillBrush;
        TitleIconHost.Content = Icons.CreateStrokeIcon(Icons.DollarCircle, p.AccentBrush, 18, 1.9);
        TitleText.Foreground = p.TextPrimary;
        SubtitleText.Foreground = p.TextSecondary;

        UnitsBadge.Background = p.SubtleFill;
        UnitsBadge.BorderBrush = p.BorderBrush;
        UnitsText.Foreground = p.TextSecondary;

        SearchBorder.Background = p.CardBackground;
        SearchBorder.BorderBrush = p.BorderBrush;
        SearchIconHost.Content = Icons.CreateStrokeIcon(Icons.Search, p.TextTertiary, 13, 1.9);
        SearchBox.Foreground = p.TextPrimary;
        SearchBox.CaretBrush = p.TextPrimary;
        SearchPlaceholder.Foreground = p.TextTertiary;
        ClearSearchButton.Content = Icons.CreateStrokeIcon(Icons.Close, p.TextSecondary, 10, 2.0);
        FooterCountText.Foreground = p.TextSecondary;

        RebuildFilterChips(p);
        UpdateLegacyButton(p);
        RebuildGroups(p);
    }

    private (ModelPriceSortColumn Column, bool Ascending) CurrentSort(string platformId) =>
        _groupSorts.TryGetValue(platformId, out var s) ? s : (ModelPriceSortColumn.OutputPrice, true);

    private void ToggleSort(string platformId, ModelPriceSortColumn column)
    {
        var cur = CurrentSort(platformId);
        _groupSorts[platformId] = cur.Column == column
            ? (column, !cur.Ascending)
            : (column, true);
        RebuildGroups(ThemeHelper.CurrentPalette());
    }

    private void RebuildFilterChips(ThemePalette p)
    {
        PlatformChipsPanel.Children.Clear();

        foreach (var (id, label) in ModelPriceCatalog.PlatformFilters)
        {
            var isSelected = _selectedPlatform == id;
            var brand = id == "all" ? null : ThemeHelper.BrandFor(id, p.IsDark);

            var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (brand is not null)
            {
                var icon = Icons.CreateProviderIcon(id, isSelected ? brand.Accent : p.TextSecondary, 11.5);
                if (icon is FrameworkElement fe) fe.Margin = new Thickness(0, 0, 5, 0);
                content.Children.Add(icon);
            }
            content.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Medium,
                Foreground = isSelected ? (brand?.Accent ?? p.AccentBrush) : p.TextSecondary
            });

            var btn = new Button
            {
                Style = (Style)FindResource("FluentChipButton"),
                Content = content,
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 6, 0),
                Background = isSelected ? (brand?.SoftFill ?? p.AccentFillBrush) : p.SubtleFill,
                BorderBrush = isSelected ? (brand?.SoftBorder ?? p.AccentBrush) : Brushes.Transparent
            };
            btn.Click += (_, _) =>
            {
                _selectedPlatform = id;
                var pal = ThemeHelper.CurrentPalette();
                RebuildFilterChips(pal);
                RebuildGroups(pal);
            };
            PlatformChipsPanel.Children.Add(btn);
        }
    }

    private void UpdateLegacyButton(ThemePalette p)
    {
        var hidingLegacy = !_preferences.ShowLegacy;
        LegacyToggleButton.Content = _preferences.ShowLegacy ? "Hide legacy" : "Legacy hidden";
        LegacyToggleButton.ToolTip = _preferences.ShowLegacy ? "Hide models marked Legacy" : "Show models marked Legacy";
        LegacyToggleButton.Background = hidingLegacy ? p.AccentFillBrush : p.SubtleFill;
        LegacyToggleButton.Foreground = hidingLegacy ? p.AccentBrush : p.TextSecondary;
        LegacyToggleButton.BorderBrush = hidingLegacy ? p.AccentBrush : Brushes.Transparent;
        LegacyToggleButton.FontWeight = hidingLegacy ? FontWeights.SemiBold : FontWeights.Medium;
    }

    private void RebuildGroups(ThemePalette p)
    {
        GroupsPanel.Children.Clear();

        var search = SearchBox.Text ?? string.Empty;
        var allGroups = ModelPriceCatalog.GroupedByPlatform(search, _preferences.ShowLegacy, CurrentSort);
        var groups = _selectedPlatform == "all"
            ? allGroups
            : allGroups.Where(g => g.PlatformId == _selectedPlatform).ToList();

        var totalModels = groups.Sum(g => g.Models.Count);
        FooterCountText.Text = $"{totalModels} models across {groups.Count} platform{(groups.Count == 1 ? "" : "s")} · Click column headers to sort";

        if (groups.Count == 0)
        {
            var empty = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 70, 0, 0) };
            empty.Children.Add(Icons.CreateStrokeIcon(Icons.Search, p.TextTertiary, 32, 1.6));
            empty.Children.Add(new TextBlock
            {
                Text = $"No models matching \"{search}\"",
                Foreground = p.TextSecondary,
                FontSize = 14,
                Margin = new Thickness(0, 12, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            GroupsPanel.Children.Add(empty);
            return;
        }

        foreach (var group in groups)
        {
            var brand = ThemeHelper.BrandFor(group.PlatformId, p.IsDark);
            var groupPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 22) };

            var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 8) };
            header.Children.Add(new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(7),
                Background = brand.SoftFill,
                BorderBrush = brand.SoftBorder,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 9, 0),
                Child = Icons.CreateProviderIcon(group.PlatformId, brand.Accent, 13)
            });
            header.Children.Add(new TextBlock
            {
                Text = group.PlatformName,
                FontFamily = (FontFamily)FindResource("Font.Display"),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = p.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            header.Children.Add(new Border
            {
                Background = p.SubtleFill,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(9, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = $"{group.Models.Count} models", FontSize = 10.5, Foreground = p.TextSecondary }
            });
            groupPanel.Children.Add(header);

            if (group.PlatformId == "cursor")
            {
                foreach (var (subTitle, subModels) in ModelPriceCatalog.CursorPriceSubgroups(group.Models))
                {
                    groupPanel.Children.Add(new TextBlock
                    {
                        Text = subTitle.ToUpperInvariant(),
                        FontSize = 10,
                        FontWeight = FontWeights.Bold,
                        Foreground = p.TextTertiary,
                        Margin = new Thickness(4, 6, 0, 5)
                    });
                    groupPanel.Children.Add(BuildTable(group.PlatformId, subModels, p));
                }
            }
            else
            {
                groupPanel.Children.Add(BuildTable(group.PlatformId, group.Models, p));
            }

            GroupsPanel.Children.Add(groupPanel);
        }
    }

    private UIElement BuildTable(string platformId, IReadOnlyList<ModelPriceEntry> models, ThemePalette p)
    {
        var sort = CurrentSort(platformId);
        var tablePanel = new StackPanel();

        var headerGrid = new Grid { Margin = new Thickness(14, 7, 14, 7) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });

        var nameBtn = CreateSortHeader("MODEL", sort.Column == ModelPriceSortColumn.Name, sort.Ascending, HorizontalAlignment.Left, p);
        nameBtn.Click += (_, _) => ToggleSort(platformId, ModelPriceSortColumn.Name);
        Grid.SetColumn(nameBtn, 0);
        headerGrid.Children.Add(nameBtn);

        var inBtn = CreateSortHeader("INPUT / 1M", sort.Column == ModelPriceSortColumn.InputPrice, sort.Ascending, HorizontalAlignment.Right, p);
        inBtn.Click += (_, _) => ToggleSort(platformId, ModelPriceSortColumn.InputPrice);
        Grid.SetColumn(inBtn, 1);
        headerGrid.Children.Add(inBtn);

        var outBtn = CreateSortHeader("OUTPUT / 1M", sort.Column == ModelPriceSortColumn.OutputPrice, sort.Ascending, HorizontalAlignment.Right, p);
        outBtn.Click += (_, _) => ToggleSort(platformId, ModelPriceSortColumn.OutputPrice);
        Grid.SetColumn(outBtn, 2);
        headerGrid.Children.Add(outBtn);

        tablePanel.Children.Add(new Border { Background = p.SubtleFill, Child = headerGrid });
        tablePanel.Children.Add(new Border { Height = 1, Background = p.DividerBrush });

        var monoFont = (FontFamily)FindResource("Font.Mono");

        for (int i = 0; i < models.Count; i++)
        {
            var model = models[i];
            var rowGrid = new Grid { Margin = new Thickness(14, 8, 14, 8) };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });

            var nameStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            var nameTop = new StackPanel { Orientation = Orientation.Horizontal };
            nameTop.Children.Add(new TextBlock
            {
                Text = model.Name,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = model.IsLegacy ? p.TextSecondary : p.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            if (model.IsLegacy)
            {
                nameTop.Children.Add(new Border
                {
                    Background = p.SubtleFill,
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(5, 1, 5, 1),
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = "Legacy", FontSize = 9.5, Foreground = p.TextTertiary, FontWeight = FontWeights.SemiBold }
                });
            }
            nameStack.Children.Add(nameTop);

            if (!string.IsNullOrEmpty(model.Note) && model.Note != "Cursor model")
            {
                nameStack.Children.Add(new TextBlock
                {
                    Text = model.Note,
                    FontSize = 10.5,
                    Foreground = p.TextTertiary,
                    Margin = new Thickness(0, 2, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }
            Grid.SetColumn(nameStack, 0);
            rowGrid.Children.Add(nameStack);

            var inText = new TextBlock
            {
                Text = ModelPriceCatalog.FormatPrice(model.InputPrice),
                FontFamily = monoFont,
                FontSize = 12,
                Foreground = p.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(inText, 1);
            rowGrid.Children.Add(inText);

            var outBrush = OutputPriceBrush(model.OutputPrice, p);
            var outText = new TextBlock
            {
                Text = ModelPriceCatalog.FormatPrice(model.OutputPrice),
                FontFamily = monoFont,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Foreground = outBrush,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(outText, 2);
            rowGrid.Children.Add(outText);

            tablePanel.Children.Add(new Border
            {
                Background = i % 2 == 1 ? p.SubtleFill : Brushes.Transparent,
                Child = rowGrid
            });

            if (i < models.Count - 1)
                tablePanel.Children.Add(new Border { Height = 1, Background = p.DividerBrush, Opacity = 0.5 });
        }

        return new Border
        {
            Background = p.CardBackground,
            BorderBrush = p.BorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(0, 0, 0, 6),
            ClipToBounds = true,
            Child = tablePanel
        };
    }

    private static Brush OutputPriceBrush(double outputPrice, ThemePalette p)
    {
        if (outputPrice <= 2.5) return p.SuccessBrush;
        if (outputPrice >= 40.0) return p.DangerBrush;
        if (outputPrice >= 20.0) return p.WarningBrush;
        return p.TextPrimary;
    }

    private Button CreateSortHeader(string label, bool isActive, bool ascending, HorizontalAlignment align, ThemePalette p)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var brush = isActive ? p.AccentBrush : p.TextTertiary;
        var text = new TextBlock { Text = label, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = brush };

        if (isActive && align == HorizontalAlignment.Right)
        {
            var chevron = Icons.CreateStrokeIcon(ascending ? Icons.ChevronUp : Icons.ChevronDown, brush, 10, 2.3);
            if (chevron is FrameworkElement fe) fe.Margin = new Thickness(0, 0, 4, 0);
            sp.Children.Add(chevron);
            sp.Children.Add(text);
        }
        else
        {
            sp.Children.Add(text);
            if (isActive)
            {
                var chevron = Icons.CreateStrokeIcon(ascending ? Icons.ChevronUp : Icons.ChevronDown, brush, 10, 2.3);
                if (chevron is FrameworkElement fe) fe.Margin = new Thickness(4, 0, 0, 0);
                sp.Children.Add(chevron);
            }
        }

        return new Button
        {
            Style = (Style)FindResource("FluentIconButton"),
            Content = sp,
            Padding = new Thickness(2, 1, 2, 1),
            HorizontalAlignment = align
        };
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        var hasText = !string.IsNullOrEmpty(SearchBox.Text);
        SearchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        ClearSearchButton.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        RebuildGroups(ThemeHelper.CurrentPalette());
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e) => SearchBox.Text = string.Empty;

    private void OnToggleLegacyClick(object sender, RoutedEventArgs e)
    {
        _preferences.ShowLegacy = !_preferences.ShowLegacy;
        var p = ThemeHelper.CurrentPalette();
        UpdateLegacyButton(p);
        RebuildGroups(p);
    }

    private void OnDoneClick(object sender, RoutedEventArgs e) => Close();
}
