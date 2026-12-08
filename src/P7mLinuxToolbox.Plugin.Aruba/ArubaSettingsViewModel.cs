// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using CommunityToolkit.Mvvm.ComponentModel;
using P7mLinuxToolbox.Core.Localization;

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
        : this(settingsPath, new PluginLocalizer(
            PluginLocalizer.PluginDirectory(typeof(ArubaSettingsViewModel).Assembly),
            ["en", "it"]))
    {
    }

    internal ArubaSettingsViewModel(string? settingsPath, PluginLocalizer localizer)
    {
        _settingsPath = settingsPath;
        Localizer = localizer;
        Localizer.PropertyChanged += (_, _) => OnPropertyChanged(string.Empty);
        var settings = ArubaSettingsStore.Load(settingsPath);
        // Assign the backing fields directly so loading does not persist the file again.
        _endpoint = settings.BaseUrl ?? ArubaOptions.DefaultBaseUrl;
        _domain = settings.Domain ?? ArubaOptions.DefaultDomain;
        _server2 = settings.Server2 ?? string.Empty;
        _certId = settings.CertId ?? ArubaOptions.DefaultCertId;
        _typeHsm = settings.TypeHsm ?? ArubaOptions.DefaultTypeHsm;
    }

    public PluginLocalizer Localizer { get; }

    public string EndpointLabel => Localizer["PluginAruba_Endpoint"];
    public string EndpointPlaceholder => Localizer["PluginAruba_EndpointPlaceholder"];
    public string Server2Label => Localizer["PluginAruba_Server2"];
    public string Server2Placeholder => Localizer["PluginAruba_Server2Placeholder"];
    public string DomainLabel => Localizer["PluginAruba_Domain"];
    public string DomainPlaceholder => Localizer["PluginAruba_DomainPlaceholder"];
    public string CertIdLabel => Localizer["PluginAruba_CertId"];
    public string CertIdPlaceholder => Localizer["PluginAruba_CertIdPlaceholder"];
    public string TypeHsmLabel => Localizer["PluginAruba_TypeHsm"];
    public string TypeHsmPlaceholder => Localizer["PluginAruba_TypeHsmPlaceholder"];
    public string HttpWarning => Localizer["PluginAruba_HttpWarning"];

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
