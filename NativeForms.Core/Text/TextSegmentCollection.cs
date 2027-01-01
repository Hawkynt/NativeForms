using System.Collections;

namespace Hawkynt.NativeForms.Text;

/// <summary>
/// A set of <see cref="TextSegment"/>s that follow the edits reported through
/// <see cref="UpdateOffsets"/>, ordered by start offset, with fast lookup of the segments touching a
/// range. Adding, removing and an edit cost O(log n) (an edit also O(m) for the m segments it overlaps),
/// and finding the segments that overlap a range costs O(log n + m) for the m it returns — so ten
/// thousand diagnostics cost a repaint only the handful on screen.
/// </summary>
/// <typeparam name="T">The segment type held.</typeparam>
/// <remarks>
/// Converted from AvalonEdit's <c>TextSegmentCollection</c> (MIT, see THIRD-PARTY-NOTICE.AvalonEdit.txt):
/// a red-black tree that is at once an offset tree (each node stores the distance from its
/// predecessor's start, so one node absorbs an edit's shift for everything after it) and an interval
/// tree (each node knows the furthest end in its subtree, so whole subtrees are skipped by a query).
/// </remarks>
public sealed partial class TextSegmentCollection<T> : ICollection<T>, IReadOnlyCollection<T>, ISegmentTree where T : TextSegment {
  private TextSegment? _root;
  private int _count;
  private readonly List<T> _scratch = [];

  /// <summary>Node visits by the last <see cref="UpdateOffsets"/> or overlap query — for the
  /// complexity tests.</summary>
  internal int VisitsForTest;

  /// <summary>The number of segments held.</summary>
  public int Count => _count;

  bool ICollection<T>.IsReadOnly => false;

  /// <summary>The segment with the lowest start offset, or <see langword="null"/> when empty.</summary>
  public T? FirstSegment => (T?)_root?.LeftMost;

  /// <summary>The segment with the highest start offset, or <see langword="null"/> when empty.</summary>
  public T? LastSegment => (T?)_root?.RightMost;

  // --- Edits ------------------------------------------------------------------------------------

  /// <summary>
  /// Moves every segment for an edit that replaced <paramref name="removalLength"/> characters at
  /// <paramref name="offset"/> with <paramref name="insertionLength"/> new ones: segments after the edit
  /// shift, a segment containing it grows or shrinks, and one cut by it is clipped to what survives.
  /// A pure insertion at a segment's start moves the segment; at its end it is not taken in.
  /// </summary>
  /// <param name="offset">Where the edit starts.</param>
  /// <param name="removalLength">How many characters it removed.</param>
  /// <param name="insertionLength">How many characters it inserted.</param>
  /// <param name="swallowed">When given, receives each segment of non-zero length that lay wholly
  /// inside the removed text (and is now empty), so the caller can drop it.</param>
  public void UpdateOffsets(int offset, int removalLength, int insertionLength, List<T>? swallowed = null) {
    ArgumentOutOfRangeException.ThrowIfNegative(offset);
    ArgumentOutOfRangeException.ThrowIfNegative(removalLength);
    ArgumentOutOfRangeException.ThrowIfNegative(insertionLength);
    this.VisitsForTest = 0;
    if (removalLength == 0)
      this.InsertText(offset, insertionLength);
    else
      this.ReplaceText(offset, removalLength, insertionLength, swallowed);
  }

  private void InsertText(int offset, int length) {
    if (length == 0 || _root is null)
      return;

    // Grow the segments the insertion lands strictly inside.
    var containing = _scratch;
    containing.Clear();
    this.FindOverlapping(containing, _root, offset, offset);
    foreach (var segment in containing) {
      var start = segment.StartOffset;
      if (start < offset && offset < start + segment._segmentLength) {
        segment._segmentLength += length;
        this.UpdateAugmentedData(segment);
      }
    }

    containing.Clear();

    // Shift every segment starting at or after the offset: the first of them carries the shift.
    if (this.FindFirstSegmentWithStartAfter(offset) is { } node) {
      node._nodeLength += length;
      this.UpdateAugmentedData(node);
    }
  }

