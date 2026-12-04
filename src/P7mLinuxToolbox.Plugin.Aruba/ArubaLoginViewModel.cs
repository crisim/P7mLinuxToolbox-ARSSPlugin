// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using CommunityToolkit.Mvvm.ComponentModel;
using P7mLinuxToolbox.Core.Abstractions;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Sign-time view model: only the Aruba account credentials.</summary>
/// <remarks>Endpoint, domain, certificate and HSM type live on the Config page
/// (<see cref="ArubaSettingsViewModel"/>). The OTP is not collected here either: it is requested
/// inside the signer, at signing time, so it cannot expire while the form sits open.</remarks>
public sealed class ArubaLoginViewModel : ObservableObject, IPluginOptionsSource
{
    private string _username = string.Empty;
    private string _password = string.Empty;

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    public IReadOnlyDictionary<string, string?> GetOptions() => new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
    {
        ["username"] = Username,
        ["password"] = Password
    };
}
