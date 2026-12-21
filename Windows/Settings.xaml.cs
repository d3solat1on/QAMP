using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using System.Text.Json;
using QAMP.Models;
using QAMP.Services;
using Microsoft.Win32;
using QAMP.Dialogs;

namespace QAMP.Windows
{
    public partial class Settings : Window
    {
        private bool isInitializing = true;
        private sealed record SettingsSnapshot(SystemSettings System, AudioSettings Audio, GraphicsSettings Graphics,
            IconSettings Icons, HotkeysSettings Hotkeys);
        private SettingsSnapshot? _originalSettingsSnapshot;
        private readonly List<IconGeometryEntry> _iconGeometryEntries;
        private bool _isRevertingText;
        public Settings()
        {
            InitializeComponent();
            _iconGeometryEntries = IconsResourceService.LoadGeometryEntries();
            IconGeometriesItemsControl.ItemsSource = _iconGeometryEntries;
            UseOriginalIconsCheckBox.IsChecked = SettingsManager.Instance.Icons.UseOriginalIcons;
            SettingsSectionList.SelectionChanged += SettingsSectionList_SelectionChanged;
            SettingsSectionList.SelectedIndex = 0;
            InitializeCustomThemes();
            InitializeCustomLanguages();
            UpdateIconsFileStatus();
            CaptureSettingsSnapshot();
        }

        private void UpdateIconsFileStatus()
        {
            if (UseOriginalIconsCheckBox.IsChecked == true)
            {
                IconsFileStatus.Text = (string)Application.Current.FindResource("LngOriginalIconsActive");
                return;
            }

            if (IconsResourceService.IsCustomDictionaryActive)
            {
                IconsFileStatus.Text = (string)Application.Current.FindResource("LngCustomIconsActive");
                return;
            }

            string defaultMessage = (string)Application.Current.FindResource("LngDefaultIconsActive");
            IconsFileStatus.Text = string.IsNullOrEmpty(IconsResourceService.LoadError)
                ? defaultMessage
                : $"{defaultMessage} {IconsResourceService.LoadError}";
        }

        private void UseOriginalIconsCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            UpdateIconsFileStatus();
        }