  private void ReplaceText(int offset, int removalLength, int insertionLength, List<T>? swallowed) {
    var removedEnd = offset + removalLength;
    var overlapping = _scratch;
    overlapping.Clear();
    if (_root is not null)
      this.FindOverlapping(overlapping, _root, offset, removedEnd);

    foreach (var segment in overlapping) {
      var start = segment.StartOffset;
      var end = start + segment._segmentLength;
      if (swallowed is not null && segment._segmentLength > 0 && start >= offset && end <= removedEnd)
        swallowed.Add(segment);

      if (start <= offset) {
        // The edit starts inside the segment: it either lies within it, or cuts off its tail.
        segment._segmentLength = end >= removedEnd ? segment._segmentLength + insertionLength - removalLength : offset - start;
        this.UpdateAugmentedData(segment);
      } else {
        // The edit starts before the segment and runs into it: keep the end, move the start past the removal.
        this.RemoveSegment(segment);
        segment._nodeLength = removedEnd;
        segment._segmentLength = Math.Max(0, end - removedEnd);
        this.AddSegment(segment);
      }
    }

    overlapping.Clear();

    // Shift every segment starting after the offset.
    if (this.FindFirstSegmentWithStartAfter(offset + 1) is { } node) {
      node._nodeLength += insertionLength - removalLength;
      this.UpdateAugmentedData(node);
    }
  }

  // --- Add / remove ----------------------------------------------------------------------------

  /// <summary>Adds a segment; from now on it follows edits.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The segment already belongs to a collection.</exception>
  public void Add(T item) {
    ArgumentNullException.ThrowIfNull(item);
    if (item._owner is not null)
      throw new ArgumentException("The segment already belongs to a collection.", nameof(item));

    this.AddSegment(item);
  }

  void ISegmentTree.Add(TextSegment segment) => this.AddSegment(segment);

  private void AddSegment(TextSegment node) {
    var insertionOffset = node._nodeLength; // a detached segment keeps its start here
    node._distanceToMaxEnd = node._segmentLength;
    if (_root is null) {
      _root = node;
      node._totalNodeLength = node._nodeLength;
      node._red = false;
    } else if (insertionOffset >= _root._totalNodeLength) {
      // Append after the last segment.
      node._nodeLength = node._totalNodeLength = insertionOffset - _root._totalNodeLength;
      this.InsertAsRight(_root.RightMost, node);
    } else {
      // Split the node whose span contains the offset.
      var next = this.FindNode(ref insertionOffset)!;
      node._totalNodeLength = node._nodeLength = insertionOffset;
      next._nodeLength -= insertionOffset;
      if (next._left is null)
        this.InsertAsLeft(next, node);
      else
        this.InsertAsRight(next._left.RightMost, node);
    }

    node._owner = this;
    ++_count;
  }

  /// <summary>Removes a segment; it keeps its last offsets and stops following edits.</summary>
  /// <returns><see langword="true"/> when the segment belonged to this collection.</returns>
  public bool Remove(T item) {
    if (!this.Contains(item))
      return false;

    this.RemoveSegment(item);
    return true;
  }

  void ISegmentTree.Remove(TextSegment segment) => this.RemoveSegment(segment);

  private void RemoveSegment(TextSegment segment) {
    var oldOffset = segment.StartOffset;
    var successor = segment.Successor;
    if (successor is not null)
      successor._nodeLength += segment._nodeLength;

    this.RemoveNode(segment);
    if (successor is not null)
      this.UpdateAugmentedData(successor);

    Disconnect(segment, oldOffset);
    --_count;
  }

  private static void Disconnect(TextSegment segment, int offset) {
    segment._left = segment._right = segment._parent = null;
    segment._owner = null;
    segment._nodeLength = offset;
  }

  /// <summary>Removes every segment.</summary>
  public void Clear() {
    // Walk first, detach after: detaching a node cuts the parent links the walk climbs.
    var segments = new TextSegment[_count];
    var i = 0;
    for (var node = _root?.LeftMost; node is not null; node = node.Successor)
      segments[i++] = node;

    _root = null;
    _count = 0;
    var offset = 0;
    foreach (var segment in segments) {
      offset += segment._nodeLength;
      Disconnect(segment, offset);
    }
  }

