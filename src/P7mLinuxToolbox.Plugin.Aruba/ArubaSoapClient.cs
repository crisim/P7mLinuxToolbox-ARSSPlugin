// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Net;
using System.Net.Http;
using System.Security;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using P7mLinuxToolbox.Core.Abstractions;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>One certificate published by ArubaSignService's <c>listCert</c>.</summary>
internal sealed record ArubaCertificateInfo(string Id, byte[] Der);

/// <summary>Raw signature returned by ArubaSignService's <c>signhash</c>.</summary>
internal sealed record ArubaSignatureResult(byte[] Signature, byte[]? CertificateDer, string? CertificateId);

/// <summary>Minimal SOAP client for the two ArubaSignService operations the plugin needs.</summary>
/// <remarks>
/// Only <c>listCert</c> (connect, username/password) and <c>signhash</c> (sign, OTP) are used.
/// Requests are built by hand to keep the plugin free of extra packages: the host loads plugin
/// DLLs in an isolated <c>AssemblyLoadContext</c> that does not resolve sibling dependencies.
/// </remarks>
internal sealed class ArubaSoapClient
{
    private const string SoapNamespace = "http://schemas.xmlsoap.org/soap/envelope/";
    private const string ArubaNamespace = "http://arubasignservice.arubapec.it/";
    private const int MaxErrorBodyCharacters = 512;

