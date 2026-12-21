using System.Diagnostics;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using QAMP.Dialogs;
using QAMP.Models;
using QAMP.Services;
using QAMP.ViewModels;

namespace QAMP.Windows
{
    public partial class Settings
    {
        private void CheckDiscordRpc(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            var config = SettingsManager.Instance.System;
            config.EnableDiscordRpc = EnabledDiscordRpc.IsChecked ?? false;
            SettingsManager.Instance.SaveSystem();
            PlayerService.Instance.RefreshDiscordPresence();
        }

        private void SystemMediaControls_Changed(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;

            bool isEnabled = EnableSystemMediaControlsRadioButton.IsChecked == true;
            SettingsManager.Instance.System.EnableSystemMediaControls = isEnabled;
            SettingsManager.Instance.SaveSystem();

            if (Owner is MainWindow mainWindow)
                mainWindow.SetMediaControlsEnabled(isEnabled);
        }

        private void CheckUseConsole(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            var config = SettingsManager.Instance.System;
            config.UseConsole = EnabledConsole.IsChecked ?? false;
            SettingsManager.Instance.SaveSystem();
        }

        private void CheckUseCustomBGUpDown(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            if (sender is not RadioButton radio || radio.IsChecked != true) return;

            var config = SettingsManager.Instance.Graphics;
            config.UseCustomBackgroundUpDown = radio == UseCustomBGUpDownradio;
        }

        private void CheckUseCustomBG(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            if (sender is not RadioButton radio || radio.IsChecked != true) return;

            var config = SettingsManager.Instance.Graphics;
            config.UseCustomBackground = radio == UseCustomBGradio;
        }

        private void CheckUseCoverCache(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            if (sender is not RadioButton radio || radio.IsChecked != true) return;

            SettingsManager.Instance.System.EnableCoverCache = radio == UseCoverCache;
        }

        private void CloseAction_Checked(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            if (sender is not RadioButton radio) return;

            SettingsManager.Instance.System.CloseToTray = radio.Name == "CloseToTrayRadio";
        }

        private void CheckAutoLaunch(object? sender, RoutedEventArgs? e)
        {
            if (isInitializing) return;

            ApplyAutoLaunchSetting(AutoLaunchEnabled.IsChecked == true);
        }
        private void CheckVisibilityIcon(object sender, RoutedEventArgs e)
        {
            if (isInitializing) return;
            var config = SettingsManager.Instance.System;
            config.ShowIconInTrayAfterHideApp = ShowAlways.IsChecked ?? false;
            IconHelper.UpdateStateIcon();
            SettingsManager.Instance.SaveSystem();
        }
        private async void ReplaceIconTray_Click(object sender, RoutedEventArgs e)
        {
            if (!Directory.Exists(AppDataManager.IconsFolderPath))
            {
                Directory.CreateDirectory(AppDataManager.IconsFolderPath);
            }

            var openFileDialog = new OpenFileDialog
            {
                Filter = "Icon files (*.ico)|*.ico|All files (*.*)|*.*",
                CheckFileExists = true
            };

            if (openFileDialog.ShowDialog() != true)
                return;

            string selectedFilePath = openFileDialog.FileName;
            string fileName = Path.GetFileName(selectedFilePath);
            string destFilePath = Path.Combine(AppDataManager.IconsFolderPath, fileName);
            try
            {
                File.Copy(selectedFilePath, destFilePath, overwrite: true);

                SettingsManager.Instance.System.CustomTrayIconPath = destFilePath;
                SettingsManager.Instance.SaveIcons();
                string message = (string)Application.Current.FindResource("LngSuccessfully");
                await SettingsInfoToast.ShowAsync(message);
                IconHelper.ApplyCustomTrayIcon(SettingsManager.Instance.System.CustomTrayIconPath);
            }
            catch (Exception ex)
            {
                string errorMessage = (string)Application.Current.FindResource("LngError");
                NotificationWindow.Show($"{errorMessage} {ex.Message}", this);
                System.Diagnostics.Debug.WriteLine($"Error in ReplaceIconTray_Click: {ex.Message}");
                App.LogException(ex, "Error in ReplaceIconTray_Click:");
            }
        }
        private void AppTrayColumnVisibility_Changed(object sender, RoutedEventArgs e)
        {
            var config = SettingsManager.Instance.System;
            bool isVisible = sender is CheckBox checkBox && checkBox.IsChecked == true;
            if (sender == ShowOpenQAMP)
                config.ShowOpenQAMP = isVisible;
            else if (sender == ShowTogglePlayPause)
                config.ShowTogglePlayPause = isVisible;
            else if (sender == ShowNext)
                config.ShowNext = isVisible;
            else if (sender == ShowPrev)
                config.ShowPrev = isVisible;
            else if (sender == ShowShuffle)
                config.ShowShuffle = isVisible;
            else if (sender == ShowShowTrackInfo)
                config.ShowShowTrackInfo = isVisible;
            IconHelper.ApplyTrayColumnVisibility();
            SettingsManager.Instance.SaveSystem();
        }

