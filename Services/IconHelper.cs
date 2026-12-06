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

        if (!string.IsNullOrWhiteSpace(customPath) && System.IO.File.Exists(customPath))
        {
            try
            {
                var customImage = new System.Windows.Media.Imaging.BitmapImage();
                customImage.BeginInit();
                customImage.UriSource = new Uri(customPath, UriKind.Absolute);
                customImage.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                customImage.EndInit();
                customImage.Freeze();
                return customImage;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Custom tray icon load error: {ex.Message}");
            }
        }

#if DEBUG
        const string defaultUri = "pack://application:,,,/icon/QAMP_icon_debug.ico";
#else
        const string defaultUri = "pack://application:,,,/icon/QAMP_icon.ico";
#endif

        return new System.Windows.Media.ImageSourceConverter()
            .ConvertFromString(defaultUri) as System.Windows.Media.ImageSource;
    }
    public static void ApplyCustomTrayIcon(string? icoPath)
    {
        if (App.TrayIcon is null) return;

        if (!string.IsNullOrWhiteSpace(icoPath) && File.Exists(icoPath))
        {
            App.TrayIcon.IconSource = new ImageSourceConverter()
                    .ConvertFromString(icoPath) as ImageSource;
            Application.Current.MainWindow.Icon = new ImageSourceConverter()
                    .ConvertFromString(icoPath) as ImageSource;
        }
        else
        {
            App.TrayIcon.IconSource = new ImageSourceConverter()
                    .ConvertFromString("pack://application:,,,/icon/QAMP_icon.ico") as ImageSource;
            Application.Current.MainWindow.Icon = new ImageSourceConverter()
                    .ConvertFromString("pack://application:,,,/icon/QAMP_icon.ico") as ImageSource;
        }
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
