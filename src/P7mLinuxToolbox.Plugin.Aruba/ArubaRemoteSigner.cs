// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using P7mLinuxToolbox.Core.Abstractions;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Remote signer backed by ArubaSignService's <c>signhash</c>.</summary>
/// <remarks>
/// The host passes the bytes to sign, never a document. This signer hashes them, asks the user
/// for the OTP (or uses the <c>otp</c> option for scripting), sends only the digest to Aruba and
/// returns the raw signature. The host builds the CMS/PDF/XML container and any timestamp.
/// </remarks>
internal sealed class ArubaRemoteSigner : IRemoteSigner
{
    private const string RsaPssOid = "1.2.840.113549.1.1.10";

    private readonly ArubaSoapClient _client;
    private readonly ArubaOptions _options;
    private readonly PluginPromptHandler? _prompt;
    private string? _otp;

    public ArubaRemoteSigner(
        X509Certificate2 certificate,
        IReadOnlyList<X509Certificate2> chain,
        ArubaSoapClient client,
        ArubaOptions options,
        PluginPromptHandler? prompt,
        string? otp)
    {
        Certificate = certificate ?? throw new ArgumentNullException(nameof(certificate));
        Chain = chain ?? throw new ArgumentNullException(nameof(chain));
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _prompt = prompt;
        _otp = string.IsNullOrWhiteSpace(otp) ? null : otp;
    }

    public X509Certificate2 Certificate { get; }

    public IReadOnlyList<X509Certificate2> Chain { get; }

    public async ValueTask<byte[]> SignAsync(RemoteSignRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.Equals(request.SignatureAlgorithmOid, RsaPssOid, StringComparison.Ordinal))
            throw new NotSupportedException("ArubaSignService does not support RSASSA-PSS; request PKCS#1 v1.5.");

        if (Certificate.GetRSAPublicKey() is null)
            throw new NotSupportedException("ArubaSignService remote signing requires an RSA certificate.");

        var (digest, hashType) = ArubaDigest.Compute(request);
        var otp = await ResolveOtpAsync(cancellationToken).ConfigureAwait(false);

        ArubaSignatureResult result;
        try
        {
            result = await _client
                .SignHashAsync(_options, hashType, digest, otp, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (ArubaSoapException ex) when (_prompt is not null && IsOtpFailure(ex) && _options.OtpRequired)
        {
            _otp = await PromptOtpAsync(
                    "The previous one-time code was rejected. Enter a new one.",
                    cancellationToken)
                .ConfigureAwait(false);

            result = await _client
                .SignHashAsync(_options, hashType, digest, _otp, cancellationToken)
                .ConfigureAwait(false);
        }

        VerifyReturnedCertificate(result);
        _otp = null; // One-time by definition: never reuse across operations.
        return result.Signature;
    }

    private async ValueTask<string?> ResolveOtpAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_otp))
            return _otp;

        if (!_options.OtpRequired)
            return null;

        if (_prompt is null)
        {
            throw new InvalidOperationException(
                "Aruba remote signing requires an OTP for this account; provide the 'otp' option or use an interactive host.");
        }

        _otp = await PromptOtpAsync("Enter the one-time code from the Aruba OTP app.", cancellationToken)
            .ConfigureAwait(false);
        return _otp;
    }

    private async ValueTask<string> PromptOtpAsync(string message, CancellationToken cancellationToken)
    {
        var value = await _prompt!(
                new PluginPromptRequest("Aruba OTP", message, IsSecret: false, Placeholder: "123456"),
                cancellationToken)
            .ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException("Aruba remote signing requires an OTP.");

        return value.Trim();
    }

    private static bool IsOtpFailure(ArubaSoapException exception)
        => (exception.Description?.Contains("otp", StringComparison.OrdinalIgnoreCase) ?? false)
            || (exception.Status?.Contains("otp", StringComparison.OrdinalIgnoreCase) ?? false);

    private void VerifyReturnedCertificate(ArubaSignatureResult result)
    {
        if (result.CertificateDer is null)
            return;

        using var returned = X509CertificateLoader.LoadCertificate(result.CertificateDer);
        if (!string.Equals(returned.Thumbprint, Certificate.Thumbprint, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "ArubaSignService signed with a different certificate than the one selected.");
        }
    }
}
