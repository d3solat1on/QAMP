#include <math.h>

float g_lastValues[513][512] = {};
float g_peakValues[513][512] = {};
float g_peakSpeeds[513][512] = {};

extern "C" __declspec(dllexport) void ResetCorePeaks()
{
    for (int bandsCount = 0; bandsCount <= 512; bandsCount++)
    {
        for (int i = 0; i < 512; i++)
        {
            g_lastValues[bandsCount][i] = 0.0f;
            g_peakValues[bandsCount][i] = 0.0f;
            g_peakSpeeds[bandsCount][i] = 0.0f;
        }
    }
}

extern "C" __declspec(dllexport) bool CalculateSpectrumFromFFT(const float *fft, float *mainBuffer, float *peakBuffer, int bandsCount)
{
    if (!fft || !mainBuffer || !peakBuffer)
        return false;

    if (bandsCount > 512)
        bandsCount = 512;
    if (bandsCount <= 0)
        return true;

    const float fallOffSpeed = 0.045f;
    const float gravity = 0.0022f;
    const float initialDelay = -0.010f;

    static bool bandRangesInitialized[513] = {};
    static int startIndices[513][512] = {};
    static int endIndices[513][512] = {};
    if (!bandRangesInitialized[bandsCount])
    {
        const double log2_512 = log2(512.0);
        for (int i = 0; i < bandsCount; i++)
        {
            double interpolation = (double)i / bandsCount;
            int startIdx = (int)(pow(2.0, pow(interpolation, 0.75) * log2_512));
            int endIdx = (int)(pow(2.0, pow((double)(i + 1) / bandsCount, 0.75) * log2_512));

            if (startIdx >= 512)
                startIdx = 511;
            if (endIdx > 512)
                endIdx = 512;
            if (endIdx <= startIdx)
                endIdx = startIdx + 1;

            startIndices[bandsCount][i] = startIdx;
            endIndices[bandsCount][i] = endIdx;
        }
        bandRangesInitialized[bandsCount] = true;
    }

    float* lastValues = g_lastValues[bandsCount];
    float* peakValues = g_peakValues[bandsCount];
    float* peakSpeeds = g_peakSpeeds[bandsCount];

    for (int i = 0; i < bandsCount; i++)
    {
        int startIdx = startIndices[bandsCount][i];
        int endIdx = endIndices[bandsCount][i];

        float maxVal = 0.0f;
        for (int j = startIdx; j < endIdx; j++)
        {
            if (fft[j] > maxVal)
                maxVal = fft[j];
        }

        if (maxVal < 0.0000001f)
            maxVal = 0.0000001f;

        float db = 20.0f * log10f(maxVal);

        float minDb = -70.0f;
        float maxDb = -3.0f;
        float intensity = (db - minDb) / (maxDb - minDb);
        if (intensity < 0.0f)
            intensity = 0.0f;
        if (intensity > 1.0f)
            intensity = 1.0f;

        intensity = powf(intensity, 1.5f);

        float frequencyFactor = (float)i / bandsCount;
        float boost = 1.0f + frequencyFactor * 0.8f;
        intensity *= boost;
        if (intensity > 0.95f)
            intensity = 0.95f;

        if (intensity >= lastValues[i])
            lastValues[i] = intensity;
        else
            lastValues[i] -= fallOffSpeed;

        if (lastValues[i] < 0.0f)
            lastValues[i] = 0.0f;

        mainBuffer[i] = lastValues[i];

        if (mainBuffer[i] >= peakValues[i])
        {
            peakValues[i] = mainBuffer[i];
            peakSpeeds[i] = initialDelay;
        }
        else
        {
            peakSpeeds[i] += gravity;
            peakValues[i] -= peakSpeeds[i];

            if (peakValues[i] < 0.0f)
            {
                peakValues[i] = 0.0f;
                peakSpeeds[i] = 0.0f;
            }
        }

        peakBuffer[i] = peakValues[i];
    }

    return true;
}