namespace Hawkynt.NativeForms.Text;

/// <summary>
/// A range of a text document that follows edits: held in a <see cref="TextSegmentCollection{T}"/>,
/// its <see cref="StartOffset"/> and <see cref="Length"/> shift when text is inserted or removed before
/// it, grow when text is inserted strictly inside it, and shrink when part of it is removed. Text
/// inserted exactly at its start pushes it along; text inserted exactly at its end is not taken in.
/// The base of every offset-tracking thing in the code editor — markers, folds, linked ranges.
/// </summary>
/// <remarks>
/// A segment is also its own tree node, so a collection of n segments costs n objects and nothing
/// else. While attached, the start offset is stored relative to the previous segment, which is what
/// makes an edit cost O(log n) however many segments follow it.
/// </remarks>
public class TextSegment {
  internal ISegmentTree? _owner;
  internal TextSegment? _left, _right, _parent;
  internal bool _red;

  /// <summary>Detached: the start offset. Attached: the distance from the previous segment's start
  /// (the first segment's from offset 0).</summary>
  internal int _nodeLength;

  /// <summary><see cref="_nodeLength"/> summed over this node's subtree.</summary>
  internal int _totalNodeLength;

  /// <summary>The segment's own length.</summary>
  internal int _segmentLength;

  /// <summary>How far the furthest end in this subtree lies beyond this node's start — the interval
  /// tree's augmentation, relative so that shifting a node does not touch it.</summary>
  internal int _distanceToMaxEnd;

  /// <summary>Creates a detached segment at offset 0 with length 0.</summary>
  public TextSegment() { }

  /// <summary>Creates a detached segment covering <paramref name="length"/> characters from
  /// <paramref name="startOffset"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">Either argument is negative.</exception>
  public TextSegment(int startOffset, int length) {
    ArgumentOutOfRangeException.ThrowIfNegative(startOffset);
    ArgumentOutOfRangeException.ThrowIfNegative(length);
    _nodeLength = startOffset;
    _segmentLength = length;
  }

  /// <summary>Whether the segment belongs to a collection and therefore follows edits.</summary>
  public bool IsAttached => _owner is not null;

  /// <summary>The offset of the first character covered. Setting it moves the segment, keeping its length.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int StartOffset {
    get {
      var node = this;
      var offset = node._nodeLength;
      if (node._left is { } left)
        offset += left._totalNodeLength;

      while (node._parent is { } parent) {
        if (node == parent._right) {
          if (parent._left is { } parentLeft)
            offset += parentLeft._totalNodeLength;

          offset += parent._nodeLength;
        }

        node = parent;
      }

      return offset;
    }
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (this.StartOffset == value)
        return;

      // Remove() clears the owner, so keep it to re-add the segment at its new place.
      var owner = _owner;
      if (owner is null)
        _nodeLength = value;
      else {
        owner.Remove(this);
        _nodeLength = value;
        owner.Add(this);
      }

      this.OnSegmentChanged();
    }
  }

  /// <summary>The number of characters covered.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int Length {
    get => _segmentLength;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (_segmentLength == value)
        return;

      _segmentLength = value;
      _owner?.UpdateAugmentedData(this);
      this.OnSegmentChanged();
    }
  }

  /// <summary>The offset just past the last character covered (<see cref="StartOffset"/> + <see cref="Length"/>).
  /// Setting it changes the length.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value lies before <see cref="StartOffset"/>.</exception>
  public int EndOffset {
    get => this.StartOffset + _segmentLength;
    set {
      var length = value - this.StartOffset;
      ArgumentOutOfRangeException.ThrowIfNegative(length, nameof(value));
      this.Length = length;
    }
  }

  /// <summary>Called after <see cref="StartOffset"/> or <see cref="Length"/> was assigned. Offset
  /// shifts caused by edits elsewhere in the document do not call it.</summary>
  protected virtual void OnSegmentChanged() { }

  internal TextSegment LeftMost {
    get {
      var node = this;
      while (node._left is { } left)
        node = left;

      return node;
    }
  }

  internal TextSegment RightMost {
    get {
      var node = this;
      while (node._right is { } right)
        node = right;

      return node;
    }
  }

  internal TextSegment? Successor {
    get {
      if (_right is { } right)
        return right.LeftMost;

      // Climb until coming out of a left subtree.
      var node = this;
      var parent = node._parent;
      while (parent is not null && parent._right == node) {
        node = parent;
        parent = node._parent;
      }

      return parent;
    }
  }

  internal TextSegment? Predecessor {
    get {
      if (_left is { } left)
        return left.RightMost;

      // Climb until coming out of a right subtree.
      var node = this;
      var parent = node._parent;
      while (parent is not null && parent._left == node) {
        node = parent;
        parent = node._parent;
      }

      return parent;
    }
  }

  /// <inheritdoc/>
  public override string ToString() => $"[{this.GetType().Name} {this.StartOffset}..{this.EndOffset}]";
}

/// <summary>The non-generic face of a <see cref="TextSegmentCollection{T}"/> a segment talks back to.</summary>
internal interface ISegmentTree {
  void Add(TextSegment segment);
  void Remove(TextSegment segment);
  void UpdateAugmentedData(TextSegment segment);
}
