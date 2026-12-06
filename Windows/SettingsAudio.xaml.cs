using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using QAMP.Models;
using QAMP.Services;
using QAMP.ViewModels;

namespace QAMP.Windows
{
    public partial class SettingsAudio : Window
    {
        private bool isInitializing;
        private readonly PlayerService _player;
        private List<EqBandViewModel>? _bands;
        
        public SettingsAudio()
        {
            isInitializing = true;
            InitializeComponent();
            _player = PlayerService.Instance;
            _player.TrackChanged += Player_TrackChanged;
            Closed += SettingsAudio_Closed;
            LoadEqualizerData();
        }

        private void LoadEqualizerData()
        {
            isInitializing = true;
            _bands = [];
            float[] freqs = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];
            var config = SettingsManager.Instance.Audio;

            for (int i = 0; i < freqs.Length; i++)
            {
                string freqLabel = freqs[i] < 1000 ? $"{freqs[i]}" : $"{freqs[i] / 1000}k";
                _bands.Add(new EqBandViewModel
                {
                    Index = i,
                    Frequency = freqLabel,
                    Gain = (float)config.EqualizerGains[i]
                });
            }

            EqItemsControl.ItemsSource = _bands;
            SetPresetComboBoxValue(_player.GetActiveEqualizerPresetName());
            ApplySavedGains();
            LoadAudioSettings();
            isInitializing = false;
        }

        private void LoadAudioSettings()
        {
            var config = SettingsManager.Instance.Audio;

            AutoEQ.IsChecked = config.UseAutoEQ;
            UseCustomEQWhenGenreIsNull.IsChecked = config.UseCustomEQWhenGenreIsNull;
            DontUseCustomEQWhenGenreIsNull.IsChecked = !config.UseCustomEQWhenGenreIsNull;

            ReverbEnabled.IsChecked = config.ReverbEnabled;
            ReverbLevelSlider.Value = config.ReverbLevel;
            ReverbLevelText.Text = $"{config.ReverbLevel:F0}%";

            EchoEnabled.IsChecked = config.EchoEnabled;
            EchoDelaySlider.Value = config.EchoDelay;
            EchoDelayText.Text = $"{config.EchoDelay:F0} ms";

            VocalEnhancementEnabled.IsChecked = config.VocalEnhancementEnabled;
            LoudnessEnabled.IsChecked = config.LoudnessEnabled;

            TempoSlider.Value = config.Tempo;
            TempoText.Text = $"{config.Tempo:F2}x";
            PitchSlider.Value = config.Pitch;
            PitchText.Text = $"{config.Pitch:F2}x";

            CrossfadeEnabled.IsChecked = config.CrossfadeEnabled;
            CrossfadeDurationSlider.Value = config.CrossfadeDuration;
            CrossfadeDurationText.Text = $"{config.CrossfadeDuration:F1} s";

            CompressorEnabled.IsChecked = config.CompressorEnabled;
            CompressorThresholdSlider.Value = config.CompressorThreshold;
            CompressorThresholdText.Text = $"{config.CompressorThreshold:F2}";

            BalanceSlider.Value = config.Balance;
            BalanceText.Text = $"{config.Balance:F2}";

            OutputDeviceComboBox.ItemsSource = PlayerService.GetOutputDevices();
            if (config.OutputDeviceId >= 0)
            {
                OutputDeviceComboBox.SelectedValue = config.OutputDeviceId;
            }
            else if (OutputDeviceComboBox.Items.Count > 0)
            {
                OutputDeviceComboBox.SelectedIndex = 0;
            }
            WASAPIEnabled.IsChecked = config.UseWASAPI;
        }

