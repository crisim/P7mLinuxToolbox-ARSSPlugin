// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Security.Cryptography;
using System.Text;
using P7mLinuxToolbox.Core.Abstractions;

namespace P7mLinuxToolbox.Plugin.Aruba.Tests;

public sealed class ArubaDigestTests
{
    private static readonly byte[] Payload = Encoding.UTF8.GetBytes("signed-attributes");

    [Theory]
    [InlineData("SHA256")]
    [InlineData("SHA384")]
    [InlineData("SHA512")]
    public void Computes_digest_and_aruba_hash_type(string algorithm)
    {
        var request = new RemoteSignRequest(Payload, new HashAlgorithmName(algorithm), "1.2.840.113549.1.1.1");

        var (digest, hashType) = ArubaDigest.Compute(request);

        Assert.Equal(algorithm, hashType);
        var expected = algorithm switch
        {
            "SHA256" => SHA256.HashData(Payload),
            "SHA384" => SHA384.HashData(Payload),
            _ => SHA512.HashData(Payload)
        };
        Assert.Equal(expected, digest);
    }

    [Fact]
    public void Supports_sha1_because_the_host_policy_already_decided()
    {
        var request = new RemoteSignRequest(Payload, HashAlgorithmName.SHA1, "1.2.840.113549.1.1.5");

        var (digest, hashType) = ArubaDigest.Compute(request);

        Assert.Equal(SHA1.HashData(Payload), digest);
        Assert.Equal("SHA1", hashType);
    }

    [Fact]
    public void Rejects_unsupported_algorithm()
    {
        var request = new RemoteSignRequest(Payload, new HashAlgorithmName("MD5"), "1.2.840.113549.1.1.4");

        Assert.Throws<NotSupportedException>(() => ArubaDigest.Compute(request));
    }
}