    private static readonly HttpClient SharedHttpClient = new(new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.All
    });

    private readonly HttpClient _httpClient;

    public ArubaSoapClient(HttpClient? httpClient = null)
        => _httpClient = httpClient ?? SharedHttpClient;

    public async Task<IReadOnlyList<ArubaCertificateInfo>> ListCertificatesAsync(
        ArubaOptions options,
        CancellationToken cancellationToken)
    {
        var envelope = BuildListCertEnvelope(options);
        var document = await PostWithFailoverAsync(options, envelope, cancellationToken).ConfigureAwait(false);
        return ParseListCertificates(document);
    }

    public async Task<ArubaSignatureResult> SignHashAsync(
        ArubaOptions options,
        string hashType,
        byte[] digest,
        string? otp,
        CancellationToken cancellationToken)
    {
        var envelope = BuildSignHashEnvelope(options, hashType, digest, otp);
        var document = await PostWithFailoverAsync(options, envelope, cancellationToken).ConfigureAwait(false);
        return ParseSignature(document);
    }

    internal static string BuildListCertEnvelope(ArubaOptions options)
        => $"""
            <soapenv:Envelope xmlns:soapenv="{SoapNamespace}" xmlns:aru="{ArubaNamespace}">
              <soapenv:Header />
              <soapenv:Body>
                <aru:listCert>
                  <aru:Identity>
                    <aru:user>{Escape(options.Username)}</aru:user>
                    <aru:userPWD>{Escape(options.Password)}</aru:userPWD>
                    <aru:typeOtpAuth>{Escape(options.Domain)}</aru:typeOtpAuth>
                    <aru:typeHSM>{Escape(options.TypeHsm)}</aru:typeHSM>
                  </aru:Identity>
                </aru:listCert>
              </soapenv:Body>
            </soapenv:Envelope>
            """;

    internal static string BuildSignHashEnvelope(ArubaOptions options, string hashType, byte[] digest, string? otp)
    {
        ArgumentNullException.ThrowIfNull(digest);

        var hash = Convert.ToBase64String(digest);
        var otpElement = string.IsNullOrWhiteSpace(otp)
            ? string.Empty
            : $"""<aru:otpPwd>{Escape(otp)}</aru:otpPwd>""";

        return $"""
            <soapenv:Envelope xmlns:soapenv="{SoapNamespace}" xmlns:aru="{ArubaNamespace}">
              <soapenv:Header />
              <soapenv:Body>
                <aru:signhash>
                  <aru:SignHashRequest>
                    <aru:certID>{Escape(options.CertId)}</aru:certID>
                    <aru:hash>{hash}</aru:hash>
                    <aru:hashtype>{Escape(hashType)}</aru:hashtype>
                    <aru:identity>
                      <aru:user>{Escape(options.Username)}</aru:user>
                      <aru:userPWD>{Escape(options.Password)}</aru:userPWD>
                      {otpElement}
                      <aru:typeOtpAuth>{Escape(options.Domain)}</aru:typeOtpAuth>
                      <aru:typeHSM>{Escape(options.TypeHsm)}</aru:typeHSM>
                    </aru:identity>
                    <aru:requirecert>true</aru:requirecert>
                  </aru:SignHashRequest>
                </aru:signhash>
              </soapenv:Body>
            </soapenv:Envelope>
            """;
    }

    public async Task<byte[]> TimestampAsync(
        ArubaOptions options,
        byte[] timestampQuery,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(timestampQuery);
        var envelope = BuildTsrEnvelope(options, timestampQuery);
        var document = await PostWithFailoverAsync(options, envelope, cancellationToken).ConfigureAwait(false);
        return ParseTimestamp(document);
    }

    internal static byte[] ParseTimestamp(XDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var result = FindReturn(document, "tsrResponse");
        var returnCode = ChildValue(result, "return_code");
        var status = ChildValue(result, "status");
        var output = ChildValue(result, "binaryoutput");

        if (!IsSuccess(returnCode, status) || string.IsNullOrWhiteSpace(output))
        {
            throw new ArubaSoapException(
                "ArubaSignService refused the timestamp request.",
                returnCode,
                status,
                ChildValue(result, "description"));
        }

        return Convert.FromBase64String(output.Trim());
    }

    /// <summary>Builds a TSR (RFC 3161) request. No OTP/cert/HSM fields: MarkRequest uses only user+password.</summary>
    internal static string BuildTsrEnvelope(ArubaOptions options, byte[] timestampQuery)
    {
        ArgumentNullException.ThrowIfNull(timestampQuery);
        var input = Convert.ToBase64String(timestampQuery);
        return $"""
            <soapenv:Envelope xmlns:soapenv="{SoapNamespace}" xmlns:aru="{ArubaNamespace}">
              <soapenv:Header />
              <soapenv:Body>
                <aru:tsr>
                  <aru:MarkRequest>
                    <aru:user>{Escape(options.Username)}</aru:user>
                    <aru:password>{Escape(options.Password)}</aru:password>
                    <aru:transport>BYNARYNET</aru:transport>
                    <aru:binaryinput>{input}</aru:binaryinput>
                  </aru:MarkRequest>
                </aru:tsr>
              </soapenv:Body>
            </soapenv:Envelope>
            """;
    }

    internal static IReadOnlyList<ArubaCertificateInfo> ParseListCertificates(XDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var result = FindReturn(document, "listCertResponse");
        var certificates = new List<ArubaCertificateInfo>();
        foreach (var entry in result.Elements().Where(e => e.Name.LocalName is "app1" or "app2"))
        {
            var id = ChildValue(entry, "id")?.Trim() ?? string.Empty;
            var value = ChildValue(entry, "value");
            if (string.IsNullOrWhiteSpace(value))
                continue;

            certificates.Add(new ArubaCertificateInfo(id, Convert.FromBase64String(value.Trim())));
        }

        if (certificates.Count == 0)
        {
            throw new ArubaSoapException(
                "ArubaSignService returned no signing certificate.",
                status: ChildValue(result, "status"),
                description: ChildValue(result, "description"));
        }

        return certificates;
    }

    internal static ArubaSignatureResult ParseSignature(XDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var result = FindReturn(document, "signhashResponse");
        var returnCode = ChildValue(result, "return_code");
        var status = ChildValue(result, "status");
        var signature = ChildValue(result, "signature");
        var certificate = ChildValue(result, "cert");
        var certificateId = ChildValue(result, "certID");

        if (!IsSuccess(returnCode, status) || string.IsNullOrWhiteSpace(signature))
        {
            throw new ArubaSoapException(
                "ArubaSignService refused the signature request.",
                returnCode,
                status,
                ChildValue(result, "description"));
        }

        return new ArubaSignatureResult(
            Convert.FromBase64String(signature.Trim()),
            string.IsNullOrWhiteSpace(certificate) ? null : Convert.FromBase64String(certificate.Trim()),
            certificateId?.Trim());
    }

    private async Task<XDocument> PostWithFailoverAsync(
        ArubaOptions options,
        string envelope,
        CancellationToken cancellationToken)
    {
        try
        {
            return await PostAsync(options.BaseUri, envelope, options.Timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (options.SecondaryUri is not null && IsTransportFailure(ex, cancellationToken))
        {
            return await PostAsync(options.SecondaryUri, envelope, options.Timeout, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<XDocument> PostAsync(
        Uri endpoint,
        string envelope,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(envelope, Encoding.UTF8, "text/xml")
        };
        request.Headers.TryAddWithoutValidation("SOAPAction", "\"\"");

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(timeout);

        using var response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseContentRead, linked.Token)
            .ConfigureAwait(false);

        var body = await response.Content.ReadAsStringAsync(linked.Token).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new ArubaSoapException(
                $"ArubaSignService returned HTTP {(int)response.StatusCode}.",
                description: Truncate(body));
        }

        XDocument document;
        try
        {
            document = XDocument.Parse(body);
        }
        catch (XmlException ex)
        {
            throw new ArubaSoapException(
                "ArubaSignService returned an invalid SOAP response.",
                description: Truncate(body),
                innerException: ex);
        }

        ThrowIfFault(document, response.StatusCode);
        return document;
    }

    private static void ThrowIfFault(XDocument document, HttpStatusCode statusCode)
    {
        var fault = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "Fault");
        if (fault is null)
            return;

        var reason = fault.Descendants()
            .FirstOrDefault(e => e.Name.LocalName is "faultstring" or "Reason")?.Value
            ?? fault.Value;

        throw new ArubaSoapException(
            $"ArubaSignService SOAP fault (HTTP {(int)statusCode}).",
            description: Truncate(reason));
    }

    private static XElement FindReturn(XDocument document, string responseName)
    {
        var response = document.Descendants()
            .FirstOrDefault(e => e.Name.LocalName.Equals(responseName, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArubaSoapException(
                $"ArubaSignService response '{responseName}' is missing.",
                description: Truncate(document.ToString()));

        return response.Elements().FirstOrDefault(e => e.Name.LocalName == "return") ?? response;
    }

    private static string? ChildValue(XElement parent, string name)
        => parent.Elements()
            .FirstOrDefault(e => e.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value;

    private static bool IsSuccess(string? returnCode, string? status)
    {
        if (!string.IsNullOrWhiteSpace(returnCode))
            return returnCode.Trim() == "0";

        return string.Equals(status?.Trim(), "OK", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status?.Trim(), "SUCCESS", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsTransportFailure(Exception exception, CancellationToken cancellationToken)
        => !cancellationToken.IsCancellationRequested
            && exception is HttpRequestException or TaskCanceledException;

    private static string Escape(string? value)
        => SecurityElement.Escape(value ?? string.Empty) ?? string.Empty;

    private static string Truncate(string value)
        => value.Length <= MaxErrorBodyCharacters ? value : value[..MaxErrorBodyCharacters] + "…";
}
