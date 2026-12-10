// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Globalization;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Validated connection and credential options for an ArubaSignService account.</summary>
/// <remarks>
/// Consumer defaults target the standard pec.it remote-signature product: production endpoint,
/// domain <c>firma</c>, certificate id <c>AS0</c>. Business tenants override <c>base-url</c> and
/// <c>domain</c> (and, if needed, <c>server2</c>) without a different build.
/// </remarks>
internal sealed record ArubaOptions
{
    public const string DefaultBaseUrl = "https://arss.arubapec.it/ArubaSignService/ArubaSignService";
    public const string DefaultDomain = "firma";
    public const string DefaultCertId = "AS0";
    public const string DefaultTypeHsm = "COSIGN";
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

    public required Uri BaseUri { get; init; }

    public Uri? SecondaryUri { get; init; }

    public required string Domain { get; init; }

    public required string CertId { get; init; }

    /// <summary>Whether the caller chose a non-default certificate id.</summary>
    public bool CertIdExplicit =>
        !string.Equals(CertId, DefaultCertId, StringComparison.OrdinalIgnoreCase);

    public required string TypeHsm { get; init; }

    public required string Username { get; init; }

    public required string Password { get; init; }

    /// <summary>Optional OTP for non-interactive callers (CLI <c>--plugin-opt otp=...</c>).</summary>
    public string? Otp { get; init; }

    /// <summary>When true (default) the account requires an OTP at sign time unless an explicit OTP is passed.</summary>
    public bool OtpRequired { get; init; } = true;

    /// <summary>Resolved account id/name (diagnostics/selection), if provided.</summary>
    public string? Account { get; init; }

    public TimeSpan Timeout { get; init; } = DefaultTimeout;

    public bool IsInsecure =>
        BaseUri.Scheme == Uri.UriSchemeHttp || SecondaryUri?.Scheme == Uri.UriSchemeHttp;

    public static ArubaOptions Parse(IReadOnlyDictionary<string, string?> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var endpoint = NormalizeEndpoint(Get(options, "base-url", "endpoint", "url"));
        if (endpoint.Length == 0)
            endpoint = DefaultBaseUrl;
        var baseUri = CreateUri(endpoint, "base-url");

        var secondaryRaw = NormalizeEndpoint(Get(options, "server2", "secondary-url"));
        var secondaryUri = secondaryRaw.Length == 0 ? null : CreateUri(secondaryRaw, "server2");

        var domain = Get(options, "domain", "type-otp-auth")?.Trim();
        if (string.IsNullOrEmpty(domain))
            domain = DefaultDomain;

        var certIdRaw = Get(options, "cert-id", "certid", "certID")?.Trim();
        var certId = string.IsNullOrEmpty(certIdRaw) ? DefaultCertId : certIdRaw;

        var typeHsm = Get(options, "type-hsm", "typehsm")?.Trim();
        if (string.IsNullOrEmpty(typeHsm))
            typeHsm = DefaultTypeHsm;

        var username = Require(Get(options, "username", "user"), "username");
        var password = Require(Get(options, "password", "userpwd"), "password");

        return new ArubaOptions
        {
            BaseUri = baseUri,
            SecondaryUri = secondaryUri,
            Domain = domain,
            CertId = certId,
            TypeHsm = typeHsm,
            Username = username,
            Password = password,
            Otp = Get(options, "otp")?.Trim(),
            OtpRequired = ParseBool(Get(options, "otp-required"), defaultValue: true),
            Account = Get(options, "account")?.Trim(),
            Timeout = ParseTimeout(Get(options, "timeout-seconds"))
        };
    }

    private static TimeSpan ParseTimeout(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return DefaultTimeout;

        if (!int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds))
            throw new ArgumentException("The 'timeout-seconds' option must be an integer.", "options");

        return TimeSpan.FromSeconds(Math.Clamp(seconds, 5, 600));
    }

    private static bool ParseBool(string? value, bool defaultValue)
    {
        if (string.IsNullOrWhiteSpace(value))
            return defaultValue;

        return value.Trim().ToLowerInvariant() switch
        {
            "1" or "true" or "yes" or "y" or "on" => true,
            "0" or "false" or "no" or "n" or "off" => false,
            _ => throw new ArgumentException("The 'otp-required' option must be a boolean.", "options")
        };
    }

    private static Uri CreateUri(string value, string option)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new ArgumentException($"The '{option}' option must be an absolute http(s) URL.", "options");
        }

        return uri;
    }

    /// <summary>Trims whitespace and drops a trailing <c>?wsdl</c>/fragment and the final slash.</summary>
    private static string NormalizeEndpoint(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var trimmed = value.Trim();
        var query = trimmed.IndexOfAny(['?', '#']);
        if (query >= 0)
            trimmed = trimmed[..query];

        return trimmed.TrimEnd('/');
    }

    private static string Require(string? value, string name)
        => !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : throw new ArgumentException($"Missing required plugin option '{name}'.", "options");

    private static string? Get(IReadOnlyDictionary<string, string?> options, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (options.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                return value;

            foreach (var pair in options)
            {
                if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(pair.Value))
                {
                    return pair.Value;
                }
            }
        }

        return null;
    }
}
