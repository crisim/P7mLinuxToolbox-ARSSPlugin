// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Globalization;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Versioned, non-secret plugin settings (endpoints + accounts). Passwords/OTPs are never stored.</summary>
internal sealed record ArubaSettingsDocument
{
    public const int CurrentVersion = 2;

    public int Version { get; init; } = CurrentVersion;

    public string? DefaultAccountId { get; init; }

    public IReadOnlyList<ArubaEndpointSettings> Endpoints { get; init; } = [];

    public IReadOnlyList<ArubaAccountSettings> Accounts { get; init; } = [];

    public static ArubaSettingsDocument CreateDefault() => FromLegacy(ArubaSettings.Default);

    /// <summary>Builds a v2 document from a legacy flat settings object (single endpoint + single default account).</summary>
    public static ArubaSettingsDocument FromLegacy(ArubaSettings legacy)
    {
        legacy ??= ArubaSettings.Default;
        var endpoint = new ArubaEndpointSettings
        {
            Id = "default-endpoint",
            Name = "Aruba",
            BaseUrl = legacy.BaseUrl ?? ArubaOptions.DefaultBaseUrl,
            Server2 = legacy.Server2,
            TimeoutSeconds = (int)ArubaOptions.DefaultTimeout.TotalSeconds
        };
        var account = new ArubaAccountSettings
        {
            Id = "default",
            Name = "Default",
            EndpointId = endpoint.Id,
            Username = string.Empty,
            Domain = legacy.Domain ?? ArubaOptions.DefaultDomain,
            CertId = legacy.CertId ?? ArubaOptions.DefaultCertId,
            TypeHsm = legacy.TypeHsm ?? ArubaOptions.DefaultTypeHsm,
            OtpRequired = true
        };
        return new ArubaSettingsDocument
        {
            Version = CurrentVersion,
            DefaultAccountId = account.Id,
            Endpoints = [endpoint],
            Accounts = [account]
        };
    }

    public ArubaSettingsDocument Normalize()
    {
        var endpoints = Endpoints
            .Where(e => e is not null)
            .Select((e, i) => e.Normalize(i))
            .ToList();
        if (endpoints.Count == 0)
            endpoints.Add(CreateDefault().Endpoints[0]);

        var endpointIds = new HashSet<string>(endpoints.Select(e => e.Id), StringComparer.OrdinalIgnoreCase);
        var defaultEndpointId = endpoints[0].Id;

        var accounts = Accounts
            .Where(a => a is not null)
            .Select((a, i) =>
            {
                var normalized = a.Normalize(i);
                if (!endpointIds.Contains(normalized.EndpointId))
                    normalized = normalized with { EndpointId = defaultEndpointId };
                return normalized;
            })
            .ToList();
        if (accounts.Count == 0)
        {
            var d = CreateDefault();
            accounts.Add(d.Accounts[0] with { EndpointId = defaultEndpointId });
        }

        var accountIds = new HashSet<string>(accounts.Select(a => a.Id), StringComparer.OrdinalIgnoreCase);
        var defaultAccountId = !string.IsNullOrWhiteSpace(DefaultAccountId) && accountIds.Contains(DefaultAccountId)
            ? accounts.First(a => string.Equals(a.Id, DefaultAccountId, StringComparison.OrdinalIgnoreCase)).Id
            : accounts[0].Id;

        return this with
        {
            Version = CurrentVersion,
            DefaultAccountId = defaultAccountId,
            Endpoints = endpoints,
            Accounts = accounts
        };
    }

