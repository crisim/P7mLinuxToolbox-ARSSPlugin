// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Security.Cryptography;
using P7mLinuxToolbox.Core.Abstractions;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Turns a host <see cref="RemoteSignRequest"/> payload into the digest Aruba's signhash expects.</summary>
/// <remarks>
/// The host passes the bytes to sign (CMS signed attributes or canonicalized XML SignedInfo),
/// not a digest: Aruba's <c>signhash</c> wants the digest, so it is computed here with the
/// algorithm the host resolved. Signing policy (e.g. whether SHA-1 is acceptable) is decided
/// by the host before the request reaches this plugin.
/// </remarks>
internal static class ArubaDigest
{
    public static (byte[] Digest, string HashType) Compute(RemoteSignRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var algorithm = request.HashAlgorithm.Name;
        var digest = algorithm switch
        {
            "SHA1" or "SHA-1" => SHA1.HashData(request.DataToSign),
            "SHA256" or "SHA-256" => SHA256.HashData(request.DataToSign),
            "SHA384" or "SHA-384" => SHA384.HashData(request.DataToSign),
            "SHA512" or "SHA-512" => SHA512.HashData(request.DataToSign),
            _ => throw new NotSupportedException($"Aruba remote signing does not support {algorithm}.")
        };

        return (digest, algorithm.Replace("-", string.Empty).ToUpperInvariant());
    }
}
