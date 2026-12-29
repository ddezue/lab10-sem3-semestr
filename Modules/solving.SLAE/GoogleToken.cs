namespace SlaeSolver;

internal sealed record GoogleToken(string AccessToken, DateTimeOffset ExpiresAt)
{
  public bool CanUse => ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1);
}
