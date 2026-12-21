using Un4seen.Bass;
using QAMP.Models;
using QAMP.Visualization;
using Un4seen.BassWasapi;

namespace QAMP.Services;

public partial class PlayerService
{
    private sealed class SpectrumBuffers(int count)
    {
        public float[] Spectrum { get; } = new float[count];
        public float[] Peaks { get; } = new float[count];
    }
    private readonly Dictionary<int, SpectrumBuffers> _spectrumBuffers = [];
    private readonly HashSet<int> _visibleSpectrumCounts = [];

    public void AddSpectrumControl(SpectrumControl control)
    {
        if (control is null) return;
        if (!SpectrumControls.Contains(control))
        {
            SpectrumControls.Add(control);
        }
    }

    public void RemoveSpectrumControl(SpectrumControl control)
    {
        if (control is null) return;
        SpectrumControls.Remove(control);
    }

    public void RefreshSpectrumControls()
    {
        int configuredBarCount = Math.Clamp(
            SettingsManager.Instance.Graphics.VisualizerBarCount,
            SpectrumControl.MinimumConfiguredBarCount,
            SpectrumControl.MaximumConfiguredBarCount);

        foreach (var control in SpectrumControls)
        {
            int targetBarCount = control.IsFullScreenSpectrum
                ? configuredBarCount * 2
                : configuredBarCount;

            if (control.BarCount == targetBarCount)
                control.RefreshDisplayType();
            else
                control.SetBarCount(targetBarCount);

            control.ApplyGraphicsSettings();
            control.RefreshColors();
        }
    }

    private void UpdateSpectrumTimerInterval()
    {
        int fps = SettingsManager.Instance.Graphics.SpectrumFps;
        if (fps <= 0) fps = 60;

        _spectrumTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / fps);
    }

    private void SpectrumTimer_Tick(object? sender, EventArgs e)
    {
        if (_currentStream == 0 || !IsPlaying || !SettingsManager.Instance.Graphics.IsVisualizerEnabled)
            return;

        _visibleSpectrumCounts.Clear();
        foreach (var control in SpectrumControls)
        {
            if (control.IsVisible && control.Visibility == System.Windows.Visibility.Visible && control.BarCount > 0)
                _visibleSpectrumCounts.Add(Math.Min(control.BarCount, SpectrumControl.MaximumBarCount));
        }

        if (_visibleSpectrumCounts.Count == 0)
            return;

        int bytesRead = _usesWasapiCurrentStream
            ? BassWasapi.BASS_WASAPI_GetData(_fftBuffer, (int)BASSData.BASS_DATA_FFT1024)
            : Bass.BASS_ChannelGetData(_currentStream, _fftBuffer, (int)BASSData.BASS_DATA_FFT1024);

        if (bytesRead <= 0)
            return;

        foreach (int count in _visibleSpectrumCounts)
        {
            if (!_spectrumBuffers.TryGetValue(count, out var buffers))
            {
                buffers = new SpectrumBuffers(count);
                _spectrumBuffers[count] = buffers;
            }

            if (!Native.QampCoreNative.CalculateSpectrumFromFFT(
                    _fftBuffer,
                    buffers.Spectrum,
                    buffers.Peaks,
                    count))
                return;
        }

        foreach (var control in SpectrumControls)
        {
            if (!control.IsVisible || control.Visibility != System.Windows.Visibility.Visible)
                continue;

            int count = Math.Min(control.BarCount, SpectrumControl.MaximumBarCount);
            if (count <= 0)
                continue;

            var buffers = _spectrumBuffers[count];
            control.UpdateSpectrum(buffers.Spectrum, buffers.Peaks, count);
        }
    }
}