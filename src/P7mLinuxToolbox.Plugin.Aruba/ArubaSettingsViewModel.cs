// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using P7mLinuxToolbox.Core.Localization;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Config-page view model for non-secret ArubaSignService settings (endpoints + accounts).</summary>
/// <remarks>Credentials and OTP are never persisted. Explicit <c>--plugin-opt</c> values override saved values.</remarks>
public sealed partial class ArubaSettingsViewModel : ObservableObject
{
    private readonly string? _settingsPath;
    private bool _loading;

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
        Load(ArubaSettingsStore.Load(settingsPath));
    }

    public PluginLocalizer Localizer { get; }

    public ObservableCollection<EndpointEditor> Endpoints { get; } = [];
    public ObservableCollection<AccountEditor> Accounts { get; } = [];

    [ObservableProperty] private EndpointEditor? _selectedEndpoint;
    [ObservableProperty] private AccountEditor? _selectedAccount;
    [ObservableProperty] private bool _isDefaultAccount;

    public string AccountsHeader => Localizer["PluginAruba_Accounts"];
    public string EndpointsHeader => Localizer["PluginAruba_Endpoints"];
    public string AccountLabel => Localizer["PluginAruba_Account"];
    public string NameLabel => Localizer["PluginAruba_Name"];
    public string EndpointLabel => Localizer["PluginAruba_Endpoint"];
    public string EndpointNameLabel => Localizer["PluginAruba_EndpointName"];
    public string EndpointUrlLabel => Localizer["PluginAruba_EndpointUrl"];
    public string EndpointPlaceholder => Localizer["PluginAruba_EndpointPlaceholder"];
    public string Server2Label => Localizer["PluginAruba_Server2"];
    public string Server2Placeholder => Localizer["PluginAruba_Server2Placeholder"];
    public string TimeoutLabel => Localizer["PluginAruba_TimeoutSeconds"];
    public string DomainLabel => Localizer["PluginAruba_Domain"];
    public string DomainPlaceholder => Localizer["PluginAruba_DomainPlaceholder"];
    public string CertIdLabel => Localizer["PluginAruba_CertId"];
    public string CertIdPlaceholder => Localizer["PluginAruba_CertIdPlaceholder"];
    public string TypeHsmLabel => Localizer["PluginAruba_TypeHsm"];
    public string TypeHsmPlaceholder => Localizer["PluginAruba_TypeHsmPlaceholder"];
    public string UsernameLabel => Localizer["PluginAruba_Username"];
    public string OtpRequiredLabel => Localizer["PluginAruba_OtpRequired"];
    public string DefaultAccountLabel => Localizer["PluginAruba_DefaultAccount"];
    public string AddAccountLabel => Localizer["PluginAruba_AddAccount"];
    public string RemoveAccountLabel => Localizer["PluginAruba_RemoveAccount"];
    public string AddEndpointLabel => Localizer["PluginAruba_AddEndpoint"];
    public string RemoveEndpointLabel => Localizer["PluginAruba_RemoveEndpoint"];
    public string HttpWarning => Localizer["PluginAruba_HttpWarning"];
    public string SecretsNote => Localizer["PluginAruba_SecretsNote"];

    public bool IsEndpointInsecure => SelectedEndpoint?.BaseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == true
        || SelectedEndpoint?.Server2.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == true;

    private void Load(ArubaSettingsDocument document)
    {
        _loading = true;
        try
        {
            Endpoints.Clear();
            foreach (var e in document.Endpoints)
                Endpoints.Add(new EndpointEditor(e, Persist));
            Accounts.Clear();
            foreach (var a in document.Accounts)
                Accounts.Add(new AccountEditor(a, Persist));
            foreach (var account in Accounts)
                account.EndpointChoices = Endpoints;

            SelectedEndpoint = Endpoints.FirstOrDefault();
            SelectedAccount = Accounts.FirstOrDefault(a => string.Equals(a.Id, document.DefaultAccountId, StringComparison.OrdinalIgnoreCase))
                ?? Accounts.FirstOrDefault();
            IsDefaultAccount = SelectedAccount is not null && string.Equals(SelectedAccount.Id, document.DefaultAccountId, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            _loading = false;
        }
        OnPropertyChanged(nameof(IsEndpointInsecure));
    }

    partial void OnSelectedEndpointChanged(EndpointEditor? value) => OnPropertyChanged(nameof(IsEndpointInsecure));
    partial void OnSelectedAccountChanged(AccountEditor? value)
    {
        var doc = ArubaSettingsStore.Load(_settingsPath).Normalize();
        IsDefaultAccount = value is not null && string.Equals(value.Id, doc.DefaultAccountId, StringComparison.OrdinalIgnoreCase);
    }
    partial void OnIsDefaultAccountChanged(bool value)
    {
        if (_loading || SelectedAccount is null || !value) return;
        Persist();
    }

    [RelayCommand]
    private void AddEndpoint()
    {
        var e = new EndpointEditor(new ArubaEndpointSettings { Id = Guid.NewGuid().ToString("N"), Name = "Endpoint", BaseUrl = ArubaOptions.DefaultBaseUrl, TimeoutSeconds = 60 }, Persist);
        Endpoints.Add(e);
        foreach (var a in Accounts) a.EndpointChoices = Endpoints;
        SelectedEndpoint = e;
        Persist();
    }

    [RelayCommand]
    private void RemoveEndpoint()
    {
        if (SelectedEndpoint is null || Endpoints.Count <= 1) return;
        var toRemove = SelectedEndpoint;
        var fallback = Endpoints.First(e => e != toRemove);
        foreach (var account in Accounts.Where(a => a.EndpointId == toRemove.Id))
            account.EndpointId = fallback.Id;
        Endpoints.Remove(toRemove);
        SelectedEndpoint = fallback;
        foreach (var a in Accounts) a.EndpointChoices = Endpoints;
        Persist();
    }

    [RelayCommand]
    private void AddAccount()
    {
        var endpointId = SelectedEndpoint?.Id ?? Endpoints.FirstOrDefault()?.Id ?? "default-endpoint";
        var a = new AccountEditor(new ArubaAccountSettings { Id = Guid.NewGuid().ToString("N"), Name = "Account", EndpointId = endpointId, Domain = ArubaOptions.DefaultDomain, CertId = ArubaOptions.DefaultCertId, TypeHsm = ArubaOptions.DefaultTypeHsm, OtpRequired = true }, Persist)
        {
            EndpointChoices = Endpoints
        };
        Accounts.Add(a);
        SelectedAccount = a;
        Persist();
    }

    [RelayCommand]
    private void RemoveAccount()
    {
        if (SelectedAccount is null || Accounts.Count <= 1) return;
        var toRemove = SelectedAccount;
        Accounts.Remove(toRemove);
        SelectedAccount = Accounts.FirstOrDefault();
        Persist();
    }

    private void Persist()
    {
        if (_loading) return;
        OnPropertyChanged(nameof(IsEndpointInsecure));
        var doc = new ArubaSettingsDocument
        {
            Version = ArubaSettingsDocument.CurrentVersion,
            DefaultAccountId = IsDefaultAccount && SelectedAccount is not null
                ? SelectedAccount.Id
                : ArubaSettingsStore.Load(_settingsPath).Normalize().DefaultAccountId,
            Endpoints = Endpoints.Select(e => e.ToModel()).ToList(),
            Accounts = Accounts.Select(a => a.ToModel()).ToList()
        }.Normalize();
        if (IsDefaultAccount && SelectedAccount is not null)
            doc = doc with { DefaultAccountId = SelectedAccount.Id };
        ArubaSettingsStore.Save(doc.Normalize(), _settingsPath);
    }
}

