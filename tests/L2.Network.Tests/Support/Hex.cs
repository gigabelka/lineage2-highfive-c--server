namespace L2.Network.Tests.Support;

/// <summary>Converts between byte arrays and the lowercase hexadecimal strings that the reference vectors are written in.</summary>
internal static class Hex
{
    public static byte[] Parse(string hex) => Convert.FromHexString(hex.Replace(" ", string.Empty, StringComparison.Ordinal));

    public static string Format(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes).ToLowerInvariant();
}
