using System.Diagnostics;
using System.Windows;
using QAMP.Models;
using Microsoft.Win32;

namespace QAMP.Services;

public sealed class SystemAppearanceWatcher : IDisposable
{
    public static SystemAppearanceWatcher Instance { get; } = new();

    private bool _isStarted;
    private volatile bool _isEnabled;
    private bool _isDisposed;

    private SystemAppearanceWatcher()
    {
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        if (_isStarted)
            return;

        _isStarted = true;
        SetEnabled(SettingsManager.Instance.Graphics.FollowOsWindows);
    }

    public void SetEnabled(bool enabled)
    {
        if (_isDisposed || !_isStarted)
            return;

        if (_isEnabled != enabled)
        {
            _isEnabled = enabled;
            if (enabled)
                SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            else
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }

        if (enabled)
            ApplySystemAppearance();
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (!_isEnabled ||
            (e.Category != UserPreferenceCategory.Color && e.Category != UserPreferenceCategory.General))
        {
            return;
        }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            return;

        if (dispatcher.CheckAccess())
        {
            ApplySystemAppearance();
        }
        else
        {
            dispatcher.BeginInvoke(new Action(ApplySystemAppearance));
        }
    }

    private void ApplySystemAppearance()
    {
        if (!_isEnabled)
            return;

        try
        {
            GraphicsSettings config = SettingsManager.Instance.Graphics;
            if (!config.FollowOsWindows)
                return;

            string systemColorScheme = WindowsAccentHelper.GetWindowsColorSchemeOrDefault();
            string systemAccentColor = WindowsAccentHelper.GetWindowsAccentHexOrDefault();
            bool themeChanged = config.ColorScheme != systemColorScheme;
            bool accentChanged = config.AccentColor != systemAccentColor;
            if (!themeChanged && !accentChanged)
                return;

            string previousColorScheme = config.ColorScheme;
            string previousAccentColor = config.AccentColor;
            config.AccentColor = systemAccentColor;

            if (themeChanged)
            {
                if (!ThemeManager.ApplyTheme(systemColorScheme))
                {
                    config.ColorScheme = previousColorScheme;
                    config.AccentColor = previousAccentColor;
                    throw new InvalidOperationException(
                        $"Could not apply the system color scheme '{systemColorScheme}'.");
                }
            }
            else
            {
                ThemeManager.UpdateAccentColor(systemAccentColor);
                SettingsManager.Instance.SaveGraphics();
            }

            if (Application.Current?.MainWindow is MainWindow mainWindow)
            {
                mainWindow.UpdateIcons();
                PlayerService.Instance.RefreshSpectrumControls();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SystemAppearanceWatcher: Failed to apply system appearance: {ex}");
            App.LogException(ex, "SystemAppearanceWatcher");
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        if (_isEnabled)
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

        _isEnabled = false;
        _isStarted = false;
        _isDisposed = true;
    }
}
