// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace P7mLinuxToolbox.Plugin.Aruba.Tests;

/// <summary>Captures outgoing SOAP envelopes and answers with deterministic XML.</summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<string, HttpResponseMessage> _respond;

    public FakeHttpMessageHandler(Func<string, HttpResponseMessage> respond) => _respond = respond;

    public List<string> Requests { get; } = [];

    public List<Uri> RequestUris { get; } = [];

    public static HttpResponseMessage Xml(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "text/xml")
    };

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(body);
        if (request.RequestUri is not null)
            RequestUris.Add(request.RequestUri);
        return _respond(body);
    }
}

internal static class TestSupport
{
    public static Dictionary<string, string?> Credentials(params (string Key, string Value)[] extra)
    {
        var options = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["username"] = "user",
            ["password"] = "secret"
        };

        foreach (var (key, value) in extra)
            options[key] = value;

        return options;
    }

    public static X509Certificate2 CreateRsaCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=Aruba Test",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    public static X509Certificate2 CreateEcCertificate()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Aruba EC Test", ecdsa, HashAlgorithmName.SHA256);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    public static string ListCertResponse(string base64Der, string id = "AS0") => $"""
        <soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/">
          <soap:Body>
            <listCertResponse xmlns="http://arubasignservice.arubapec.it/">
              <return>
                <app1><id>{id}</id><value>{base64Der}</value></app1>
                <status>OK</status>
                <description>OK</description>
              </return>
            </listCertResponse>
          </soap:Body>
        </soap:Envelope>
        """;

    public static string SignHashResponse(
        string base64Signature,
        string? base64Certificate = null,
        string returnCode = "0",
        string status = "OK",
        string description = "OK") => $"""
        <soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/">
          <soap:Body>
            <signhashResponse xmlns="http://arubasignservice.arubapec.it/">
              <return>
                {(base64Certificate is null ? string.Empty : $"<cert>{base64Certificate}</cert>")}
                <certID>AS0</certID>
                <return_code>{returnCode}</return_code>
                <signature>{base64Signature}</signature>
                <status>{status}</status>
                <description>{description}</description>
              </return>
            </signhashResponse>
          </soap:Body>
        </soap:Envelope>
        """;
}
