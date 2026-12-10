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

        Assert.Single(vm.Endpoints);
        Assert.Single(vm.Accounts);
        Assert.Equal(ArubaOptions.DefaultBaseUrl, vm.SelectedEndpoint!.BaseUrl);
        Assert.Equal(ArubaOptions.DefaultDomain, vm.SelectedAccount!.Domain);
        Assert.Equal(ArubaOptions.DefaultCertId, vm.SelectedAccount.CertId);
        Assert.Equal(ArubaOptions.DefaultTypeHsm, vm.SelectedAccount.TypeHsm);
        Assert.Equal(string.Empty, vm.SelectedEndpoint.Server2);
        Assert.False(vm.IsEndpointInsecure);
        Assert.True(vm.SelectedAccount.OtpRequired);
    }

    [Fact]
    public void Editing_a_value_persists_and_reloads()
    {
        var path = TempPath();
        try
        {
            var vm = new ArubaSettingsViewModel(path);
            vm.SelectedAccount!.Domain = "frUNINA";
            vm.SelectedEndpoint!.BaseUrl = "https://arss-unina.arubapec.it/ArubaSignService/ArubaSignService";

            var reloaded = new ArubaSettingsViewModel(path);
            Assert.Equal("frUNINA", reloaded.SelectedAccount!.Domain);
            Assert.Equal("https://arss-unina.arubapec.it/ArubaSignService/ArubaSignService", reloaded.SelectedEndpoint!.BaseUrl);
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
        var vm = new ArubaSettingsViewModel(path);
        vm.SelectedEndpoint!.BaseUrl = "http://10.0.0.5:8080/ArubaSignService/ArubaSignService";

        Assert.True(vm.IsEndpointInsecure);
    }

    [Fact]
    public void Add_account_persists_and_can_be_selected_as_default()
    {
        var path = TempPath();
        try
        {
            var vm = new ArubaSettingsViewModel(path);
            vm.AddAccountCommand.Execute(null);
            vm.SelectedAccount!.Name = "Company";
            vm.SelectedAccount.Username = "svc";
            vm.SelectedAccount.OtpRequired = false;
            vm.IsDefaultAccount = true;

            var reloaded = new ArubaSettingsViewModel(path);
            Assert.Equal(2, reloaded.Accounts.Count);
            Assert.Equal("Company", reloaded.SelectedAccount!.Name);
            Assert.Equal("svc", reloaded.SelectedAccount.Username);
            Assert.False(reloaded.SelectedAccount.OtpRequired);
            Assert.True(reloaded.IsDefaultAccount);
        }
        finally { Delete(path); }
    }

    [Fact]
    public void Login_view_collects_account_and_credentials_only()
    {
        var path = TempPath();
        try
        {
            ArubaSettingsStore.Save(new ArubaSettingsDocument
            {
                Endpoints = [new ArubaEndpointSettings { Id = "e1", Name = "E", BaseUrl = ArubaOptions.DefaultBaseUrl, TimeoutSeconds = 60 }],
                Accounts = [new ArubaAccountSettings { Id = "a1", Name = "A", EndpointId = "e1", Username = "saved", Domain = "firma", CertId = "AS0", TypeHsm = "COSIGN", OtpRequired = true }],
                DefaultAccountId = "a1"
            }, path);

            var vm = new ArubaLoginViewModel(path);
            Assert.Equal("saved", vm.Username);
            vm.Password = "secret";

            var options = vm.GetOptions();
            Assert.Equal("a1", options["account"]);
            Assert.Equal("saved", options["username"]);
            Assert.Equal("secret", options["password"]);
            Assert.False(options.ContainsKey("otp"));
            Assert.False(options.ContainsKey("base-url"));
            Assert.False(options.ContainsKey("domain"));
        }
        finally { Delete(path); }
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
