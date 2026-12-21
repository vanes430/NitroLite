using System.Globalization;
using System.Management;

namespace NitroLite.Core;

/// <summary>
/// Reads the device serial number from <c>Win32_BIOS</c> and derives the Acer SNID using the same
/// conversion as Acer's SerialNumberDetectionTool. Cached after the first lookup and deliberately
/// excluded from logs and exported reports for privacy.
/// </summary>
public static class AcerSerialInfo
{
    private static readonly Lazy<(string Serial, string Snid)> Cached = new(ReadCore);

    public static string SerialNumber => Cached.Value.Serial;

    public static string Snid => Cached.Value.Snid;

    private static (string Serial, string Snid) ReadCore()
    {
        var serial = ReadBiosSerial();
        if (string.IsNullOrWhiteSpace(serial))
            return ("", "");

        var snid = ComputeSnid(serial);
        return (serial, snid);
    }

    private static string ReadBiosSerial()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_BIOS");
            using var results = searcher.Get();
            foreach (ManagementBaseObject obj in results)
            {
                using (obj)
                {
                    var raw = obj[nameof(SerialNumber)]?.ToString()?.Trim();
                    if (string.IsNullOrWhiteSpace(raw))
                        continue;

                    if (string.Equals(raw, "To be filled by O.E.M.", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(raw, "Default string", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(raw, "System Serial Number", StringComparison.OrdinalIgnoreCase))
                        continue;

                    return raw;
                }
            }
        }
        catch
        {
            // Never throw from an informational lookup.
        }

        return "";
    }

    public static string ComputeSnid(string serial)
    {
        if (string.IsNullOrWhiteSpace(serial) || serial.Length < 20)
            return "";

        try
        {
            var part1 = serial.Substring(10, 3);
            if (!int.TryParse(serial.AsSpan(13, 5), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var mid))
                return "";

            var part2 = mid.ToString(CultureInfo.InvariantCulture).PadLeft(6, '0');
            var part3 = serial.Substring(18, 1);

            var c = char.ToUpperInvariant(serial[19]);
            var part4 = c switch
            {
                >= '0' and <= '9' => c - '0',
                >= 'A' and <= 'Z' => c - 'A' + 10,
                _ => -1
            };
            if (part4 < 0)
                return "";

            return string.Concat(part1, part2, part3, part4.ToString(CultureInfo.InvariantCulture));
        }
        catch
        {
            return "";
        }
    }
}
