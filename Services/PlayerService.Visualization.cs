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
        public long Frame { get; set; }
    }

    // public List<SpectrumControl> SpectrumControls { get; } = [];

    private readonly Dictionary<int, SpectrumBuffers> _resampledSpectrumBuffers = [];
    // private readonly float[] _nativeSpectrumBuffer = new float[SpectrumControl.MaximumBarCount];
    // private readonly float[] _nativePeakBuffer = new float[SpectrumControl.MaximumBarCount];
    // private readonly float[] _fftBuffer = new float[512];

    private long _spectrumFrame;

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

        int maxBarsNeeded = 0;
        foreach (var control in SpectrumControls)
        {
            if (control.IsVisible && control.Visibility == System.Windows.Visibility.Visible && control.BarCount > maxBarsNeeded)
            {
                maxBarsNeeded = control.BarCount;
            }
        }

        if (maxBarsNeeded <= 0)
            return;

        maxBarsNeeded = Math.Min(maxBarsNeeded, _nativeSpectrumBuffer.Length);

        int bytesRead = _usesWasapiCurrentStream
            ? BassWasapi.BASS_WASAPI_GetData(_fftBuffer, (int)BASSData.BASS_DATA_FFT1024)
            : Bass.BASS_ChannelGetData(_currentStream, _fftBuffer, (int)BASSData.BASS_DATA_FFT1024);

        if (bytesRead <= 0)
            return;

        if (!Native.QampCoreNative.CalculateSpectrumFromFFT(_fftBuffer, _nativeSpectrumBuffer, _nativePeakBuffer, maxBarsNeeded))
            return;

        long currentFrame = ++_spectrumFrame;
        ReadOnlySpan<float> fullSpectrum = _nativeSpectrumBuffer.AsSpan(0, maxBarsNeeded);
        ReadOnlySpan<float> fullPeaks = _nativePeakBuffer.AsSpan(0, maxBarsNeeded);

        foreach (var control in SpectrumControls)
        {
            if (!control.IsVisible || control.Visibility != System.Windows.Visibility.Visible)
                continue;

            int count = Math.Min(control.BarCount, maxBarsNeeded);
            if (count <= 0)
                continue;

            if (count == maxBarsNeeded)
            {
                control.UpdateSpectrum(fullSpectrum, fullPeaks, count);
                continue;
            }

            if (!_resampledSpectrumBuffers.TryGetValue(count, out var buffers))
            {
                buffers = new SpectrumBuffers(count);
                _resampledSpectrumBuffers[count] = buffers;
            }

            if (buffers.Frame != currentFrame)
            {
                ResampleSpectrum(fullSpectrum, fullPeaks, buffers.Spectrum, buffers.Peaks);
                buffers.Frame = currentFrame;
            }

            control.UpdateSpectrum(buffers.Spectrum, buffers.Peaks, count);
        }
    }

    private static void ResampleSpectrum(
        ReadOnlySpan<float> spectrum,
        ReadOnlySpan<float> peaks,
        Span<float> resampledSpectrum,
        Span<float> resampledPeaks)
    {
        int sourceCount = Math.Min(spectrum.Length, peaks.Length);
        int destinationCount = Math.Min(resampledSpectrum.Length, resampledPeaks.Length);

        for (int i = 0; i < destinationCount; i++)
        {
            int start = (int)((long)i * sourceCount / destinationCount);
            int end = (int)((long)(i + 1) * sourceCount / destinationCount);
            float maxSpectrum = 0f;
            float maxPeak = 0f;

            for (int j = start; j < end; j++)
            {
                if (spectrum[j] > maxSpectrum) maxSpectrum = spectrum[j];
                if (peaks[j] > maxPeak) maxPeak = peaks[j];
            }

            resampledSpectrum[i] = maxSpectrum;
            resampledPeaks[i] = maxPeak;
        }
    }
}