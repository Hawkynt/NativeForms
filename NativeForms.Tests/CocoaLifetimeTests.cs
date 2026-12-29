using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Hawkynt.NativeForms.Backends.MacOS;

namespace Hawkynt.NativeForms.Tests;

/// <summary>When a disposed Cocoa control's native objects are released (#1138); the views themselves are counted by the "views:" checks of <see cref="CocoaRuntimeServicesTests"/>.</summary>
[TestFixture]
internal sealed partial class CocoaLifetimeTests {
  /// <summary>The callbacks that only answer AppKit and run no handler of an application.</summary>
  private static readonly HashSet<string> _answers = [
    "AcceptsFirstMouse", "AcceptsFirstResponder", "CursorUpdate", "FieldEditor", "FileName", "GetObjectValue", "IsFlipped", "IsPartialStringValid",
    "NumberOfRows", "ObjectValue", "PanelCanBecomeKey", "Received", "ResetCursorRects", "SheetCompleted", "SheetEnded", "ShouldPresent",
    "SourceOperationMask", "StringForObjectValue", "WritePromise",
  ];

  [Test]
  public void Given_no_callback_When_released_Then_it_goes_at_once() {
    List<nint> released = [];
    var queue = new CocoaReleaseQueue(released.Add);

    queue.Release(1);

    Assert.That(released, Is.EqualTo(new nint[] { 1 }));
  }

  [Test]
  public void Given_a_running_callback_When_released_Then_it_waits_for_the_outermost_one_to_return() {
    List<nint> released = [];
    var queue = new CocoaReleaseQueue(released.Add);

    using (queue.Enter()) {
      using (queue.Enter()) {
        queue.Release(1);
        queue.Release(2);
        queue.Drain();
      }

      queue.Drain(); // a loop turned inside the outer handler
      Assert.That(released, Is.Empty);
    }

    Assert.That(released, Is.Empty, "AppKit still runs below the callback that returned");
    queue.Drain();
    Assert.That(released, Is.EqualTo(new nint[] { 1, 2 }));
    queue.Drain();
    Assert.That(released, Has.Count.EqualTo(2), "each reference is given back once");
  }

  [Test]
  public void Given_a_release_that_disposes_more_When_drained_Then_that_goes_too_and_once() {
    List<nint> released = [];
    CocoaReleaseQueue? queue = null;
    queue = new(instance => {
      released.Add(instance);
      if (instance != 1)
        return;

      using (queue!.Enter())
        queue.Release(2);
      queue.Drain();
    });

    queue.Release(1);

    Assert.That(released, Is.EqualTo(new nint[] { 1, 2 }));
  }

  [Test]
  public void Nothing_is_not_released() {
    List<nint> released = [];

    new CocoaReleaseQueue(released.Add).Release(0);

    Assert.That(released, Is.Empty);
  }

  [Test]
  public void Every_callback_that_can_run_a_handler_holds_the_releases_back() {
    var backend = Path.Combine(Path.GetDirectoryName(Here())!, "..", "NativeForms.Backends.MacOS");
    if (!Directory.Exists(backend))
      Assert.Ignore("The sources are not on this machine.");

    var seen = 0;
    List<string> missing = [];
    foreach (var file in Directory.GetFiles(backend, "*.cs"))
      foreach (Match callback in Callback().Matches(File.ReadAllText(file))) {
        ++seen;
        if (!_answers.Contains(callback.Groups["name"].Value) && !Held().IsMatch(callback.Groups["body"].Value.ReplaceLineEndings("\n")))
          missing.Add($"{Path.GetFileName(file)}: {callback.Groups["name"].Value}");
      }

    Assert.Multiple(() => {
      Assert.That(seen, Is.GreaterThan(50), "the callbacks are found");
      Assert.That(missing, Is.Empty);
    });
  }

  private static string Here([CallerFilePath] string file = "") => file;

  [GeneratedRegex(@"UnmanagedCallersOnly\]\s+private static \w+ (?<name>\w+)\([^)]*\)(?:\s*=>[^\n]*| \{(?<body>.*?)\n  \})", RegexOptions.Singleline)]
  private static partial Regex Callback();

  /// <summary>The hold opens the <c>try</c>, and the <c>catch</c> whose exception handler can dispose controls too.</summary>
  [GeneratedRegex(@"^\n    try \{\n      using var held = CocoaLifetime\.Hold\(\);.*\n    \} catch \(Exception exception\) \{\n      using var held = CocoaLifetime\.Hold\(\);", RegexOptions.Singleline)]
  private static partial Regex Held();
}
