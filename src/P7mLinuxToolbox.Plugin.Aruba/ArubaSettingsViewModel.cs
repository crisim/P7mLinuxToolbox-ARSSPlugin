// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using CommunityToolkit.Mvvm.ComponentModel;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Config-page view model for the non-secret ArubaSignService connection settings.</summary>
/// <remarks>Consumer defaults are pre-filled; business tenants change endpoint and domain. Values
/// are persisted by the plugin (never credentials or OTPs) and merged into the connection options
/// at sign time, with explicit <c>--plugin-opt</c> values taking precedence.</remarks>
public sealed class ArubaSettingsViewModel : ObservableObject
{
    private readonly string? _settingsPath;
    private string _endpoint;
    private string _domain;
    private string _server2;
    private string _certId;
    private string _typeHsm;

    public ArubaSettingsViewModel()
        : this(null)
    {
    }

    internal ArubaSettingsViewModel(string? settingsPath)
    {
        _settingsPath = settingsPath;
        var settings = ArubaSettingsStore.Load(settingsPath);
        _endpoint = settings.BaseUrl ?? ArubaOptions.DefaultBaseUrl;
        _domain = settings.Domain ?? ArubaOptions.DefaultDomain;
        _server2 = settings.Server2 ?? string.Empty;
        _certId = settings.CertId ?? ArubaOptions.DefaultCertId;
        _typeHsm = settings.TypeHsm ?? ArubaOptions.DefaultTypeHsm;
    }

    public string Endpoint
    {
        get => _endpoint;
        set
        {
            if (SetProperty(ref _endpoint, value))
            {
                OnPropertyChanged(nameof(IsInsecure));
                Persist();
            }
        }
    }

    public string Domain
    {
        get => _domain;
        set
        {
            if (SetProperty(ref _domain, value))
                Persist();
        }
    }

    public string Server2
    {
        get => _server2;
        set
        {
            if (SetProperty(ref _server2, value))
                Persist();
        }
    }

    public string CertId
    {
        get => _certId;
        set
        {
            if (SetProperty(ref _certId, value))
                Persist();
        }
    }

    public string TypeHsm
    {
        get => _typeHsm;
        set
        {
            if (SetProperty(ref _typeHsm, value))
                Persist();
        }
    }

    /// <summary>True when the configured endpoint would send credentials over plain HTTP.</summary>
    public bool IsInsecure => Endpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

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
