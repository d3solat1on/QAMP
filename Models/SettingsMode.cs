using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Input;
using QAMP.Services;

namespace QAMP.Models;

public abstract class ObservableSettings : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}

public class SystemSettings : ObservableSettings
{
    public bool EnableDiscordRpc { get; set; } = false;
    public bool CloseToTray { get; set; } = true;
    public bool UseConsole { get; set; } = false;
    public bool EnableCoverCache { get; set; } = true;
    public bool IsAutoLaunchEnabled { get; set; } = false;
    public PlaylistSortOrder CurrentPlaylistSort { get; set; } = PlaylistSortOrder.Manual;
    public string Language { get; set; } = "eng";
    public bool EnableSystemMediaControls { get; set; } = true;
    public bool ShowIconInTrayAfterHideApp { get; set; } = true;
    public bool? ShowOpenQAMP { get; set; }
    public bool? ShowTogglePlayPause { get; set; }
    public bool? ShowNext { get; set; }
    public bool? ShowPrev { get; set; }
    public bool? ShowShuffle { get; set; }
    public bool? ShowShowTrackInfo { get; set; }
    public string? CustomTrayIconPath { get; set; }
}

public class AudioSettings : ObservableSettings
{
    private const int EqualizerBandCount = 10;
    public double[] EqualizerGains { get; set; } = new double[EqualizerBandCount];
    public double[] CustomEqualizerGains { get; set; } = new double[EqualizerBandCount];
    public string EqualizerPreset { get; set; } = "Default";
    public bool ReverbEnabled { get; set; } = false;
    public double ReverbLevel { get; set; } = 50.0;
    public bool EchoEnabled { get; set; } = false;
    public double EchoDelay { get; set; } = 300.0;
    public bool VocalEnhancementEnabled { get; set; } = false;
    public bool LoudnessEnabled { get; set; } = false;
    public bool CompressorEnabled { get; set; } = false;
    public double CompressorThreshold { get; set; } = 0.5;
    public double Balance { get; set; } = 0.0;
    public double Tempo { get; set; } = 1.0;
    public double Pitch { get; set; } = 1.0;
    public int OutputDeviceId { get; set; } = -1;
    public string OutputDeviceName { get; set; } = string.Empty;
    public bool CrossfadeEnabled { get; set; } = true;
    public double CrossfadeDuration { get; set; } = 3.0;
    public bool UseWASAPI { get; set; } = false;
    public bool UseAutoEQ { get; set; } = false;
    public bool UseCustomEQWhenGenreIsNull { get; set; } = false;
}

public class GraphicsSettings : ObservableSettings
{
    private bool _isCompactMode = true;
    private string? _customBackgroundPath;
    private string? _customBackgroundUpDownPath;
    private bool _useCustomBackgroundUpDown;
    private bool _useCustomBackground;
    public bool FollowOsWindows { get; set; } = true;
    public int SpectrumFps { get; set; } = 60;
    public bool IsVisualizerEnabled { get; set; } = true;
    public int VisualizerBarCount { get; set; } = 64;
    public bool UseSpectrumGradient { get; set; } = false;
    public string SpectrumGradientStartColor { get; set; } = "#0f172a";
    public string SpectrumGradientEndColor { get; set; } = "#4338ca";
    public Visualization.SpectrumDisplayType SpectrumType { get; set; } = Visualization.SpectrumDisplayType.Bars;
    public Visualization.SpectrumGradientType GradientType { get; set; } = Visualization.SpectrumGradientType.Horizontal;
    public int SpectrumHeight { get; set; } = 150;
    public double TotalSpacingRatio { get; set; } = 0.25;
    public double PeakHeight { get; set; } = 1.25;
    public double Thickness { get; set; } = 2;
    public string ColorScheme { get; set; } = WindowsAccentHelper.GetWindowsColorSchemeOrDefault();
    public string AccentColor { get; set; } = WindowsAccentHelper.GetWindowsAccentHexOrDefault();
    public string TextBrush { get; set; } = "#FFFFFF";
    public int CurrentRound { get; set; } = 0;
    public string SelectedFontName { get; set; } = "GOST type A [GOSTA]";
    public double FontSize { get; set; } = 16.0;
    public double FontSizeDataGrid { get; set; } = 18.0;
    public bool UseAdaptiveGradients { get; set; } = true;
    public bool IsControlPanelOnTop { get; set; } = false;
    public bool IsNowPlayingOnLeft { get; set; } = false;
    public bool IsNowPlayingIsVisible { get; set; } = true;
    public bool? ShowTrackCoverColumn { get; set; }
    public bool? ShowTrackTitleColumn { get; set; }
    public bool? ShowTrackArtistColumn { get; set; }
    public bool? ShowTrackAlbumColumn { get; set; }
    public bool? ShowTrackDurationColumn { get; set; }
    public bool? ShowTrackBitrateColumn { get; set; }
    public bool? ShowTrackGenreColumn { get; set; }
    public bool? ShowTrackDateColumn { get; set; }
    public bool? ShowTrackNubmerColumn { get; set; }

