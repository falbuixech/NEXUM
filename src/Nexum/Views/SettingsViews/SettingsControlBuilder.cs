using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nexum.Localization;
using Nexum.ViewModels;

namespace Nexum.Views.SettingsViews;

/// <summary>
/// Convierte un ajuste declarado en un control de WinUI. Centralizar esta traducción permite que
/// la ventana de ajustes y el asistente inicial compartan exactamente la misma presentación.
/// </summary>
public static class SettingsControlBuilder
{
    /// <summary>Crea la tarjeta completa con cabecera, descripción y control interactivo.</summary>
    public static SettingsCard BuildCard(SettingItemViewModel item)
    {
        var card = new SettingsCard
        {
            Header = item.Title,
            Description = item.Description,
            HeaderIcon = new FontIcon { Glyph = item.Glyph, FontSize = 16 },
            HorizontalContentAlignment = HorizontalAlignment.Right
        };

        card.Content = BuildControl(item);
        return card;
    }

    private static FrameworkElement BuildControl(SettingItemViewModel item)
    {
        switch (item.Kind)
        {
            case SettingKind.Toggle:
                var toggle = new ToggleSwitch
                {
                    IsOn = item.IsOn,
                    MinWidth = 0,
                    OnContent = Localization.Loc.Get("ToggleOn"),
                    OffContent = Localization.Loc.Get("ToggleOff")
                };
                toggle.Toggled += (_, _) => item.IsOn = toggle.IsOn;

                // El modelo de vista puede revertir el valor (un ajuste que el sistema rechaza) o
                // refrescarlo con el estado real leído al sistema: el interruptor debe seguirlo.
                item.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(SettingItemViewModel.IsOn) && toggle.IsOn != item.IsOn)
                    {
                        toggle.IsOn = item.IsOn;
                    }
                };
                return toggle;

            case SettingKind.Choice:
                var combo = new ComboBox
                {
                    ItemsSource = item.Options,
                    DisplayMemberPath = nameof(ChoiceOption.Label),
                    SelectedItem = item.SelectedOption,
                    MinWidth = 150
                };
                combo.SelectionChanged += (_, _) =>
                {
                    if (combo.SelectedItem is ChoiceOption option)
                    {
                        item.SelectedOption = option;
                    }
                };
                return combo;

            case SettingKind.Text:
                var textBox = new TextBox
                {
                    Text = item.Text,
                    MinWidth = 190,
                    PlaceholderText = item.Description
                };
                textBox.LostFocus += (_, _) => item.Text = textBox.Text;
                return textBox;

            case SettingKind.Number:
                var numberBox = new NumberBox
                {
                    Value = item.Number,
                    Minimum = item.Minimum,
                    Maximum = item.Maximum,
                    SmallChange = item.Step,
                    LargeChange = item.Step,
                    SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
                    MinWidth = 120
                };
                numberBox.ValueChanged += (_, args) =>
                {
                    if (!double.IsNaN(args.NewValue))
                    {
                        item.Number = (int)args.NewValue;
                    }
                };
                return numberBox;

            case SettingKind.Action:
                var button = new Button { Content = item.ActionText };
                button.Click += async (_, _) => await item.ExecuteCommand.ExecuteAsync(null);
                return button;

            default:
                return new TextBlock
                {
                    Text = item.Description,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
                    MaxWidth = 320
                };
        }
    }
}
