using System.Security.Cryptography;
using System.Text;
using HelloGuest.Application.Common.Abstractions;
using Microsoft.Extensions.Options;
using QRCoder;

namespace HelloGuest.Infrastructure.Security;

public sealed class QrSecurityOptions
{
    public const string SectionName = "QrSecurity";
    public string HmacKey { get; set; } = string.Empty;
}

public sealed class HmacQrTokenService : IQrTokenService
{
    private const string Prefix = "HGQR1";
    private readonly byte[] _hmacKey;

    public HmacQrTokenService(IOptions<QrSecurityOptions> options)
    {
        _hmacKey = Encoding.UTF8.GetBytes(options.Value.HmacKey);
    }

    public string CreateSignedPayload(Guid qrTokenId)
    {
        var idBytes = qrTokenId.ToByteArray();
        var idEncoded = Base64UrlEncode(idBytes);
        var signature = ComputeHmac(idBytes);
        return $"{Prefix}.{idEncoded}.{Base64UrlEncode(signature)}";
    }

    public bool TryVerifyPayload(string payload, out Guid qrTokenId)
    {
        qrTokenId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(payload)) return false;

        var parts = payload.Trim().Split('.');
        if (parts.Length != 3 || !string.Equals(parts[0], Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (!TryBase64UrlDecode(parts[1], out var idBytes) || idBytes.Length != 16)
        {
            return false;
        }

        if (!TryBase64UrlDecode(parts[2], out var providedSig) || providedSig.Length != 32)
        {
            return false;
        }

        var expectedSig = ComputeHmac(idBytes);
        if (!CryptographicOperations.FixedTimeEquals(expectedSig, providedSig))
        {
            return false;
        }

        qrTokenId = new Guid(idBytes);
        return true;
    }

    public byte[] RenderPng(string payload, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        using var qrCode = new PngByteQRCode(data);
        return qrCode.GetGraphic(pixelsPerModule);
    }

    public string RenderSvg(string payload, int pixelsPerModule = 8)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        using var qrCode = new SvgQRCode(data);
        return qrCode.GetGraphic(pixelsPerModule);
    }

    private byte[] ComputeHmac(byte[] data)
    {
        using var hmac = new HMACSHA256(_hmacKey);
        return hmac.ComputeHash(data);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static bool TryBase64UrlDecode(string input, out byte[] bytes)
    {
        bytes = [];
        try
        {
            var padded = input.Replace('-', '+').Replace('_', '/');
            switch (padded.Length % 4)
            {
                case 2: padded += "=="; break;
                case 3: padded += "="; break;
                case 1: return false;
            }
            bytes = Convert.FromBase64String(padded);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
