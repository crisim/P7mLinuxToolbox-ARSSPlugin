// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

namespace P7mLinuxToolbox.Plugin.Aruba.Tests;

public sealed class ArubaSettingsStoreTests
{
    [Fact]
    public void Missing_file_returns_consumer_defaults()
    {
        var path = TempPath();
        var settings = ArubaSettingsStore.Load(path);

        Assert.Equal(ArubaOptions.DefaultBaseUrl, settings.BaseUrl);
        Assert.Equal(ArubaOptions.DefaultDomain, settings.Domain);
        Assert.Equal(ArubaOptions.DefaultCertId, settings.CertId);
        Assert.Equal(ArubaOptions.DefaultTypeHsm, settings.TypeHsm);
        Assert.Null(settings.Server2);
    }

    [Fact]
    public void Round_trip_persists_only_non_secret_settings()
    {
        var path = TempPath();
        try
        {
            ArubaSettingsStore.Save(new ArubaSettings
            {
                BaseUrl = "https://arss-unina.arubapec.it/ArubaSignService/ArubaSignService",
                Server2 = "https://backup.example.test/ArubaSignService/ArubaSignService",
                Domain = "frUNINA",
                CertId = "CUSTOM",
                TypeHsm = "COSIGN"
            }, path);

            var loaded = ArubaSettingsStore.Load(path);
            Assert.Equal("https://arss-unina.arubapec.it/ArubaSignService/ArubaSignService", loaded.BaseUrl);
            Assert.Equal("https://backup.example.test/ArubaSignService/ArubaSignService", loaded.Server2);
            Assert.Equal("frUNINA", loaded.Domain);
            Assert.Equal("CUSTOM", loaded.CertId);

            var json = File.ReadAllText(path);
            Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("otp", json, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public void Blank_values_fall_back_to_defaults()
    {
        var path = TempPath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, """{"baseUrl": " ", "domain": "", "certId": null}""");

            var loaded = ArubaSettingsStore.Load(path);
            Assert.Equal(ArubaOptions.DefaultBaseUrl, loaded.BaseUrl);
            Assert.Equal(ArubaOptions.DefaultDomain, loaded.Domain);
            Assert.Equal(ArubaOptions.DefaultCertId, loaded.CertId);
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public void Corrupt_file_falls_back_to_defaults()
    {
        var path = TempPath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "not-json{{{");

            var loaded = ArubaSettingsStore.Load(path);
            Assert.Equal(ArubaOptions.DefaultBaseUrl, loaded.BaseUrl);
            Assert.Equal(ArubaOptions.DefaultDomain, loaded.Domain);
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public void ToOptions_uses_plugin_opt_key_names()
    {
        var options = new ArubaSettings
        {
            BaseUrl = "https://example.test/ArubaSignService/ArubaSignService",
            Domain = "firma",
            CertId = "AS0",
            TypeHsm = "COSIGN"
        }.ToOptions();

        Assert.Equal("https://example.test/ArubaSignService/ArubaSignService", options["base-url"]);
        Assert.Equal("firma", options["domain"]);
        Assert.False(options.ContainsKey("server2"));
    }

    private static string TempPath()
        => Path.Combine(Path.GetTempPath(), "p7m-aruba-settings-" + Guid.NewGuid().ToString("N"), "aruba-sign.json");

    private static void Delete(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (dir is not null && Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }
}
