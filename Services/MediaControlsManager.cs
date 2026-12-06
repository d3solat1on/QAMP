using Windows.Media;
using Windows.Storage.Streams;
using System.IO;
using System.Windows.Media.Imaging;

namespace QAMP.Services
{
    public sealed partial class MediaControlsManager : IDisposable
    {
        private readonly global::Windows.Media.Playback.MediaPlayer? _dummyPlayer;
        private readonly SystemMediaTransportControls? _smtc;
        private IRandomAccessStream? _thumbnailStream;
        private int _trackInfoUpdateId;
        private int _isDisposed;

        public event Action? OnPlayRequested;
        public event Action? OnPauseRequested;
        public event Action? OnNextRequested;
        public event Action? OnPreviousRequested;

        public MediaControlsManager()
        {
            try
            {
                _dummyPlayer = new global::Windows.Media.Playback.MediaPlayer();
                _dummyPlayer.CommandManager.IsEnabled = true;

                _smtc = _dummyPlayer.SystemMediaTransportControls;

                if (_smtc != null)
                {
                    _smtc.IsPlayEnabled = true;
                    _smtc.IsPauseEnabled = true;
                    _smtc.IsNextEnabled = true;
                    _smtc.IsPreviousEnabled = true;
                    _smtc.ButtonPressed += Smtc_ButtonPressed;
                }
            }
            catch (Exception ex)
            {
                App.LogException(ex, "SMTC Error");
            }
        }

        private void Smtc_ButtonPressed(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs args)
        {
            if (Volatile.Read(ref _isDisposed) != 0)
                return;

            switch (args.Button)
            {
                case SystemMediaTransportControlsButton.Play:
                    OnPlayRequested?.Invoke();
                    break;
                case SystemMediaTransportControlsButton.Pause:
                    OnPauseRequested?.Invoke();
                    break;
                case SystemMediaTransportControlsButton.Next:
                    OnNextRequested?.Invoke();
                    break;
                case SystemMediaTransportControlsButton.Previous:
                    OnPreviousRequested?.Invoke();
                    break;
            }
        }

        public void UpdatePlaybackStatus(bool isPlaying)
        {
            if (_smtc == null || Volatile.Read(ref _isDisposed) != 0) return;
            try
            {
                _smtc.PlaybackStatus = isPlaying ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused;
            }
            catch (Exception ex)
            {
                App.LogException(ex, "SMTC UpdatePlaybackStatusError");
            }
        }

        public async void UpdateTrackInfo(string? name, string? executor, string? album, byte[]? coverImage)
        {
            if (_smtc == null || Volatile.Read(ref _isDisposed) != 0) return;

            int updateId = Interlocked.Increment(ref _trackInfoUpdateId);
            InMemoryRandomAccessStream? thumbnailStream = null;

            try
            {
                var updater = _smtc.DisplayUpdater;

                if (coverImage != null && coverImage.Length > 0)
                {
                    try
                    {
                        thumbnailStream = new InMemoryRandomAccessStream();
                        using (var writer = new DataWriter(thumbnailStream))
                        {
                            writer.WriteBytes(coverImage);
                            await writer.StoreAsync();
                            writer.DetachStream();
                        }

                        thumbnailStream.Seek(0);
                    }
                    catch (Exception imgEx)
                    {
                        thumbnailStream?.Dispose();
                        thumbnailStream = null;
                        App.LogException(imgEx, "SMTC SetThumbnailError");
                    }
                }

                if (updateId != Volatile.Read(ref _trackInfoUpdateId) ||
                    Volatile.Read(ref _isDisposed) != 0)
                {
                    thumbnailStream?.Dispose();
                    return;
                }

                updater.Type = MediaPlaybackType.Music;
                updater.MusicProperties.Title = name ?? "Unknown Track";
                updater.MusicProperties.Artist = executor ?? "Unknown Artist";
                updater.MusicProperties.AlbumTitle = album ?? "Unknown Album";
#if DEBUG
                updater.AppMediaId = "QAMP_Debug";
#else
                updater.AppMediaId = "QAMP";
#endif
                updater.Thumbnail = thumbnailStream == null
                    ? null
                    : RandomAccessStreamReference.CreateFromStream(thumbnailStream);

                var previousThumbnailStream = _thumbnailStream;
                _thumbnailStream = thumbnailStream;
                updater.Update();
                previousThumbnailStream?.Dispose();
            }
            catch (Exception ex)
            {
                thumbnailStream?.Dispose();
                App.LogException(ex, "UpdateTrackInfoError");
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
                return;

            Interlocked.Increment(ref _trackInfoUpdateId);

            if (_smtc != null)
            {
                try
                {
                    _smtc.ButtonPressed -= Smtc_ButtonPressed;
                    _smtc.PlaybackStatus = MediaPlaybackStatus.Stopped;
                    _smtc.IsPlayEnabled = false;
                    _smtc.IsPauseEnabled = false;
                    _smtc.IsNextEnabled = false;
                    _smtc.IsPreviousEnabled = false;
                    var updater = _smtc.DisplayUpdater;
                    updater.Type = MediaPlaybackType.Unknown;
                    updater.MusicProperties.Title = string.Empty;
                    updater.MusicProperties.Artist = string.Empty;
                    updater.MusicProperties.AlbumTitle = string.Empty;
                    updater.Thumbnail = null;
                    updater.Update();
                }
                catch (Exception ex)
                {
                    App.LogException(ex, "SMTC DisposeError");
                }
            }

            try
            {
                _thumbnailStream?.Dispose();
            }
            catch (Exception ex)
            {
                App.LogException(ex, "SMTC Thumbnail DisposeError");
            }
            finally
            {
                _thumbnailStream = null;
            }

            OnPlayRequested = null;
            OnPauseRequested = null;
            OnNextRequested = null;
            OnPreviousRequested = null;

            try
            {
                _dummyPlayer?.Dispose();
            }
            catch (Exception ex)
            {
                App.LogException(ex, "SMTC MediaPlayer DisposeError");
            }
            GC.SuppressFinalize(this);
        }

        private static byte[] PrepareThumbnailBytes(byte[] rawBytes, int maxSize = 200, int jpegQuality = 75)
        {
            if (rawBytes.Length == 0)
                return rawBytes;

            try
            {
                using var inputStream = new MemoryStream(rawBytes);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = inputStream;

                if (maxSize > 0)
                {
                    bitmap.DecodePixelWidth = maxSize;
                }

                bitmap.EndInit();
                bitmap.Freeze();

                var encoder = new JpegBitmapEncoder
                {
                    QualityLevel = Math.Clamp(jpegQuality, 1, 100)
                };
                encoder.Frames.Add(BitmapFrame.Create(bitmap));

                using var outputStream = new MemoryStream();
                encoder.Save(outputStream);
                byte[] compressed = outputStream.ToArray();

                if (compressed.Length > 0 && compressed.Length < rawBytes.Length)
                {
                    return compressed;
                }
                else
                {
                    return rawBytes;
                }
            }
            catch
            {
                return rawBytes;
            }
        }
    }
}