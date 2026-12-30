using System.Drawing;
#if !NETFRAMEWORK || NET45_OR_GREATER
using System.Net.Http;
#endif
using Hawkynt.NativeForms.Drawing;
using AsyncCompletedEventArgs = System.ComponentModel.AsyncCompletedEventArgs;
using AsyncCompletedEventHandler = System.ComponentModel.AsyncCompletedEventHandler;
using ProgressChangedEventArgs = System.ComponentModel.ProgressChangedEventArgs;
using ProgressChangedEventHandler = System.ComponentModel.ProgressChangedEventHandler;

namespace Hawkynt.NativeForms;

// Loading from a path or URL, the initial and error images, and the SizeMode/AutoSize plumbing (#464).
// Everything rare lives on one lazily created LoadState, so a box that only shows an Image pays a
// single null reference; the events ride the control's sparse event list.
public partial class PictureBox {
  private static readonly object _sizeModeChangedEvent = new();
  private static readonly object _loadCompletedEvent = new();
  private static readonly object _loadProgressChangedEvent = new();

  /// <summary>The chunk size the loader reads in; also the progress granularity.</summary>
  private const int _ReadChunk = 16 * 1024;

#if !NETFRAMEWORK || NET45_OR_GREATER
  private static HttpClient? _http;
#endif

  private LoadState? _load;

  /// <summary>The rarely used loading state: the location, the placeholders and the running load.</summary>
  private sealed class LoadState {
    public string? Location;
    public IImage? ErrorImage;
    public IImage? InitialImage;
    public bool WaitOnLoad;

    /// <summary>The initial image during a background load, the error image after a failed one.</summary>
    public IImage? Placeholder;

    /// <summary>The shown <see cref="Image"/> came from <see cref="Location"/>, so clearing the location clears it.</summary>
    public bool FromLocation;

    /// <summary>Starts the load the next paint owes, set by the location setter (see <see cref="OnPaint"/>).</summary>
    public Action<PictureBox>? PendingStart;

    /// <summary>The running background load's cancellation, or <see langword="null"/> when none runs.</summary>
    public CancellationTokenSource? Running;
  }

  /// <summary>
  /// The path or URL of the image to show: a file path (relative paths resolve against the working
  /// directory), a <c>file:</c> URI, or an <c>http:</c>/<c>https:</c> URL. Decoded by
  /// <see cref="ImageDecoder"/>, so every format it reads (PNG, JPEG, BMP, GIF, ICO, …) loads.
  /// </summary>
  /// <remarks>
  /// As in Windows Forms, setting it only remembers the location: the box loads it on its first paint —
  /// in the background, or synchronously when <see cref="WaitOnLoad"/> is set — or when
  /// <see cref="Load()"/>/<see cref="LoadAsync()"/> is called. A box already on screen with
  /// <see cref="WaitOnLoad"/> loads at once; a failure there shows <see cref="ErrorImage"/> rather
  /// than throwing. Clearing the location removes an image it loaded, and a new location abandons a
  /// background load still running.
  /// </remarks>
  public string? ImageLocation {
    get => _load?.Location;
    set {
      if (_load is null && value is null)
        return;

      var load = _load ??= new();
      this.AbandonLoad();
      load.Location = value;
      if (string.IsNullOrEmpty(value)) {
        load.PendingStart = null;
        if (load.FromLocation) {
          load.FromLocation = false;
          load.Placeholder = null;
          this.InstallImage(null);
        }

        return;
      }

      if (load.WaitOnLoad && this.IsHandleCreated) {
        load.PendingStart = null;
        LoadOrShowError(this);
        return;
      }

      load.PendingStart = static box => {
        if (box.WaitOnLoad)
          LoadOrShowError(box);
        else
          box.LoadAsync();
      };
      this.Invalidate();
    }
  }

  /// <summary>Whether a load of <see cref="ImageLocation"/> blocks until the image is there instead
  /// of running in the background. <see langword="false"/> by default.</summary>
  public bool WaitOnLoad {
    get => _load?.WaitOnLoad ?? false;
    set {
      if (_load is null && !value)
        return;

      (_load ??= new()).WaitOnLoad = value;
    }
  }

  /// <summary>Shown, centered at its own size, after loading <see cref="ImageLocation"/> failed.
  /// <see langword="null"/> (the default) shows nothing.</summary>
  public IImage? ErrorImage {
    get => _load?.ErrorImage;
    set {
      if (_load is null && value is null)
        return;

      var load = _load ??= new();
      if (load.Placeholder is { } shown && shown == load.ErrorImage)
        this.ShowPlaceholder(value);

      load.ErrorImage = value;
    }
  }