        private async void CheckDB_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                List<BrokenTrackInfo> brokenTracks = await Task.Run(DatabaseService.FindBrokenTracks);
                if (brokenTracks.Count == 0)
                {
                    string noTracksMessage = Application.Current.TryFindResource("LngBrokenTracksNone") as string
                                             ?? "No missing tracks were found.";
                    await SettingsInfoToast.ShowAsync(noTracksMessage);
                    return;
                }

                string summaryFormat = Application.Current.TryFindResource("LngBrokenTracksConfirmFormat") as string
                                       ?? "Found {0} tracks whose files are unavailable. Delete them from the library and playlists?";
                string report = BuildBrokenTracksReport(brokenTracks);
                var dialog = new BrokenTracksDialog(
                    string.Format(summaryFormat, brokenTracks.Count),
                    report)
                {
                    Owner = this
                };

                if (dialog.ShowDialog() != true)
                    return;

                int[] brokenTrackIds = brokenTracks.Select(static track => track.Id).ToArray();
                List<int> deletedTrackIds = await Task.Run(() => DatabaseService.DeleteBrokenTracks(brokenTrackIds));
                if (deletedTrackIds.Count == 0)
                {
                    string noTracksMessage = Application.Current.TryFindResource("LngBrokenTracksNone") as string
                                             ?? "No missing tracks were found.";
                    await SettingsInfoToast.ShowAsync(noTracksMessage);
                    return;
                }

                RemoveBrokenTracksFromMemory(deletedTrackIds);

