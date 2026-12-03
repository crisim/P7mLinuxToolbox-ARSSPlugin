// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.ComponentModel;
using System.Runtime.CompilerServices;
using P7mLinuxToolbox.Core.Abstractions;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Sign-time view model: only the Aruba account credentials.</summary>
/// <remarks>Endpoint, domain, certificate and HSM type live on the Config page
/// (<see cref="ArubaSettingsViewModel"/>). The OTP is not collected here either: it is requested
/// inside the signer, at signing time, so it cannot expire while the form sits open.</remarks>
public sealed class ArubaLoginViewModel : INotifyPropertyChanged, IPluginOptionsSource
{
    private string _username = string.Empty;
    private string _password = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Username
    {
        get => _username;
        set => Set(ref _username, value);
    }

    public string Password
    {
        get => _password;
        set => Set(ref _password, value);
    }

    public IReadOnlyDictionary<string, string?> GetOptions() => new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
    {
        ["username"] = Username,
        ["password"] = Password
    };

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
}