  /// <summary>Shown, centered at its own size, while <see cref="ImageLocation"/> loads in the
  /// background. <see langword="null"/> (the default) shows nothing.</summary>
  public IImage? InitialImage {
    get => _load?.InitialImage;
    set {
      if (_load is null && value is null)
        return;

      var load = _load ??= new();
      if (load.Running is not null)
        this.ShowPlaceholder(value);

      load.InitialImage = value;
    }
  }

  /// <summary>Raised after <see cref="SizeMode"/> changed.</summary>
  public event EventHandler? SizeModeChanged {
    add => this.AddHandler(_sizeModeChangedEvent, value);
    remove => this.RemoveHandler(_sizeModeChangedEvent, value);
  }

  /// <summary>Raised on the UI thread when a background load (<see cref="LoadAsync()"/>) finished:
  /// <see cref="AsyncCompletedEventArgs.Error"/> carries the failure, <see cref="AsyncCompletedEventArgs.Cancelled"/>
  /// a <see cref="CancelAsync"/>. A synchronous <see cref="Load()"/> raises nothing, as in Windows Forms.</summary>
  public event AsyncCompletedEventHandler? LoadCompleted {
    add => this.AddHandler(_loadCompletedEvent, value);
    remove => this.RemoveHandler(_loadCompletedEvent, value);
  }

  /// <summary>Raised on the UI thread as a background load progresses, with the percentage read — only
  /// when the size is known up front (a file, or a download that declares its length).</summary>
  public event ProgressChangedEventHandler? LoadProgressChanged {
    add => this.AddHandler(_loadProgressChangedEvent, value);
    remove => this.RemoveHandler(_loadProgressChangedEvent, value);
  }

  /// <summary>Raises <see cref="SizeModeChanged"/>.</summary>
  protected virtual void OnSizeModeChanged(EventArgs e) => this.RaiseEvent(_sizeModeChangedEvent, e);

  /// <summary>Raises <see cref="LoadCompleted"/>.</summary>
  protected virtual void OnLoadCompleted(AsyncCompletedEventArgs e) => (this.GetHandler(_loadCompletedEvent) as AsyncCompletedEventHandler)?.Invoke(this, e);

  /// <summary>Raises <see cref="LoadProgressChanged"/>.</summary>
  protected virtual void OnLoadProgressChanged(ProgressChangedEventArgs e) => (this.GetHandler(_loadProgressChangedEvent) as ProgressChangedEventHandler)?.Invoke(this, e);

  /// <summary>Loads <see cref="ImageLocation"/> synchronously and shows it.</summary>
  /// <exception cref="InvalidOperationException"><see cref="ImageLocation"/> is not set.</exception>
  /// <exception cref="IOException">The file or URL could not be read (<see cref="ErrorImage"/> shows).</exception>
  /// <exception cref="HttpRequestException">The download failed (<see cref="ErrorImage"/> shows).</exception>
  /// <exception cref="FormatException">The bytes are no image the decoder reads (<see cref="ErrorImage"/> shows).</exception>
  public void Load() {
    var location = this.RequireLocation();
    var load = _load!;
    this.AbandonLoad();
    load.PendingStart = null;
    IImage image;
    try {
      image = AnimatedImage.Decode(ReadAll(location));
    } catch (Exception exception) when (IsLoadFailure(exception)) {
      this.ShowPlaceholder(load.ErrorImage, clearImage: true);
      throw;
    }

    this.ShowLoaded(image);
  }

  /// <summary>Sets <see cref="ImageLocation"/> to <paramref name="url"/> and loads it synchronously.</summary>
  /// <inheritdoc cref="Load()"/>
  public void Load(string url) {
    this.SetLocationQuietly(url);
    this.Load();
  }

  /// <summary>
  /// Loads <see cref="ImageLocation"/> in the background: <see cref="InitialImage"/> shows meanwhile,
  /// <see cref="LoadProgressChanged"/> reports progress and <see cref="LoadCompleted"/> the outcome, both
  /// on the UI thread; a failure shows <see cref="ErrorImage"/>. A call while a load runs does nothing.
  /// </summary>
  /// <exception cref="InvalidOperationException"><see cref="ImageLocation"/> is not set.</exception>
  public void LoadAsync() {
    var location = this.RequireLocation();
    var load = _load!;
    if (load.Running is not null)
      return;

    load.PendingStart = null;
    var running = new CancellationTokenSource();
    load.Running = running;
    this.ShowPlaceholder(load.InitialImage, clearImage: true);
    _ = this.RunLoadAsync(location, running, SynchronizationContext.Current);
  }