                string deletedFormat = Application.Current.TryFindResource("LngBrokenTracksDeletedFormat") as string
                                       ?? "Removed {0} unavailable tracks.";
                await SettingsInfoToast.ShowAsync(string.Format(deletedFormat, deletedTrackIds.Count));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to check the database for broken tracks: {ex}");
                App.LogException(ex, "Check database for broken tracks");
                string errorMessage = Application.Current.TryFindResource("LngUnsuccessful") as string
                                      ?? "Operation failed.";
                NotificationWindow.Show($"{errorMessage} {ex.Message}", this);
            }
        }

        private static string BuildBrokenTracksReport(IEnumerable<BrokenTrackInfo> brokenTracks)
        {
            string pathLabel = Application.Current.TryFindResource("LngBrokenTracksPathLabel") as string ?? "Path";
            string playlistsLabel = Application.Current.TryFindResource("LngBrokenTracksPlaylistsLabel") as string
                                    ?? "Playlists";
            string notInPlaylist = Application.Current.TryFindResource("LngBrokenTracksNotInPlaylist") as string
                                   ?? "Not in a playlist";
            var report = new System.Text.StringBuilder();

            foreach (BrokenTrackInfo track in brokenTracks)
            {
                string title = string.IsNullOrWhiteSpace(track.Name)
                    ? System.IO.Path.GetFileNameWithoutExtension(track.Path)
                    : track.Name;
                string trackLabel = string.IsNullOrWhiteSpace(track.Executor)
                    ? title
                    : $"{title} — {track.Executor}";
                string playlists = track.PlaylistNames.Count == 0
                    ? notInPlaylist
                    : string.Join(", ", track.PlaylistNames);

                report.AppendLine(trackLabel);
                report.AppendLine($"  {pathLabel}: {track.Path}");
                report.AppendLine($"  {playlistsLabel}: {playlists}");
                report.AppendLine();
            }

            return report.ToString();
        }

        private static void RemoveBrokenTracksFromMemory(IEnumerable<int> trackIds)
        {
            HashSet<int> removedIds = trackIds.ToHashSet();
            MusicLibrary library = MusicLibrary.Instance;
            var playlists = library.Playlists.ToList();

            if (library.CurrentPlaylist != null && !playlists.Contains(library.CurrentPlaylist))
                playlists.Add(library.CurrentPlaylist);
            if (library.PlayingPlaylist != null && !playlists.Contains(library.PlayingPlaylist))
                playlists.Add(library.PlayingPlaylist);

            foreach (Playlist playlist in playlists)
            {
                Track[] remainingTracks = playlist.Tracks
                    .Where(track => !removedIds.Contains(track.Id))
                    .ToArray();
                if (remainingTracks.Length != playlist.Tracks.Count)
                    playlist.ReplaceTracks(remainingTracks);
            }

            PlayerService player = PlayerService.Instance;
            player._actualPlayingQueue.RemoveAll(track => removedIds.Contains(track.Id));
            player.ShuffledQueue.RemoveAll(track => removedIds.Contains(track.Id));

            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                mainWindow.SyncPlaybackQueueWithCurrentState();
            }
            else
            {
                foreach (Track track in library.PlaybackQueue.Where(track => removedIds.Contains(track.Id)).ToList())
                    library.PlaybackQueue.Remove(track);
            }
        }

        private void ApplyAutoLaunchSetting(bool isEnabled)
        {
            if (!OperatingSystem.IsWindows())
                return;

            var config = SettingsManager.Instance.System;
            config.IsAutoLaunchEnabled = isEnabled;
            SettingsManager.Instance.SaveSystem();

            string keyName = @"Software\Microsoft\Windows\CurrentVersion\Run";
            string appName = "QAMP";
            string appPath = AppContext.BaseDirectory;

            if (isEnabled)
            {
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey(keyName, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(keyName, writable: true)
                        ?? throw new InvalidOperationException("Could not access the current user's startup registry key.");
                    key.SetValue(appName, $"\"{appPath}QAMP.exe\"");
                }
                catch (Exception ex) when (IsRegistryAccessError(ex))
                {
                    Debug.WriteLine($"Failed to enable auto-launch: {ex}");
                    string message = (string)Application.Current.FindResource("LngFailedAutorun");
                    NotificationWindow.Show(message, this);
                    SetAutoLaunchRadioState(false);
                    config.IsAutoLaunchEnabled = false;
                    SettingsManager.Instance.SaveSystem();
                }
            }
            else
            {
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey(keyName, true);
                    key?.DeleteValue(appName, false);
                }
                catch (Exception ex) when (IsRegistryAccessError(ex))
                {
                    Debug.WriteLine($"Failed to disable auto-launch: {ex}");
                    string message = (string)Application.Current.FindResource("LngFailedDisableAutorun");
                    NotificationWindow.Show(message, this);
                    SetAutoLaunchRadioState(true);
                    config.IsAutoLaunchEnabled = true;
                    SettingsManager.Instance.SaveSystem();
                }
            }
        }

        private static bool IsRegistryAccessError(Exception exception) =>
            exception is UnauthorizedAccessException
                or SecurityException
                or IOException
                or InvalidOperationException;

        private void SetAutoLaunchRadioState(bool isEnabled)
        {
            bool wasInitializing = isInitializing;
            isInitializing = true;
            AutoLaunchEnabled.IsChecked = isEnabled;
            AutoLaunchDisabled.IsChecked = !isEnabled;
            isInitializing = wasInitializing;
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                CancelButton_Click(sender, e);
                e.Handled = true;
            }
        }
    }
}