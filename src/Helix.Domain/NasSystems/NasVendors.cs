namespace Helix.Domain.NasSystems;

public static class NasVendors
{
    public const int QnapHttpPort = 8080;

    public const int QnapHttpsPort = 443;

    public const int UgreenHttpPort = 9999;

    public const int UgreenHttpsPort = 9443;

    public const int SynologyHttpPort = 5000;

    public const int SynologyHttpsPort = 5001;

    public static bool IsKnown(this NasVendor vendor) => Enum.IsDefined(vendor);

    public static int DefaultPort(this NasVendor vendor, bool useHttps) => vendor switch
    {
        NasVendor.Qnap => useHttps ? QnapHttpsPort : QnapHttpPort,
        NasVendor.Ugreen => useHttps ? UgreenHttpsPort : UgreenHttpPort,
        NasVendor.Synology => useHttps ? SynologyHttpsPort : SynologyHttpPort,
        _ => useHttps ? 443 : 80,
    };

    public static bool IsValidPort(int port) => port is > 0 and <= 65535;
}
