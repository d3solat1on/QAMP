using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using QAMP.Models;
using QAMP.Services;

namespace QAMP.Windows
{
    public partial class Settings
    {
        private void HeihtSpectrumTextChanged(object sender, RoutedEventArgs e)
        {
            var config = SettingsManager.Instance.Graphics;
            if(int.TryParse(HeightSpectrum.Text, out int Height))
            {
                config.SpectrumHeight = Height;
                if (Application.Current.MainWindow is MainWindow mainWindow)
                {
                    mainWindow.ChangeSizeSpectrum(Height);
                }
            }
            else
            {
                string errorMessage = (string)(Application.Current.TryFindResource("LngError") ?? "Error");
                HeightSpectrum.Text = errorMessage;
            }
        }
        private void LoadSpectrumNumberInputs()
        {
            var g = SettingsManager.Instance.Graphics;
            SetTextBoxValue(SpectrumTotalSpacingRatioTextBox, g.TotalSpacingRatio);
            SetTextBoxValue(SpectrumThicknessTextBox, g.Thickness);
            SetTextBoxValue(SpectrumPeakHeightTextBox, g.PeakHeight);
        }
        private static bool TryParseDoubleFlexible(string? rawText, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(rawText))
                return false;

            string normalized = rawText.Trim().Replace(',', '.');
            return double.TryParse(
                normalized,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out value)
                && !double.IsNaN(value)
                && !double.IsInfinity(value);
        }
        private void SetTextBoxValue(TextBox textBox, double value)
        {
            _isRevertingText = true;
            try
            {
                textBox.Text = value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            }
            finally
            {
                _isRevertingText = false;
            }
        }
        private void SpectrumNumberTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (isInitializing || _isRevertingText || sender is not TextBox textBox)
                return;

