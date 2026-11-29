using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nexum.Models;
using Nexum.Services;
using Nexum.ViewModels;

namespace Nexum.Views.SettingsViews;

/// <summary>
/// Diálogo de gestión de presets de tamaño y posición. Permite crear, revisar y eliminar presets;
/// los cuatro integrados se muestran pero no se pueden borrar.
/// </summary>
public sealed class WindowPresetsDialog : ContentDialog
{
    private readonly WindowPresetService _service;
    private readonly StackPanel _listPanel = new() { Spacing = 4 };
    private readonly TextBox _nameBox;
    private readonly NumberBox _widthBox;
    private readonly NumberBox _heightBox;
    private readonly ComboBox _anchorBox;

    public WindowPresetsDialog(WindowPresetService service, XamlRoot xamlRoot)
    {
        _service = service;
        XamlRoot = xamlRoot;
        Title = Localization.Loc.Get("WindowPresetsTitle");
        CloseButtonText = Localization.Loc.Get("Close");
        DefaultButton = ContentDialogButton.Close;

        _nameBox = new TextBox
        {
            PlaceholderText = Localization.Loc.Get("PresetNamePlaceholder"),
            MinWidth = 160
        };

        _widthBox = new NumberBox
        {
            Minimum = 200,
            Maximum = 1600,
            Value = 380,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            Header = Localization.Loc.Get("WidthLabel"),
            MinWidth = 110
        };

        _heightBox = new NumberBox
        {
            Minimum = 150,
            Maximum = 1600,
            Value = 600,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            Header = Localization.Loc.Get("HeightLabel"),
            MinWidth = 110
        };

        _anchorBox = new ComboBox
        {
            Header = Localization.Loc.Get("AnchorLabel"),
            ItemsSource = new List<ChoiceOption>
            {
                new(Localization.Loc.Get("AnchorTopLeft"), nameof(WindowAnchor.TopLeft)),
                new(Localization.Loc.Get("AnchorTopRight"), nameof(WindowAnchor.TopRight)),
                new(Localization.Loc.Get("AnchorBottomLeft"), nameof(WindowAnchor.BottomLeft)),
                new(Localization.Loc.Get("AnchorBottomRight"), nameof(WindowAnchor.BottomRight)),
                new(Localization.Loc.Get("AnchorCenter"), nameof(WindowAnchor.Center))
            },
            DisplayMemberPath = nameof(ChoiceOption.Label),
            SelectedIndex = 3,
            MinWidth = 170
        };

        Content = BuildContent();
        Refresh();
    }

    private UIElement BuildContent()
    {
        var root = new StackPanel { Spacing = 12, MinWidth = 420 };

        root.Children.Add(new TextBlock
        {
            Text = Localization.Loc.Get("WindowPresetsDescription"),
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"]
        });

        var listScroll = new ScrollViewer
        {
            MaxHeight = 220,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _listPanel
        };
        root.Children.Add(listScroll);

        root.Children.Add(new Border
        {
            Height = 1,
            Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"]
        });

        root.Children.Add(_nameBox);

        var sizeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        sizeRow.Children.Add(_widthBox);
        sizeRow.Children.Add(_heightBox);
        sizeRow.Children.Add(_anchorBox);
        root.Children.Add(sizeRow);

        var addButton = new Button
        {
            Content = Localization.Loc.Get("AddPreset"),
            Style = (Style)Application.Current.Resources["AccentButtonStyle"]
        };
        addButton.Click += (_, _) => CreatePreset();
        root.Children.Add(addButton);

        return root;
    }

    private void CreatePreset()
    {
        string name = _nameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name) ||
            double.IsNaN(_widthBox.Value) ||
            double.IsNaN(_heightBox.Value))
        {
            return;
        }

        var anchor = _anchorBox.SelectedItem is ChoiceOption option
            ? Enum.Parse<WindowAnchor>(option.Value)
            : WindowAnchor.BottomRight;

        _service.Save(new WindowPreset
        {
            Id = Guid.NewGuid(),
            Name = name,
            Width = Math.Clamp(_widthBox.Value, 200, 1600),
            Height = Math.Clamp(_heightBox.Value, 150, 1600),
            Anchor = anchor,
            MarginX = 15,
            MarginY = 6
        });

        _nameBox.Text = string.Empty;
        Refresh();
    }

    private void Refresh()
    {
        _listPanel.Children.Clear();

        foreach (var preset in _service.GetAll())
        {
            var row = new Grid { ColumnSpacing = 8, Padding = new Thickness(2, 4, 2, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = new TextBlock
            {
                Text = $"{preset.DisplaySummary} · {Localization.Loc.DescribeAnchor(preset.Anchor)}",
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            row.Children.Add(label);

            if (preset.IsBuiltIn)
            {
                var badge = new TextBlock
                {
                    Text = Localization.Loc.Get("BuiltInPreset"),
                    Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorTertiaryBrush"],
                    Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(badge, 1);
                row.Children.Add(badge);
            }
            else
            {
                var delete = new Button
                {
                    Content = new FontIcon { Glyph = "\uE74D", FontSize = 12 },
                    Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(6)
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(delete, Localization.Loc.Get("DeletePreset"));
                delete.Click += (_, _) =>
                {
                    _service.Delete(preset.Id);
                    Refresh();
                };
                Grid.SetColumn(delete, 1);
                row.Children.Add(delete);
            }

            _listPanel.Children.Add(row);
        }
    }
}
