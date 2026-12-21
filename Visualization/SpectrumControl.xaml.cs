using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QAMP.Models;
using QAMP.Services;

namespace QAMP.Visualization
{
    public class SpectrumControl : FrameworkElement
    {
#if DEBUG
        private int _renderFrames;
        private double _totalRenderMs;
        private double _maxRenderMs;
        private long _fpsReportTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        private long _lastRenderTimestamp;
        private double _maxFrameGapMs;
#endif
        public const int MinimumConfiguredBarCount = 16;
        public const int MaximumConfiguredBarCount = 256;
        public const int MaximumBarCount = MaximumConfiguredBarCount * 2;
        private double _totalSpacingRatio;
        private double _thickness;
        private double _peakHeight;

        private readonly float[] _spectrumValues = new float[MaximumBarCount];
        private readonly float[] _peakValues = new float[MaximumBarCount];
        private int _barCount;
        private readonly List<(MenuItem Item, SpectrumDisplayType Type)> _displayTypeItems = [];
        private readonly List<(MenuItem Item, int Count)> _barCountItems = [];
        private MenuItem _displayTypeMenuItem = null!;
        private MenuItem _barCountMenuItem = null!;

        private WriteableBitmap? _bitmap;
        private byte[] _pixelBuffer = [];
        private Color[] _rectangleColors = [];
        private double[] _rectangleCoverageX = [];
        private int _bitmapPixelWidth;
        private int _bitmapPixelHeight;
        private double _bitmapScaleX;
        private double _bitmapScaleY;
        private bool _useGradient;
        private Color _gradientStartColor = Colors.White;
        private Color _gradientEndColor = Colors.Black;
        private Color _barColor = Colors.Black;
        private Brush _backgroundBrush = Brushes.Transparent;

        private double _fadeMultiplier = 0.0;
        private long _lastFadeTimestamp;
        private bool _isRenderingSubscribed;
        private bool _isLoaded;

        public bool IsFullScreenSpectrum { get; set; }
        public int BarCount => _barCount;

        public SpectrumControl()
        {
            SnapsToDevicePixels = true;
            _barCount = Math.Clamp(
                SettingsManager.Instance.Graphics.VisualizerBarCount,
                MinimumConfiguredBarCount,
                MaximumConfiguredBarCount);

            ApplyGraphicsSettings();
            RefreshColors();
            InitializeContextMenu();

            IsVisibleChanged += OnIsVisibleChanged;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private void InitializeContextMenu()
        {
            var contextMenu = new ContextMenu
            {
                Style = Application.Current?.TryFindResource("ModernContextMenu") as Style
            };

            _displayTypeMenuItem = new MenuItem();
            _displayTypeMenuItem.SetResourceReference(Control.ForegroundProperty, "ForegroundBrush");
            foreach (SpectrumDisplayType type in Enum.GetValues<SpectrumDisplayType>())
            {
                var item = new MenuItem
                {
                    IsCheckable = true
                };
                item.SetResourceReference(Control.ForegroundProperty, "ForegroundBrush");
                item.Click += (_, _) => SetSpectrumType(type);
                _displayTypeItems.Add((item, type));
                _displayTypeMenuItem.Items.Add(item);
            }

            _barCountMenuItem = new MenuItem();
            _barCountMenuItem.SetResourceReference(Control.ForegroundProperty, "ForegroundBrush");
            for (int count = MinimumConfiguredBarCount; count <= MaximumConfiguredBarCount; count += 16)
            {
                var item = new MenuItem
                {
                    Header = count.ToString(),
                    IsCheckable = true
                };
                item.SetResourceReference(Control.ForegroundProperty, "ForegroundBrush");
                item.Click += (_, _) => SetSpectrumBarCount(count);
                _barCountItems.Add((item, count));
                _barCountMenuItem.Items.Add(item);
            }

            contextMenu.Items.Add(_displayTypeMenuItem);
            contextMenu.Items.Add(_barCountMenuItem);
            contextMenu.Opened += (_, _) => RefreshContextMenuLabelsAndChecks();
            ContextMenu = contextMenu;
        }

        private void RefreshContextMenuLabelsAndChecks()
        {
            _displayTypeMenuItem.Header = GetLocalizedString("LngSpectrumType", "Spectrum type");
            _barCountMenuItem.Header = GetLocalizedString("LngSpectrumColumns", "Number of columns");

            var graphics = SettingsManager.Instance.Graphics;
            foreach (var (item, type) in _displayTypeItems)
            {
                item.Header = type switch
                {
                    SpectrumDisplayType.Bars => GetLocalizedString("LngSpectrumTypeBars", "Bars"),
                    SpectrumDisplayType.Line => GetLocalizedString("LngSpectrumTypeLine", "Line"),
                    SpectrumDisplayType.CenteredBars => GetLocalizedString("LngSpectrumCenteredBars", "Centered Bars"),
                    _ => type.ToString()
                };
                item.IsChecked = graphics.SpectrumType == type;
            }

            foreach (var (item, count) in _barCountItems)
                item.IsChecked = graphics.VisualizerBarCount == count;
        }

        private static string GetLocalizedString(string key, string fallback) =>
            Application.Current?.TryFindResource(key) as string ?? fallback;

        private void SetSpectrumType(SpectrumDisplayType type)
        {
            SettingsManager.Instance.Graphics.SpectrumType = type;
            SettingsManager.Instance.SaveGraphics();
            PlayerService.Instance.RefreshSpectrumControls();
            RefreshContextMenuLabelsAndChecks();
        }

        private void SetSpectrumBarCount(int count)
        {
            SettingsManager.Instance.Graphics.VisualizerBarCount = count;
            SettingsManager.Instance.SaveGraphics();
            PlayerService.Instance.RefreshSpectrumControls();
            RefreshContextMenuLabelsAndChecks();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _isLoaded = true;
            _lastFadeTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            PlayerService.Instance.PlaybackStateChanged += OnPlaybackStateChanged;
            InvalidateVisual();
            EnsureFadeAnimation();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _isLoaded = false;
            PlayerService.Instance.PlaybackStateChanged -= OnPlaybackStateChanged;
            UnsubscribeRendering();
        }

        private void OnPlaybackStateChanged()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(OnPlaybackStateChanged);
                return;
            }

