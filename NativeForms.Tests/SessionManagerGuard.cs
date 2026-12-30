namespace Hawkynt.NativeForms.Tests;

/// <summary>Cuts the test run off from the user's session manager (#1026): a loop under test must not become its client.</summary>
[SetUpFixture]
public sealed class SessionManagerGuard {
  [OneTimeSetUp]
  public void Forget() {
    Environment.SetEnvironmentVariable("SESSION_MANAGER", null);
  }
}