  /// <summary>Whether <paramref name="item"/> belongs to this collection.</summary>
  public bool Contains(T item) => item is not null && item._owner == this;

  // --- Queries ---------------------------------------------------------------------------------

  /// <summary>The segment after <paramref name="segment"/> in start order, or <see langword="null"/> for the last.</summary>
  /// <exception cref="ArgumentException">The segment does not belong to this collection.</exception>
  public T? GetNextSegment(T segment) {
    if (!this.Contains(segment))
      throw new ArgumentException("The segment does not belong to this collection.", nameof(segment));

    return (T?)segment.Successor;
  }

  /// <summary>The segment before <paramref name="segment"/> in start order, or <see langword="null"/> for the first.</summary>
  /// <exception cref="ArgumentException">The segment does not belong to this collection.</exception>
  public T? GetPreviousSegment(T segment) {
    if (!this.Contains(segment))
      throw new ArgumentException("The segment does not belong to this collection.", nameof(segment));

    return (T?)segment.Predecessor;
  }

  /// <summary>The first segment whose start offset is at or after <paramref name="startOffset"/>, or
  /// <see langword="null"/>.</summary>
  public T? FindFirstSegmentWithStartAfter(int startOffset) {
    if (_root is null)
      return null;

    if (startOffset <= 0)
      return (T)_root.LeftMost;

    var node = this.FindNode(ref startOffset);

    // A remainder of 0 means the node before starts exactly at the offset (and maybe others with it).
    while (startOffset == 0) {
      var previous = node is null ? _root.RightMost : node.Predecessor!;
      startOffset += previous._nodeLength;
      node = previous;
    }

    return (T?)node;
  }

  /// <summary>Finds the node whose span holds <paramref name="offset"/>, leaving the offset relative to
  /// the node's start; <see langword="null"/> past the last node.</summary>
  private TextSegment? FindNode(ref int offset) {
    var node = _root!;
    while (true) {
      if (node._left is { } left) {
        if (offset < left._totalNodeLength) {
          node = left;
          continue;
        }

        offset -= left._totalNodeLength;
      }

      if (offset < node._nodeLength)
        return node;

      offset -= node._nodeLength;
      if (node._right is not { } right)
        return null;

      node = right;
    }
  }

  /// <summary>The segments containing <paramref name="offset"/> (start ≤ offset ≤ end), in start order.</summary>
  public IReadOnlyList<T> FindSegmentsContaining(int offset) => this.FindOverlappingSegments(offset, 0);

  /// <summary>The segments overlapping or touching the range, in start order, as a new list.</summary>
  public IReadOnlyList<T> FindOverlappingSegments(int offset, int length) {
    var results = new List<T>();
    this.FindOverlappingSegments(offset, length, results);
    return results;
  }

  /// <summary>Appends the segments overlapping or touching the range to <paramref name="results"/>, in
  /// start order — the allocation-free form for a paint path that reuses one list.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative.</exception>
  public void FindOverlappingSegments(int offset, int length, List<T> results) {
    ArgumentOutOfRangeException.ThrowIfNegative(length);
    ArgumentNullException.ThrowIfNull(results);
    this.VisitsForTest = 0;
    if (_root is not null)
      this.FindOverlapping(results, _root, offset, offset + length);
  }

  /// <param name="results">Receives the hits.</param>
  /// <param name="node">The subtree to search.</param>
  /// <param name="low">The range start, relative to the start of the subtree's leftmost node span.</param>
  /// <param name="high">The range end, relative likewise.</param>
  private void FindOverlapping(List<T> results, TextSegment node, int low, int high) {
    ++this.VisitsForTest;
    if (high < 0)
      return; // every segment here starts after the range

    var nodeLow = low - node._nodeLength;
    var nodeHigh = high - node._nodeLength;
    if (node._left is { } left) {
      nodeLow -= left._totalNodeLength;
      nodeHigh -= left._totalNodeLength;
    }

    if (node._distanceToMaxEnd < nodeLow)
      return; // every segment here ends before the range

    if (node._left is { } l)
      this.FindOverlapping(results, l, low, high);

    if (nodeHigh < 0)
      return; // this node and its right subtree start after the range

    if (nodeLow <= node._segmentLength)
      results.Add((T)node);

    if (node._right is { } right)
      this.FindOverlapping(results, right, nodeLow, nodeHigh);
  }

