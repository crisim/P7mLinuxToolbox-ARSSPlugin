// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using CommunityToolkit.Mvvm.ComponentModel;
using P7mLinuxToolbox.Core.Abstractions;
using P7mLinuxToolbox.Core.Localization;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Sign-time view model: account selection + Aruba credentials.</summary>
/// <remarks>Endpoint/domain/cert/HSM are stored per account in config. The OTP is not collected here:
/// it is requested inside the signer at signing time, so it cannot expire while the form sits open.</remarks>
public sealed partial class ArubaLoginViewModel : ObservableObject, IPluginOptionsSource
{
    private readonly string? _settingsPath;

    public ArubaLoginViewModel()
        : this(null)
    {
    }

    internal ArubaLoginViewModel(string? settingsPath)
        : this(settingsPath, new PluginLocalizer(
            PluginLocalizer.PluginDirectory(typeof(ArubaLoginViewModel).Assembly),
            ["en", "it"]))
    {
    }

    internal ArubaLoginViewModel(string? settingsPath, PluginLocalizer localizer)
    {
        _settingsPath = settingsPath;
        Localizer = localizer;
        Localizer.PropertyChanged += (_, _) => OnPropertyChanged(string.Empty);
        ReloadAccounts();
    }

    public PluginLocalizer Localizer { get; }

    public string Title => Localizer["PluginAruba_LoginTitle"];
    public string Hint => Localizer["PluginAruba_LoginHint"];
    public string AccountLabel => Localizer["PluginAruba_Account"];
    public string UsernameLabel => Localizer["PluginAruba_Username"];
    public string PasswordLabel => Localizer["PluginAruba_Password"];

    public IReadOnlyList<ArubaAccountChoice> Accounts { get; private set; } = [];

    [ObservableProperty]
    private ArubaAccountChoice? _selectedAccount;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    public void ReloadAccounts()
    {
        var doc = ArubaSettingsStore.Load(_settingsPath).Normalize();
        Accounts = doc.Accounts.Select(a => new ArubaAccountChoice(a.Id, a.Name, a.Username ?? string.Empty)).ToList();
        OnPropertyChanged(nameof(Accounts));
        SelectedAccount = Accounts.FirstOrDefault(a => string.Equals(a.Id, doc.DefaultAccountId, StringComparison.OrdinalIgnoreCase))
            ?? Accounts.FirstOrDefault();
    }

    partial void OnSelectedAccountChanged(ArubaAccountChoice? value)
    {
        if (value is not null)
            Username = value.Username;
    }

    public IReadOnlyDictionary<string, string?> GetOptions()
    {
        var options = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["username"] = Username,
            ["password"] = Password
        };
        if (SelectedAccount is not null)
            options["account"] = SelectedAccount.Id;
        return options;
    }
}

public sealed record ArubaAccountChoice(string Id, string Name, string Username)
{
    public override string ToString() => Name;
}
