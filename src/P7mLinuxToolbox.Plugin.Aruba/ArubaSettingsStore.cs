// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Text.Json;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Persists <see cref="ArubaSettingsDocument"/> under the shared P7mLinuxToolbox config directory.</summary>
/// <remarks>Only non-secret connection/account values are written; the file never contains passwords or OTPs.
/// Read/write failures are non-fatal: the plugin falls back to the consumer defaults.</remarks>
internal static class ArubaSettingsStore
{
    private const string DirectoryName = "P7mLinuxToolbox";
    private const string FileName = "aruba-sign.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        DirectoryName,
        FileName);

    public static ArubaSettingsDocument Load(string? path = null)
    {
        path ??= DefaultPath();
        try
        {
            if (!File.Exists(path))
                return ArubaSettingsDocument.CreateDefault();

            var json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
                return ArubaSettingsDocument.CreateDefault();

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return ArubaSettingsDocument.CreateDefault();

            // v2 (or explicit versioned) document.
            if (HasProperty(root, "version") || HasProperty(root, "endpoints") || HasProperty(root, "accounts"))
            {
                var v2 = JsonSerializer.Deserialize<ArubaSettingsDocument>(json, JsonOptions);
                return (v2 ?? ArubaSettingsDocument.CreateDefault()).Normalize();
            }

            // Legacy flat v1.
            var legacy = JsonSerializer.Deserialize<ArubaSettings>(json, JsonOptions);
            return ArubaSettingsDocument.FromLegacy(legacy ?? ArubaSettings.Default).Normalize();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or ArgumentException)
        {
            return ArubaSettingsDocument.CreateDefault();
        }
    }

    public static void Save(ArubaSettingsDocument settings, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        path ??= DefaultPath();
        WriteJson(JsonSerializer.Serialize(settings.Normalize(), JsonOptions), path);
    }

    /// <summary>Compatibility save for existing call sites/tests.</summary>
    public static void Save(ArubaSettings settings, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Save(ArubaSettingsDocument.FromLegacy(settings), path);
    }

    private static void WriteJson(string json, string path)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            // Unique temp name so concurrent saves cannot move the same file.
            var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(tmp, json);
                File.Move(tmp, path, overwrite: true);
            }
            finally
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // Read-only or full filesystem: keep using the in-memory values.
        }
    }

    private static bool HasProperty(JsonElement obj, string name)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
