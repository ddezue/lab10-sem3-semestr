namespace Integral;

internal sealed record IntegrationResult(
    IntegrationMethod Method,
    int Partitions,
    double Value,
    double? EstimatedError,
    bool ReachedTolerance,
    string? Warning = null);
