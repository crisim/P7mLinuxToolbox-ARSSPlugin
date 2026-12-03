// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Non-secret connection settings persisted by the plugin and edited on the host Config page.</summary>
/// <remarks>Credentials and OTP are deliberately absent: username/password come from the sign-time
/// view, the OTP is requested at sign time. Explicit options (CLI <c>--plugin-opt</c>) override these
/// values; values absent here fall back to the consumer defaults in <see cref="ArubaOptions"/>.</remarks>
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
