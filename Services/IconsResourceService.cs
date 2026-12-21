using System.Diagnostics;
using System.IO;
using System.Xml;
using System.Xml.Linq;
using QAMP.Models;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace QAMP.Services;

public static class IconsResourceService
{
    private const string DefaultIconKey = "closeGeometry";
    private static readonly XNamespace PresentationNamespace =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XName GeometryElementName = PresentationNamespace + "Geometry";
    private static readonly XName KeyAttributeName =
        XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Key";
    private static ResourceDictionary? _defaultDictionary;
    private static int _dictionaryIndex = -1;

    public static string UserIconsFilePath =>
        Path.Combine(AppDataManager.IconsForButtons, "Icons.xaml");

    public static bool IsCustomDictionaryActive { get; private set; }
    public static string? LoadError { get; private set; }

    public static List<IconGeometryEntry> LoadGeometryEntries()
    {
        XDocument defaultDocument = LoadDocument(GetBuiltInIconsFilePath());
        Dictionary<string, XElement> defaultElements = GetGeometryElements(defaultDocument);
        XDocument sourceDocument = defaultDocument;

        try
        {
            sourceDocument = LoadCustomDocument(defaultElements) ?? defaultDocument;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Failed to read the custom icon file for editing: {ex}");
            App.LogException(ex, "ReadEditableIconsError");
        }

        Dictionary<string, XElement> sourceElements = GetGeometryElements(sourceDocument);
        return defaultElements
            .Select(item => new IconGeometryEntry(
                item.Key,
                sourceElements[item.Key].Value,
                item.Value.Value))
            .ToList();
    }