            _lastFadeTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            EnsureFadeAnimation();
        }

        private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!IsVisible)
            {
                UnsubscribeRendering();
                return;
            }

            _lastFadeTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            InvalidateVisual();
            EnsureFadeAnimation();
        }

        private void EnsureFadeAnimation()
        {
            if (!_isLoaded || !IsVisible)
            {
                UnsubscribeRendering();
                return;
            }

            double target = SettingsManager.Instance.Graphics.IsVisualizerEnabled &&
                PlayerService.Instance.IsPlaying ? 1.0 : 0.0;
            if (Math.Abs(target - _fadeMultiplier) > 0.005)
            {
                SubscribeRendering();
                return;
            }

            bool fadeChanged = _fadeMultiplier != target;
            _fadeMultiplier = target;
            if (fadeChanged)
                InvalidateVisual();
            UnsubscribeRendering();
        }

        private void SubscribeRendering()
        {
            if (_isRenderingSubscribed) return;
            CompositionTarget.Rendering += CompositionTarget_Rendering;
            _isRenderingSubscribed = true;
        }

        private void UnsubscribeRendering()
        {
            if (!_isRenderingSubscribed) return;
            CompositionTarget.Rendering -= CompositionTarget_Rendering;
            _isRenderingSubscribed = false;
        }

        public void SetBarCount(int count)
        {
            int clamped = Math.Clamp(count, MinimumConfiguredBarCount, MaximumBarCount);
            if (clamped == _barCount) return;

            _barCount = clamped;
            InvalidateVisual();
        }

        public void UpdateSpectrum(ReadOnlySpan<float> spectrum, ReadOnlySpan<float> peaks, int count)
        {
            if (!Dispatcher.CheckAccess())
            {
                float[] specCopy = new float[Math.Min(count, _barCount)];
                float[] peakCopy = new float[Math.Min(count, _barCount)];
                spectrum[..specCopy.Length].CopyTo(specCopy);
                peaks[..peakCopy.Length].CopyTo(peakCopy);
                Dispatcher.BeginInvoke(() => UpdateSpectrum(specCopy, peakCopy, specCopy.Length));
                return;
            }

            if (!IsVisible || Visibility != Visibility.Visible) return;

            int len = Math.Clamp(count, 0, _barCount);
            if (len <= 0) return;

            spectrum[..len].CopyTo(_spectrumValues);
            peaks[..len].CopyTo(_peakValues);

            if (len < _barCount)
            {
                Array.Clear(_spectrumValues, len, _barCount - len);
                Array.Clear(_peakValues, len, _barCount - len);
            }

            InvalidateVisual();
        }

        private void CompositionTarget_Rendering(object? sender, EventArgs e)
        {
            if (!IsVisible || Visibility != Visibility.Visible)
            {
                UnsubscribeRendering();
                return;
            }

            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            double elapsedSeconds = System.Diagnostics.Stopwatch.GetElapsedTime(_lastFadeTimestamp, now).TotalSeconds;
            if (elapsedSeconds > 0.5) elapsedSeconds = 0.016;
            _lastFadeTimestamp = now;

            var graphics = SettingsManager.Instance.Graphics;
            bool isPlaying = graphics.IsVisualizerEnabled && Services.PlayerService.Instance.IsPlaying;

            double target = isPlaying ? 1.0 : 0.0;
            double responseTime = isPlaying ? 0.06 : 0.12;
            double amount = 1.0 - Math.Exp(-elapsedSeconds / responseTime);

            double previousFade = _fadeMultiplier;
            _fadeMultiplier += (target - _fadeMultiplier) * amount;

            if (Math.Abs(target - _fadeMultiplier) < 0.005)
                _fadeMultiplier = target;

            if (previousFade != _fadeMultiplier)
                InvalidateVisual();

            if (Math.Abs(target - _fadeMultiplier) <= 0.005)
                UnsubscribeRendering();
        }

        protected override void OnRender(DrawingContext dc)
        {
#if DEBUG
            long renderStart = System.Diagnostics.Stopwatch.GetTimestamp();
            if (_lastRenderTimestamp != 0)
            {
                double frameGapMs = System.Diagnostics.Stopwatch.GetElapsedTime(_lastRenderTimestamp, renderStart).TotalMilliseconds;
                if (frameGapMs > _maxFrameGapMs)
                    _maxFrameGapMs = frameGapMs;
            }
            _lastRenderTimestamp = renderStart;
#endif
            try
            {
                base.OnRender(dc);

                double width = ActualWidth;
                double height = ActualHeight;

                if (width <= 0 || height <= 0 || _barCount <= 0) return;

                if (!IsFullScreenSpectrum && _backgroundBrush != Brushes.Transparent)
                {
                    dc.DrawRectangle(_backgroundBrush, null, new Rect(0, 0, width, height));
                }

                if (_fadeMultiplier <= 0)
                    return;

                EnsureBitmap(width, height);
                Array.Clear(_pixelBuffer);

                var displayType = SettingsManager.Instance.Graphics.SpectrumType;

                switch (displayType)
                {
                    case SpectrumDisplayType.CenteredBars:
                        DrawCenteredBars(width, height);
                        break;
                    case SpectrumDisplayType.Line:
                        DrawLineSpectrum(width, height);
                        break;
                    case SpectrumDisplayType.Bars:
                    default:
                        DrawStandardBars(width, height);
                        break;
                }

                _bitmap!.WritePixels(
                    new Int32Rect(0, 0, _bitmapPixelWidth, _bitmapPixelHeight),
                    _pixelBuffer,
                    _bitmapPixelWidth * 4,
                    0);
                dc.DrawImage(_bitmap, new Rect(0, 0, width, height));
            }
            finally
            {
#if DEBUG
                double elapsedMs = System.Diagnostics.Stopwatch.GetElapsedTime(renderStart).TotalMilliseconds;
                _renderFrames++;
                _totalRenderMs += elapsedMs;
                if (elapsedMs > _maxRenderMs)
                    _maxRenderMs = elapsedMs;

                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                double windowSeconds = System.Diagnostics.Stopwatch.GetElapsedTime(_fpsReportTimestamp, now).TotalSeconds;
                if (windowSeconds >= 1.0)
                {
                    double fps = _renderFrames / windowSeconds;
                    double avgMs = _renderFrames > 0 ? _totalRenderMs / _renderFrames : 0.0;

                    System.Diagnostics.Debug.WriteLine(
                        $"[Spectrum FPS] fps={fps:F1}, avgRender={avgMs:F2}ms, maxRender={_maxRenderMs:F2}ms, maxFrameGap={_maxFrameGapMs:F2}ms, bars={_barCount}");

                    _renderFrames = 0;
                    _totalRenderMs = 0.0;
                    _maxRenderMs = 0.0;
                    _maxFrameGapMs = 0.0;
                    _fpsReportTimestamp = now;
                }
#endif
            }
        }

        private void EnsureBitmap(double width, double height)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            int pixelWidth = Math.Max(1, (int)Math.Ceiling(width * dpi.DpiScaleX));
            int pixelHeight = Math.Max(1, (int)Math.Ceiling(height * dpi.DpiScaleY));
            _bitmapScaleX = pixelWidth / width;
            _bitmapScaleY = pixelHeight / height;
            if (_bitmap is not null && pixelWidth == _bitmapPixelWidth && pixelHeight == _bitmapPixelHeight)
                return;

            _bitmapPixelWidth = pixelWidth;
            _bitmapPixelHeight = pixelHeight;
            _pixelBuffer = new byte[checked(pixelWidth * pixelHeight * 4)];
            _rectangleColors = new Color[pixelWidth];
            _rectangleCoverageX = new double[pixelWidth];
            _bitmap = new WriteableBitmap(
                pixelWidth,
                pixelHeight,
                dpi.PixelsPerInchX,
                dpi.PixelsPerInchY,
                PixelFormats.Bgra32,
                null);
        }

        private void DrawStandardBars(double width, double height)
        {
            double slotWidth = width / _barCount;
            double barWidth = Math.Max(1.0, slotWidth * (1.0 - _totalSpacingRatio));
            double spacing = slotWidth * _totalSpacingRatio;
            for (int i = 0; i < _barCount; i++)
            {
                double x = i * slotWidth + spacing * 0.5;

                double val = Math.Clamp(_spectrumValues[i], 0.0f, 1.0f) * _fadeMultiplier;
                double barHeight = val * height;
                double y = height - barHeight;
                DrawBitmapRectangle(x, y, barWidth, barHeight, gradientAcrossShape: true);

                double peakVal = Math.Clamp(_peakValues[i], 0.0f, 1.0f) * _fadeMultiplier;
                double peakY = Math.Max(0.0, height - (peakVal * height) - _peakHeight);
                DrawBitmapRectangle(x, peakY, barWidth, _peakHeight, gradientAcrossShape: true);
            }
        }

        private void DrawCenteredBars(double width, double height)
        {
            double centerY = height * 0.5;
            double slotWidth = width / _barCount;
            double barWidth = Math.Max(1.0, slotWidth * (1.0 - _totalSpacingRatio));
            double spacing = slotWidth * _totalSpacingRatio;
            for (int i = 0; i < _barCount; i++)
            {
                double x = i * slotWidth + spacing * 0.5;

                double val = Math.Clamp(_spectrumValues[i], 0.0f, 1.0f) * _fadeMultiplier;
                double halfBarHeight = (val * height) * 0.5;
                DrawBitmapRectangle(x, centerY - halfBarHeight, barWidth, halfBarHeight * 2.0, gradientAcrossShape: true);

                double peakVal = Math.Clamp(_peakValues[i], 0.0f, 1.0f) * _fadeMultiplier;
                double peakDist = (peakVal * height) * 0.5;

                DrawBitmapRectangle(x, centerY - peakDist - _peakHeight, barWidth, _peakHeight, gradientAcrossShape: true);
                DrawBitmapRectangle(x, centerY + peakDist, barWidth, _peakHeight, gradientAcrossShape: true);
            }
        }

        private void DrawLineSpectrum(double width, double height)
        {
            if (_barCount < 2) return;

            double slotWidth = width / (_barCount - 1);
            double previousX = 0;
            double previousY = 0;

            for (int i = 0; i < _barCount; i++)
            {
                double x = i * slotWidth;
                double val = Math.Clamp(_spectrumValues[i], 0.0f, 1.0f) * _fadeMultiplier;
                double y = height - (val * height);

                if (i > 0)
                    DrawBitmapLine(previousX, previousY, x, y);

                previousX = x;
                previousY = y;
            }
        }

        private void DrawBitmapRectangle(double x, double y, double width, double height, bool gradientAcrossShape)
        {
            if (width <= 0 || height <= 0 || !double.IsFinite(x) || !double.IsFinite(y))
                return;

            double left = x * _bitmapScaleX;
            double top = y * _bitmapScaleY;
            double right = (x + width) * _bitmapScaleX;
            double bottom = (y + height) * _bitmapScaleY;
            int startX = Math.Max(0, (int)Math.Floor(left));
            int endX = Math.Min(_bitmapPixelWidth, (int)Math.Ceiling(right));
            int startY = Math.Max(0, (int)Math.Floor(top));
            int endY = Math.Min(_bitmapPixelHeight, (int)Math.Ceiling(bottom));
            int rectangleWidth = endX - startX;
            if (rectangleWidth <= 0 || endY <= startY)
                return;

            for (int columnIndex = 0; columnIndex < rectangleWidth; columnIndex++)
            {
                int pixelX = startX + columnIndex;
                double coverageX = Math.Min(right, pixelX + 1.0) - Math.Max(left, pixelX);
                double gradientPosition = gradientAcrossShape
                    ? (pixelX + 0.5 - left) / (right - left)
                    : (pixelX + 0.5) / _bitmapPixelWidth;
                _rectangleCoverageX[columnIndex] = coverageX;
                _rectangleColors[columnIndex] = GetBarColor(gradientPosition);
            }

            for (int pixelY = startY; pixelY < endY; pixelY++)
            {
                double coverageY = Math.Min(bottom, pixelY + 1.0) - Math.Max(top, pixelY);
                for (int columnIndex = 0; columnIndex < rectangleWidth; columnIndex++)
                {
                    BlendPixel(
                        startX + columnIndex,
                        pixelY,
                        _rectangleColors[columnIndex],
                        _rectangleCoverageX[columnIndex] * coverageY);
                }
            }
        }

        private void DrawBitmapLine(double x1, double y1, double x2, double y2)
        {
            double startX = x1 * _bitmapScaleX;
            double startY = y1 * _bitmapScaleY;
            double endX = x2 * _bitmapScaleX;
            double endY = y2 * _bitmapScaleY;
            double deltaX = endX - startX;
            double deltaY = endY - startY;
            double lengthSquared = deltaX * deltaX + deltaY * deltaY;
            double radius = Math.Max(0.5, _thickness * (_bitmapScaleX + _bitmapScaleY) * 0.25);
            int left = Math.Max(0, (int)Math.Floor(Math.Min(startX, endX) - radius - 1));
            int right = Math.Min(_bitmapPixelWidth, (int)Math.Ceiling(Math.Max(startX, endX) + radius + 1));
            int top = Math.Max(0, (int)Math.Floor(Math.Min(startY, endY) - radius - 1));
            int bottom = Math.Min(_bitmapPixelHeight, (int)Math.Ceiling(Math.Max(startY, endY) + radius + 1));

            for (int pixelY = top; pixelY < bottom; pixelY++)
            {
                double centerY = pixelY + 0.5;
                for (int pixelX = left; pixelX < right; pixelX++)
                {
                    double centerX = pixelX + 0.5;
                    double position = lengthSquared == 0
                        ? 0
                        : ((centerX - startX) * deltaX + (centerY - startY) * deltaY) / lengthSquared;
                    if (position < 0 || position > 1)
                        continue;

                    double nearestX = startX + position * deltaX;
                    double nearestY = startY + position * deltaY;
                    double distance = Math.Sqrt(
                        (centerX - nearestX) * (centerX - nearestX) +
                        (centerY - nearestY) * (centerY - nearestY));
                    double coverage = Math.Clamp(radius + 0.5 - distance, 0, 1);
                    if (coverage <= 0)
                        continue;

                    BlendPixel(pixelX, pixelY, GetBarColor(centerX / _bitmapPixelWidth), coverage);
                }
            }
        }

        private Color GetBarColor(double position)
        {
            if (!_useGradient)
                return _barColor;

            position = Math.Clamp(position, 0, 1);
            return Color.FromArgb(
                (byte)Math.Round(_gradientStartColor.A + (_gradientEndColor.A - _gradientStartColor.A) * position),
                (byte)Math.Round(_gradientStartColor.R + (_gradientEndColor.R - _gradientStartColor.R) * position),
                (byte)Math.Round(_gradientStartColor.G + (_gradientEndColor.G - _gradientStartColor.G) * position),
                (byte)Math.Round(_gradientStartColor.B + (_gradientEndColor.B - _gradientStartColor.B) * position));
        }

        private void BlendPixel(int x, int y, Color color, double coverage)
        {
            int offset = (y * _bitmapPixelWidth + x) * 4;
            if (coverage >= 1 && color.A == 255)
            {
                _pixelBuffer[offset] = color.B;
                _pixelBuffer[offset + 1] = color.G;
                _pixelBuffer[offset + 2] = color.R;
                _pixelBuffer[offset + 3] = 255;
                return;
            }

            double sourceAlpha = color.A / 255.0 * Math.Clamp(coverage, 0, 1);
            if (sourceAlpha <= 0)
                return;

            double destinationAlpha = _pixelBuffer[offset + 3] / 255.0;
            double outputAlpha = sourceAlpha + destinationAlpha * (1 - sourceAlpha);
            double destinationWeight = destinationAlpha * (1 - sourceAlpha);

            _pixelBuffer[offset] = ToByte((color.B * sourceAlpha + _pixelBuffer[offset] * destinationWeight) / outputAlpha);
            _pixelBuffer[offset + 1] = ToByte((color.G * sourceAlpha + _pixelBuffer[offset + 1] * destinationWeight) / outputAlpha);
            _pixelBuffer[offset + 2] = ToByte((color.R * sourceAlpha + _pixelBuffer[offset + 2] * destinationWeight) / outputAlpha);
            _pixelBuffer[offset + 3] = ToByte(outputAlpha * 255);
        }

        private static byte ToByte(double value) => (byte)Math.Clamp((int)Math.Round(value), 0, 255);

        public void RefreshColors()
        {
            var graphics = SettingsManager.Instance.Graphics;

            _useGradient = graphics.UseSpectrumGradient;
            if (_useGradient)
            {
                _gradientStartColor = ParseHexColor(graphics.SpectrumGradientStartColor, Colors.White);
                _gradientEndColor = ParseHexColor(graphics.SpectrumGradientEndColor, Colors.Black);
            }
            else if (Application.Current?.Resources["AccentBrush"] is Brush accentBrush)
            {
                _barColor = accentBrush is SolidColorBrush solidBrush
                    ? solidBrush.Color
                    : Colors.DeepSkyBlue;
            }
            else
            {
                _barColor = Colors.DeepSkyBlue;
            }

            if (IsFullScreenSpectrum || !string.IsNullOrEmpty(graphics.CustomBackgroundPath))
            {
                _backgroundBrush = Brushes.Transparent;
            }
            else if (Application.Current?.Resources["TertiaryBackgroundBrush"] is Brush bgBrush)
            {
                _backgroundBrush = bgBrush;
            }
            else
            {
                _backgroundBrush = Brushes.Black;
            }

            InvalidateVisual();
            EnsureFadeAnimation();
        }

        public void ClearSpectrum()
        {
            Array.Clear(_spectrumValues, 0, _spectrumValues.Length);
            Array.Clear(_peakValues, 0, _peakValues.Length);
            InvalidateVisual();
        }
        public void ApplyGraphicsSettings()
        {
            var g = SettingsManager.Instance.Graphics;

            _totalSpacingRatio = Math.Clamp(g.TotalSpacingRatio, 0, 1);
            _thickness = Math.Max(0, g.Thickness);
            _peakHeight = Math.Max(0, g.PeakHeight);

            InvalidateVisual();
        }
        public void RefreshDisplayType()
        {
            InvalidateVisual();
            EnsureFadeAnimation();
        }

        private static Color ParseHexColor(string? value, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            try
            {
                var normalized = value.Trim();
                if (!normalized.StartsWith('#')) normalized = $"#{normalized}";
                return (Color)ColorConverter.ConvertFromString(normalized);
            }
            catch
            {
                return fallback;
            }
        }
    }

    public enum SpectrumDisplayType
    {
        Bars,
        Line,
        CenteredBars
    }

    public enum SpectrumGradientType
    {
        Horizontal
    }
}