public sealed partial class EndpointEditor : ObservableObject
{
    private readonly Action _persist;
    internal EndpointEditor(ArubaEndpointSettings model, Action persist)
    {
        _persist = persist;
        Id = model.Id;
        _name = model.Name;
        _baseUrl = model.BaseUrl ?? ArubaOptions.DefaultBaseUrl;
        _server2 = model.Server2 ?? string.Empty;
        _timeoutSeconds = model.TimeoutSeconds;
    }

    public string Id { get; }
    [ObservableProperty] private string _name;
    [ObservableProperty] private string _baseUrl;
    [ObservableProperty] private string _server2;
    [ObservableProperty] private int _timeoutSeconds;

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Id : Name;
    partial void OnNameChanged(string value) { OnPropertyChanged(nameof(DisplayName)); _persist(); }
    partial void OnBaseUrlChanged(string value) => _persist();
    partial void OnServer2Changed(string value) => _persist();
    partial void OnTimeoutSecondsChanged(int value) => _persist();
    internal ArubaEndpointSettings ToModel() => new() { Id = Id, Name = Name, BaseUrl = BaseUrl, Server2 = Server2, TimeoutSeconds = TimeoutSeconds };
    public override string ToString() => DisplayName;
}

public sealed partial class AccountEditor : ObservableObject
{
    private readonly Action _persist;
    internal AccountEditor(ArubaAccountSettings model, Action persist)
    {
        _persist = persist;
        Id = model.Id;
        _name = model.Name;
        _endpointId = model.EndpointId;
        _username = model.Username ?? string.Empty;
        _domain = model.Domain ?? ArubaOptions.DefaultDomain;
        _certId = model.CertId ?? ArubaOptions.DefaultCertId;
        _typeHsm = model.TypeHsm ?? ArubaOptions.DefaultTypeHsm;
        _otpRequired = model.OtpRequired;
    }

    public string Id { get; }
    [ObservableProperty] private string _name;
    [ObservableProperty] private string _endpointId;
    [ObservableProperty] private string _username;
    [ObservableProperty] private string _domain;
    [ObservableProperty] private string _certId;
    [ObservableProperty] private string _typeHsm;
    [ObservableProperty] private bool _otpRequired;
    [ObservableProperty] private IReadOnlyList<EndpointEditor> _endpointChoices = [];

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Id : Name;
    partial void OnNameChanged(string value) { OnPropertyChanged(nameof(DisplayName)); _persist(); }
    partial void OnEndpointIdChanged(string value) => _persist();
    partial void OnUsernameChanged(string value) => _persist();
    partial void OnDomainChanged(string value) => _persist();
    partial void OnCertIdChanged(string value) => _persist();
    partial void OnTypeHsmChanged(string value) => _persist();
    partial void OnOtpRequiredChanged(bool value) => _persist();
    internal ArubaAccountSettings ToModel() => new() { Id = Id, Name = Name, EndpointId = EndpointId, Username = Username, Domain = Domain, CertId = CertId, TypeHsm = TypeHsm, OtpRequired = OtpRequired };
    public override string ToString() => DisplayName;
}