    public static void SaveGeometryEntries(IReadOnlyCollection<IconGeometryEntry> entries)
    {
        if (!entries.Any(entry => !string.Equals(
                entry.GeometryData,
                entry.OriginalGeometryData,
                StringComparison.Ordinal)))
        {
            return;
        }

        XDocument document = LoadDocument(GetBuiltInIconsFilePath());
        Dictionary<string, XElement> defaultElements = GetGeometryElements(document);
        Dictionary<string, XElement> targetElements = defaultElements;

        XDocument? customDocument = LoadCustomDocument(defaultElements);
        if (customDocument is not null)
        {
            document = customDocument;
            targetElements = GetGeometryElements(customDocument);
        }

        if (entries.Count != defaultElements.Count ||
            entries.Any(entry => !defaultElements.ContainsKey(entry.Key)))
        {
            throw new InvalidDataException("The icon editor entries do not match the built-in Icons.xaml resources.");
        }

        foreach (IconGeometryEntry entry in entries)
        {
            Geometry geometry = Geometry.Parse(entry.GeometryData);
            if (geometry.IsEmpty())
                throw new InvalidDataException($"Geometry for '{entry.Key}' must not be empty.");

            targetElements[entry.Key].Value = entry.GeometryData;
        }

        string? directory = Path.GetDirectoryName(UserIconsFilePath);
        if (string.IsNullOrEmpty(directory))
            throw new InvalidOperationException("The user icons directory could not be resolved.");

        Directory.CreateDirectory(directory);
        string tempPath = UserIconsFilePath + ".tmp";
        try
        {
            using (XmlWriter writer = XmlWriter.Create(tempPath, new XmlWriterSettings
            {
                Indent = false,
                NewLineHandling = NewLineHandling.None
            }))
            {
                document.Save(writer);
            }

            File.Move(tempPath, UserIconsFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    public static void Initialize()
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;

        if (_defaultDictionary is null)
        {
            _dictionaryIndex = dictionaries
                .Select((dictionary, index) => (dictionary, index))
                .Where(item => item.dictionary.Contains(DefaultIconKey))
                .Select(item => item.index)
                .DefaultIfEmpty(-1)
                .First();

            if (_dictionaryIndex >= 0)
                _defaultDictionary = dictionaries[_dictionaryIndex];
        }

        if (_defaultDictionary is null)
        {
            LoadError = "The built-in icon resource dictionary could not be found.";
            LogLoadError(new InvalidOperationException(LoadError));
            return;
        }

        try
        {
            EnsureUserIconsFileExists();
            if (SettingsManager.Instance.Icons.UseOriginalIcons)
            {
                UseDefaultDictionary();
                return;
            }

            LoadUserDictionary();
        }
        catch (Exception ex)
        {
            UseDefaultDictionary(ex);
        }
    }

    private static void EnsureUserIconsFileExists()
    {
        if (File.Exists(UserIconsFilePath))
            return;

        string sourcePath = GetBuiltInIconsFilePath();
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("The built-in Icons.xaml file was not found.", sourcePath);

        Directory.CreateDirectory(AppDataManager.IconsForButtons);
        File.Copy(sourcePath, UserIconsFilePath);
    }

    private static string GetBuiltInIconsFilePath() =>
        Path.Combine(AppContext.BaseDirectory, "Resources", "Icons.xaml");

    private static XDocument? LoadCustomDocument(IReadOnlyDictionary<string, XElement> defaultElements)
    {
        if (!File.Exists(UserIconsFilePath))
            return null;

        try
        {
            ResourceDictionary candidate = new()
            {
                Source = new Uri(UserIconsFilePath, UriKind.Absolute)
            };
            ValidateDictionary(candidate);

            XDocument document = LoadDocument(UserIconsFilePath);
            ValidateGeometryKeys(defaultElements, GetGeometryElements(document));
            return document;
        }
        catch (Exception ex) when (
            ex is XmlException or XamlParseException or InvalidDataException or FormatException or ArgumentException)
        {
            Debug.WriteLine($"Custom Icons.xaml is invalid for geometry editing: {ex}");
            App.LogException(ex, "InvalidEditableIconsError");
            return null;
        }
    }

    private static XDocument LoadDocument(string path)
    {
        using XmlReader reader = XmlReader.Create(path, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        });
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }

    private static Dictionary<string, XElement> GetGeometryElements(XDocument document)
    {
        XElement root = document.Root
            ?? throw new InvalidDataException("Icons.xaml has no root element.");

        Dictionary<string, XElement> elements = [];
        foreach (XElement element in root.Elements(GeometryElementName))
        {
            string? key = (string?)element.Attribute(KeyAttributeName);
            if (string.IsNullOrWhiteSpace(key) || !elements.TryAdd(key, element))
                throw new InvalidDataException("Icons.xaml contains a geometry with a missing or duplicate key.");
        }

        return elements;
    }

    private static void ValidateGeometryKeys(
        IReadOnlyDictionary<string, XElement> required,
        IReadOnlyDictionary<string, XElement> candidate)
    {
        foreach (string key in required.Keys)
        {
            if (!candidate.ContainsKey(key))
                throw new InvalidDataException($"Icons.xaml is missing the required geometry key '{key}'.");
        }

        foreach ((string key, XElement element) in candidate)
        {
            Geometry geometry = Geometry.Parse(element.Value);
            if (geometry.IsEmpty())
                throw new InvalidDataException($"Icons.xaml geometry '{key}' must not be empty.");
        }
    }

    private static void LoadUserDictionary()
    {
        ResourceDictionary candidate = new()
        {
            Source = new Uri(UserIconsFilePath, UriKind.Absolute)
        };

        ValidateDictionary(candidate);
        Application.Current.Resources.MergedDictionaries[_dictionaryIndex] = candidate;
        IsCustomDictionaryActive = true;
        LoadError = null;
    }

    private static void ValidateDictionary(ResourceDictionary candidate)
    {
        foreach (object key in _defaultDictionary!.Keys)
        {
            if (!candidate.Contains(key))
                throw new InvalidDataException($"Icons.xaml is missing the required resource key '{key}'.");

            object? defaultValue = _defaultDictionary[key];
            object? customValue = candidate[key];
            if (defaultValue is null || customValue is null || defaultValue.GetType() != customValue.GetType())
            {
                throw new InvalidDataException(
                    $"Icons.xaml resource '{key}' must have type '{defaultValue?.GetType().Name}'.");
            }

            if (defaultValue is Geometry defaultGeometry &&
                customValue is Geometry customGeometry &&
                !defaultGeometry.IsEmpty() &&
                customGeometry.IsEmpty())
            {
                throw new InvalidDataException($"Icons.xaml resource '{key}' must not be empty.");
            }

            if (defaultValue is DrawingImage defaultImage &&
                customValue is DrawingImage customImage &&
                defaultImage.Drawing is Drawing defaultDrawing &&
                !defaultDrawing.Bounds.IsEmpty &&
                (customImage.Drawing is not Drawing customDrawing || customDrawing.Bounds.IsEmpty))
            {
                throw new InvalidDataException($"Icons.xaml resource '{key}' must not be empty.");
            }
        }
    }

    private static void UseDefaultDictionary(Exception exception)
    {
        Application.Current.Resources.MergedDictionaries[_dictionaryIndex] = _defaultDictionary!;
        IsCustomDictionaryActive = false;
        LoadError = exception.Message;
        LogLoadError(exception);
    }

    private static void UseDefaultDictionary()
    {
        Application.Current.Resources.MergedDictionaries[_dictionaryIndex] = _defaultDictionary!;
        IsCustomDictionaryActive = false;
        LoadError = null;
    }

    private static void LogLoadError(Exception exception)
    {
        Debug.WriteLine($"Failed to load custom icons. Using built-in icons: {exception}");
        App.LogException(exception, "LoadCustomIconsError");
    }
}
