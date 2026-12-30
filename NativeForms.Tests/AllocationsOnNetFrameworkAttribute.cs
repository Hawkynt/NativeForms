#if NETFRAMEWORK
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: Hawkynt.NativeForms.Tests.AllocationsOnNetFramework]

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Leaves the allocation budgets out on .NET Framework: they are promised for .NET 10 and later (docs/PRD.md, section 4). Its library
/// has no span overloads, so text is copied where .NET writes in place, and its counter moves by whole 8 KB blocks.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
internal sealed class AllocationsOnNetFrameworkAttribute : Attribute, ITestAction {
  public ActionTargets Targets => ActionTargets.Test;

  public void BeforeTest(ITest test) {
    if (test.ClassName is { } fixture && (fixture.EndsWith(nameof(AllocationBudgetTests), StringComparison.Ordinal) || fixture.EndsWith(nameof(AllocationMeterTests), StringComparison.Ordinal))
        || test.Name.IndexOf("allocat", StringComparison.OrdinalIgnoreCase) >= 0)
      Assert.Ignore("Allocation budgets hold on .NET 10 and later.");
  }

  public void AfterTest(ITest test) { }
}
#endif
