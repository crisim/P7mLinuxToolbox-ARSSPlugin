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

        var account = settings.ResolveAccount(null);
        var endpoint = settings.ResolveEndpoint(account.EndpointId);
        Assert.Equal(ArubaOptions.DefaultBaseUrl, endpoint.BaseUrl);
        Assert.Equal(ArubaOptions.DefaultDomain, account.Domain);
        Assert.Equal(ArubaOptions.DefaultCertId, account.CertId);
        Assert.Equal(ArubaOptions.DefaultTypeHsm, account.TypeHsm);
        Assert.Null(endpoint.Server2);
        Assert.True(account.OtpRequired);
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
            var account = loaded.ResolveAccount(null);
            var endpoint = loaded.ResolveEndpoint(account.EndpointId);
            Assert.Equal("https://arss-unina.arubapec.it/ArubaSignService/ArubaSignService", endpoint.BaseUrl);
            Assert.Equal("https://backup.example.test/ArubaSignService/ArubaSignService", endpoint.Server2);
            Assert.Equal("frUNINA", account.Domain);
            Assert.Equal("CUSTOM", account.CertId);

            var json = File.ReadAllText(path);
            Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"otp\"", json, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public void Legacy_v1_migrates_to_v2_account_and_endpoint()
    {
        var path = TempPath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, """{"baseUrl":"https://example.test/ArubaSignService/ArubaSignService","domain":"frUNINA","certId":"AS1","typeHsm":"COSIGN","server2":"https://backup.test/svc"}""");

            var loaded = ArubaSettingsStore.Load(path);
            Assert.Equal(2, loaded.Version);
            Assert.Single(loaded.Endpoints);
            Assert.Single(loaded.Accounts);
            var account = loaded.ResolveAccount(null);
            var endpoint = loaded.ResolveEndpoint(account.EndpointId);
            Assert.Equal("https://example.test/ArubaSignService/ArubaSignService", endpoint.BaseUrl);
            Assert.Equal("https://backup.test/svc", endpoint.Server2);
            Assert.Equal("frUNINA", account.Domain);
            Assert.Equal("AS1", account.CertId);
            Assert.Equal(string.Empty, account.Username);
            Assert.True(account.OtpRequired);
        }
        finally { Delete(path); }
    }

    [Fact]
    public void V2_round_trip_preserves_accounts_endpoints_and_username()
    {
        var path = TempPath();
        try
        {
            var doc = new ArubaSettingsDocument
            {
                Version = 2,
                DefaultAccountId = "acc2",
                Endpoints = [new ArubaEndpointSettings { Id = "e1", Name = "Prod", BaseUrl = ArubaOptions.DefaultBaseUrl, TimeoutSeconds = 45 }],
                Accounts = [
                    new ArubaAccountSettings { Id = "acc1", Name = "Personal", EndpointId = "e1", Username = "alice", Domain = "firma", CertId = "AS0", TypeHsm = "COSIGN", OtpRequired = true },
                    new ArubaAccountSettings { Id = "acc2", Name = "Company", EndpointId = "e1", Username = "svc", Domain = "firma", CertId = "AS1", TypeHsm = "COSIGN", OtpRequired = false }
                ]
            };
            ArubaSettingsStore.Save(doc, path);

            var loaded = ArubaSettingsStore.Load(path);
            Assert.Equal("acc2", loaded.DefaultAccountId);
            Assert.Equal(2, loaded.Accounts.Count);
            var company = loaded.ResolveAccount("acc2");
            Assert.Equal("svc", company.Username);
            Assert.False(company.OtpRequired);
            Assert.Equal(45, loaded.ResolveEndpoint(company.EndpointId).TimeoutSeconds);

            var json = File.ReadAllText(path);
            Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"otp\"", json, StringComparison.OrdinalIgnoreCase);
        }
        finally { Delete(path); }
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
            var account = loaded.ResolveAccount(null);
            var endpoint = loaded.ResolveEndpoint(account.EndpointId);
            Assert.Equal(ArubaOptions.DefaultBaseUrl, endpoint.BaseUrl);
            Assert.Equal(ArubaOptions.DefaultDomain, account.Domain);
            Assert.Equal(ArubaOptions.DefaultCertId, account.CertId);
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
            var account = loaded.ResolveAccount(null);
            Assert.Equal(ArubaOptions.DefaultDomain, account.Domain);
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public void ToOptions_uses_plugin_opt_key_names_and_selected_account()
    {
        var doc = new ArubaSettingsDocument
        {
            Endpoints = [new ArubaEndpointSettings { Id = "e1", Name = "E", BaseUrl = "https://example.test/ArubaSignService/ArubaSignService", TimeoutSeconds = 60 }],
            Accounts = [
                new ArubaAccountSettings { Id = "a1", Name = "A", EndpointId = "e1", Username = "alice", Domain = "firma", CertId = "AS0", TypeHsm = "COSIGN", OtpRequired = true },
                new ArubaAccountSettings { Id = "a2", Name = "B", EndpointId = "e1", Username = "bob", Domain = "frX", CertId = "AS1", TypeHsm = "COSIGN", OtpRequired = false }
            ],
            DefaultAccountId = "a1"
        }.Normalize();

        var options = doc.ToOptions("a2");
        Assert.Equal("https://example.test/ArubaSignService/ArubaSignService", options["base-url"]);
        Assert.Equal("frX", options["domain"]);
        Assert.Equal("bob", options["username"]);
        Assert.Equal("false", options["otp-required"]);
        Assert.Equal("a2", options["account"]);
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