        private void OutputDeviceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isInitializing) return;
            if (OutputDeviceComboBox.SelectedItem is OutputDeviceInfo device)
            {
                var config = SettingsManager.Instance.Audio;
                config.OutputDeviceId = device.Id;
                config.OutputDeviceName = device.Name;
                SettingsManager.Instance.SaveAudio();
                _player.SetOutputDevice(device.Id);
            }
        }

        private void EqSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (isInitializing) return;
            if (sender is Slider slider && slider.DataContext is EqBandViewModel band)
            {
                float newValue = (float)e.NewValue;
                _player.EqGains[band.Index] = newValue;

                var config = SettingsManager.Instance.Audio;
                config.EqualizerGains[band.Index] = newValue;
                SettingsManager.Instance.SaveAudio();

                // Применить эквалайзер к текущему потоку в реальном времени
                _player.ApplyCurrentEqGains();
                DrawEqGraph();
            }
        }

        private void PresetComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isInitializing) return;

            if (PresetComboBox.SelectedItem is ComboBoxItem item)
            {
                string presetName = item.Content?.ToString() ?? "Default";
                ApplyPresetByName(presetName);
            }
        }

        private bool ApplyPresetByName(string presetName)
        {
            float[]? gains;

            if (string.Equals(presetName, "Custom", StringComparison.OrdinalIgnoreCase))
            {
                gains = SettingsManager.Instance.Audio.CustomEqualizerGains?
                    .Select(g => (float)g)
                    .ToArray();
            }
            else
            {
                Models.EqualizerPresets.Presets.TryGetValue(presetName, out gains);
            }

            if (gains is null || gains.Length == 0)
                return false;

            ApplyPreset(gains);

            var config = SettingsManager.Instance.Audio;
            config.EqualizerPreset = presetName;
            SettingsManager.Instance.SaveAudio();
            return true;
        }
        private void ApplyPreset(float[] gains)
        {
            if (_bands == null) return;

            for (int i = 0; i < _bands.Count && i < gains.Length; i++)
            {
                _bands[i].Gain = gains[i];
            }

            _player.UpdateEqualizerGains(gains);

            var config = SettingsManager.Instance.Audio;
            for (int i = 0; i < gains.Length; i++)
            {
                config.EqualizerGains[i] = gains[i];
            }
            config.EqualizerPreset = GetCurrentPresetName();
            SettingsManager.Instance.SaveAudio();

            DrawEqGraph();
        }

        private void SavePresetButton_Click(object sender, RoutedEventArgs e)
        {
            if (_bands == null) return;

            var config = SettingsManager.Instance.Audio;
            for (int i = 0; i < _bands.Count; i++)
            {
                config.CustomEqualizerGains[i] = _bands[i].Gain;
            }
            config.EqualizerPreset = "Custom";
            SettingsManager.Instance.SaveAudio();
            SetPresetComboBoxValue("Custom");
        }


        private string GetCurrentPresetName()
        {
            if (PresetComboBox.SelectedItem is ComboBoxItem item)
            {
                return item.Content?.ToString() ?? "Default";
            }
            return "Default";
        }

        private async void AudioProcessingSettingChanged(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            var config = SettingsManager.Instance.Audio;
            bool wasapiModeChanged = config.UseWASAPI != (WASAPIEnabled.IsChecked ?? false);
            config.ReverbEnabled = ReverbEnabled.IsChecked ?? false;
            config.EchoEnabled = EchoEnabled.IsChecked ?? false;
            config.VocalEnhancementEnabled = VocalEnhancementEnabled.IsChecked ?? false;
            config.LoudnessEnabled = LoudnessEnabled.IsChecked ?? false;
            config.CompressorEnabled = CompressorEnabled.IsChecked ?? false;
            config.CrossfadeEnabled = CrossfadeEnabled.IsChecked ?? false;
            config.UseWASAPI = WASAPIEnabled.IsChecked ?? false;
            SettingsManager.Instance.SaveAudio();
            if (wasapiModeChanged)
            {
                await _player.SwitchOutputModeAsync(config.UseWASAPI);
            }
            _player.ApplyAudioEffects();
        }

        private void AutoEQChecked(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            var config = SettingsManager.Instance.Audio;
            config.UseAutoEQ = AutoEQ.IsChecked ?? false;
            config.UseCustomEQWhenGenreIsNull = UseCustomEQWhenGenreIsNull.IsChecked ?? false;
            SettingsManager.Instance.SaveAudio();
            _player.ApplyEqualizerForCurrentTrack();
            UpdatePresetSelection();
        }

        private void Player_TrackChanged(Track track)
        {
            if (Dispatcher.CheckAccess())
            {
                UpdatePresetSelection();
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(UpdatePresetSelection));
            }
        }

        private void SettingsAudio_Closed(object? sender, EventArgs e)
        {
            _player.TrackChanged -= Player_TrackChanged;
        }

        private void UpdatePresetSelection()
        {
            bool wasInitializing = isInitializing;
            isInitializing = true;
            try
            {
                SetPresetComboBoxValue(_player.GetActiveEqualizerPresetName());

                if (_bands != null)
                {
                    for (int i = 0; i < _bands.Count && i < _player.EqGains.Length; i++)
                        _bands[i].Gain = _player.EqGains[i];
                }

                DrawEqGraph();
            }
            finally
            {
                isInitializing = wasInitializing;
            }
        }

        private void ReverbLevelSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (isInitializing) return;
            var config = SettingsManager.Instance.Audio;
            config.ReverbLevel = e.NewValue;
            ReverbLevelText.Text = $"{e.NewValue:F0}%";
            SettingsManager.Instance.SaveAudio();
            _player.ApplyAudioEffects();
        }

        private void EchoDelaySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (isInitializing) return;
            var config = SettingsManager.Instance.Audio;
            config.EchoDelay = e.NewValue;
            EchoDelayText.Text = $"{e.NewValue:F0} ms";
            SettingsManager.Instance.SaveAudio();
            _player.ApplyAudioEffects();
        }

        private void TempoPitchSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (isInitializing) return;
            if (TempoSlider == null || PitchSlider == null || TempoText == null || PitchText == null) return;
            var config = SettingsManager.Instance.Audio;
            config.Tempo = TempoSlider.Value;
            config.Pitch = PitchSlider.Value;
            TempoText.Text = $"{config.Tempo:F2}x";
            PitchText.Text = $"{config.Pitch:F2}x";
            SettingsManager.Instance.SaveAudio();
            _player.ApplyPlaybackRate(config.Tempo, config.Pitch);
        }

        private void CrossfadeDurationSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (isInitializing) return;
            var config = SettingsManager.Instance.Audio;
            config.CrossfadeDuration = e.NewValue;
            CrossfadeDurationText.Text = $"{e.NewValue:F1} s";
            SettingsManager.Instance.SaveAudio();
        }

        private void CompressorThresholdSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (isInitializing) return;
            var config = SettingsManager.Instance.Audio;
            config.CompressorThreshold = e.NewValue;
            CompressorThresholdText.Text = $"{e.NewValue:F2}";
            SettingsManager.Instance.SaveAudio();
            _player.ApplyAudioEffects();
        }

        private void BalanceSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (isInitializing) return;
            var config = SettingsManager.Instance.Audio;
            config.Balance = e.NewValue;
            BalanceText.Text = $"{e.NewValue:F2}";
            SettingsManager.Instance.SaveAudio();
            _player.SetBalance((float)e.NewValue);
        }

        private void ResetEq_Click(object sender, RoutedEventArgs e)
        {
            ApplyPreset(new float[10]);
            PresetComboBox.SelectedIndex = 0;
        }

        private async void ResetAllAudioSettings_Click(object sender, RoutedEventArgs e)
        {
            isInitializing = true;
            bool wasapiModeChanged = false;
            try
            {
                var config = SettingsManager.Instance.Audio;
                wasapiModeChanged = config.UseWASAPI;

                for (int i = 0; i < config.EqualizerGains.Length; i++)
                {
                    config.EqualizerGains[i] = 0.0;
                }

                config.EqualizerPreset = "Default";
                config.ReverbEnabled = false;
                config.ReverbLevel = 50.0;
                config.EchoEnabled = false;
                config.EchoDelay = 300.0;
                config.VocalEnhancementEnabled = false;
                config.LoudnessEnabled = false;
                config.CompressorEnabled = false;
                config.CompressorThreshold = 0.5;
                config.Balance = 0.0;
                config.Tempo = 1.0;
                config.Pitch = 1.0;
                config.CrossfadeEnabled = true;
                config.CrossfadeDuration = 3.0;
                config.UseWASAPI = false;
                config.UseAutoEQ = false;
                config.UseCustomEQWhenGenreIsNull = false;
                SettingsManager.Instance.SaveAudio();

                if (_bands != null)
                {
                    for (int i = 0; i < _bands.Count; i++)
                    {
                        _bands[i].Gain = 0f;
                    }
                }

                for (int i = 0; i < _player.EqGains.Length; i++)
                {
                    _player.EqGains[i] = 0f;
                }

                AutoEQ.IsChecked = false;
                DontUseCustomEQWhenGenreIsNull.IsChecked = true;
                ReverbEnabled.IsChecked = false;
                ReverbLevelSlider.Value = 50.0;
                ReverbLevelText.Text = "50%";

                EchoEnabled.IsChecked = false;
                EchoDelaySlider.Value = 300.0;
                EchoDelayText.Text = "300 ms";

                VocalEnhancementEnabled.IsChecked = false;
                LoudnessEnabled.IsChecked = false;

                CompressorEnabled.IsChecked = false;
                CompressorThresholdSlider.Value = 0.5;
                CompressorThresholdText.Text = "0.50";

                BalanceSlider.Value = 0.0;
                BalanceText.Text = "0.00";

                TempoSlider.Value = 1.0;
                TempoText.Text = "1.00x";
                PitchSlider.Value = 1.0;
                PitchText.Text = "1.00x";

                CrossfadeEnabled.IsChecked = true;
                CrossfadeDurationSlider.Value = 3.0;
                CrossfadeDurationText.Text = "3.0 s";
                WASAPIEnabled.IsChecked = false;

                PresetComboBox.SelectedIndex = 0;

                _player.ApplyAudioEffects();
                _player.SetBalance(0f);
                _player.ApplyPlaybackRate(1.0, 1.0);
                _player.ApplyCurrentEqGains();
                DrawEqGraph();
            }
            finally
            {
                isInitializing = false;
            }

            if (wasapiModeChanged)
            {
                await _player.ApplyOutputModeAsync();
            }
        }

        private void ApplySavedGains()
        {
            if (_player == null) return;

            var config = SettingsManager.Instance.Audio;
            if (config.UseAutoEQ && _player.CurrentTrack != null)
            {
                _player.ApplyEqualizerForCurrentTrack();
            }
            else
            {
                for (int i = 0; i < config.EqualizerGains.Length && i < _player.EqGains.Length; i++)
                    _player.EqGains[i] = (float)config.EqualizerGains[i];

                _player.ApplyCurrentEqGains();
            }

            UpdatePresetSelection();
        }

        private void SetPresetComboBoxValue(string presetName)
        {
            if (string.Equals(presetName, "Custom", StringComparison.OrdinalIgnoreCase))
            {
                PresetComboBox.SelectedIndex = 0;
                return;
            }

            for (int i = 0; i < PresetComboBox.Items.Count; i++)
            {
                if (PresetComboBox.Items[i] is ComboBoxItem item
                    && string.Equals(item.Content?.ToString(), presetName, StringComparison.OrdinalIgnoreCase))
                {
                    PresetComboBox.SelectedIndex = i;
                    return;
                }
            }
            PresetComboBox.SelectedIndex = 0;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            DrawEqGraph();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
            MemoryOptimizer.RunAsync(Dispatcher);
        }

        private void DrawEqGraph()
        {
            if (EqGraphCanvas == null) return;

            EqGraphCanvas.Children.Clear();

            double canvasWidth = EqGraphCanvas.ActualWidth;
            double canvasHeight = EqGraphCanvas.ActualHeight;
            if (canvasWidth <= 0 || canvasHeight <= 0) return;

            const double maxDb = 12;
            double midY = canvasHeight / 2;

            float[] gains = new float[10];
            if (_bands != null)
            {
                for (int i = 0; i < _bands.Count; i++)
                {
                    gains[i] = _bands[i].Gain;
                }
            }

            DrawGridLines(canvasWidth, canvasHeight, midY);

            var zeroLine = new Line
            {
                X1 = 0,
                Y1 = midY,
                X2 = canvasWidth,
                Y2 = midY,
                Stroke = new SolidColorBrush(Color.FromArgb(60, 0, 200, 0)),
                StrokeThickness = 1,
                StrokeDashArray = [3, 3]
            };
            EqGraphCanvas.Children.Add(zeroLine);

            var points = new PointCollection();
            for (int i = 0; i <= 100; i++)
            {
                double t = i / 100.0;
                int bandIndex = (int)(t * (gains.Length - 1));
                double bandFraction = t * (gains.Length - 1) - bandIndex;

                float gainValue;
                if (bandIndex >= gains.Length - 1)
                {
                    gainValue = gains[gains.Length - 1];
                }
                else
                {
                    gainValue = gains[bandIndex] * (1 - (float)bandFraction) + gains[bandIndex + 1] * (float)bandFraction;
                }

                double y = midY - gainValue / maxDb * (midY - 2);
                double x = i / 100.0 * canvasWidth;
                points.Add(new Point(x, y));
            }

            var polyline = new Polyline
            {
                Points = points,
                Stroke = (Brush)TryFindResource("AccentBrush") ?? new SolidColorBrush(Colors.Green),
                StrokeThickness = 2.5,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            EqGraphCanvas.Children.Add(polyline);

            double stepX = canvasWidth / (gains.Length - 1);
            for (int i = 0; i < gains.Length; i++)
            {
                double x = i * stepX;
                double y = midY - gains[i] / maxDb * (midY - 2);

                var circle = new Ellipse
                {
                    Width = 6,
                    Height = 6,
                    Fill = (Brush)TryFindResource("AccentBrush") ?? new SolidColorBrush(Colors.Green)
                };
                Canvas.SetLeft(circle, x - 3);
                Canvas.SetTop(circle, y - 3);
                EqGraphCanvas.Children.Add(circle);
            }
        }

        private void DrawGridLines(double canvasWidth, double canvasHeight, double midY)
        {
            for (int i = 0; i < 10; i++)
            {
                double x = i / 9.0 * canvasWidth;
                var line = new Line
                {
                    X1 = x,
                    Y1 = 0,
                    X2 = x,
                    Y2 = canvasHeight,
                    Stroke = new SolidColorBrush(Color.FromArgb(20, 200, 200, 200)),
                    StrokeThickness = 1
                };
                EqGraphCanvas.Children.Add(line);
            }

            double stepY = canvasHeight / 4.0;
            for (int i = 0; i <= 4; i++)
            {
                double y = i * stepY;
                var line = new Line
                {
                    X1 = 0,
                    Y1 = y,
                    X2 = canvasWidth,
                    Y2 = y,
                    Stroke = new SolidColorBrush(Color.FromArgb(20, 200, 200, 200)),
                    StrokeThickness = 1
                };
                EqGraphCanvas.Children.Add(line);
            }
        }
        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
                DragMove();
        }
        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        }
    }
}