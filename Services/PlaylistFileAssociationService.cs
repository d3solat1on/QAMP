using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace QAMP.Services;

[SupportedOSPlatform("windows")]
internal static partial class PlaylistFileAssociationService
{
    private static readonly string[] SupportedExtensions =
    [
        ".m3u",
        ".m3u8",
        ".pls",
        ".wpl",
        ".asx",
        ".xspf"
    ];

    public static void Register(string executablePath, string applicationName, string applicationKey)
    {
        string fullExecutablePath = Path.GetFullPath(executablePath);
        string executableName = Path.GetFileName(fullExecutablePath);
        string capabilitiesPath = $@"Software\{applicationKey}\Capabilities";
        string openCommand = $"\"{fullExecutablePath}\" \"%1\"";
        string appRegistrationPath = $@"Software\Classes\Applications\{executableName}";

        using (RegistryKey capabilities = CreateSubKey(Registry.CurrentUser, capabilitiesPath))
        using (RegistryKey fileAssociations = CreateSubKey(capabilities, "FileAssociations"))
        using (RegistryKey registeredApplications =
               CreateSubKey(Registry.CurrentUser, @"Software\RegisteredApplications"))
        using (RegistryKey applicationRegistration =
               CreateSubKey(Registry.CurrentUser, appRegistrationPath))
        using (RegistryKey applicationCommand =
               CreateSubKey(applicationRegistration, @"shell\open\command"))
        using (RegistryKey supportedTypes =
               CreateSubKey(applicationRegistration, "SupportedTypes"))
        {
            capabilities.SetValue("ApplicationName", applicationName, RegistryValueKind.String);
            capabilities.SetValue(
                "ApplicationDescription",
                $"{applicationName} playlist support",
                RegistryValueKind.String);
            registeredApplications.SetValue(applicationName, capabilitiesPath, RegistryValueKind.String);

            applicationRegistration.SetValue("FriendlyAppName", applicationName, RegistryValueKind.String);
            applicationCommand.SetValue(string.Empty, openCommand, RegistryValueKind.String);

            foreach (string extension in SupportedExtensions)
            {
                string progId = $"{applicationKey}.Playlist{extension.Replace(".", string.Empty)}";
                fileAssociations.SetValue(extension, progId, RegistryValueKind.String);
                supportedTypes.SetValue(extension, string.Empty, RegistryValueKind.String);

                using RegistryKey progIdKey = CreateSubKey(
                    Registry.CurrentUser,
                    $@"Software\Classes\{progId}");
                using RegistryKey iconKey = CreateSubKey(progIdKey, "DefaultIcon");
                using RegistryKey commandKey = CreateSubKey(progIdKey, @"shell\open\command");
                using RegistryKey extensionKey =
                    CreateSubKey(Registry.CurrentUser, $@"Software\Classes\{extension}");
                using RegistryKey openWithKey = CreateSubKey(extensionKey, "OpenWithProgids");

                iconKey.SetValue(string.Empty, $"\"{fullExecutablePath}\",0", RegistryValueKind.String);
                commandKey.SetValue(string.Empty, openCommand, RegistryValueKind.String);
                openWithKey.SetValue(progId, string.Empty, RegistryValueKind.String);
            }
        }

        SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);
    }

    private static RegistryKey CreateSubKey(RegistryKey parent, string path) =>
        parent.CreateSubKey(path)
        ?? throw new InvalidOperationException($"Could not create the registry key '{path}'.");

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(
        uint eventId,
        uint flags,
        IntPtr item1,
        IntPtr item2);
}
