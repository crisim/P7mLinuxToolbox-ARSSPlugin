// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using CommunityToolkit.Mvvm.ComponentModel;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Config-page view model for the non-secret ArubaSignService connection settings.</summary>
/// <remarks>Consumer defaults are pre-filled; business tenants change endpoint and domain. Values
/// are persisted by the plugin (never credentials or OTPs) and merged into the connection options
/// at sign time, with explicit <c>--plugin-opt</c> values taking precedence.</remarks>
public sealed partial class ArubaSettingsViewModel : ObservableObject
{
    private readonly string? _settingsPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInsecure))]
    private string _endpoint;

    [ObservableProperty]
    private string _domain;

    [ObservableProperty]
    private string _server2;

    [ObservableProperty]
    private string _certId;

    [ObservableProperty]
    private string _typeHsm;

    public ArubaSettingsViewModel()
        : this(null)
    {
    }

    internal ArubaSettingsViewModel(string? settingsPath)
    {
        _settingsPath = settingsPath;
        var settings = ArubaSettingsStore.Load(settingsPath);
        // Assign the backing fields directly so loading does not persist the file again.
        _endpoint = settings.BaseUrl ?? ArubaOptions.DefaultBaseUrl;
        _domain = settings.Domain ?? ArubaOptions.DefaultDomain;
        _server2 = settings.Server2 ?? string.Empty;
        _certId = settings.CertId ?? ArubaOptions.DefaultCertId;
        _typeHsm = settings.TypeHsm ?? ArubaOptions.DefaultTypeHsm;
    }

    /// <summary>True when the configured endpoint would send credentials over plain HTTP.</summary>
    public bool IsInsecure => Endpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

    partial void OnEndpointChanged(string value) => Persist();

    partial void OnDomainChanged(string value) => Persist();

    partial void OnServer2Changed(string value) => Persist();

    partial void OnCertIdChanged(string value) => Persist();

    partial void OnTypeHsmChanged(string value) => Persist();

    private void Persist() => ArubaSettingsStore.Save(
        new ArubaSettings
        {
            BaseUrl = Endpoint,
            Domain = Domain,
            Server2 = Server2,
            CertId = CertId,
            TypeHsm = TypeHsm
        },
        _settingsPath);
}
