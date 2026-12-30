using System.Collections;
using System.Globalization;

namespace Hawkynt.NativeForms;

public partial class LinkLabel {
  /// <summary>
  /// One link of a <see cref="LinkLabel"/>: a range of its text (<see cref="Start"/> and
  /// <see cref="Length"/>, in text elements), the data it stands for, and its own enabled and visited
  /// state. The counterpart of <c>System.Windows.Forms.LinkLabel.Link</c>.
  /// </summary>
  public sealed partial class Link {
    private int _start;
    private int _length;
    private bool _enabled = true;
    private bool _visited;

    /// <summary>Creates a link with an empty range, for <see cref="LinkCollection.Add(Link)"/>.</summary>
    public Link() { }

    /// <summary>Creates a link over <paramref name="length"/> text elements from <paramref name="start"/>.</summary>
    public Link(int start, int length) {
      _start = start;
      _length = length;
    }

    /// <summary>Creates a link over a range that stands for <paramref name="linkData"/>.</summary>
    public Link(int start, int length, object? linkData) : this(start, length) => this.LinkData = linkData;

    /// <summary>The label the link belongs to, once added.</summary>
    internal LinkLabel? Owner { get; set; }

    /// <summary>The stored length: -1 runs to the end of the text.</summary>
    internal int RawLength => _length;

    /// <summary>The first text element of the link.</summary>
    public int Start {
      get => _start;
      set {
        if (_start == value)
          return;

        _start = value;
        this.Owner?.OnLinkRangeChanged();
      }
    }

    /// <summary>The number of text elements the link spans; a link made to run to the end of the text
    /// (length -1) reports how many that is now.</summary>
    public int Length {
      get {
        if (_length != -1)
          return _length;

        var text = this.Owner?.Text;
        return string.IsNullOrEmpty(text) ? 0 : Math.Max(0, new StringInfo(text).LengthInTextElements - _start);
      }
      set {
        if (_length == value)
          return;

        _length = value;
        this.Owner?.OnLinkRangeChanged();
      }
    }

    /// <summary>What the link stands for — typically the address to open in the
    /// <see cref="LinkClicked"/> handler.</summary>
    public object? LinkData { get; set; }

    /// <summary>Any object the application wants to keep with the link.</summary>
    public object? Tag { get; set; }

    /// <summary>The link's name, for <see cref="LinkCollection"/>'s string indexer. Never <see langword="null"/>.</summary>
    public string Name {
      get => field;
      set => field = value ?? string.Empty;
    } = string.Empty;

    /// <summary>What a screen reader says about the link, or <see langword="null"/>.</summary>
    public string? Description { get; set; }

    /// <summary>Whether the link can be activated; a disabled link is drawn in
    /// <see cref="DisabledLinkColor"/> and skipped by Tab.</summary>
    public bool Enabled {
      get => _enabled;
      set {
        if (_enabled == value)
          return;

        _enabled = value;
        this.Owner?.OnLinkStateChanged(this);
      }
    }

    /// <summary>Whether the link has been followed; drawn in <see cref="VisitedLinkColor"/>.</summary>
    public bool Visited {
      get => _visited;
      set {
        if (_visited == value)
          return;

        _visited = value;
        this.Owner?.OnLinkStateChanged(this);
      }
    }
  }

  /// <summary>
  /// The links of a <see cref="LinkLabel"/>, kept in <see cref="Link.Start"/> order. A new label holds
  /// one link over the whole text; adding a link to a label still holding only that one replaces it, as
  /// in Windows Forms. Links may not overlap.
  /// </summary>
  public sealed partial class LinkCollection : ICollection<Link> {
    private readonly LinkLabel _owner;

    /// <summary>A view onto the links of <paramref name="owner"/>: it reads and changes the same links as <see cref="LinkLabel.Links"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> is <see langword="null"/>.</exception>
    public LinkCollection(LinkLabel owner) => _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    private List<Link> Items => _owner.Parts.Links;

    /// <summary>The link at <paramref name="index"/>; replacing one re-sorts the collection.</summary>
    public Link this[int index] {
      get => this.Items[index];
      set {
        ArgumentNullException.ThrowIfNull(value);
        var items = this.Items;
        var old = items[index];
        old.Owner = null;
        value.Owner = _owner;
        items[index] = value;
        if (!_owner.SortAndValidate()) {
          items[items.IndexOf(value)] = old;
          old.Owner = _owner;
          value.Owner = null;
          _owner.SortAndValidate();
          throw new InvalidOperationException(OverlapMessage);
        }

        _owner.OnLinksChanged();
      }
    }

