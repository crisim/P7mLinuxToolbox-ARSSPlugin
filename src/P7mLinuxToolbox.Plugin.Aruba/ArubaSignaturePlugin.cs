// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Security.Cryptography.X509Certificates;
using P7mLinuxToolbox.Core.Abstractions;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>ArubaSignService remote-signature plugin entry point.</summary>
/// <remarks>
/// <see cref="ConnectAsync"/> only lists the account certificates (username, password and domain);
/// the OTP is collected inside <see cref="ArubaRemoteSigner.SignAsync"/>, at signing time, when it
/// is actually needed. Connection settings (endpoints/accounts, non-secret) live on the host Config
/// page via <see cref="IPluginSettingsViewProvider"/> and are persisted by the plugin; explicit
/// <c>--plugin-opt</c> values override them. Consumer defaults are the standard pec.it product;
/// business tenants change endpoint and domain without a different build.
/// </remarks>
public sealed class ArubaSignaturePlugin : ISignaturePlugin, ITimestampPlugin, ISignaturePluginViewProvider, IPluginSettingsViewProvider, IPluginLocalization
{
    private readonly Func<HttpClient>? _httpClientFactory;
    private readonly string? _settingsPath;

    public ArubaSignaturePlugin()
    {
    }

    internal ArubaSignaturePlugin(Func<HttpClient>? httpClientFactory, string? settingsPath = null)
    {
        _httpClientFactory = httpClientFactory;
        _settingsPath = settingsPath;
    }

    public string Id => "aruba-sign";

    public string DisplayName => "Aruba Remote Sign";

    public string Description => "ArubaSignService remote signing: HTTPS SOAP signhash, certificate download and OTP at sign time.";

    /// <summary>Languages shipped in <c>locale/</c> (en + it).</summary>
    public IReadOnlyList<string> SupportedLanguages => ["en", "it"];

    public string PluginId => Id;

    /// <summary>Sign-time view: account selector + credentials (OTP is requested when signing).</summary>
    public object CreateConfigurationView() => new ArubaLoginView
    {
        DataContext = new ArubaLoginViewModel(_settingsPath)
    };

    /// <summary>Config-page view: non-secret connection settings persisted by the plugin.</summary>
    public object CreateSettingsView() => new ArubaSettingsView
    {
        DataContext = new ArubaSettingsViewModel(_settingsPath)
    };

    public async ValueTask<IRemoteSigner> ConnectAsync(
        IReadOnlyDictionary<string, string?> options,
        PluginPromptHandler? prompt = null,
        CancellationToken cancellationToken = default)
    {
        var parsed = ArubaOptions.Parse(MergeSettings(options));
        var client = new ArubaSoapClient(_httpClientFactory?.Invoke());
        var certificates = await client.ListCertificatesAsync(parsed, cancellationToken).ConfigureAwait(false);

        var selected = SelectCertificate(certificates, parsed);
        var certificate = X509CertificateLoader.LoadCertificate(selected.Der);

        // signhash must use the certificate id the service actually returned, not the configured default.
        var signingOptions = string.IsNullOrWhiteSpace(selected.Id)
            ? parsed
            : parsed with { CertId = selected.Id };

        return new ArubaRemoteSigner(certificate, [certificate], client, signingOptions, prompt, parsed.Otp);
    }

    async ValueTask<ITimestamper> ITimestampPlugin.ConnectAsync(
        IReadOnlyDictionary<string, string?> options,
        PluginPromptHandler? prompt,
        CancellationToken cancellationToken)
    {
        // TSR (MarkRequest) uses only user+password; no OTP/cert/HSM. Reuse the same saved account credentials.
        var merged = MergeSettings(options);
        // Reuse ArubaOptions parsing for endpoint/credentials/account resolution; OTP is not used by TSR.
        var parsed = ArubaOptions.Parse(merged);
        return new ArubaTimestamper(new ArubaSoapClient(_httpClientFactory?.Invoke()), parsed);
    }

    /// <summary>Persisted settings are defaults; values passed explicitly by the caller win.</summary>
    private IReadOnlyDictionary<string, string?> MergeSettings(IReadOnlyDictionary<string, string?> options)
    {
        var document = ArubaSettingsStore.Load(_settingsPath);
        var accountSelector = GetOption(options, "account");
        IReadOnlyDictionary<string, string?> accountDefaults;
        try
        {
            accountDefaults = document.ToOptions(accountSelector);
        }
        catch (ArgumentException) when (string.IsNullOrWhiteSpace(accountSelector))
        {
            accountDefaults = document.ToOptions(null);
        }

        var merged = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in accountDefaults)
            merged[pair.Key] = pair.Value;

        foreach (var pair in options)
        {
            if (!string.IsNullOrWhiteSpace(pair.Value))
                merged[pair.Key] = pair.Value;
        }

        // Keep selected account stable when caller didn't pass it.
        if (!merged.ContainsKey("account") && !string.IsNullOrWhiteSpace(accountSelector))
            merged["account"] = accountSelector;

        return merged;
    }

    private static string? GetOption(IReadOnlyDictionary<string, string?> options, string key)
    {
        if (options.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            return value;
        foreach (var pair in options)
        {
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(pair.Value))
                return pair.Value;
        }
        return null;
    }

    private static ArubaCertificateInfo SelectCertificate(
        IReadOnlyList<ArubaCertificateInfo> certificates,
        ArubaOptions options)
    {
        var match = certificates.FirstOrDefault(
            c => string.Equals(c.Id, options.CertId, StringComparison.OrdinalIgnoreCase));

        if (match is not null)
            return match;

        if (options.CertIdExplicit)
            throw new InvalidOperationException($"ArubaSignService did not return certificate '{options.CertId}'.");

        // Consumer default AS0 does not match: fall back to the first published certificate.
        return certificates[0];
    }
}