    public bool IsCompactMode
    {
        get => _isCompactMode;
        set => SetField(ref _isCompactMode, value);
    }
    public string? CustomBackgroundPath
    {
        get => _customBackgroundPath;
        set => SetField(ref _customBackgroundPath, value);
    }
    public string? CustomBackgroundUpDownPath
    {
        get => _customBackgroundUpDownPath;
        set => SetField(ref _customBackgroundUpDownPath, value);
    }
    public bool UseCustomBackgroundUpDown
    {
        get => _useCustomBackgroundUpDown;
        set
        {
            if (SetField(ref _useCustomBackgroundUpDown, value))
                OnPropertyChanged(nameof(CustomBackgroundUpDownPath));
        }
    }
    public bool UseCustomBackground
    {
        get => _useCustomBackground;
        set
        {
            if (SetField(ref _useCustomBackground, value))
                OnPropertyChanged(nameof(CustomBackgroundPath));
        }
    }
    public void NotifyThemeResourcesChanged() =>
        OnPropertyChanged(nameof(CustomBackgroundPath));
}

public class IconSettings : ObservableSettings
{
    public Dictionary<string, string> CustomIcons { get; set; } = [];
    public bool UseOriginalIcons { get; set; }
}

public class HotkeysSettings : ObservableSettings
{
    public HotkeysSettings()
    {
        if (Hotkeys == null || Hotkeys.Count == 0)
            InitializeDefaultHotkeys();
    }

    public List<HotkeyItem> Hotkeys { get; set; } = [];

    public void InitializeDefaultHotkeys()
    {
        Hotkeys =
        [
            new HotkeyItem(HotkeyAction.TogglePlayPause, Key.Space, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.SeekForward, Key.Right, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.SeekBackward, Key.Left, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.VolumeUp, Key.Up, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.VolumeDown, Key.Down, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.NextTrack, Key.N, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.PreviousTrack, Key.B, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.ViewLyrics, Key.L, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.ShowTrackInfo, Key.I, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.ToggleRepeat, Key.R, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.ToggleShuffle, Key.S, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.OpenFullScreenSpectrum, Key.W, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.ToggleFocusGrid, Key.Tab, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.ToggleFavorite, Key.F, ModifierKeys.Control),
            new HotkeyItem(HotkeyAction.OpenConsole, Key.F12, ModifierKeys.Control)
        ];
    }
}
public class SettingsManager : INotifyPropertyChanged
{
    private static SettingsManager? _instance;
    private static readonly Lock _lock = new();

