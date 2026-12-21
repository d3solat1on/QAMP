using System.IO;
using System.Windows;
using System.Windows.Media;
using H.NotifyIcon.Core;
using QAMP.Models;

namespace QAMP.Services;

public class IconHelper
{
    public static System.Windows.Media.ImageSource? ResolveTrayIconSource()
    {
        string? customPath = Models.SettingsManager.Instance.System.CustomTrayIconPath;

        if (!string.IsNullOrWhiteSpace(customPath) && File.Exists(customPath))
        {
            var customIcon = LoadCustomIcon(customPath);
            if (customIcon is not null)
                return customIcon;
        }

        return LoadDefaultIcon();
    }

    public static void UpdateThemeIcon()
    {
        var icon = ResolveTrayIconSource();
        if (icon is null)
            return;

        if (App.TrayIcon is not null)
            App.TrayIcon.IconSource = icon;

        if (Application.Current?.MainWindow is Window mainWindow)
            mainWindow.Icon = icon;
    }

    private static System.Windows.Media.ImageSource? LoadDefaultIcon()
    {
        bool isLightTheme = string.Equals(
            SettingsManager.Instance.Graphics.ColorScheme,
            "Light",
            StringComparison.OrdinalIgnoreCase);

#if DEBUG
        const string darkThemeUri = "pack://application:,,,/icon/QAMP_icon_debug.ico";
#else
        const string darkThemeUri = "pack://application:,,,/icon/QAMP_icon.ico";
#endif
        string defaultUri = isLightTheme
            ? "pack://application:,,,/icon/QAMP_Icon_for_white_theme.ico"
            : darkThemeUri;

        return new System.Windows.Media.ImageSourceConverter()
            .ConvertFromString(defaultUri) as System.Windows.Media.ImageSource;
    }

    private static System.Windows.Media.Imaging.BitmapImage? LoadCustomIcon(string path)
    {
        try
        {
            var customImage = new System.Windows.Media.Imaging.BitmapImage();
            customImage.BeginInit();
            customImage.UriSource = new Uri(path, UriKind.Absolute);
            customImage.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            customImage.EndInit();
            customImage.Freeze();
            return customImage;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Custom tray icon load error: {ex.Message}");
            return null;
        }
    }

    public static void ApplyCustomTrayIcon(string? icoPath)
    {
        if (!string.IsNullOrWhiteSpace(icoPath) && File.Exists(icoPath))
        {
            var customIcon = LoadCustomIcon(icoPath);
            if (customIcon is not null)
            {
                ApplyIconToApp(customIcon);
                return;
            }
        }

        var defaultIcon = LoadDefaultIcon();
        if (defaultIcon is not null)
            ApplyIconToApp(defaultIcon);
    }

    private static void ApplyIconToApp(ImageSource icon)
    {
        if (App.TrayIcon is not null)
            App.TrayIcon.IconSource = icon;

        if (Application.Current?.MainWindow is Window mainWindow)
            mainWindow.Icon = icon;
    }
    public static void ApplyTrayColumnVisibility()
    {
        var app = Application.Current;
        var menu = App.TrayIcon?.ContextMenu;
        if (app == null || menu == null) return;

        void Update()
        {
            var config = SettingsManager.Instance.System;
            SetMenuItemVisibility(menu, "OpenQAMP", config.ShowOpenQAMP);
            SetMenuItemVisibility(menu, "TogglePlayPause", config.ShowTogglePlayPause);
            SetMenuItemVisibility(menu, "NextTrack", config.ShowNext);
            SetMenuItemVisibility(menu, "PreviousTrack", config.ShowPrev);
            SetMenuItemVisibility(menu, "Shuffle", config.ShowShuffle);
            SetMenuItemVisibility(menu, "ShowTrackInfo", config.ShowShowTrackInfo);
        }

        if (app.Dispatcher.CheckAccess())
            Update();
        else
            app.Dispatcher.Invoke(Update);
    }
    private static void SetMenuItemVisibility(System.Windows.Controls.ContextMenu menu, string itemName, bool? show)
    {
        if (LogicalTreeHelper.FindLogicalNode(menu, itemName) is System.Windows.Controls.MenuItem item)
        {
            item.Visibility = (show ?? true) ? Visibility.Visible : Visibility.Collapsed;
        }
    }
    public static void UpdateStateIcon()
    {
        var config = Models.SettingsManager.Instance.System;
        bool isWindowHidden = Application.Current.MainWindow is not MainWindow mainWindow ||
            !mainWindow.IsVisible ||
            mainWindow.WindowState == WindowState.Minimized;

        App.TrayIcon?.Visibility = config.ShowIconInTrayAfterHideApp || isWindowHidden
            ? Visibility.Visible
            : Visibility.Collapsed;
    }
}