    /// <summary>The first link named <paramref name="key"/> (in any case), or <see langword="null"/>.</summary>
    public Link? this[string key] => this.IndexOfKey(key) is var index and >= 0 ? this.Items[index] : null;

    /// <inheritdoc/>
    public int Count => this.Items.Count;

    /// <inheritdoc/>
    public bool IsReadOnly => false;

    /// <summary>Whether a link with a non-zero length has been added since the label was created.</summary>
    public bool LinksAdded { get; private set; }

    /// <summary>Adds a link over <paramref name="length"/> text elements from <paramref name="start"/>.</summary>
    /// <exception cref="InvalidOperationException">The link overlaps another.</exception>
    public Link Add(int start, int length) => this.Add(start, length, null);

    /// <summary>Adds a link over a range that stands for <paramref name="linkData"/>.</summary>
    /// <exception cref="InvalidOperationException">The link overlaps another.</exception>
    public Link Add(int start, int length, object? linkData) {
      var link = new Link(start, length, linkData);
      this.Add(link);
      return link;
    }

    /// <summary>Adds <paramref name="link"/> and returns its index in <see cref="Link.Start"/> order.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="link"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The link overlaps another.</exception>
    public int Add(Link link) {
      ArgumentNullException.ThrowIfNull(link);
      var items = this.Items;

      // A label still holding only the implicit whole-text link gives it up for the first real one.
      List<Link>? replaced = null;
      if (items is [{ Start: 0, RawLength: -1 } only] && !this.LinksAdded) {
        replaced = [only];
        items.Clear();
        only.Owner = null;
      }

      link.Owner = _owner;
      items.Add(link);
      if (!_owner.SortAndValidate()) {
        items.Remove(link);
        link.Owner = null;
        if (replaced is not null) {
          replaced[0].Owner = _owner;
          items.Add(replaced[0]);
        }

        throw new InvalidOperationException(OverlapMessage);
      }

      if (link.RawLength != 0)
        this.LinksAdded = true;

      _owner.OnLinksChanged();
      return items.IndexOf(link);
    }

    void ICollection<Link>.Add(Link item) => this.Add(item);

    /// <summary>Removes every link.</summary>
    public void Clear() {
      var items = this.Items;
      foreach (var link in items)
        link.Owner = null;

      items.Clear();
      _owner.OnLinksChanged();
    }

    /// <inheritdoc/>
    public bool Contains(Link item) => this.Items.Contains(item);

    /// <summary>Whether a link is named <paramref name="key"/> (in any case).</summary>
    public bool ContainsKey(string? key) => this.IndexOfKey(key) >= 0;

    /// <summary>The index of <paramref name="link"/>, or -1.</summary>
    public int IndexOf(Link link) => this.Items.IndexOf(link);

    /// <summary>The index of the first link named <paramref name="key"/> (in any case), or -1; empty
    /// keys match nothing.</summary>
    public int IndexOfKey(string? key) {
      if (string.IsNullOrEmpty(key))
        return -1;

      var items = this.Items;
      for (var i = 0; i < items.Count; ++i)
        if (string.Equals(items[i].Name, key, StringComparison.OrdinalIgnoreCase))
          return i;

      return -1;
    }

    /// <inheritdoc/>
    public void CopyTo(Link[] array, int arrayIndex) => this.Items.CopyTo(array, arrayIndex);

    /// <inheritdoc/>
    public bool Remove(Link item) {
      if (!this.Items.Remove(item))
        return false;

      item.Owner = null;
      _owner.OnLinksChanged();
      return true;
    }

    /// <summary>Removes the link at <paramref name="index"/>.</summary>
    public void RemoveAt(int index) => this.Remove(this.Items[index]);

    /// <summary>Removes the first link named <paramref name="key"/>, if any.</summary>
    public void RemoveByKey(string? key) {
      if (this.IndexOfKey(key) is var index and >= 0)
        this.RemoveAt(index);
    }

    /// <inheritdoc/>
    public IEnumerator<Link> GetEnumerator() => this.Items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
  }
}
