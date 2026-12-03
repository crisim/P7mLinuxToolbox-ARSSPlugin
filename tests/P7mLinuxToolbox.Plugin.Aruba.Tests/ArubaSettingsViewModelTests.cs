// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

namespace P7mLinuxToolbox.Plugin.Aruba.Tests;

public sealed class ArubaSettingsViewModelTests
{
    [Fact]
    public void Starts_with_consumer_defaults_when_no_file()
    {
        var path = TempPath();
        var vm = new ArubaSettingsViewModel(path);

        Assert.Equal(ArubaOptions.DefaultBaseUrl, vm.Endpoint);
        Assert.Equal(ArubaOptions.DefaultDomain, vm.Domain);
        Assert.Equal(ArubaOptions.DefaultCertId, vm.CertId);
        Assert.Equal(ArubaOptions.DefaultTypeHsm, vm.TypeHsm);
        Assert.Equal(string.Empty, vm.Server2);
        Assert.False(vm.IsInsecure);
    }

    [Fact]
    public void Editing_a_value_persists_and_reloads()
    {
        var path = TempPath();
        try
        {
            var vm = new ArubaSettingsViewModel(path)
            {
                Domain = "frUNINA",
                Endpoint = "https://arss-unina.arubapec.it/ArubaSignService/ArubaSignService"
            };

            var reloaded = new ArubaSettingsViewModel(path);
            Assert.Equal("frUNINA", reloaded.Domain);
            Assert.Equal("https://arss-unina.arubapec.it/ArubaSignService/ArubaSignService", reloaded.Endpoint);
            Assert.Equal("frUNINA", vm.Domain);
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public void Http_endpoint_is_flagged_insecure()
    {
        var path = TempPath();
        var vm = new ArubaSettingsViewModel(path)
        {
            Endpoint = "http://10.0.0.5:8080/ArubaSignService/ArubaSignService"
        };

        Assert.True(vm.IsInsecure);
    }

    [Fact]
    public void Login_view_collects_only_credentials()
    {
        var vm = new ArubaLoginViewModel
        {
            Username = "user",
            Password = "secret"
        };

        var options = vm.GetOptions();
        Assert.Equal("user", options["username"]);
        Assert.Equal("secret", options["password"]);
        Assert.False(options.ContainsKey("otp"));
        Assert.False(options.ContainsKey("base-url"));
        Assert.False(options.ContainsKey("domain"));
    }

    private static string TempPath()
        => Path.Combine(Path.GetTempPath(), "p7m-aruba-vm-" + Guid.NewGuid().ToString("N"), "aruba-sign.json");

    private static void Delete(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (dir is not null && Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }
}
