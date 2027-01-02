using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace ZAYNA.Infrastructure.WhatsApp;

public static class WebhookSignature
{
    /// <summary>Checks Meta's X-Hub-Signature-256 header against the raw request body.</summary>
    public static bool IsValid(byte[] body, string? header, string? appSecret)
    {
        if (string.IsNullOrEmpty(appSecret) || header is null || !header.StartsWith("sha256=", StringComparison.Ordinal))
            return false;
        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), body)).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(header[7..].ToLowerInvariant()));
    }
}

/// <summary>AES-256-GCM for access tokens at rest. The salon id is authenticated data, so a ciphertext copied
/// to another salon's row cannot be decrypted.</summary>
public static class TokenCipher
{
    public static byte[] ParseKey(string? base64)
    {
        var key = new byte[64];
        if (base64 is null || !Convert.TryFromBase64String(base64, key, out var n) || n != 32)
            throw new InvalidOperationException("WhatsApp:TokenEncryptionKey must be 32 random bytes, base64 encoded.");
        return key[..32];
    }

    public static string Encrypt(string plain, byte[] key, Guid salonId)
    {
        var data = Encoding.UTF8.GetBytes(plain);
        var output = new byte[12 + 16 + data.Length];
        RandomNumberGenerator.Fill(output.AsSpan(0, 12));
        using var gcm = new AesGcm(key, 16);
        gcm.Encrypt(output.AsSpan(0, 12), data, output.AsSpan(28), output.AsSpan(12, 16), salonId.ToByteArray());
        return "v1." + Convert.ToBase64String(output);
    }

    public static string Decrypt(string cipher, byte[] key, Guid salonId)
    {
        if (!cipher.StartsWith("v1.", StringComparison.Ordinal)) throw new CryptographicException("Unknown token format.");
        var input = Convert.FromBase64String(cipher[3..]);
        var plain = new byte[input.Length - 28];
        using var gcm = new AesGcm(key, 16);
        gcm.Decrypt(input.AsSpan(0, 12), input.AsSpan(28), input.AsSpan(12, 16), plain, salonId.ToByteArray());
        return Encoding.UTF8.GetString(plain);
    }
}

/// <summary>The configured keys: one current, and optionally the previous one while rotating.</summary>
public static class TokenKeys
{
    public static byte[] Current(IConfiguration config) => TokenCipher.ParseKey(config["WhatsApp:TokenEncryptionKey"]);

    public static string Read(string cipher, IConfiguration config, Guid salonId)
    {
        try { return TokenCipher.Decrypt(cipher, Current(config), salonId); }
        catch (CryptographicException) when (!string.IsNullOrWhiteSpace(config["WhatsApp:PreviousTokenEncryptionKey"]))
        {
            return TokenCipher.Decrypt(cipher, TokenCipher.ParseKey(config["WhatsApp:PreviousTokenEncryptionKey"]), salonId);
        }
    }

    /// <summary>The token re-encrypted under the current key, or null when it already is.</summary>
    public static string? Rotate(string cipher, IConfiguration config, Guid salonId)
    {
        try { TokenCipher.Decrypt(cipher, Current(config), salonId); return null; }
        catch (CryptographicException) { return TokenCipher.Encrypt(Read(cipher, config, salonId), Current(config), salonId); }
    }
}

/// <summary>Signed, expiring "state" that binds an Embedded Signup attempt to one salon.</summary>
public static class SignupState
{
    public static string Create(Guid salonId, DateTimeOffset now, byte[] key)
    {
        var payload = $"{salonId:N}.{now.AddMinutes(15).ToUnixTimeSeconds()}.{Convert.ToHexString(RandomNumberGenerator.GetBytes(8))}";
        return $"{payload}.{Sign(payload, key)}";
    }

    public static bool IsValid(string? state, Guid salonId, DateTimeOffset now, byte[] key)
    {
        var p = state?.Split('.');
        if (p is not { Length: 4 }) return false;
        var sig = Sign($"{p[0]}.{p[1]}.{p[2]}", key);
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(sig), Encoding.ASCII.GetBytes(p[3]))
            && p[0] == salonId.ToString("N")
            && long.TryParse(p[1], out var exp) && now.ToUnixTimeSeconds() <= exp;
    }

    private static string Sign(string payload, byte[] key) =>
        Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes("signup|" + payload)));
}
