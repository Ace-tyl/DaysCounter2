using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using DaysCounter2.Utils;

namespace DaysCounter2.Mobile;

internal sealed class MobileFiles
{
    private readonly string dataPath;

    internal MobileFiles(string? dataPath = null)
    {
        this.dataPath = dataPath ?? Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "DaysCounter2");
    }

    internal List<Event> ReadEvents() => Read<List<Event>>("days_counter_database.json") ?? [];
    internal SettingsManager? ReadSettings() => Read<SettingsManager>("settings.json");
    internal void SaveEvents(List<Event> events) => Save("days_counter_database.json", events);
    internal void SaveSettings(SettingsManager settings) => Save("settings.json", settings);

    internal static List<Event> ReadEventFile(Stream stream) =>
        (List<Event>?)new DataContractJsonSerializer(typeof(List<Event>)).ReadObject(stream)
        ?? throw new SerializationException("Missing event list.");

    internal static void WriteEventFile(Stream stream, List<Event> events) =>
        new DataContractJsonSerializer(typeof(List<Event>)).WriteObject(stream, events);

    private T? Read<T>(string name) where T : class
    {
        try
        {
            string path = Path.Combine(dataPath, name);
            if (File.Exists(path))
            {
                using var stream = File.OpenRead(path);
                return (T?)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SerializationException)
        {
            // A failed read leaves the existing file available for recovery.
        }
        return null;
    }

    private void Save<T>(string name, T value)
    {
        Directory.CreateDirectory(dataPath);
        string path = Path.Combine(dataPath, name);
        string pending = path + ".tmp";
        try
        {
            using (var stream = File.Create(pending))
                new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
            File.Move(pending, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(pending))
                File.Delete(pending);
        }
    }
}
