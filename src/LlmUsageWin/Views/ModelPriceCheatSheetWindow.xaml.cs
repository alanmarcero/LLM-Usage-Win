using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LlmUsageWin.Models;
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
        ApplyBaseTheme();
        RebuildAll();
    }

    private void ApplyBaseTheme()
    {
        var p = ThemeHelper.CurrentPalette();
        Background = p.WindowBackground;
        TitleText.Foreground = p.TextPrimary;
        UnitsBadge.Background = p.SubtleFill;
        UnitsText.Foreground = p.TextSecondary;
        SearchBorder.Background = p.CardBackground;
        SearchBorder.BorderBrush = p.BorderBrush;
        SearchBox.Foreground = p.TextPrimary;
        SearchBox.CaretBrush = p.TextPrimary;
        SearchPlaceholder.Foreground = p.TextSecondary;
        ClearSearchButton.Foreground = p.TextSecondary;
        DividerTop.Background = p.DividerBrush;
        DividerBottom.Background = p.DividerBrush;
        FooterCountText.Foreground = p.TextSecondary;
        DoneButton.Background = p.AccentFillBrush;
        DoneButton.Foreground = p.AccentBrush;
        DoneButton.BorderBrush = p.AccentBrush;
    }

    private (ModelPriceSortColumn Column, bool Ascending) CurrentSort(string platformId) =>
        _groupSorts.TryGetValue(platformId, out var s) ? s : (ModelPriceSortColumn.OutputPrice, true);

    private void ToggleSort(string platformId, ModelPriceSortColumn column)
    {
        var cur = CurrentSort(platformId);
        if (cur.Column == column)
            _groupSorts[platformId] = (column, !cur.Ascending);
        else
            _groupSorts[platformId] = (column, true);
        RebuildGroups();
    }

    private void RebuildAll()
    {
        RebuildFilterChips();
        UpdateLegacyButton();
        RebuildGroups();
    }

    private void RebuildFilterChips()
    {
        var p = ThemeHelper.CurrentPalette();
        PlatformChipsPanel.Children.Clear();

        foreach (var (id, label) in ModelPriceCatalog.PlatformFilters)
        {
            var isSelected = _selectedPlatform == id;
            var btn = new Button
            {
                Content = label,
                FontSize = 11,
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = isSelected ? p.AccentFillBrush : p.SubtleFill,
                Foreground = isSelected ? p.AccentBrush : p.TextPrimary,
                BorderBrush = isSelected ? p.AccentBrush : Brushes.Transparent,
                BorderThickness = new Thickness(1)
            };
            btn.Click += (_, _) =>
            {
                _selectedPlatform = id;
                RebuildFilterChips();
                RebuildGroups();
            };
            PlatformChipsPanel.Children.Add(btn);
        }
    }

    private void UpdateLegacyButton()
    {
        var p = ThemeHelper.CurrentPalette();
        LegacyToggleButton.Content = _preferences.ShowLegacy ? "Hide legacy" : "Show legacy";
        LegacyToggleButton.ToolTip = _preferences.ShowLegacy ? "Hide models marked Legacy" : "Show models marked Legacy";
        LegacyToggleButton.Background = _preferences.ShowLegacy ? p.SubtleFill : p.AccentFillBrush;
        LegacyToggleButton.Foreground = _preferences.ShowLegacy ? p.TextPrimary : p.AccentBrush;
        LegacyToggleButton.BorderBrush = _preferences.ShowLegacy ? Brushes.Transparent : p.AccentBrush;
        LegacyToggleButton.BorderThickness = new Thickness(1);
    }

    private void RebuildGroups()
    {
        var p = ThemeHelper.CurrentPalette();
        GroupsPanel.Children.Clear();

        var search = SearchBox.Text ?? string.Empty;
        var allGroups = ModelPriceCatalog.GroupedByPlatform(search, _preferences.ShowLegacy, CurrentSort);
        var groups = _selectedPlatform == "all"
            ? allGroups
            : allGroups.Where(g => g.PlatformId == _selectedPlatform).ToList();

        var totalModels = groups.Sum(g => g.Models.Count);
        FooterCountText.Text = $"{totalModels} models across {groups.Count} platform{(groups.Count == 1 ? "" : "s")} · Click column titles to sort";

        if (groups.Count == 0)
        {
            GroupsPanel.Children.Add(new TextBlock
            {
                Text = $"No models matching \"{search}\"",
                Foreground = p.TextSecondary,
                FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 60, 0, 0)
            });
            return;
        }

        foreach (var group in groups)
        {
            var groupPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };

            var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 6) };
            header.Children.Add(new Border
            {
                Background = p.AccentFillBrush,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 8, 0),
                Child = new TextBlock { Text = group.PlatformGlyph, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = p.AccentBrush }
            });
            header.Children.Add(new TextBlock
            {
                Text = group.PlatformName,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = p.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            header.Children.Add(new Border
            {
                Background = p.SubtleFill,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = $"{group.Models.Count} models", FontSize = 10, Foreground = p.TextSecondary }
            });
            groupPanel.Children.Add(header);

            if (group.PlatformId == "cursor")
            {
                foreach (var (subTitle, subModels) in ModelPriceCatalog.CursorPriceSubgroups(group.Models))
                {
                    groupPanel.Children.Add(new TextBlock
                    {
                        Text = subTitle,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = p.TextSecondary,
                        Margin = new Thickness(4, 4, 0, 4)
                    });
                    groupPanel.Children.Add(BuildTable(group.PlatformId, group.PlatformName, subModels, p));
                }
            }
            else
            {
                groupPanel.Children.Add(BuildTable(group.PlatformId, group.PlatformName, group.Models, p));
            }

            GroupsPanel.Children.Add(groupPanel);
        }
    }

    private UIElement BuildTable(string platformId, string platformName, IReadOnlyList<ModelPriceEntry> models, ThemePalette p)
    {
        var sort = CurrentSort(platformId);
        var tablePanel = new StackPanel();

        // Column headers
        var headerGrid = new Grid { Margin = new Thickness(12, 6, 12, 6) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(105) });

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

        for (int i = 0; i < models.Count; i++)
        {
            var model = models[i];
            var rowGrid = new Grid { Margin = new Thickness(12, 7, 12, 7) };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(105) });

            var namePanel = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            namePanel.Children.Add(new TextBlock
            {
                Text = model.Name,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = p.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });

            if (!string.IsNullOrEmpty(model.Note) && model.Note != "Cursor model")
            {
                namePanel.Children.Add(new Border
                {
                    Background = p.SubtleFill,
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(5, 1, 5, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = model.Note, FontSize = 10, Foreground = p.TextSecondary }
                });
            }
            Grid.SetColumn(namePanel, 0);
            rowGrid.Children.Add(namePanel);

            var inText = new TextBlock
            {
                Text = ModelPriceCatalog.FormatPrice(model.InputPrice),
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 12.5,
                Foreground = p.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(inText, 1);
            rowGrid.Children.Add(inText);

            var outText = new TextBlock
            {
                Text = ModelPriceCatalog.FormatPrice(model.OutputPrice),
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = p.TextPrimary,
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
            CornerRadius = new CornerRadius(8),
            Margin = new Thickness(0, 0, 0, 6),
            ClipToBounds = true,
            Child = tablePanel
        };
    }

    private static Button CreateSortHeader(string label, bool isActive, bool ascending, HorizontalAlignment align, ThemePalette p)
    {
        var arrow = isActive ? (ascending ? " ▲" : " ▼") : string.Empty;
        return new Button
        {
            Content = align == HorizontalAlignment.Right ? (isActive ? (ascending ? "▲ " : "▼ ") : "") + label : label + arrow,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = isActive ? p.AccentBrush : p.TextSecondary,
            HorizontalAlignment = align,
            Cursor = System.Windows.Input.Cursors.Hand,
            Padding = new Thickness(0)
        };
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        var hasText = !string.IsNullOrEmpty(SearchBox.Text);
        SearchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        ClearSearchButton.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        RebuildGroups();
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
    }

    private void OnToggleLegacyClick(object sender, RoutedEventArgs e)
    {
        _preferences.ShowLegacy = !_preferences.ShowLegacy;
        UpdateLegacyButton();
        RebuildGroups();
    }

    private void OnDoneClick(object sender, RoutedEventArgs e) => Close();
}
