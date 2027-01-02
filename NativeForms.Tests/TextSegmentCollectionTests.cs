using System.Linq;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="TextSegmentCollection{T}"/> is an augmented red-black tree; these tests hold it against a
/// plain list that applies the same edit rules segment by segment, over thousands of random edits.
/// </summary>
[TestFixture]
internal sealed class TextSegmentCollectionTests {
  private sealed class Model(TextSegment segment, int start, int length) {
    public TextSegment Segment { get; } = segment;
    public int Start = start;
    public int Length = length;
    public int End => this.Start + this.Length;
  }

  /// <summary>The edit rules, applied naively: an insertion strictly inside grows, at or before the
  /// start shifts; a removal clips what it cuts and shifts what follows.</summary>
  private static void Apply(List<Model> models, int offset, int removal, int insertion) {
    foreach (var m in models) {
      if (removal == 0) {
        if (m.Start < offset && offset < m.End)
          m.Length += insertion;
        else if (m.Start >= offset)
          m.Start += insertion;

        continue;
      }

      var removedEnd = offset + removal;
      if (m.Start <= removedEnd && m.End >= offset) {
        if (m.Start <= offset)
          m.Length = m.End >= removedEnd ? m.Length + insertion - removal : offset - m.Start;
        else {
          m.Length = Math.Max(0, m.End - removedEnd);
          m.Start = removedEnd;
        }
      }

      if (m.Start > offset)
        m.Start += insertion - removal;
    }
  }

  [Test]
  public void Random_edits_agree_with_a_naive_model() {
    var random = new Random(1234);
    var tree = new TextSegmentCollection<TextSegment>();
    var models = new List<Model>();
    var documentLength = 2000;

    for (var step = 0; step < 4000; ++step) {
      switch (random.Next(10)) {
        case < 3: {
          var start = random.Next(documentLength + 1);
          var length = random.Next(Math.Min(60, documentLength - start) + 1);
          var segment = new TextSegment(start, length);
          tree.Add(segment);
          models.Add(new(segment, start, length));
          break;
        }
        case 3 when models.Count > 0: {
          var victim = models[random.Next(models.Count)];
          Assert.That(tree.Remove(victim.Segment), Is.True);
          models.Remove(victim);
          break;
        }
        default: {
          var offset = random.Next(documentLength + 1);
          var removal = random.Next(3) == 0 ? 0 : random.Next(Math.Min(40, documentLength - offset) + 1);
          var insertion = random.Next(30);
          tree.UpdateOffsets(offset, removal, insertion);
          Apply(models, offset, removal, insertion);
          documentLength += insertion - removal;
          break;
        }
      }

      if (step % 50 != 0)
        continue;

      Assert.That(tree.Count, Is.EqualTo(models.Count));
      foreach (var m in models) {
        Assert.That(m.Segment.StartOffset, Is.EqualTo(m.Start), $"start at step {step}");
        Assert.That(m.Segment.Length, Is.EqualTo(m.Length), $"length at step {step}");
      }

      var queryStart = random.Next(documentLength + 1);
      var queryLength = random.Next(100);
      var expected = models.Where(m => m.Start <= queryStart + queryLength && m.End >= queryStart).Select(m => m.Segment).ToHashSet();
      var actual = tree.FindOverlappingSegments(queryStart, queryLength);
      Assert.That(actual.ToHashSet().SetEquals(expected), Is.True, $"overlap query at step {step}");
      Assert.That(actual.Select(s => s.StartOffset), Is.Ordered, "results come in start order");
      Assert.That(tree.Select(s => s.StartOffset), Is.Ordered, "enumeration is in start order");
    }
  }

  [Test]
  public void Insertion_before_a_segment_shifts_it() {
    var tree = new TextSegmentCollection<TextSegment>();
    var segment = new TextSegment(10, 5);
    tree.Add(segment);

    tree.UpdateOffsets(5, 0, 3);

    Assert.That((segment.StartOffset, segment.EndOffset), Is.EqualTo((13, 18)));
  }

