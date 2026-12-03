// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Text.Json;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Persists <see cref="ArubaSettings"/> under the shared P7mLinuxToolbox config directory.</summary>
/// <remarks>Only non-secret connection values are written; the file never contains credentials or OTPs.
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

    public static ArubaSettings Load(string? path = null)
    {
        path ??= DefaultPath();
        try
        {
            if (!File.Exists(path))
                return ArubaSettings.Default;

            var json = File.ReadAllText(path);
            var settings = JsonSerializer.Deserialize<ArubaSettings>(json, JsonOptions);
            return settings is null ? ArubaSettings.Default : Merge(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or ArgumentException)
        {
            return ArubaSettings.Default;
        }
    }

    public static void Save(ArubaSettings settings, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        path ??= DefaultPath();

        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var json = JsonSerializer.Serialize(settings, JsonOptions);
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

    /// <summary>Fills missing values with consumer defaults so the Config page never shows blank fields.</summary>
    private static ArubaSettings Merge(ArubaSettings settings)
    {
        var defaults = ArubaSettings.Default;
        return new ArubaSettings
        {
            BaseUrl = string.IsNullOrWhiteSpace(settings.BaseUrl) ? defaults.BaseUrl : settings.BaseUrl,
            Server2 = string.IsNullOrWhiteSpace(settings.Server2) ? null : settings.Server2,
            Domain = string.IsNullOrWhiteSpace(settings.Domain) ? defaults.Domain : settings.Domain,
            CertId = string.IsNullOrWhiteSpace(settings.CertId) ? defaults.CertId : settings.CertId,
            TypeHsm = string.IsNullOrWhiteSpace(settings.TypeHsm) ? defaults.TypeHsm : settings.TypeHsm
        };
    }
}