            ApplyOrRevertDouble(textBox);
        }
        private void SpectrumNumberTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter || isInitializing || _isRevertingText || sender is not TextBox textBox)
                return;

            ApplyOrRevertDouble(textBox);
            e.Handled = true;
        }
        private void ApplyOrRevertDouble(TextBox textBox)
        {
            var g = SettingsManager.Instance.Graphics;

            if (TryParseDoubleFlexible(textBox.Text, out double number))
            {
                if (ReferenceEquals(textBox, SpectrumTotalSpacingRatioTextBox))
                    g.TotalSpacingRatio = number;
                else if (ReferenceEquals(textBox, SpectrumThicknessTextBox))
                    g.Thickness = number;
                else if (ReferenceEquals(textBox, SpectrumPeakHeightTextBox))
                    g.PeakHeight = number;

                SetTextBoxValue(textBox, number);
                SaveAndRefresh();
            }
            else
            {
                double fallback = ReferenceEquals(textBox, SpectrumTotalSpacingRatioTextBox) ? g.TotalSpacingRatio :
                                  ReferenceEquals(textBox, SpectrumThicknessTextBox) ? g.Thickness :
                                  g.PeakHeight;

                SetTextBoxValue(textBox, fallback);
            }
        }
        private void SpectrumTotalSpacingRatioTextBox_TextChanged(object sender, RoutedEventArgs e)
        {
            HandleDoubleSettingChanged(
                SpectrumTotalSpacingRatioTextBox,
                val => SettingsManager.Instance.Graphics.TotalSpacingRatio = val);
        }

        private void SpectrumThicknessTextBox_TextChanged(object sender, RoutedEventArgs e)
        {
            HandleDoubleSettingChanged(
                SpectrumThicknessTextBox,
                val => SettingsManager.Instance.Graphics.Thickness = val);
        }

        private void SpectrumPeakHeightTextBox_TextChanged(object sender, RoutedEventArgs e)
        {
            HandleDoubleSettingChanged(
                SpectrumPeakHeightTextBox,
                val => SettingsManager.Instance.Graphics.PeakHeight = val);
        }
        private void HandleDoubleSettingChanged(TextBox textBox, Action<double> applyValue)
        {
            if (isInitializing)
                return;

            if (TryParseDoubleFlexible(textBox.Text, out double number))
            {
                applyValue(number);
                SaveAndRefresh();
            }
            else
            {
                string errorText = (Application.Current?.TryFindResource("LngError") as string) ?? "Error";
                if (textBox.Text != errorText)
                {
                    textBox.Text = errorText;
                }
            }
        }
        private static void SaveAndRefresh()
        {
            SettingsManager.Instance.SaveGraphics();
            PlayerService.Instance.RefreshSpectrumControls();
            if (Application.Current?.MainWindow is MainWindow mainWindow)
            {
                mainWindow.SpectrumViewer.ApplyGraphicsSettings();
            }
        }
        private void CheckSystemAppearanceWatcher(object sender, RoutedEventArgs e)
        {
            if (isInitializing || sender is not RadioButton radio || radio.IsChecked != true)
                return;

            var config = SettingsManager.Instance.Graphics;
            config.FollowOsWindows = radio == EnabledStyleLikeOS;
            SettingsManager.Instance.SaveGraphics();
            SystemAppearanceWatcher.Instance.SetEnabled(config.FollowOsWindows);
        }

        private void DisableSystemAppearanceFollow(bool saveSettings = false)
        {
            var config = SettingsManager.Instance.Graphics;
            bool wasFollowingSystemAppearance = config.FollowOsWindows;
            config.FollowOsWindows = false;
            SystemAppearanceWatcher.Instance.SetEnabled(false);

            bool wasInitializing = isInitializing;
            isInitializing = true;
            EnabledStyleLikeOS.IsChecked = false;
            DisabledStyleLikeOS.IsChecked = true;
            isInitializing = wasInitializing;

            if (saveSettings && wasFollowingSystemAppearance)
                SettingsManager.Instance.SaveGraphics();
        }
        private void AdaptiveGradients_Checked(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;

            GraphicsSettings config = SettingsManager.Instance.Graphics;
            config.UseAdaptiveGradients = AdaptiveGradientsRadio.IsChecked ?? false;
            SettingsManager.Instance.SaveGraphics();
        }

        private void GradientToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;

            GraphicsSettings config = SettingsManager.Instance.Graphics;
            config.UseSpectrumGradient = GradientEnabled.IsChecked ?? false;
            SettingsManager.Instance.SaveGraphics();
            PlayerService.Instance.RefreshSpectrumControls();
        }

        private void SpectrumType_Checked(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;

            GraphicsSettings config = SettingsManager.Instance.Graphics;
            switch (sender)
            {
                case RadioButton radio when radio == SpectrumBarsRadio:
                    config.SpectrumType = Visualization.SpectrumDisplayType.Bars;
                    break;
                case RadioButton radio when radio == SpectrumLineRadio:
                    config.SpectrumType = Visualization.SpectrumDisplayType.Line;
                    break;
                case RadioButton radio when radio == SpectrumCenteredBarsRadio:
                    config.SpectrumType = Visualization.SpectrumDisplayType.CenteredBars;
                    break;
            }

            SettingsManager.Instance.SaveGraphics();
            PlayerService.Instance.RefreshSpectrumControls();
        }

        private void SpectrumColumnsSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (SpectrumColumnsValueText != null)
                SpectrumColumnsValueText.Text = ((int)e.NewValue).ToString();

            if (isInitializing)
                return;

            int count = (int)e.NewValue;
            GraphicsSettings config = SettingsManager.Instance.Graphics;
            if (config.VisualizerBarCount == count)
                return;

            config.VisualizerBarCount = count;
            PlayerService.Instance.RefreshSpectrumControls();
        }

        private void SpectrumGradientTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (isInitializing) return;

            GraphicsSettings config = SettingsManager.Instance.Graphics;
            config.SpectrumGradientStartColor = SpectrumGradientStartColorTextBox.Text.Trim();
            config.SpectrumGradientEndColor = SpectrumGradientEndColorTextBox.Text.Trim();

            bool isValidStart = IsHexColorValid(config.SpectrumGradientStartColor);
            bool isValidEnd = IsHexColorValid(config.SpectrumGradientEndColor);

            if (!isValidStart || !isValidEnd)
                return;
            UpdateColorPreview(SpectrumGradientStartColorTextBox, ColorPreviewSpectrumGradientStartColor);
            UpdateColorPreview(SpectrumGradientEndColorTextBox, ColorPreviewSpectrumGradientEndColor);
            SettingsManager.Instance.SaveGraphics();
            PlayerService.Instance.RefreshSpectrumControls();
        }
        private static bool IsHexColorValid(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var normalized = value.Trim();
            if (!normalized.StartsWith('#'))
                normalized = $"#{normalized}";

            try
            {
                var color = (Color)ColorConverter.ConvertFromString(normalized);
                return color.A >= 0;
            }
            catch
            {
                return false;
            }
        }

        private void VisualizerToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;

            GraphicsSettings config = SettingsManager.Instance.Graphics;
            config.IsVisualizerEnabled = VisualizerEnabled.IsChecked ?? false;
            PlayerService.Instance.RefreshSpectrumControls();
            SettingsManager.Instance.SaveGraphics();
        }
    }
}