    public static SettingsManager Instance
    {
        get
        {
            if (_instance is null)
            {
                lock (_lock)
                {
                    _instance ??= new SettingsManager();
                }
            }
            return _instance;
        }
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _systemPath = AppDataManager.SettingsPath;
    private readonly string _audioSettingsPath = AppDataManager.AudioSettingsPath;
    private readonly string _graphicsSettingsPath = AppDataManager.GraphicsSettingsPath;
    private readonly string _iconSettingsPath = AppDataManager.IconSettingsPath;
    private readonly string _hotkeysSettingsPath = AppDataManager.HotkeysSettingsPath;

    public string SystemPath => _systemPath;
    public string AudioSettingsPath => _audioSettingsPath;
    public string GraphicsSettingsPath => _graphicsSettingsPath;
    public string IconSettingsPath => _iconSettingsPath;
    public string HotkeysSettingsPath => _hotkeysSettingsPath;

    private SystemSettings _system = new();
    public SystemSettings System
    {
        get => _system;
        set
        {
            _system = value;
            OnPropertyChanged(nameof(System));
        }
    }

    private AudioSettings _audio = new();
    public AudioSettings Audio
    {
        get => _audio;
        set
        {
            _audio = value;
            OnPropertyChanged(nameof(Audio));
        }
    }

    private GraphicsSettings _graphics = new();
    public GraphicsSettings Graphics
    {
        get => _graphics;
        set
        {
            _graphics = value;
            OnPropertyChanged(nameof(Graphics));
        }
    }

    private IconSettings _icons = new();
    public IconSettings Icons
    {
        get => _icons;
        set
        {
            _icons = value;
            OnPropertyChanged(nameof(Icons));
        }
    }

    private HotkeysSettings _hotkeys = new();
    public HotkeysSettings Hotkeys
    {
        get => _hotkeys;
        set
        {
            _hotkeys = value;
            OnPropertyChanged(nameof(Hotkeys));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public SettingsManager()
    {
        AppDataManager.EnsureAppDataFolderExists();

        MigrateLegacySettings();

        System = LoadOrCreate<SystemSettings>(_systemPath);
        Audio = LoadOrCreate<AudioSettings>(_audioSettingsPath);
        Graphics = LoadOrCreate<GraphicsSettings>(_graphicsSettingsPath);
        Icons = LoadOrCreate<IconSettings>(_iconSettingsPath);
        Hotkeys = LoadOrCreate<HotkeysSettings>(_hotkeysSettingsPath);

    }

    private void MigrateLegacySettings()
    {
        string legacyPath = AppDataManager.GetFilePath("settings.json");
        if (!File.Exists(legacyPath))
            return;

        try
        {
            string json = File.ReadAllText(legacyPath);
            SystemSettings system = JsonSerializer.Deserialize<SystemSettings>(json, SerializerOptions) ?? new SystemSettings();
            AudioSettings audio = JsonSerializer.Deserialize<AudioSettings>(json, SerializerOptions) ?? new AudioSettings();
            GraphicsSettings graphics = JsonSerializer.Deserialize<GraphicsSettings>(json, SerializerOptions) ?? new GraphicsSettings();
            HotkeysSettings hotkeys = JsonSerializer.Deserialize<HotkeysSettings>(json, SerializerOptions) ?? new HotkeysSettings();

            if (!File.Exists(_systemPath))
                SaveAtomic(_systemPath, system);

            if (!File.Exists(_audioSettingsPath))
                SaveAtomic(_audioSettingsPath, audio);

            if (!File.Exists(_graphicsSettingsPath))
                SaveAtomic(_graphicsSettingsPath, graphics);

            if (!File.Exists(_iconSettingsPath))
                SaveAtomic(_iconSettingsPath, new IconSettings());

            if (!File.Exists(_hotkeysSettingsPath))
                SaveAtomic(_hotkeysSettingsPath, hotkeys);

            Debug.WriteLine($"Migrated legacy settings from '{legacyPath}'.");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to migrate legacy settings from '{legacyPath}': {ex}");
            App.LogException(ex, "MigrateLegacySettingsError");
        }
    }

    public void SaveSystem() => SaveAtomic(_systemPath, System);
    public void SaveAudio() => SaveAtomic(_audioSettingsPath, Audio);
    public void SaveGraphics() => SaveAtomic(_graphicsSettingsPath, Graphics);
    public void SaveIcons() => SaveAtomic(_iconSettingsPath, Icons);
    public void SaveHotkeys() => SaveAtomic(_hotkeysSettingsPath, Hotkeys);
    public void SaveAll()
    {
        SaveSystem();
        SaveAudio();
        SaveGraphics();
        SaveIcons();
        SaveHotkeys();
    }

    private static T LoadOrCreate<T>(string path) where T : new()
    {
        if (!File.Exists(path))
            return new T();

        try
        {
            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<T>(json, SerializerOptions) ?? new T();
        }
        catch
        {
            return new T();
        }
    }

    private static void SaveAtomic<T>(string targetPath, T settings)
    {
        string? directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        string tempPath = targetPath + ".tmp";
        string json = JsonSerializer.Serialize(settings, SerializerOptions);

        File.WriteAllText(tempPath, json);
        File.Move(tempPath, targetPath, overwrite: true);
    }
}