  // --- Augmentation ----------------------------------------------------------------------------

  void ISegmentTree.UpdateAugmentedData(TextSegment segment) => this.UpdateAugmentedData(segment);

  private void UpdateAugmentedData(TextSegment node) {
    while (true) {
      ++this.VisitsForTest;
      var totalLength = node._nodeLength;
      var distanceToMaxEnd = node._segmentLength;
      if (node._left is { } left) {
        totalLength += left._totalNodeLength;

        // Relative to the left child's start; move it into this node's coordinates.
        var leftDistance = left._distanceToMaxEnd - node._nodeLength;
        if (left._right is { } leftRight)
          leftDistance -= leftRight._totalNodeLength;

        distanceToMaxEnd = Math.Max(distanceToMaxEnd, leftDistance);
      }

      if (node._right is { } right) {
        totalLength += right._totalNodeLength;
        var rightDistance = right._distanceToMaxEnd + right._nodeLength;
        if (right._left is { } rightLeft)
          rightDistance += rightLeft._totalNodeLength;

        distanceToMaxEnd = Math.Max(distanceToMaxEnd, rightDistance);
      }

      if (node._totalNodeLength == totalLength && node._distanceToMaxEnd == distanceToMaxEnd)
        return;

      node._totalNodeLength = totalLength;
      node._distanceToMaxEnd = distanceToMaxEnd;
      if (node._parent is not { } parent)
        return;

      node = parent;
    }
  }

  // --- Red-black tree --------------------------------------------------------------------------

  private void InsertAsLeft(TextSegment parent, TextSegment node) {
    parent._left = node;
    node._parent = parent;
    node._red = true;
    this.UpdateAugmentedData(parent);
    this.FixTreeOnInsert(node);
  }

  private void InsertAsRight(TextSegment parent, TextSegment node) {
    parent._right = node;
    node._parent = parent;
    node._red = true;
    this.UpdateAugmentedData(parent);
    this.FixTreeOnInsert(node);
  }

  private void FixTreeOnInsert(TextSegment node) {
    while (true) {
      var parent = node._parent;
      if (parent is null) {
        node._red = false; // the root is black
        return;
      }

      if (!parent._red)
        return;

      // A red parent is never the root, so there is a grandparent.
      var grandparent = parent._parent!;
      var uncle = parent == grandparent._left ? grandparent._right : grandparent._left;
      if (uncle is { _red: true }) {
        parent._red = false;
        uncle._red = false;
        grandparent._red = true;
        node = grandparent;
        continue;
      }

      if (node == parent._right && parent == grandparent._left) {
        this.RotateLeft(parent);
        node = node._left!;
      } else if (node == parent._left && parent == grandparent._right) {
        this.RotateRight(parent);
        node = node._right!;
      }

      parent = node._parent!;
      grandparent = parent._parent!;
      parent._red = false;
      grandparent._red = true;
      if (node == parent._left && parent == grandparent._left)
        this.RotateRight(grandparent);
      else
        this.RotateLeft(grandparent);

      return;
    }
  }

  private void RemoveNode(TextSegment removed) {
    if (removed._left is not null && removed._right is not null) {
      // Put the in-order successor in the removed node's place.
      var leftMost = removed._right.LeftMost;
      this.RemoveNode(leftMost);
      this.ReplaceNode(removed, leftMost);
      leftMost._left = removed._left;
      if (leftMost._left is not null)
        leftMost._left._parent = leftMost;

      leftMost._right = removed._right;
      if (leftMost._right is not null)
        leftMost._right._parent = leftMost;

      leftMost._red = removed._red;
      this.UpdateAugmentedData(leftMost);
      if (leftMost._parent is not null)
        this.UpdateAugmentedData(leftMost._parent);

      return;
    }

    var parent = removed._parent;
    var child = removed._left ?? removed._right;
    this.ReplaceNode(removed, child);
    if (parent is not null)
      this.UpdateAugmentedData(parent);

    if (removed._red)
      return;

    if (child is { _red: true })
      child._red = false;
    else
      this.FixTreeOnDelete(child, parent);
  }

