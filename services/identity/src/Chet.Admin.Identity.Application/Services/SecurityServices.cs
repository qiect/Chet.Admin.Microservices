using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.Identity.Application.Abstractions;
using Chet.Admin.Identity.Application.Configuration;
using Chet.Admin.Identity.Domain;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Chet.Admin.Identity.Application.Services;

public sealed class PasswordService : IPasswordService
{
    private const int WorkFactor = 12;
    private const int MaximumLength = 72;
    private readonly IdentitySecurityOptions _options;

    public PasswordService(IOptions<IdentitySecurityOptions> options)
    {
        _options = options.Value;
    }

    public string Hash(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new ArgumentException("Password cannot be empty", nameof(password));
        }

        if (password.Length < 6)
        {
            throw new ArgumentException("Password must be at least 6 characters", nameof(password));
        }

        return BCrypt.Net.BCrypt.HashPassword(password, workFactor: WorkFactor);
    }

    public bool Verify(string password, string hash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(hash))
        {
            return false;
        }

        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch
        {
            return false;
        }
    }

    public void Validate(string password)
    {
        var policy = _options.PasswordPolicy ?? new PasswordPolicyOptions();
        var minLength = Math.Max(6, policy.MinLength);
        if (string.IsNullOrWhiteSpace(password) || password.Length < minLength)
        {
            throw new BadRequestException($"密码长度不能少于 {minLength} 位");
        }

        if (password.Length > MaximumLength)
        {
            throw new BadRequestException($"密码长度不能超过 {MaximumLength} 位");
        }

        if (policy.RequireUppercase && !password.Any(char.IsUpper))
        {
            throw new BadRequestException("密码必须包含大写字母");
        }

        if (policy.RequireLowercase && !password.Any(char.IsLower))
        {
            throw new BadRequestException("密码必须包含小写字母");
        }

        if (policy.RequireDigit && !password.Any(char.IsDigit))
        {
            throw new BadRequestException("密码必须包含数字");
        }

        if (policy.RequireSpecialChar && password.All(char.IsLetterOrDigit))
        {
            throw new BadRequestException("密码必须包含特殊字符");
        }
    }

    public bool IsPasswordChangeRequired(User user)
    {
        if (user.MustChangePassword)
        {
            return true;
        }

        var days = _options.PasswordPolicy?.ExpirationDays ?? 0;
        return days > 0 && user.PasswordChangedAt.HasValue
            && (DateTime.UtcNow - user.PasswordChangedAt.Value).TotalDays > days;
    }
}

public static class TokenHashing
{
    public static string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}

/// <summary>
/// 服务端像素级渲染 PNG 验证码位图：字符经位图字体放大绘制并叠加噪点/干扰线，
/// 答案不会出现在响应体中（旧的 SVG text 方案可被客户端直接正则提取，验证码形同虚设）。
/// </summary>
public static class CaptchaPngRenderer
{
    private const int Width = 128;
    private const int Height = 40;
    private const int Scale = 4;
    private const int GlyphWidth = 5 * Scale;
    private const int GlyphHeight = 7 * Scale;
    private const int CharSpacing = 8;

