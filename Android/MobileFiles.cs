using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using DaysCounter2.Utils;

namespace DaysCounter2.Mobile;

internal sealed class MobileFiles(string? dataPath = null)
{
    internal string DataPath { get; } = dataPath ?? Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "DaysCounter2");

    internal SettingsManager? ReadSettings()
    {
        try
        {
            string path = Path.Combine(DataPath, "settings.json");
            if (!File.Exists(path)) return null;
            using var stream = File.OpenRead(path);
            return (SettingsManager?)new DataContractJsonSerializer(typeof(SettingsManager)).ReadObject(stream);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SerializationException)
        {
            return null;
        }
    }
}
