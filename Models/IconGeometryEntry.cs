using System.ComponentModel;

namespace QAMP.Models;

public sealed class IconGeometryEntry(string key, string geometryData, string defaultGeometryData) : INotifyPropertyChanged
{
    public string Key { get; } = key;
    public string OriginalGeometryData { get; } = geometryData;
    public string DefaultGeometryData { get; } = defaultGeometryData;
    private string _geometryData = geometryData;

    public string GeometryData
    {
        get => _geometryData;
        set
        {
            if (_geometryData == value)
                return;

            _geometryData = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(GeometryData)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
