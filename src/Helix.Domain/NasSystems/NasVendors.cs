namespace Helix.Domain.NasSystems;

public static class NasVendors
{
    public const int QnapHttpPort = 8080;

    public const int QnapHttpsPort = 443;

    public const int UgreenHttpPort = 9999;

    public const int UgreenHttpsPort = 9443;

    public static bool IsKnown(this NasVendor vendor) => Enum.IsDefined(vendor);

    public static int DefaultPort(this NasVendor vendor, bool useHttps) => vendor switch
    {
        NasVendor.Qnap => useHttps ? QnapHttpsPort : QnapHttpPort,
        NasVendor.Ugreen => useHttps ? UgreenHttpsPort : UgreenHttpPort,
        _ => useHttps ? 443 : 80,
    };

    public static bool IsValidPort(int port) => port is > 0 and <= 65535;
}