    private static readonly IReadOnlyDictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
    {
        ['A'] = [".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
        ['B'] = ["####.", "#...#", "#...#", "####.", "#...#", "#...#", "####."],
        ['C'] = [".###.", "#...#", "#....", "#....", "#....", "#...#", ".###."],
        ['D'] = ["####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####."],
        ['E'] = ["#####", "#....", "#....", "####.", "#....", "#....", "#####"],
        ['F'] = ["#####", "#....", "#....", "####.", "#....", "#....", "#...."],
        ['G'] = [".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".###."],
        ['H'] = ["#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
        ['J'] = ["..###", "...#.", "...#.", "...#.", "...#.", "#..#.", ".##.."],
        ['K'] = ["#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#"],
        ['L'] = ["#....", "#....", "#....", "#....", "#....", "#....", "#####"],
        ['M'] = ["#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#"],
        ['N'] = ["#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#"],
        ['P'] = ["####.", "#...#", "#...#", "####.", "#....", "#....", "#...."],
        ['Q'] = [".###.", "#...#", "#...#", "#...#", "#.#.#", ".###.", "....#"],
        ['R'] = ["####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#"],
        ['S'] = [".###.", "#...#", "#....", ".###.", "....#", "#...#", ".###."],
        ['T'] = ["#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.."],
        ['U'] = ["#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###."],
        ['V'] = ["#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.."],
        ['W'] = ["#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#"],
        ['X'] = ["#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#"],
        ['Y'] = ["#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.."],
        ['Z'] = ["#####", "....#", "...#.", "..#..", ".#...", "#....", "#####"],
        ['2'] = [".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####"],
        ['3'] = [".###.", "#...#", "....#", ".##..", "....#", "#...#", ".###."],
        ['4'] = ["...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#."],
        ['5'] = ["#####", "#....", "####.", "....#", "....#", "#...#", ".###."],
        ['6'] = [".###.", "#....", "#....", "####.", "#...#", "#...#", ".###."],
        ['7'] = ["#####", "....#", "...#.", "..#..", ".#...", "#....", "#...."],
        ['8'] = [".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###."],
        ['9'] = [".###.", "#...#", "#...#", ".####", "....#", "...#.", ".###."],
    };

    public static byte[] Render(string code)
    {
        var pixels = new byte[Width * Height * 3];
        FillBackground(pixels);
        DrawNoiseLines(pixels);

        var totalCharWidth = code.Length * GlyphWidth + Math.Max(0, code.Length - 1) * CharSpacing;
        var x = Math.Max(4, (Width - totalCharWidth) / 2);
        foreach (var ch in code)
        {
            var color = (
                (byte)RandomNumberGenerator.GetInt32(20, 130),
                (byte)RandomNumberGenerator.GetInt32(20, 130),
                (byte)RandomNumberGenerator.GetInt32(20, 130));
            var yOffset = RandomNumberGenerator.GetInt32(-2, 3);
            DrawGlyph(pixels, ch, x, 6 + yOffset, color);
            x += GlyphWidth + CharSpacing;
        }

        DrawNoiseDots(pixels);
        return Encode(Width, Height, pixels);
    }

    private static void FillBackground(byte[] pixels)
    {
        for (var i = 0; i < Width * Height; i++)
        {
            var shade = (byte)RandomNumberGenerator.GetInt32(232, 256);
            pixels[i * 3] = shade;
            pixels[(i * 3) + 1] = shade;
            pixels[(i * 3) + 2] = shade;
        }
    }

    private static void DrawNoiseLines(byte[] pixels)
    {
        for (var line = 0; line < 3; line++)
        {
            var x0 = RandomNumberGenerator.GetInt32(0, Width);
            var y0 = RandomNumberGenerator.GetInt32(0, Height);
            var x1 = RandomNumberGenerator.GetInt32(0, Width);
            var y1 = RandomNumberGenerator.GetInt32(0, Height);
            var shade = (byte)RandomNumberGenerator.GetInt32(150, 210);
            DrawLine(pixels, x0, y0, x1, y1, shade, shade, shade);
        }
    }

    private static void DrawNoiseDots(byte[] pixels)
    {
        for (var i = 0; i < 120; i++)
        {
            var x = RandomNumberGenerator.GetInt32(0, Width);
            var y = RandomNumberGenerator.GetInt32(0, Height);
            var shade = (byte)RandomNumberGenerator.GetInt32(140, 220);
            SetPixel(pixels, x, y, shade, shade, shade);
        }
    }

    private static void DrawGlyph(byte[] pixels, char ch, int originX, int originY, (byte R, byte G, byte B) color)
    {
        if (!Glyphs.TryGetValue(ch, out var rows))
        {
            return;
        }

        for (var row = 0; row < rows.Length; row++)
        {
            for (var col = 0; col < rows[row].Length; col++)
            {
                if (rows[row][col] != '#')
                {
                    continue;
                }

                for (var dy = 0; dy < Scale; dy++)
                {
                    for (var dx = 0; dx < Scale; dx++)
                    {
                        SetPixel(pixels, originX + (col * Scale) + dx, originY + (row * Scale) + dy, color.R, color.G, color.B);
                    }
                }
            }
        }
    }

    private static void DrawLine(byte[] pixels, int x0, int y0, int x1, int y1, byte r, byte g, byte b)
    {
        var dx = Math.Abs(x1 - x0);
        var dy = Math.Abs(y1 - y0);
        var sx = x0 < x1 ? 1 : -1;
        var sy = y0 < y1 ? 1 : -1;
        var err = dx - dy;
        while (true)
        {
            SetPixel(pixels, x0, y0, r, g, b);
            if (x0 == x1 && y0 == y1)
            {
                return;
            }

            var doubledError = 2 * err;
            if (doubledError > -dy)
            {
                err -= dy;
                x0 += sx;
            }

            if (doubledError < dx)
            {
                err += dx;
                y0 += sy;
            }
        }
    }

    private static void SetPixel(byte[] pixels, int x, int y, byte r, byte g, byte b)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            return;
        }

        var offset = ((y * Width) + x) * 3;
        pixels[offset] = r;
        pixels[offset + 1] = g;
        pixels[offset + 2] = b;
    }

    private static byte[] Encode(int width, int height, byte[] rgb)
    {
        using var output = new MemoryStream();
        output.Write((ReadOnlySpan<byte>)new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

        Span<byte> header = stackalloc byte[13];
        WriteInt32BigEndian(header[..4], width);
        WriteInt32BigEndian(header.Slice(4, 4), height);
        header[8] = 8; // bit depth
        header[9] = 2; // truecolor RGB
        header[10] = 0; // deflate
        header[11] = 0; // adaptive filtering
        header[12] = 0; // no interlace
        WriteChunk(output, "IHDR"u8, header);

        var stride = 1 + (width * 3);
        var raw = new byte[height * stride];
        for (var y = 0; y < height; y++)
        {
            raw[y * stride] = 0; // filter: none
            Buffer.BlockCopy(rgb, y * width * 3, raw, (y * stride) + 1, width * 3);
        }

        using var compressed = new MemoryStream();
        using (var zlib = new System.IO.Compression.ZLibStream(compressed, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
        {
            zlib.Write(raw);
        }

        WriteChunk(output, "IDAT"u8, compressed.ToArray());
        WriteChunk(output, "IEND"u8, ReadOnlySpan<byte>.Empty);
        return output.ToArray();
    }

    private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> length = stackalloc byte[4];
        WriteInt32BigEndian(length, data.Length);
        stream.Write(length);

        uint crc = 0xFFFF_FFFF;
        foreach (var value in type)
        {
            stream.WriteByte(value);
            crc = UpdateCrc(crc, value);
        }

        foreach (var value in data)
        {
            stream.WriteByte(value);
            crc = UpdateCrc(crc, value);
        }

        crc ^= 0xFFFF_FFFF;
        Span<byte> crcBytes = stackalloc byte[4];
        WriteInt32BigEndian(crcBytes, (int)crc);
        stream.Write(crcBytes);
    }

    private static uint UpdateCrc(uint crc, byte value)
    {
        crc ^= value;
        for (var bit = 0; bit < 8; bit++)
        {
            crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB8_8320 : crc >> 1;
        }

        return crc;
    }

    private static void WriteInt32BigEndian(Span<byte> target, int value)
    {
        target[0] = (byte)(value >> 24);
        target[1] = (byte)(value >> 16);
        target[2] = (byte)(value >> 8);
        target[3] = (byte)value;
    }
}

public static class CaptchaSvg
{
    /// <summary>
    /// 将 PNG 位图包装为内嵌 data-URI 的 SVG，保持既有响应契约（前端 v-html 渲染）不变。
    /// </summary>
    public static string Render(string code)
    {
        var png = Convert.ToBase64String(CaptchaPngRenderer.Render(code));
        return $"<svg xmlns='http://www.w3.org/2000/svg' width='128' height='40'><image href='data:image/png;base64,{png}' width='128' height='40'/></svg>";
    }
}

/// <summary>
/// 内存图形验证码服务：一次性使用，5 分钟过期；单例。
/// </summary>
public sealed class CaptchaService
{
    private const string Chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private readonly IMemoryCache _cache;

    public CaptchaService(IMemoryCache cache)
    {
        _cache = cache;
    }

    public (string Id, string Code) Generate()
    {
        var id = Guid.NewGuid().ToString("N");
        var code = new string(Enumerable.Range(0, 4).Select(_ => Chars[RandomNumberGenerator.GetInt32(Chars.Length)]).ToArray());
        _cache.Set($"captcha:{id}", code, TimeSpan.FromMinutes(5));
        return (id, code);
    }

    public bool Validate(string? id, string? code)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(code))
        {
            return false;
        }

        var key = $"captcha:{id}";
        if (_cache.TryGetValue(key, out string? cached))
        {
            _cache.Remove(key);
            return string.Equals(cached, code, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}

/// <summary>
/// 在线用户与强制下线令牌黑名单（单例内存维护）。
/// </summary>
public sealed class OnlineUserService
{
    private static readonly ConcurrentDictionary<int, Contracts.OnlineUserDto> OnlineUsers = new();
    private static readonly ConcurrentDictionary<int, DateTime> RevokedUsers = new();
    private static readonly TimeSpan BlacklistRetention = TimeSpan.FromHours(2);
    private readonly ILogger<OnlineUserService> _logger;

    public OnlineUserService(ILogger<OnlineUserService> logger)
    {
        _logger = logger;
    }

    public void UserOnline(int userId, string userName, string clientIp)
    {
        OnlineUsers[userId] = new Contracts.OnlineUserDto
        {
            UserId = userId,
            UserName = userName,
            ClientIp = clientIp,
            LoginTime = DateTime.UtcNow,
            LastActiveTime = DateTime.UtcNow,
        };
    }

    public void UserOffline(int userId) => OnlineUsers.TryRemove(userId, out _);

    public void ForceOffline(int userId)
    {
        OnlineUsers.TryRemove(userId, out _);
        RevokedUsers[userId] = DateTime.UtcNow;
        _logger.LogInformation("User {UserId} forced offline and added to token blacklist.", userId);
    }

    public bool IsTokenRevoked(int userId, DateTime tokenIssuedAt)
    {
        Cleanup();
        if (!RevokedUsers.TryGetValue(userId, out var revokedAt))
        {
            return false;
        }

        var issuedUtc = tokenIssuedAt.Kind == DateTimeKind.Utc ? tokenIssuedAt : tokenIssuedAt.ToUniversalTime();
        return issuedUtc < revokedAt;
    }

    public void UpdateActivity(int userId)
    {
        if (OnlineUsers.TryGetValue(userId, out var info))
        {
            info.LastActiveTime = DateTime.UtcNow;
        }
    }

    public List<Contracts.OnlineUserDto> GetOnlineUsers()
    {
        var threshold = DateTime.UtcNow.AddMinutes(-30);
        foreach (var pair in OnlineUsers)
        {
            if (pair.Value.LastActiveTime < threshold)
            {
                OnlineUsers.TryRemove(pair.Key, out _);
            }
        }

        return OnlineUsers.Values.OrderByDescending(x => x.LastActiveTime).ToList();
    }

    private static void Cleanup()
    {
        var cutoff = DateTime.UtcNow.Subtract(BlacklistRetention);
        foreach (var pair in RevokedUsers)
        {
            if (pair.Value < cutoff)
            {
                RevokedUsers.TryRemove(pair.Key, out _);
            }
        }
    }
}