        private void ResetIconGeometry_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { DataContext: IconGeometryEntry entry })
                entry.GeometryData = entry.DefaultGeometryData;
        }

        private static T CloneSection<T>(T source) where T : new()
        {
            string json = JsonSerializer.Serialize(source);
            return JsonSerializer.Deserialize<T>(json) ?? new T();
        }
        private void CaptureSettingsSnapshot()
        {
            var sm = SettingsManager.Instance;
            _originalSettingsSnapshot = new SettingsSnapshot(
                CloneSection(sm.System),
                CloneSection(sm.Audio),
                CloneSection(sm.Graphics),
                CloneSection(sm.Icons),
                CloneSection(sm.Hotkeys));
        }
        private void SettingsSectionList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int selectedIndex = SettingsSectionList.SelectedIndex;
            InterfaceSettingsSection.Visibility = selectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
            GraphicsSettingsSection.Visibility = selectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            SystemSettingsSection.Visibility = selectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
            HotKeysSettingsSection.Visibility = selectedIndex == 3 ? Visibility.Visible : Visibility.Collapsed;
            IconsSettingsSection.Visibility = selectedIndex == 4 ? Visibility.Visible : Visibility.Collapsed;
            SettingsContentScrollViewer.ScrollToTop();
        }

        private void InitializeCustomThemes()
        {
            var appSettings = SettingsManager.Instance.Graphics;
            DarkThemeRadio.Checked -= StandardThemeRadio_Checked;
            LightThemeRadio.Checked -= StandardThemeRadio_Checked;
            CustomThemesComboBox.SelectionChanged -= CustomThemesComboBox_SelectionChanged;

            try
            {

                if (!Directory.Exists(AppDataManager.ThemesFolderPath))
                {
                    Directory.CreateDirectory(AppDataManager.ThemesFolderPath);
                }

                RefreshThemesList();
                DarkThemeRadio.IsChecked = false;
                LightThemeRadio.IsChecked = false;
                CustomThemesComboBox.SelectedIndex = -1;

                if (appSettings.ColorScheme != null)
                {
                    string currentTheme = appSettings.ColorScheme;

                    if (currentTheme == "Dark")
                    {
                        DarkThemeRadio.IsChecked = true;
                    }
                    else if (currentTheme == "Light")
                    {
                        LightThemeRadio.IsChecked = true;
                    }
                    else
                    {
                        if (CustomThemesComboBox.Items.Contains(currentTheme))
                        {
                            CustomThemesComboBox.SelectedItem = currentTheme;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                App.LogException(ex, "InitializeCustomThemes");
                Debug.WriteLine($"InitializeCustomThemes: {ex}");
            }
            DarkThemeRadio.Checked += StandardThemeRadio_Checked;
            LightThemeRadio.Checked += StandardThemeRadio_Checked;
            CustomThemesComboBox.SelectionChanged += CustomThemesComboBox_SelectionChanged;
        }
        private void InitFontSettingsUI()
        {
            FontRadioPanel.Children.Clear();

            var fontService = FontService.Instance;
            var currentSelectedFont = fontService.FindFont(SettingsManager.Instance.Graphics.SelectedFontName)
                ?? fontService.DefaultFont;

            foreach (var fontOption in fontService.AvailableFonts)
            {
                AddFontRadioButton(fontOption, isChecked: fontOption == currentSelectedFont);
            }
        }
        private void AddFontRadioButton(FontService.FontOption fontOption, bool isChecked)
        {
            var radioButton = new RadioButton
            {
                Content = fontOption.DisplayName,
                GroupName = "AvailableFonts",
                Tag = fontOption,
                IsChecked = isChecked,
                Foreground = (Brush)FindResource("ForegroundBrush"),
                Margin = new Thickness(0, 0, 0, 5)
            };

            FontRadioPanel.Children.Add(radioButton);

            radioButton.Checked += (s, e) =>
            {
                if (radioButton.IsChecked == true && radioButton.Tag is FontService.FontOption selectedFont)
                {
                    var config = SettingsManager.Instance.Graphics;
                    config.SelectedFontName = selectedFont.DisplayName;
                    FontService.ApplyFontToApplication(selectedFont.Family);
                    SettingsManager.Instance.SaveGraphics();
                }
            };
        }
        private void ReplaceFont_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog openFileDialog = new()
            {
                Filter = (string)Application.Current.FindResource("LngFontFiles") ?? "Файлы шрифтов (*.ttf;*.otf)|*.ttf;*.otf",
                Title = (string)Application.Current.FindResource("LngSelectedFont") ?? "Выберите файл шрифта"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                string filePath = openFileDialog.FileName;

                var importedFont = FontService.Instance.ImportFont(filePath);

                if (importedFont is not null)
                {
                    InitFontSettingsUI();
                    var importedRadio = FontRadioPanel.Children
                        .OfType<RadioButton>()
                        .FirstOrDefault(radio =>
                            radio.Tag is FontService.FontOption option && option == importedFont);
                    importedRadio?.IsChecked = true;

                    string message = (string)Application.Current.FindResource("LngFontWasAdded") ?? "Шрифт успешно добавлен";
                    _ = SettingsInfoToast.ShowAsync(message);
                }
            }
        }

        private void RefreshThemesList()
        {
            Debug.WriteLine("[QAMP Theme Debug] Updating themes list in ComboBox");

            CustomThemesComboBox.SelectionChanged -= CustomThemesComboBox_SelectionChanged;
            CustomThemesComboBox.Items.Clear();

            if (Directory.Exists(AppDataManager.ThemesFolderPath))
            {
                var xamlFiles = Directory.GetFiles(AppDataManager.ThemesFolderPath, "*.xaml")
                                         .Select(Path.GetFileName)
                                         .ToList();

                foreach (var file in xamlFiles)
                {
                    CustomThemesComboBox.Items.Add(file);
                }
            }

            CustomThemesComboBox.SelectionChanged += CustomThemesComboBox_SelectionChanged;
            CustomThemesComboBox.UpdateLayout();
        }


        private async void AddThemeButton_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new()
            {
                Filter = "XAML |*.xaml"

            };

            if (openFileDialog.ShowDialog() == true)
            {
                string selectedFilePath = openFileDialog.FileName;
                string fileName = Path.GetFileName(selectedFilePath);
                string destFilePath = Path.Combine(AppDataManager.ThemesFolderPath, fileName);

                if (!ThemeManager.IsThemeValid(selectedFilePath, out string error))
                {
                    string message = (string)Application.Current.FindResource("LngFailedImportTheme");
                    NotificationWindow.Show($"{message}\n{error}", this);
                    return;
                }

                try
                {
                    File.Copy(selectedFilePath, destFilePath, overwrite: true);
                    RefreshThemesList();
                    CustomThemesComboBox.SelectedItem = fileName;

                    string message = (string)Application.Current.FindResource("LngThemeAdded");
                    await SettingsInfoToast.ShowAsync(message);
                }
                catch (Exception ex)
                {
                    string message = (string)Application.Current.FindResource("LngFailedToCopyFile");
                    NotificationWindow.Show($"{message} {ex.Message}", this);
                    Debug.WriteLine($"{message} {ex.Message}");
                }
            }
        }

        private void InitializeCustomLanguages()
        {
            RefreshLanguagesList();
            var config = SettingsManager.Instance.System;
            if (string.IsNullOrEmpty(config.Language)) return;

            string languageFileName = $"{config.Language}.xaml";

            var match = CustomLanguagesComboBox.Items.Cast<string>()
                .FirstOrDefault(item => string.Equals(item, languageFileName,
                    StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                CustomLanguagesComboBox.SelectedItem = match;
                if (CustomLanguageRadio != null)
                    CustomLanguageRadio.IsChecked = true;
            }
            else
            {
                if (config.Language == "ru") LanguageRuRadio.IsChecked = true;
                else if (config.Language == "en") LanguageEnRadio.IsChecked = true;
            }
        }
        private void RefreshLanguagesList()
        {
            CustomLanguagesComboBox.SelectionChanged -= CustomLanguagesComboBox_SelectionChanged;
            CustomLanguagesComboBox.Items.Clear();

            if (!Directory.Exists(AppDataManager.LanguageFolderPath))
            {
                Directory.CreateDirectory(AppDataManager.LanguageFolderPath);
            }

            var xamlFiles = Directory.GetFiles(AppDataManager.LanguageFolderPath, "*.xaml")
                                     .Select(Path.GetFileName)
                                     .ToList();

            foreach (var file in xamlFiles)
                CustomLanguagesComboBox.Items.Add(file);

            CustomLanguagesComboBox.SelectionChanged += CustomLanguagesComboBox_SelectionChanged;
            CustomLanguagesComboBox.UpdateLayout();
        }

        private void CustomLanguagesComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isInitializing) return;

            if (CustomLanguagesComboBox.SelectedItem is string selectedLanguageFile)
            {
                var config = SettingsManager.Instance.System;
                config.Language = Path.GetFileNameWithoutExtension(selectedLanguageFile);
                SettingsManager.Instance.SaveSystem();

                try
                {
                    LanguageManager.ApplyLanguage(config.Language);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Error occurred while applying language: {ex.Message}");
                }
            }
        }

        private async void AddLanguageButton_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new()
            {
                Filter = "XAML |*.xaml"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                string selectedFilePath = openFileDialog.FileName;
                string fileName = Path.GetFileName(selectedFilePath);
                string destFilePath = Path.Combine(AppDataManager.LanguageFolderPath, fileName);

                if (!LanguageManager.IsLanguageAvailable(selectedFilePath, out string errorMessage))
                {
                    string message = (string)Application.Current.FindResource("LngFailedImportLanguage");
                    NotificationWindow.Show($"{message}\n{errorMessage}", this);
                    return;
                }

                try
                {
                    Directory.CreateDirectory(AppDataManager.LanguageFolderPath);
                    File.Copy(selectedFilePath, destFilePath, overwrite: true);
                    RefreshLanguagesList();

                    if (CustomLanguagesComboBox.Items.Contains(fileName))
                    {
                        CustomLanguagesComboBox.SelectedItem = fileName;
                    }

                    string newLang = Path.GetFileNameWithoutExtension(fileName);
                    var config = SettingsManager.Instance.System;
                    config.Language = newLang;
                    SettingsManager.Instance.SaveSystem();

                    if (CustomLanguageRadio != null)
                        CustomLanguageRadio.IsChecked = true;

                    LanguageManager.ApplyLanguage(newLang);

                    string message = (string)Application.Current.FindResource("LngLanguageAdded");
                    await SettingsInfoToast.ShowAsync(message);
                }
                catch (Exception ex)
                {
                    string message = (string)Application.Current.FindResource("LngFailedToCopyFile");
                    NotificationWindow.Show($"{message} {ex.Message}", this);
                    Debug.WriteLine($"{message} {ex}");
                }
            }
        }
        private void StandardThemeRadio_Checked(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            if (CustomThemesComboBox == null) return;

            CustomThemesComboBox.SelectionChanged -= CustomThemesComboBox_SelectionChanged;
            CustomThemesComboBox.SelectedIndex = -1;
            CustomThemesComboBox.SelectionChanged += CustomThemesComboBox_SelectionChanged;

            string themeName;
            if (sender == DarkThemeRadio)
            {
                themeName = "Dark";
            }
            else
            {
                themeName = "Light";
            }

            ApplyTheme(themeName);
            DisableSystemAppearanceFollow(saveSettings: true);

        }

        private void CustomThemeRadio_Checked(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            if (CustomThemesComboBox == null) return;

            if (CustomThemesComboBox.SelectedItem is string selectedThemeFile)
            {
                ApplyTheme(selectedThemeFile);
                DisableSystemAppearanceFollow(saveSettings: true);
            }
        }

        private void CustomThemesComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isInitializing) return;

            if (CustomThemesComboBox.SelectedItem is string selectedThemeFile)
            {
                DarkThemeRadio.Checked -= StandardThemeRadio_Checked;
                LightThemeRadio.Checked -= StandardThemeRadio_Checked;

                DarkThemeRadio.IsChecked = false;
                LightThemeRadio.IsChecked = false;

                DarkThemeRadio.Checked += StandardThemeRadio_Checked;
                LightThemeRadio.Checked += StandardThemeRadio_Checked;

                ApplyTheme(selectedThemeFile);
                DisableSystemAppearanceFollow(saveSettings: true);
            }
        }

        private void ApplyTheme(string themeName)
        {
            if (ThemeManager.ApplyTheme(themeName))
            {
                return;
            }

            string message = Application.Current.TryFindResource("LngError") as string
                             ?? "Could not apply the selected theme.";
            NotificationWindow.Show($"{message} {themeName}", this);
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            isInitializing = true;

            var configSystem = SettingsManager.Instance.System;
            var configGrap = SettingsManager.Instance.Graphics;
            VisualizerEnabled.IsChecked = configGrap.IsVisualizerEnabled;
            VisualizerDisabled.IsChecked = !configGrap.IsVisualizerEnabled;
            SpectrumColumnsSlider.Value = Math.Clamp(
                configGrap.VisualizerBarCount,
                Visualization.SpectrumControl.MinimumConfiguredBarCount,
                Visualization.SpectrumControl.MaximumConfiguredBarCount);
            SpectrumColumnsValueText.Text = ((int)SpectrumColumnsSlider.Value).ToString();
            SpectrumGradientStartColorTextBox.Text = configGrap.SpectrumGradientStartColor;
            SpectrumGradientEndColorTextBox.Text = configGrap.SpectrumGradientEndColor;
            UpdateColorPreview(SpectrumGradientStartColorTextBox, ColorPreviewSpectrumGradientStartColor);
            UpdateColorPreview(SpectrumGradientEndColorTextBox, ColorPreviewSpectrumGradientEndColor);
            switch (configGrap.ColorScheme)
            {
                case "Dark":
                    DarkThemeRadio.IsChecked = true;
                    break;
                case "Light":
                    LightThemeRadio.IsChecked = true;
                    break;
                default:
                    CustomThemeRadio.IsChecked = true;
                    break;
            }

            AccentColorTextBox.Text = configGrap.AccentColor;
            UpdateColorPreview(AccentColorTextBox, ColorPreview);
            TextBrushTextBox.Text = configGrap.TextBrush;
            UpdateColorPreview(TextBrushTextBox, ColorPreviewTextBrush);

            CurrentRoundTextBox.Text = configGrap.CurrentRound.ToString();
            HeightSpectrum.Text = configGrap.SpectrumHeight.ToString();

            CloseToTrayRadio.IsChecked = configSystem.CloseToTray;
            CloseAppRadio.IsChecked = !configSystem.CloseToTray;

            AdaptiveGradientsRadio.IsChecked = configGrap.UseAdaptiveGradients;
            StaticGradientsRadio.IsChecked = !configGrap.UseAdaptiveGradients;

            AutoLaunchEnabled.IsChecked = configSystem.IsAutoLaunchEnabled;
            AutoLaunchDisabled.IsChecked = !configSystem.IsAutoLaunchEnabled;

            UseCustomBGradio.IsChecked = configGrap.UseCustomBackground;
            NotUseCustomBGradio.IsChecked = !configGrap.UseCustomBackground;
            UseCustomBGUpDownradio.IsChecked = configGrap.UseCustomBackgroundUpDown;
            NotUseCustomBGUpDownradio.IsChecked = !configGrap.UseCustomBackgroundUpDown;

            UseCoverCache.IsChecked = configSystem.EnableCoverCache;
            NotUseCoverCache.IsChecked = !configSystem.EnableCoverCache;

            InitializeCustomLanguages();

            if (configGrap.IsCompactMode)
                CompactModeRadio.IsChecked = true;
            else
                DefaultModeRadio.IsChecked = true;

            LoadCurrentHotkeys();

            //    ??

            GradientEnabled.IsChecked = configGrap.UseSpectrumGradient;
            GradientDisabled.IsChecked = !configGrap.UseSpectrumGradient;
            SpectrumBarsRadio.IsChecked = configGrap.SpectrumType == Visualization.SpectrumDisplayType.Bars;
            SpectrumLineRadio.IsChecked = configGrap.SpectrumType == Visualization.SpectrumDisplayType.Line;
            SpectrumCenteredBarsRadio.IsChecked = configGrap.SpectrumType == Visualization.SpectrumDisplayType.CenteredBars;
            EnabledConsole.IsChecked = configSystem.UseConsole;
            DisabledConsole.IsChecked = !configSystem.UseConsole;
            EnabledDiscordRpc.IsChecked = configSystem.EnableDiscordRpc;
            DisabledDiscordRpc.IsChecked = !configSystem.EnableDiscordRpc;
            EnableSystemMediaControlsRadioButton.IsChecked = configSystem.EnableSystemMediaControls;
            DisabledSystemMediaControlsRadioButton.IsChecked = !configSystem.EnableSystemMediaControls;
            ControlPanelTopRadio.IsChecked = configGrap.IsControlPanelOnTop;
            ControlPanelBottomRadio.IsChecked = !configGrap.IsControlPanelOnTop;
            NowPlayingLeftRadio.IsChecked = configGrap.IsNowPlayingOnLeft;
            NowPlayingRightRadio.IsChecked = !configGrap.IsNowPlayingOnLeft;
            NowPlayingPanelVisible.IsChecked = configGrap.IsNowPlayingIsVisible;
            NowPlayingPanelHidden.IsChecked = !configGrap.IsNowPlayingIsVisible;
            ShowAlways.IsChecked = configSystem.ShowIconInTrayAfterHideApp;
            ShowOnlyWhenHide.IsChecked = !configSystem.ShowIconInTrayAfterHideApp;
            EnabledStyleLikeOS.IsChecked = configGrap.FollowOsWindows;
            DisabledStyleLikeOS.IsChecked = !configGrap.FollowOsWindows;
            LoadSpectrumNumberInputs();
            InitializeTrackColumnVisibilityControls();
            InitTrayColumnVisibilityControls();
            InitFontSettingsUI();


            isInitializing = false;
        }
        private void NowPlayingPanelVisbile_Changed(object sender, RoutedEventArgs e)
        {
            if (isInitializing)
                return;
            var config = SettingsManager.Instance.Graphics;
            config.IsNowPlayingIsVisible = NowPlayingPanelVisible.IsChecked == true;
            config.IsNowPlayingIsVisible = NowPlayingPanelHidden.IsChecked == false;
            SettingsManager.Instance.SaveGraphics();
            (Owner as MainWindow)?.ApplyPanelLayout();
        }
        private void PanelLayout_Changed(object sender, RoutedEventArgs e)
        {
            if (isInitializing)
                return;

            var config = SettingsManager.Instance.Graphics;
            config.IsControlPanelOnTop = ControlPanelTopRadio.IsChecked == true;
            config.IsNowPlayingOnLeft = NowPlayingLeftRadio.IsChecked == true;
            SettingsManager.Instance.SaveGraphics();
            (Owner as MainWindow)?.ApplyPanelLayout();
        }

        private void TrackColumnVisibility_Changed(object sender, RoutedEventArgs e)
        {
            if (isInitializing)
                return;

            var config = SettingsManager.Instance.Graphics;
            bool isVisible = sender is CheckBox checkBox && checkBox.IsChecked == true;
            if (sender == ShowTrackCoverColumnCheckBox)
                config.ShowTrackCoverColumn = isVisible;
            else if (sender == ShowTrackNubmerColumnCheckBox)
            {
                config.ShowTrackNubmerColumn = isVisible;
            }
            else if (sender == ShowTrackTitleColumnCheckBox)
                config.ShowTrackTitleColumn = isVisible;
            else if (sender == ShowTrackArtistColumnCheckBox)
                config.ShowTrackArtistColumn = isVisible;
            else if (sender == ShowTrackAlbumColumnCheckBox)
                config.ShowTrackAlbumColumn = isVisible;
            else if (sender == ShowTrackDurationColumnCheckBox)
                config.ShowTrackDurationColumn = isVisible;
            else if (sender == ShowTrackBitrateColumnCheckBox)
                config.ShowTrackBitrateColumn = isVisible;
            else if (sender == ShowTrackGenreColumnCheckBox)
                config.ShowTrackGenreColumn = isVisible;
            else if (sender == ShowTrackDateColumnCheckBox)
                config.ShowTrackDateColumn = isVisible;

            SettingsManager.Instance.SaveGraphics();
            (Owner as MainWindow)?.ApplyTrackColumnVisibility();
        }
        private void InitTrayColumnVisibilityControls()
        {
            bool wasInitializing = isInitializing;
            var config = SettingsManager.Instance.System;
            ShowOpenQAMP.IsChecked = config.ShowOpenQAMP ?? true;
            ShowTogglePlayPause.IsChecked = config.ShowTogglePlayPause ?? true;
            ShowNext.IsChecked = config.ShowNext ?? true;
            ShowPrev.IsChecked = config.ShowPrev ?? true;
            ShowShuffle.IsChecked = config.ShowShuffle ?? true;
            ShowShowTrackInfo.IsChecked = config.ShowShowTrackInfo ?? true;
            isInitializing = true;
            isInitializing = wasInitializing;
        }
        private void InitializeTrackColumnVisibilityControls()
        {
            bool wasInitializing = isInitializing;
            isInitializing = true;
            ShowTrackCoverColumnCheckBox.IsChecked = SettingsManager.Instance.Graphics.ShowTrackCoverColumn ?? !SettingsManager.Instance.Graphics.IsCompactMode;
            ShowTrackNubmerColumnCheckBox.IsChecked = SettingsManager.Instance.Graphics.ShowTrackNubmerColumn ?? true;
            ShowTrackTitleColumnCheckBox.IsChecked = SettingsManager.Instance.Graphics.ShowTrackTitleColumn ?? true;
            ShowTrackArtistColumnCheckBox.IsChecked = SettingsManager.Instance.Graphics.ShowTrackArtistColumn ?? true;
            ShowTrackAlbumColumnCheckBox.IsChecked = SettingsManager.Instance.Graphics.ShowTrackAlbumColumn ?? true;
            ShowTrackDurationColumnCheckBox.IsChecked = SettingsManager.Instance.Graphics.ShowTrackDurationColumn ?? true;
            ShowTrackBitrateColumnCheckBox.IsChecked = SettingsManager.Instance.Graphics.ShowTrackBitrateColumn ?? !SettingsManager.Instance.Graphics.IsCompactMode;
            ShowTrackGenreColumnCheckBox.IsChecked = SettingsManager.Instance.Graphics.ShowTrackGenreColumn ?? !SettingsManager.Instance.Graphics.IsCompactMode;
            ShowTrackDateColumnCheckBox.IsChecked = SettingsManager.Instance.Graphics.ShowTrackDateColumn ?? !SettingsManager.Instance.Graphics.IsCompactMode;
            isInitializing = wasInitializing;
        }

        private void LanguageRadio_Checked(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            if (sender is not RadioButton radio) return;

            string lang;
            if (radio == LanguageEnRadio)
            {
                lang = "en";
            }
            else if (radio == LanguageRuRadio)
            {
                lang = "ru";
            }
            else if (radio == CustomLanguageRadio)
            {
                if (CustomLanguagesComboBox.SelectedItem is string selectedFile)
                {
                    lang = Path.GetFileNameWithoutExtension(selectedFile);
                }
                else
                {
                    return;
                }
            }
            else
            {
                return;
            }

            var config = SettingsManager.Instance.System;
            if (config.Language == lang) return;

            config.Language = lang;
            SettingsManager.Instance.SaveSystem();

            try
            {
                LanguageManager.ApplyLanguage(lang);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Language] Apply error: {ex.Message}");
            }
        }

        private void Format_Checked(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            if (sender is RadioButton radio && radio.IsChecked == true)
            {
                bool isCompact = radio == CompactModeRadio;
                var config = SettingsManager.Instance.Graphics;

                if (config.IsCompactMode != isCompact)
                {
                    config.IsCompactMode = isCompact;
                    Debug.WriteLine($"Mode changed: Compact = {isCompact}");
                    InitializeTrackColumnVisibilityControls();
                    (Owner as MainWindow)?.ApplyTrackColumnVisibility();
                }
            }
        }
        private void AccentColorTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (isInitializing)
                return;

            var config = SettingsManager.Instance.Graphics;
            config.AccentColor = AccentColorTextBox.Text;
            DisableSystemAppearanceFollow();
            ThemeManager.UpdateAccentColor(config.AccentColor);
            if (Application.Current.MainWindow is MainWindow mainWin)
            {
                mainWin.UpdateIcons();
            }
            PlayerService.Instance.RefreshSpectrumControls();
            UpdateColorPreview(AccentColorTextBox, ColorPreview);
        }
        private void TextBrushTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            var config = SettingsManager.Instance.Graphics;
            config.TextBrush = TextBrushTextBox.Text;
            ThemeManager.UpdateTextBrush(config.TextBrush);
            UpdateColorPreview(TextBrushTextBox, ColorPreviewTextBrush);
        }

        private static void UpdateColorPreview(TextBox colorTextBox, TextBlock preview)
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(colorTextBox.Text);
                string messageColor = (string)Application.Current.FindResource("LngPreviewColor");
                preview.Text = $"{messageColor}({color.R}, {color.G}, {color.B})";
                preview.Foreground = new SolidColorBrush(color);
            }
            catch
            {
                string message = Application.Current.FindResource("LngInvalidColor") as string
                                ?? "Invalid color format";
                preview.Text = message;
                preview.Foreground = Brushes.Red;
            }
        }
        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                IconsResourceService.SaveGeometryEntries(_iconGeometryEntries);
            }
            catch (Exception ex)
            {
                string errorMessage = Application.Current.TryFindResource("LngError") as string ?? "Error";
                NotificationWindow.Show($"{errorMessage} {ex.Message}", this);
                return;
            }

            SettingsManager.Instance.Icons.UseOriginalIcons = UseOriginalIconsCheckBox.IsChecked == true;
            SettingsManager.Instance.SaveAll();


            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                mainWindow.RefreshAdaptiveGradients();

                if (!SettingsManager.Instance.Graphics.IsVisualizerEnabled)
                {
                    mainWindow.SpectrumViewer?.ClearSpectrum();
                }
            }

            DialogResult = true;
            Close();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (_originalSettingsSnapshot is null)
            {
                DialogResult = false;
                Close();
                return;
            }

            var snapshot = _originalSettingsSnapshot;
            var sm = SettingsManager.Instance;

            bool autoLaunchChanged = sm.System.IsAutoLaunchEnabled != snapshot.System.IsAutoLaunchEnabled;

            sm.System = snapshot.System;
            sm.Audio = snapshot.Audio;
            sm.Graphics = snapshot.Graphics;
            sm.Icons = snapshot.Icons;
            sm.Hotkeys = snapshot.Hotkeys;

            var graphics = sm.Graphics;
            var system = sm.System;

            ApplyTheme(graphics.ColorScheme);
            ThemeManager.UpdateAccentColor(graphics.AccentColor);
            ThemeManager.UpdateTextBrush(graphics.TextBrush);
            Application.Current.Resources["AppCornerRadius"] = new CornerRadius(graphics.CurrentRound);
            SystemAppearanceWatcher.Instance.SetEnabled(graphics.FollowOsWindows);

            var font = FontService.Instance.FindFont(graphics.SelectedFontName) ?? FontService.Instance.DefaultFont;
            FontService.ApplyFontToApplication(font.Family);

            LanguageManager.ApplyLanguage(system.Language);

            SetAutoLaunchRadioState(system.IsAutoLaunchEnabled);

            if (autoLaunchChanged)
                ApplyAutoLaunchSetting(system.IsAutoLaunchEnabled);

            sm.SaveAll();
            PlayerService.Instance.RefreshSpectrumControls();
            PlayerService.Instance.RefreshDiscordPresence();
            IconHelper.ApplyTrayColumnVisibility();
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                mainWindow.SetMediaControlsEnabled(system.EnableSystemMediaControls);
                mainWindow.UpdateIcons();
                mainWindow.RefreshAdaptiveGradients();
                mainWindow.ApplyPanelLayout();
                mainWindow.ApplyTrackColumnVisibility();
                mainWindow.ChangeSizeSpectrum(graphics.SpectrumHeight);

                if (!graphics.IsVisualizerEnabled)
                    mainWindow.SpectrumViewer?.ClearSpectrum();
            }

            DialogResult = false;
            Close();
            MemoryOptimizer.RunAsync(Dispatcher);
        }

        private void HelpWindowButton_Click(object sender, RoutedEventArgs e)
        {
            var helpWindow = new HelpWindow() { Owner = this };
            helpWindow.ShowHelpWindow();
        }

        private void OpenDatabaseLocation_Click(object sender, RoutedEventArgs e)
        {
            string path = AppDataManager.AppDataPath;
            Process.Start("explorer.exe", path);
        }

        private void OpenAppLocation_Click(object sender, RoutedEventArgs e)
        {
            string path = AppContext.BaseDirectory;
            Process.Start("explorer.exe", path);
        }

        private async void ReplaceBG_Click(object sender, RoutedEventArgs e)
        {
            if (!Directory.Exists(AppDataManager.BGFolderPath))
            {
                Directory.CreateDirectory(AppDataManager.BGFolderPath); //v pizdu nahuy 
            }

            OpenFileDialog openFileDialog = new();

            if (openFileDialog.ShowDialog() == true)
            {
                string selectedFilePath = openFileDialog.FileName;
                string fileName = Path.GetFileName(selectedFilePath);
                string destFilePath = Path.Combine(AppDataManager.BGFolderPath, fileName);

                try
                {
                    File.Copy(selectedFilePath, destFilePath, overwrite: true);

                    var config = SettingsManager.Instance.Graphics;
                    config.CustomBackgroundPath = destFilePath;

                    string message = (string)Application.Current.FindResource("LngSuccessfullyBG");
                    await SettingsInfoToast.ShowAsync(message);
                    SettingsManager.Instance.SaveGraphics();
                    config.UseCustomBackground = true;
                }
                catch (Exception ex)
                {
                    string errorMessage = (string)Application.Current.FindResource("LngError");
                    NotificationWindow.Show($"{errorMessage} {ex.Message}", this);
                    Debug.WriteLine($"[DEBUG] {ex.Message}");
                }
            }
        }
        private async void ReplaceBGUpDown_Click(object sender, RoutedEventArgs e)
        {
            if (!Directory.Exists(AppDataManager.BGFolderPath))
            {
                Directory.CreateDirectory(AppDataManager.BGFolderPath);
            }

            OpenFileDialog openFileDialog = new();

            if (openFileDialog.ShowDialog() == true)
            {
                string selectedFilePath = openFileDialog.FileName;
                string fileName = Path.GetFileName(selectedFilePath);
                string destFilePath = Path.Combine(AppDataManager.BGFolderPath, fileName);

                try
                {
                    File.Copy(selectedFilePath, destFilePath, overwrite: true);

                    var config = SettingsManager.Instance.Graphics;
                    config.CustomBackgroundUpDownPath = destFilePath;

                    string message = (string)Application.Current.FindResource("LngSuccessfullyBG");
                    await SettingsInfoToast.ShowAsync(message);
                    SettingsManager.Instance.SaveGraphics();
                    config.UseCustomBackground = true;
                }
                catch (Exception ex)
                {
                    string errorMessage = (string)Application.Current.FindResource("LngError");
                    NotificationWindow.Show($"{errorMessage} {ex.Message}", this);
                    Debug.WriteLine($"[DEBUG] {ex.Message}");
                }
            }
        }

        private void CurrentRound_TextChanged(object sender, RoutedEventArgs e)
        {
            if (isInitializing || CurrentRoundTextBox == null) return;

            var config = SettingsManager.Instance.Graphics;
            string currentRoundText = CurrentRoundTextBox.Text;

            if (string.IsNullOrWhiteSpace(currentRoundText)) return;

            if (int.TryParse(currentRoundText, out int parsedRound))
            {
                if (parsedRound >= 0 && parsedRound <= 10)
                {
                    config.CurrentRound = parsedRound;
                    SettingsManager.Instance.SaveGraphics();
                    Application.Current.Resources["AppCornerRadius"] = new CornerRadius(parsedRound);
                }
                else
                {
                    ShowRoundError();
                }
            }
            else
            {
                ShowRoundError();
            }
        }

        private void ShowRoundError()
        {
            string errorMessage = Application.Current.FindResource("LngErrorMessageRound") as string
                                  ?? "Введите целое число от 0 до 10";
            NotificationWindow.Show(errorMessage, this);
        }
        private void ResetAllSettings_Click(object sender, RoutedEventArgs e)
        {
            string message = (string)Application.Current.FindResource("LngAreYouSure") ?? "Are you sure?";
            var confirmation = NotificationWindow.Show(message, this, NotificationWindow.NotificationMode.Confirm);
            if (confirmation == false || confirmation == null)
            {
                return;
            }
            if (confirmation == true)
            {
                ResetAllSettingsToDefault();
            }
        }
        private void ResetAllSettingsToDefault()
        {
            SettingsManager.Instance.System = new SystemSettings();
            SettingsManager.Instance.Audio = new AudioSettings();
            SettingsManager.Instance.Graphics = new GraphicsSettings();
            SettingsManager.Instance.Icons = new IconSettings { UseOriginalIcons = true };
            SettingsManager.Instance.Hotkeys = new HotkeysSettings();
            UseOriginalIconsCheckBox.IsChecked = true;

            bool wasInitializing = isInitializing;
            isInitializing = true;
            EnabledStyleLikeOS.IsChecked = SettingsManager.Instance.Graphics.FollowOsWindows;
            DisabledStyleLikeOS.IsChecked = !SettingsManager.Instance.Graphics.FollowOsWindows;
            isInitializing = wasInitializing;

            ApplyTheme(SettingsManager.Instance.Graphics.ColorScheme);
            ThemeManager.UpdateAccentColor(SettingsManager.Instance.Graphics.AccentColor);
            ThemeManager.UpdateTextBrush(SettingsManager.Instance.Graphics.TextBrush);
            Application.Current.Resources["AppCornerRadius"] = new CornerRadius(SettingsManager.Instance.Graphics.CurrentRound);
            SystemAppearanceWatcher.Instance.SetEnabled(SettingsManager.Instance.Graphics.FollowOsWindows);

            var font = FontService.Instance.FindFont(SettingsManager.Instance.Graphics.SelectedFontName) ?? FontService.Instance.DefaultFont;
            FontService.ApplyFontToApplication(font.Family);

            LanguageManager.ApplyLanguage(SettingsManager.Instance.System.Language);

            SetAutoLaunchRadioState(SettingsManager.Instance.System.IsAutoLaunchEnabled);

            ApplyAutoLaunchSetting(SettingsManager.Instance.System.IsAutoLaunchEnabled);

            PlayerService.Instance.RefreshSpectrumControls();
            PlayerService.Instance.RefreshDiscordPresence();

            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                EnableSystemMediaControlsRadioButton.IsChecked = SettingsManager.Instance.System.EnableSystemMediaControls;
                mainWindow.SetMediaControlsEnabled(SettingsManager.Instance.System.EnableSystemMediaControls);
                mainWindow.UpdateIcons();
                mainWindow.RefreshAdaptiveGradients();
                mainWindow.ApplyPanelLayout();
                mainWindow.ApplyTrackColumnVisibility();
                mainWindow.ChangeSizeSpectrum(150);

                if (!SettingsManager.Instance.Graphics.IsVisualizerEnabled)
                    mainWindow.SpectrumViewer?.ClearSpectrum();
            }

            SettingsManager.Instance.SaveSystem();
            SettingsManager.Instance.SaveAudio();
            SettingsManager.Instance.SaveGraphics();
            SettingsManager.Instance.SaveIcons();
            SettingsManager.Instance.SaveHotkeys();
        }
    }
}