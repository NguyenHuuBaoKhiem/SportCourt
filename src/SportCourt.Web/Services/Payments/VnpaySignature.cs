using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace SportCourt.Web.Services.Payments;

public static class VnpaySignature
{
    public static string Sign(IEnumerable<KeyValuePair<string, string>> fields, string secret)
    {
        var data = string.Join("&", fields
            .Where(x => x.Key.StartsWith("vnp_", StringComparison.Ordinal) &&
                x.Key is not ("vnp_SecureHash" or "vnp_SecureHashType"))
            .OrderBy(x => x.Key, StringComparer.Ordinal)
            .Select(x => $"{WebUtility.UrlEncode(x.Key)}={WebUtility.UrlEncode(x.Value)}"));
        return Convert.ToHexString(HMACSHA512.HashData(
            Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(data)));
    }

    public static bool Verify(IReadOnlyDictionary<string, string> fields, string secret)
    {
        if (string.IsNullOrWhiteSpace(secret) || !fields.TryGetValue("vnp_SecureHash", out var supplied) ||
            supplied.Length != 128 || !supplied.All(Uri.IsHexDigit))
        {
            return false;
        }

        var expected = Convert.FromHexString(Sign(fields, secret));
        var actual = Convert.FromHexString(supplied);
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
