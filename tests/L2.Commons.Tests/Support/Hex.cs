namespace L2.Commons.Tests.Support;

/// <summary>Converts between byte arrays and the lowercase hexadecimal strings that the reference vectors are written in.</summary>
public static class Hex
{
    public static byte[] Parse(string hex)
    {
        var clean = hex.Replace(" ", string.Empty, StringComparison.Ordinal);
        return Convert.FromHexString(clean);
    }

    public static string Format(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes).ToLowerInvariant();
}