  [Test]
  public void Insertion_at_the_edges_does_not_grow_and_inside_does() {
    var tree = new TextSegmentCollection<TextSegment>();
    var segment = new TextSegment(10, 5);
    tree.Add(segment);

    tree.UpdateOffsets(15, 0, 2); // at the end: not taken in
    Assert.That((segment.StartOffset, segment.Length), Is.EqualTo((10, 5)));

    tree.UpdateOffsets(10, 0, 2); // at the start: pushed along
    Assert.That((segment.StartOffset, segment.Length), Is.EqualTo((12, 5)));

    tree.UpdateOffsets(14, 0, 2); // inside: grows
    Assert.That((segment.StartOffset, segment.Length), Is.EqualTo((12, 7)));
  }

  [Test]
  public void A_deletion_covering_a_segment_collapses_it_and_reports_it() {
    var tree = new TextSegmentCollection<TextSegment>();
    var segment = new TextSegment(10, 5);
    var survivor = new TextSegment(12, 10);
    tree.Add(segment);
    tree.Add(survivor);
    var swallowed = new List<TextSegment>();

    tree.UpdateOffsets(8, 10, 0, swallowed);

    Assert.Multiple(() => {
      Assert.That((segment.StartOffset, segment.Length), Is.EqualTo((8, 0)));
      Assert.That((survivor.StartOffset, survivor.Length), Is.EqualTo((8, 4)), "the tail past the removal survives");
      Assert.That(swallowed, Is.EqualTo(new[] { segment }));
    });
  }

  [Test]
  public void Removing_keeps_the_last_offsets_and_detaches() {
    var tree = new TextSegmentCollection<TextSegment>();
    var a = new TextSegment(5, 1);
    var b = new TextSegment(20, 2);
    tree.Add(a);
    tree.Add(b);

    tree.Remove(a);
    tree.UpdateOffsets(0, 0, 10);

    Assert.Multiple(() => {
      Assert.That(a.IsAttached, Is.False);
      Assert.That(a.StartOffset, Is.EqualTo(5), "a removed segment no longer follows edits");
      Assert.That(b.StartOffset, Is.EqualTo(30));
      Assert.That(tree.Count, Is.EqualTo(1));
    });
  }

  [Test]
  public void Setting_the_start_of_an_attached_segment_reorders_it() {
    var tree = new TextSegmentCollection<TextSegment>();
    var a = new TextSegment(5, 1);
    var b = new TextSegment(20, 2);
    tree.Add(a);
    tree.Add(b);

    a.StartOffset = 40;

    Assert.Multiple(() => {
      Assert.That(tree.FirstSegment, Is.SameAs(b));
      Assert.That(tree.LastSegment, Is.SameAs(a));
      Assert.That(tree.GetNextSegment(b), Is.SameAs(a));
      Assert.That(tree.FindFirstSegmentWithStartAfter(21), Is.SameAs(a));
    });
  }

  [Test]
  public void Clear_detaches_every_segment_at_its_offset() {
    var tree = new TextSegmentCollection<TextSegment>();
    var a = new TextSegment(5, 1);
    var b = new TextSegment(20, 2);
    tree.Add(a);
    tree.Add(b);

    tree.Clear();

    Assert.Multiple(() => {
      Assert.That(tree.Count, Is.Zero);
      Assert.That((a.IsAttached, a.StartOffset, b.StartOffset), Is.EqualTo((false, 5, 20)));
    });
  }

  [Test]
  public void An_edit_touches_logarithmically_many_nodes() {
    var tree = new TextSegmentCollection<TextSegment>();
    for (var i = 0; i < 10_000; ++i)
      tree.Add(new TextSegment(i * 10, 5));

    tree.UpdateOffsets(50_000, 0, 3);       // between segments
    var insertVisits = tree.VisitsForTest;
    tree.UpdateOffsets(10, 4, 1);           // a small replacement near the front
    var replaceVisits = tree.VisitsForTest;
    tree.FindOverlappingSegments(70_000, 100, []);
    var queryVisits = tree.VisitsForTest;

    // log2(10 000) ≈ 13.3 and a red-black tree is at most twice as deep: a linear walk would be 10 000.
    Assert.Multiple(() => {
      Assert.That(insertVisits, Is.LessThan(200), "insertion");
      Assert.That(replaceVisits, Is.LessThan(200), "replacement");
      Assert.That(queryVisits, Is.LessThan(200), "overlap query");
    });
  }
}
