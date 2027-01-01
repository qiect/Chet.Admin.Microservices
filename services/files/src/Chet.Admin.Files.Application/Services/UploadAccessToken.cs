using System.Security.Cryptography;
using System.Text;

namespace Chet.Admin.Files.Application.Services;

/// <summary>
/// 静态文件签名访问令牌：HMAC-SHA256(storedName:expiresUtcSeconds)。
/// 用于 &lt;img&gt; 等浏览器无法携带 Authorization 头的场景；未认证访问 /uploads 必须持有有效签名。
/// </summary>
public static class UploadAccessToken
{
    public const string ExpiresQueryName = "expires";

    public const string SignatureQueryName = "sig";

    /// <summary>为静态路径生成带签名的访问 URL。</summary>
    public static string BuildUrl(string filePath, string secret, TimeSpan ttl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);

        var expires = DateTimeOffset.UtcNow.Add(ttl).ToUnixTimeSeconds();
        var storedName = Path.GetFileName(filePath);
        return $"{filePath}?{ExpiresQueryName}={expires}&{SignatureQueryName}={CreateSignature(storedName, expires, secret)}";
    }

    /// <summary>校验未认证请求携带的签名与过期时间（常数时间比较）。</summary>
    public static bool TryValidate(string storedName, string? expiresRaw, string? signature, string secret)
    {
        if (string.IsNullOrWhiteSpace(storedName)
            || string.IsNullOrWhiteSpace(expiresRaw)
            || string.IsNullOrWhiteSpace(signature)
            || string.IsNullOrWhiteSpace(secret))
        {
            return false;
        }

        if (!long.TryParse(expiresRaw, out var expires)
            || expires < DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        {
            return false;
        }

        var expected = Encoding.UTF8.GetBytes(CreateSignature(storedName, expires, secret));
        var provided = Encoding.UTF8.GetBytes(signature);
        return expected.Length == provided.Length
            && CryptographicOperations.FixedTimeEquals(expected, provided);
    }

    private static string CreateSignature(string storedName, long expiresUtcSeconds, string secret)
    {
        var payload = Encoding.UTF8.GetBytes($"{storedName}:{expiresUtcSeconds}");
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(payload));
    }
}
