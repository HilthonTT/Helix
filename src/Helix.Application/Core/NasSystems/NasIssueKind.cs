namespace Helix.Application.Core.NasSystems;

public enum NasIssueKind
{
    PoolCorrupted = 0,
    PoolDegraded = 1,
    PoolWarning = 2,
    PoolRebuilding = 3,
    PoolNearlyFull = 4,
    DiskFailing = 5,
    DiskWarning = 6,
    DiskHot = 7,
    CpuHot = 8,
    SystemHot = 9,
    FanAlert = 10
}
