using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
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

        private float[] _spectrumValues = new float[MaximumBarCount];
        private float[] _peakValues = new float[MaximumBarCount];
        private int _barCount;
        private readonly StreamGeometry _lineGeometry = new();
        private readonly List<(MenuItem Item, SpectrumDisplayType Type)> _displayTypeItems = [];
        private readonly List<(MenuItem Item, int Count)> _barCountItems = [];
        private MenuItem _displayTypeMenuItem = null!;
        private MenuItem _barCountMenuItem = null!;

        private Brush _barBrush = Brushes.Black;
        private Brush _peakBrush = Brushes.White;
        private Brush _backgroundBrush = Brushes.Transparent;
        private Pen _linePen;

        private double _fadeMultiplier = 0.0;
        private long _lastFadeTimestamp;
        private bool _needsRedraw = true;
        private bool _isRenderingSubscribed;

        public bool IsFullScreenSpectrum { get; set; }
        public int BarCount => _barCount;

        public SpectrumControl()
        {
            SnapsToDevicePixels = true;
            _barCount = Math.Clamp(
                SettingsManager.Instance.Graphics.VisualizerBarCount,
                MinimumConfiguredBarCount,
                MaximumConfiguredBarCount);

            _linePen = new Pen(_barBrush, 2.0);
            _linePen.Freeze();

            RefreshColors();
            InitializeContextMenu();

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
            _lastFadeTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            SubscribeRendering();
            _needsRedraw = true;
            InvalidateVisual();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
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
            _needsRedraw = true;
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

            _needsRedraw = true;
        }

        private void CompositionTarget_Rendering(object? sender, EventArgs e)
        {
            if (!IsVisible || Visibility != Visibility.Visible)
                return;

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

            bool isFading = Math.Abs(previousFade - _fadeMultiplier) > 0.0001;
            if (isFading || _needsRedraw)
            {
                _needsRedraw = false;
                InvalidateVisual();
            }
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

                var displayType = SettingsManager.Instance.Graphics.SpectrumType;

                switch (displayType)
                {
                    case SpectrumDisplayType.CenteredBars:
                        DrawCenteredBars(dc, width, height);
                        break;
                    case SpectrumDisplayType.Line:
                        DrawLineSpectrum(dc, width, height);
                        break;
                    case SpectrumDisplayType.Bars:
                    default:
                        DrawStandardBars(dc, width, height);
                        break;
                }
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

        private void DrawStandardBars(DrawingContext dc, double width, double height)
        {
            const double totalSpacingRatio = 0.25;
            double slotWidth = width / _barCount;
            double barWidth = Math.Max(1.0, slotWidth * (1.0 - totalSpacingRatio));
            double spacing = slotWidth * totalSpacingRatio;
            const double peakHeight = 2.0;
            for (int i = 0; i < _barCount; i++)
            {
                double x = i * slotWidth + spacing * 0.5;

                double val = Math.Clamp(_spectrumValues[i], 0.0f, 1.0f) * _fadeMultiplier;
                double barHeight = val * height;
                double y = height - barHeight;
                dc.DrawRectangle(_barBrush, null, new Rect(x, y, barWidth, barHeight));

                double peakVal = Math.Clamp(_peakValues[i], 0.0f, 1.0f) * _fadeMultiplier;
                double peakY = Math.Max(0.0, height - (peakVal * height) - peakHeight);
                dc.DrawRectangle(_peakBrush, null, new Rect(x, peakY, barWidth, peakHeight));
            }
        }

        private void DrawCenteredBars(DrawingContext dc, double width, double height)
        {
            double centerY = height * 0.5;
            const double totalSpacingRatio = 0.25;
            double slotWidth = width / _barCount;
            double barWidth = Math.Max(1.0, slotWidth * (1.0 - totalSpacingRatio));
            double spacing = slotWidth * totalSpacingRatio;
            const double peakHeight = 2.0;
            for (int i = 0; i < _barCount; i++)
            {
                double x = i * slotWidth + spacing * 0.5;

                double val = Math.Clamp(_spectrumValues[i], 0.0f, 1.0f) * _fadeMultiplier;
                double halfBarHeight = (val * height) * 0.5;
                dc.DrawRectangle(_barBrush, null, new Rect(x, centerY - halfBarHeight, barWidth, halfBarHeight * 2.0));

                double peakVal = Math.Clamp(_peakValues[i], 0.0f, 1.0f) * _fadeMultiplier;
                double peakDist = (peakVal * height) * 0.5;

                dc.DrawRectangle(_peakBrush, null, new Rect(x, centerY - peakDist - peakHeight, barWidth, peakHeight));
                dc.DrawRectangle(_peakBrush, null, new Rect(x, centerY + peakDist, barWidth, peakHeight));
            }
        }

        private void DrawLineSpectrum(DrawingContext dc, double width, double height)
        {
            if (_barCount < 2) return;

            using (var context = _lineGeometry.Open())
            {
                double slotWidth = width / (_barCount - 1);

                for (int i = 0; i < _barCount; i++)
                {
                    double x = i * slotWidth;
                    double val = Math.Clamp(_spectrumValues[i], 0.0f, 1.0f) * _fadeMultiplier;
                    double y = height - (val * height);

                    if (i == 0)
                        context.BeginFigure(new Point(x, y), isFilled: false, isClosed: false);
                    else
                        context.LineTo(new Point(x, y), isStroked: true, isSmoothJoin: true);
                }
            }
            dc.DrawGeometry(null, _linePen, _lineGeometry);
        }

        public void RefreshColors()
        {
            var graphics = SettingsManager.Instance.Graphics;

            if (graphics.UseSpectrumGradient)
            {
                var startColor = ParseHexColor(graphics.SpectrumGradientStartColor, Colors.White);
                var endColor = ParseHexColor(graphics.SpectrumGradientEndColor, Colors.Black);
                var gradientBrush = new LinearGradientBrush(startColor, endColor, new Point(0, 0), new Point(1, 0));
                gradientBrush.Freeze();
                _barBrush = gradientBrush;
            }
            else if (Application.Current?.Resources["AccentBrush"] is Brush accentBrush)
            {
                _barBrush = accentBrush;
            }
            else
            {
                _barBrush = Brushes.DeepSkyBlue;
            }

            _peakBrush = _barBrush;

            var pen = new Pen(_barBrush, 2.0);
            pen.Freeze();
            _linePen = pen;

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

            _needsRedraw = true;
            InvalidateVisual();
        }

        public void ClearSpectrum()
        {
            Array.Clear(_spectrumValues, 0, _spectrumValues.Length);
            Array.Clear(_peakValues, 0, _peakValues.Length);
            _needsRedraw = true;
            InvalidateVisual();
        }

        public void RefreshDisplayType()
        {
            _needsRedraw = true;
            InvalidateVisual();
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