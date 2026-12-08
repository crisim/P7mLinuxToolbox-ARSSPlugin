// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using CommunityToolkit.Mvvm.ComponentModel;
using P7mLinuxToolbox.Core.Abstractions;
using P7mLinuxToolbox.Core.Localization;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Sign-time view model: only the Aruba account credentials.</summary>
/// <remarks>Endpoint, domain, certificate and HSM type live on the Config page
/// (<see cref="ArubaSettingsViewModel"/>). The OTP is not collected here either: it is requested
/// inside the signer, at signing time, so it cannot expire while the form sits open.</remarks>
public sealed partial class ArubaLoginViewModel : ObservableObject, IPluginOptionsSource
{
    public ArubaLoginViewModel()
        : this(new PluginLocalizer(
            PluginLocalizer.PluginDirectory(typeof(ArubaLoginViewModel).Assembly),
            ["en", "it"]))
    {
    }

    internal ArubaLoginViewModel(PluginLocalizer localizer)
    {
        Localizer = localizer;
        Localizer.PropertyChanged += (_, _) => OnPropertyChanged(string.Empty);
    }

    public PluginLocalizer Localizer { get; }

    public string Title => Localizer["PluginAruba_LoginTitle"];
    public string Hint => Localizer["PluginAruba_LoginHint"];
    public string UsernameLabel => Localizer["PluginAruba_Username"];
    public string PasswordLabel => Localizer["PluginAruba_Password"];

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    public IReadOnlyDictionary<string, string?> GetOptions() => new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
    {
        ["username"] = Username,
        ["password"] = Password
    };
}