  private void FixTreeOnDelete(TextSegment? node, TextSegment? parent) {
    while (parent is not null) {
      var sibling = (node == parent._left ? parent._right : parent._left)!;
      if (sibling._red) {
        parent._red = true;
        sibling._red = false;
        if (node == parent._left)
          this.RotateLeft(parent);
        else
          this.RotateRight(parent);

        sibling = (node == parent._left ? parent._right : parent._left)!;
      }

      if (!parent._red && !sibling._red && !IsRed(sibling._left) && !IsRed(sibling._right)) {
        sibling._red = true;
        node = parent;
        parent = parent._parent;
        continue;
      }

      if (parent._red && !sibling._red && !IsRed(sibling._left) && !IsRed(sibling._right)) {
        sibling._red = true;
        parent._red = false;
        return;
      }

      if (node == parent._left && !sibling._red && IsRed(sibling._left) && !IsRed(sibling._right)) {
        sibling._red = true;
        sibling._left!._red = false;
        this.RotateRight(sibling);
      } else if (node == parent._right && !sibling._red && IsRed(sibling._right) && !IsRed(sibling._left)) {
        sibling._red = true;
        sibling._right!._red = false;
        this.RotateLeft(sibling);
      }

      sibling = (node == parent._left ? parent._right : parent._left)!;
      sibling._red = parent._red;
      parent._red = false;
      if (node == parent._left) {
        if (sibling._right is not null)
          sibling._right._red = false;

        this.RotateLeft(parent);
      } else {
        if (sibling._left is not null)
          sibling._left._red = false;

        this.RotateRight(parent);
      }

      return;
    }
  }

  private static bool IsRed(TextSegment? node) => node is { _red: true };

  private void ReplaceNode(TextSegment replaced, TextSegment? node) {
    if (replaced._parent is not { } parent)
      _root = node;
    else if (parent._left == replaced)
      parent._left = node;
    else
      parent._right = node;

    if (node is not null)
      node._parent = replaced._parent;

    replaced._parent = null;
  }

  private void RotateLeft(TextSegment p) {
    var q = p._right!;
    this.ReplaceNode(p, q);
    p._right = q._left;
    if (p._right is not null)
      p._right._parent = p;

    q._left = p;
    p._parent = q;
    this.UpdateAugmentedData(p);
    this.UpdateAugmentedData(q);
  }

  private void RotateRight(TextSegment p) {
    var q = p._left!;
    this.ReplaceNode(p, q);
    p._left = q._right;
    if (p._left is not null)
      p._left._parent = p;

    q._right = p;
    p._parent = q;
    this.UpdateAugmentedData(p);
    this.UpdateAugmentedData(q);
  }

  // --- Enumeration -----------------------------------------------------------------------------

  /// <summary>Copies the segments, in start order, into <paramref name="array"/> from <paramref name="arrayIndex"/>.</summary>
  public void CopyTo(T[] array, int arrayIndex) {
    ArgumentNullException.ThrowIfNull(array);
    ArgumentOutOfRangeException.ThrowIfNegative(arrayIndex);
    if (array.Length - arrayIndex < _count)
      throw new ArgumentException("The array is too small.", nameof(array));

    foreach (var segment in this)
      array[arrayIndex++] = segment;
  }

  /// <summary>Enumerates the segments in start order without allocating. Do not edit the collection while enumerating.</summary>
  public Enumerator GetEnumerator() => new(_root?.LeftMost);

  IEnumerator<T> IEnumerable<T>.GetEnumerator() => this.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  /// <summary>Walks the segments in start order.</summary>
  public partial struct Enumerator : IEnumerator<T> {
    private TextSegment? _next;
    private T? _current;

    internal Enumerator(TextSegment? first) {
      _next = first;
      _current = null;
    }

    /// <inheritdoc/>
    public readonly T Current => _current!;

    readonly object IEnumerator.Current => this.Current;

    /// <inheritdoc/>
    public bool MoveNext() {
      if (_next is null)
        return false;

      _current = (T)_next;
      _next = _next.Successor;
      return true;
    }

    /// <inheritdoc/>
    public readonly void Reset() => throw new NotSupportedException();

    /// <inheritdoc/>
    public readonly void Dispose() { }
  }
}