  /// <summary>Sets <see cref="ImageLocation"/> to <paramref name="url"/> and loads it in the background.</summary>
  /// <inheritdoc cref="LoadAsync()"/>
  public void LoadAsync(string url) {
    this.SetLocationQuietly(url);
    this.LoadAsync();
  }

  /// <summary>Cancels a running background load: <see cref="LoadCompleted"/> then reports it as
  /// cancelled and the box keeps showing what it showed. Does nothing when no load runs.</summary>
  public void CancelAsync() => _load?.Running?.Cancel();

  /// <summary>The width of the border on each side — 1 for a single line, else 0.</summary>
  private int BorderWidth => this.BorderStyle == BorderStyle.None ? 0 : 1;

  /// <summary>Under <see cref="PictureBoxSizeMode.AutoSize"/>, sizes the box to the shown image plus its border.</summary>
  private void ApplyAutoSize() {
    if (this.SizeMode != PictureBoxSizeMode.AutoSize || (_image ?? _load?.Placeholder) is not { } image)
      return;

    var border = 2 * this.BorderWidth;
    this.Size = new(image.Width + border, image.Height + border);
  }

  /// <summary>Shows a loaded image in place of any placeholder.</summary>
  private void ShowLoaded(IImage image) {
    var load = _load!;
    load.Placeholder = null;
    load.FromLocation = true;
    this.InstallImage(image);
  }

  /// <summary>Shows <paramref name="placeholder"/> (the initial or error image), optionally dropping the image first.</summary>
  private void ShowPlaceholder(IImage? placeholder, bool clearImage = false) {
    var load = _load ??= new();
    load.Placeholder = placeholder;
    if (clearImage) {
      load.FromLocation = false;
      _image = null;
    }

    this.ApplyAutoSize();
    this.UpdateImageAnimation();
    this.Invalidate();
  }

  /// <summary>Abandons a running background load without reporting it: its outcome is discarded.</summary>
  private void AbandonLoad() {
    if (_load?.Running is not { } running)
      return;

    _load.Running = null;
    running.Cancel();
  }

  /// <summary>Sets the location for <see cref="Load(string)"/>/<see cref="LoadAsync(string)"/> without the setter's deferred start.</summary>
  private void SetLocationQuietly(string url) {
    var load = _load ??= new();
    if (load.Location != url)
      this.AbandonLoad();

    load.Location = url;
    load.PendingStart = null;
  }

  private string RequireLocation()
      => _load?.Location is { Length: > 0 } location
          ? location
          : throw new InvalidOperationException("ImageLocation must be set before the image can be loaded.");

  /// <summary>The deferred synchronous load: a failure shows the error image instead of escaping a setter or a paint.</summary>
  private static void LoadOrShowError(PictureBox box) {
    try {
      box.Load();
    } catch (Exception exception) when (IsLoadFailure(exception)) {
      // Load already shows the error image.
    }
  }

  /// <summary>The failures a load reports rather than lets escape: unreadable, undownloadable or undecodable.</summary>
  private static bool IsLoadFailure(Exception exception)
      => exception is IOException or UnauthorizedAccessException or HttpRequestException or FormatException
          or NotSupportedException or ArgumentException or InvalidOperationException or TaskCanceledException;

  /// <summary>Reads, decodes and reports a background load, then hands the outcome to the UI thread.</summary>
  private async Task RunLoadAsync(string location, CancellationTokenSource running, SynchronizationContext? context) {
    var token = running.Token;
    IImage? image = null;
    Exception? error = null;
    try {
      var bytes = await ReadAllAsync(location, this.HasProgressListener ? percent => this.Dispatch(context, () => {
        if (_load?.Running == running)
          this.OnLoadProgressChanged(new(percent, null));
      }) : null, token).ConfigureAwait(false);
      image = AnimatedImage.Decode(bytes);
    } catch (OperationCanceledException) when (token.IsCancellationRequested) {
      // Reported below as a cancellation, or dropped when the load was abandoned.
    } catch (Exception exception) {
      error = exception;
    }

    this.Dispatch(context, () => {
      var load = _load!;
      if (load.Running != running)
        return; // abandoned for a new location or a directly set image

      load.Running = null;
      running.Dispose();
      var cancelled = token.IsCancellationRequested;
      if (!cancelled) {
        if (error is null && image is not null)
          this.ShowLoaded(image);
        else
          this.ShowPlaceholder(load.ErrorImage, clearImage: true);
      }

      this.OnLoadCompleted(new(cancelled ? null : error, cancelled, null));
    });
  }

  private bool HasProgressListener => this.GetHandler(_loadProgressChangedEvent) is not null;