    public ArubaAccountSettings ResolveAccount(string? accountSelector)
    {
        var doc = Normalize();
        if (string.IsNullOrWhiteSpace(accountSelector))
            return doc.Accounts.First(a => string.Equals(a.Id, doc.DefaultAccountId, StringComparison.OrdinalIgnoreCase));

        var selector = accountSelector.Trim();
        return doc.Accounts.FirstOrDefault(a => string.Equals(a.Id, selector, StringComparison.OrdinalIgnoreCase))
            ?? doc.Accounts.FirstOrDefault(a => string.Equals(a.Name, selector, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Unknown Aruba account '{selector}'.", "options");
    }

    public ArubaEndpointSettings ResolveEndpoint(string endpointId)
    {
        var doc = Normalize();
        return doc.Endpoints.FirstOrDefault(e => string.Equals(e.Id, endpointId, StringComparison.OrdinalIgnoreCase))
            ?? doc.Endpoints[0];
    }

    /// <summary>Flattens selected account+endpoint into the key names accepted by <see cref="ArubaOptions.Parse"/>.</summary>
    public IReadOnlyDictionary<string, string?> ToOptions(string? accountSelector = null)
    {
        var doc = Normalize();
        var account = doc.ResolveAccount(accountSelector);
        var endpoint = doc.ResolveEndpoint(account.EndpointId);

        var options = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        Add(options, "account", account.Id);
        Add(options, "base-url", endpoint.BaseUrl);
        Add(options, "server2", endpoint.Server2);
        Add(options, "timeout-seconds", endpoint.TimeoutSeconds.ToString(CultureInfo.InvariantCulture));
        Add(options, "domain", account.Domain);
        Add(options, "cert-id", account.CertId);
        Add(options, "type-hsm", account.TypeHsm);
        Add(options, "username", account.Username);
        // Password/OTP intentionally absent.
        options["otp-required"] = account.OtpRequired ? "true" : "false";
        return options;
    }

    private static void Add(Dictionary<string, string?> options, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            options[key] = value.Trim();
    }
}

internal sealed record ArubaEndpointSettings
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? BaseUrl { get; init; }
    public string? Server2 { get; init; }
    public int TimeoutSeconds { get; init; } = 60;

    public ArubaEndpointSettings Normalize(int index)
    {
        var id = string.IsNullOrWhiteSpace(Id) ? $"endpoint-{index + 1}" : Id.Trim();
        var name = string.IsNullOrWhiteSpace(Name) ? id : Name.Trim();
        var baseUrl = string.IsNullOrWhiteSpace(BaseUrl) ? ArubaOptions.DefaultBaseUrl : BaseUrl.Trim();
        var server2 = string.IsNullOrWhiteSpace(Server2) ? null : Server2.Trim();
        var timeout = TimeoutSeconds <= 0 ? (int)ArubaOptions.DefaultTimeout.TotalSeconds : Math.Clamp(TimeoutSeconds, 5, 600);
        return this with { Id = id, Name = name, BaseUrl = baseUrl, Server2 = server2, TimeoutSeconds = timeout };
    }
}

internal sealed record ArubaAccountSettings
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string EndpointId { get; init; } = string.Empty;
    public string? Username { get; init; }
    public string? Domain { get; init; }
    public string? CertId { get; init; }
    public string? TypeHsm { get; init; }
    public bool OtpRequired { get; init; } = true;

    public ArubaAccountSettings Normalize(int index)
    {
        var id = string.IsNullOrWhiteSpace(Id) ? $"account-{index + 1}" : Id.Trim();
        var name = string.IsNullOrWhiteSpace(Name) ? id : Name.Trim();
        var endpointId = string.IsNullOrWhiteSpace(EndpointId) ? "default-endpoint" : EndpointId.Trim();
        return this with
        {
            Id = id,
            Name = name,
            EndpointId = endpointId,
            Username = string.IsNullOrWhiteSpace(Username) ? string.Empty : Username.Trim(),
            Domain = string.IsNullOrWhiteSpace(Domain) ? ArubaOptions.DefaultDomain : Domain.Trim(),
            CertId = string.IsNullOrWhiteSpace(CertId) ? ArubaOptions.DefaultCertId : CertId.Trim(),
            TypeHsm = string.IsNullOrWhiteSpace(TypeHsm) ? ArubaOptions.DefaultTypeHsm : TypeHsm.Trim()
        };
    }
}

/// <summary>Legacy flat settings (v1) kept for migration/compat.</summary>
internal sealed record ArubaSettings
{
    public string? BaseUrl { get; init; }

    public string? Server2 { get; init; }

    public string? Domain { get; init; }

    public string? CertId { get; init; }

    public string? TypeHsm { get; init; }

    public static ArubaSettings Default => new()
    {
        BaseUrl = ArubaOptions.DefaultBaseUrl,
        Domain = ArubaOptions.DefaultDomain,
        CertId = ArubaOptions.DefaultCertId,
        TypeHsm = ArubaOptions.DefaultTypeHsm
    };

    /// <summary>Flattens the settings into the key names accepted by <see cref="ArubaOptions.Parse"/>.</summary>
    public IReadOnlyDictionary<string, string?> ToOptions()
    {
        var options = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        Add("base-url", BaseUrl);
        Add("server2", Server2);
        Add("domain", Domain);
        Add("cert-id", CertId);
        Add("type-hsm", TypeHsm);
        return options;

        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                options[key] = value.Trim();
        }
    }
}
