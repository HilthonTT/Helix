using Helix.Domain.NasSystems;

namespace Helix.Application.Abstractions.NasSystems;

public sealed record NasDetection(NasVendor Vendor, int Port, bool UseHttps);