  /// <summary>Runs <paramref name="action"/> on the UI thread: through the context the load started on,
  /// else through the control's loop, else (no loop at all) right here.</summary>
  private void Dispatch(SynchronizationContext? context, Action action) {
    if (context is not null) {
      context.Post(static state => ((Action)state!)(), action);
      return;
    }

    if (this.IsHandleCreated || Application.Current is not null) {
      try {
        this.BeginInvoke(action);
        return;
      } catch (InvalidOperationException) {
        // The loop went away in between: fall through and run it here.
      }
    }

    action();
  }

  /// <summary>The location as a URI: an absolute URI as given, anything else a path resolved to a full one.</summary>
  private static Uri Resolve(string location)
      => Uri.TryCreate(location, UriKind.Absolute, out var uri) ? uri : new Uri(Path.GetFullPath(location));

#if !NETFRAMEWORK || NET45_OR_GREATER
  private static HttpClient Http => Volatile.Read(ref _http) ?? Interlocked.CompareExchange(ref _http, new HttpClient(), null) ?? _http!;
#endif

  /// <summary>Reads every byte at <paramref name="location"/> synchronously.</summary>
  private static byte[] ReadAll(string location) {
    var uri = Resolve(location);
    if (uri.IsFile)
      return File.ReadAllBytes(uri.LocalPath);

    RequireHttp(uri);
#if NET5_0_OR_GREATER
    using var response = Http.Send(new HttpRequestMessage(HttpMethod.Get, uri), HttpCompletionOption.ResponseHeadersRead);
    response.EnsureSuccessStatusCode();
    using var stream = response.Content.ReadAsStream();
    using var buffer = new MemoryStream();
    stream.CopyTo(buffer);
    return buffer.ToArray();
#else
    // No synchronous requests before .NET 5: waited for on a pool thread, where no message loop can be blocked by it.
    return Task.Run(() => ReadAllAsync(location, null, CancellationToken.None)).GetAwaiter().GetResult();
#endif
  }

  /// <summary>Reads every byte at <paramref name="location"/> in the background, reporting the percentage when the length is known.</summary>
  private static async Task<byte[]> ReadAllAsync(string location, Action<int>? progress, CancellationToken token) {
    var uri = Resolve(location);
    if (uri.IsFile) {
#if NETCOREAPP3_0_OR_GREATER || NETSTANDARD2_1_OR_GREATER
      await
#endif
      using var file = new FileStream(uri.LocalPath, FileMode.Open, FileAccess.Read, FileShare.Read, _ReadChunk, useAsync: true);
      return await CopyAsync(file, file.Length, progress, token).ConfigureAwait(false);
    }

    RequireHttp(uri);
#if NETFRAMEWORK && !NET45_OR_GREATER
    // No HttpClient before .NET Framework 4.5; its request object blocks, so a pool thread waits for the answer.
    var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(uri);
    using var abort = token.Register(request.Abort);
    using var response = await Task.Run(request.GetResponse).ConfigureAwait(false);
    using var stream = response.GetResponseStream()!;
    return await CopyAsync(stream, response.ContentLength, progress, token).ConfigureAwait(false);
#else
    using var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
    response.EnsureSuccessStatusCode();
    var length = response.Content.Headers.ContentLength ?? -1;
#if NET5_0_OR_GREATER
    await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
#else
    using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
#endif
#if NETFRAMEWORK
    // A read from the network does not hear the token there; closing the answer ends it.
    using var abort = token.Register(response.Dispose);
    try {
      return await CopyAsync(stream, length, progress, token).ConfigureAwait(false);
    } catch (Exception) when (token.IsCancellationRequested) {
      throw new OperationCanceledException(token);
    }
#else
    return await CopyAsync(stream, length, progress, token).ConfigureAwait(false);
#endif
#endif
  }

  private static void RequireHttp(Uri uri) {
    if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
      throw new NotSupportedException($"PictureBox loads files and http(s) URLs, not '{uri.Scheme}:' locations.");
  }

  /// <summary>Copies <paramref name="source"/> into memory, reporting each new whole percentage of <paramref name="length"/>.</summary>
  private static async Task<byte[]> CopyAsync(Stream source, long length, Action<int>? progress, CancellationToken token) {
    using var buffer = length is > 0 and <= int.MaxValue ? new MemoryStream((int)length) : new MemoryStream();
    var chunk = new byte[_ReadChunk];
    var reported = -1;
    int read;
    while ((read = await source.ReadAsync(chunk, token).ConfigureAwait(false)) > 0) {
      buffer.Write(chunk, 0, read);
      if (progress is null || length <= 0)
        continue;

      var percent = (int)Math.Min(100, buffer.Length * 100 / length);
      if (percent == reported)
        continue;

      reported = percent;
      progress(percent);
    }

    return buffer.ToArray();
  }
}
