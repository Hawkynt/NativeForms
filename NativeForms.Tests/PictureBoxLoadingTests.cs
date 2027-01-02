using System.ComponentModel;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #464: <see cref="PictureBox"/> loads from <see cref="PictureBox.ImageLocation"/> (a path, a
/// <c>file:</c> URI or an http(s) URL), synchronously or in the background, shows the initial image
/// while loading and the error image on failure, reports progress and completion, and sizes itself to
/// the image under <see cref="PictureBoxSizeMode.AutoSize"/>.
/// </summary>
[TestFixture]
internal sealed class PictureBoxLoadingTests {
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);
  private string _directory = null!;

  [SetUp]
  public void SetUp() {
    _directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "picturebox-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(_directory);
  }

  [TearDown]
  public void TearDown() => Directory.Delete(_directory, true);

  private string WriteBmp(int width, int height, string name = "picture.bmp") {
    var path = Path.Combine(_directory, name);
    File.WriteAllBytes(path, Bmp(width, height));
    return path;
  }

  private static byte[] Bmp(int width, int height) => TestImageEncoder.EncodeBmp24(width, height, new int[width * height]);

  private static HeadlessCanvasPeer Realize(PictureBox box) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First();
  }

  /// <summary>Starts the background load and waits for its <see cref="PictureBox.LoadCompleted"/>.</summary>
  private static AsyncCompletedEventArgs LoadAndWait(PictureBox box, Action start) {
    var completed = new TaskCompletionSource<AsyncCompletedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
    box.LoadCompleted += (_, e) => completed.TrySetResult(e);
    start();
    Assert.That(completed.Task.Wait(Timeout), Is.True, "LoadCompleted fired");
    return completed.Task.Result;
  }

  [Test]
  public void Given_ImageLocation_of_a_local_file_Then_the_first_paint_loads_it_and_LoadCompleted_fires() {
    var path = this.WriteBmp(12, 7);
    var box = new PictureBox { Bounds = new(0, 0, 50, 40), ImageLocation = path };
    var canvas = Realize(box);
    Assert.That(box.Image, Is.Null, "the location is only remembered until the box paints");

    var e = LoadAndWait(box, () => canvas.RaisePaint());

    Assert.Multiple(() => {
      Assert.That(e.Error, Is.Null);
      Assert.That(e.Cancelled, Is.False);
      Assert.That((box.Image?.Width, box.Image?.Height), Is.EqualTo((12, 7)));
      Assert.That(canvas.RaisePaint().Operations, Does.Contain("image 12x7 @0,0,12,7"));
    });
  }

  [Test]
  public void Given_a_file_URI_Then_LoadAsync_reads_the_file() {
    var path = this.WriteBmp(3, 4);
    var box = new PictureBox();

    var e = LoadAndWait(box, () => box.LoadAsync(new Uri(path).AbsoluteUri));

    Assert.That((e.Error, box.Image?.Width, box.Image?.Height), Is.EqualTo(((Exception?)null, 3, 4)));
  }

  [Test]
  public void Given_a_relative_path_Then_it_resolves_against_the_working_directory() {
    var path = this.WriteBmp(5, 5);
    var previous = Environment.CurrentDirectory;
    Environment.CurrentDirectory = _directory;
    try {
      var box = new PictureBox();
      box.Load(Path.GetFileName(path));

      Assert.That(box.Image?.Width, Is.EqualTo(5));
    } finally {
      Environment.CurrentDirectory = previous;
    }
  }

  [Test]
  public void Given_an_unreachable_URL_Then_ErrorImage_shows_and_LoadCompleted_carries_the_error() {
    var error = new HeadlessImage(9, 9);
    var box = new PictureBox { Bounds = new(0, 0, 51, 41), ErrorImage = error, SizeMode = PictureBoxSizeMode.StretchImage };
    var canvas = Realize(box);

    var e = LoadAndWait(box, () => box.LoadAsync("http://127.0.0.1:1/missing.png"));

    Assert.Multiple(() => {
      Assert.That(e.Error, Is.Not.Null);
      Assert.That(e.Cancelled, Is.False);
      Assert.That(box.Image, Is.Null, "nothing was loaded");
      Assert.That(canvas.RaisePaint().Operations, Does.Contain("image 9x9 @21,16,9,9"), "the error image is centered at its own size whatever the SizeMode");
    });
  }

  [Test]
  public void Given_a_missing_file_Then_LoadAsync_reports_the_error_and_shows_ErrorImage() {
    var error = new HeadlessImage(4, 4);
    var box = new PictureBox { Bounds = new(0, 0, 20, 20), ErrorImage = error };
    var canvas = Realize(box);

    var e = LoadAndWait(box, () => box.LoadAsync(Path.Combine(_directory, "nope.png")));

    Assert.Multiple(() => {
      Assert.That(e.Error, Is.InstanceOf<IOException>());
      Assert.That(canvas.RaisePaint().Operations, Does.Contain("image 4x4 @8,8,4,4"));
    });
  }

  [Test]
  public void Given_bytes_that_are_no_image_Then_the_load_fails_with_a_format_error() {
    var path = Path.Combine(_directory, "text.png");
    File.WriteAllText(path, "not an image");
    var box = new PictureBox();

    var e = LoadAndWait(box, () => box.LoadAsync(path));

    Assert.That(e.Error, Is.InstanceOf<FormatException>());
  }

  [Test]
  public void The_synchronous_Load_throws_on_failure_and_shows_ErrorImage() {
    var error = new HeadlessImage(4, 4);
    var box = new PictureBox { Bounds = new(0, 0, 20, 20), ErrorImage = error };
    var canvas = Realize(box);

    Assert.Throws<FileNotFoundException>(() => box.Load(Path.Combine(_directory, "nope.bmp")));
    Assert.That(canvas.RaisePaint().Operations, Does.Contain("image 4x4 @8,8,4,4"));
  }

  [Test]
  public void Load_without_a_location_is_an_error() {
    var box = new PictureBox();

    Assert.Multiple(() => {
      Assert.Throws<InvalidOperationException>(() => box.Load());
      Assert.Throws<InvalidOperationException>(() => box.LoadAsync());
    });
  }

  [Test]
  public void Load_of_an_url_sets_ImageLocation_and_loads_without_raising_LoadCompleted() {
    var path = this.WriteBmp(6, 2);
    var box = new PictureBox();
    var raised = false;
    box.LoadCompleted += (_, _) => raised = true;

    box.Load(path);

    Assert.Multiple(() => {
      Assert.That(box.ImageLocation, Is.EqualTo(path));
      Assert.That(box.Image?.Width, Is.EqualTo(6));
      Assert.That(raised, Is.False, "only the background load reports completion, as in Windows Forms");
    });
  }

  [Test]
  public void Given_WaitOnLoad_Then_the_first_paint_loads_synchronously() {
    var path = this.WriteBmp(8, 8);
    var box = new PictureBox { Bounds = new(0, 0, 20, 20), ImageLocation = path, WaitOnLoad = true };
    var canvas = Realize(box);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(box.Image?.Width, Is.EqualTo(8));
      Assert.That(g.Operations, Does.Contain("image 8x8 @0,0,8,8"), "the very paint that loaded it shows it");
    });
  }

  [Test]
  public void Given_WaitOnLoad_on_a_shown_box_Then_setting_ImageLocation_loads_at_once() {
    var path = this.WriteBmp(8, 3);
    var box = new PictureBox { WaitOnLoad = true };
    Realize(box);

    box.ImageLocation = path;

    Assert.That(box.Image?.Height, Is.EqualTo(3));
  }

  [Test]
  public void Given_WaitOnLoad_and_a_bad_location_Then_the_setter_shows_ErrorImage_instead_of_throwing() {
    var error = new HeadlessImage(2, 2);
    var box = new PictureBox { WaitOnLoad = true, ErrorImage = error, Bounds = new(0, 0, 10, 10) };
    var canvas = Realize(box);

    Assert.DoesNotThrow(() => box.ImageLocation = Path.Combine(_directory, "gone.bmp"));
    Assert.That(canvas.RaisePaint().Operations, Does.Contain("image 2x2 @4,4,2,2"));
  }

  [Test]
  public void Clearing_ImageLocation_removes_the_image_it_loaded_but_not_a_directly_set_one() {
    var path = this.WriteBmp(4, 4);
    var box = new PictureBox();
    box.Load(path);

    box.ImageLocation = null;
    Assert.That(box.Image, Is.Null);

    var direct = new HeadlessImage(3, 3);
    box.Image = direct;
    box.ImageLocation = "";
    Assert.That(box.Image, Is.SameAs(direct));
  }

  [Test]
  public void While_loading_the_InitialImage_shows_and_CancelAsync_keeps_it_and_reports_cancellation() {
    using var server = new SlowServer(Bmp(10, 10));
    var initial = new HeadlessImage(6, 6);
    var box = new PictureBox { Bounds = new(0, 0, 20, 20), InitialImage = initial };
    var canvas = Realize(box);
    var completed = new TaskCompletionSource<AsyncCompletedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
    box.LoadCompleted += (_, e) => completed.TrySetResult(e);

    box.LoadAsync(server.Url);
    Assert.That(canvas.RaisePaint().Operations, Does.Contain("image 6x6 @7,7,6,6"), "the initial image is centered while loading");
    Assert.That(server.HeadersSent.Wait(Timeout), Is.True);

    box.CancelAsync();

    Assert.That(completed.Task.Wait(Timeout), Is.True);
    Assert.Multiple(() => {
      Assert.That(completed.Task.Result.Cancelled, Is.True);
      Assert.That(box.Image, Is.Null);
      Assert.That(canvas.RaisePaint().Operations, Does.Contain("image 6x6 @7,7,6,6"), "a cancelled load leaves the image as it was");
    });
  }

  [Test]
  public void Given_an_http_URL_Then_LoadAsync_downloads_it_and_reports_progress() {
    var bytes = Bmp(16, 9);
    using var server = new SlowServer(bytes, delay: false);
    var box = new PictureBox();
    var progress = new List<int>();
    box.LoadProgressChanged += (_, e) => { lock (progress) progress.Add(e.ProgressPercentage); };

    var e = LoadAndWait(box, () => box.LoadAsync(server.Url));

    Assert.Multiple(() => {
      Assert.That(e.Error, Is.Null);
      Assert.That((box.Image?.Width, box.Image?.Height), Is.EqualTo((16, 9)));
      Assert.That(progress, Is.Not.Empty.And.Ordered);
      Assert.That(progress[^1], Is.EqualTo(100));
    });
  }

  [Test]
  public void A_direct_Image_cancels_a_running_load_without_overwriting_it() {
    using var server = new SlowServer(Bmp(10, 10));
    var box = new PictureBox();
    box.LoadAsync(server.Url);
    Assert.That(server.HeadersSent.Wait(Timeout), Is.True);
    var direct = new HeadlessImage(2, 2);

    box.Image = direct;
    server.Release();
    Thread.Sleep(200);

    Assert.That(box.Image, Is.SameAs(direct));
  }

  [Test]
  public void Given_SizeMode_AutoSize_Then_the_control_takes_the_image_size() {
    var box = new PictureBox { Bounds = new(5, 6, 100, 100), Image = new HeadlessImage(30, 20), SizeMode = PictureBoxSizeMode.AutoSize };

    Assert.That(box.Bounds, Is.EqualTo(new Rectangle(5, 6, 30, 20)));

    box.Image = new HeadlessImage(41, 17);
    Assert.That(box.Size, Is.EqualTo(new Size(41, 17)), "a new image resizes again");

    box.BorderStyle = BorderStyle.FixedSingle;
    Assert.That(box.Size, Is.EqualTo(new Size(43, 19)), "the border is added around the image");
  }

  [Test]
  public void Given_SizeMode_AutoSize_Then_the_image_paints_at_native_size_inside_the_border() {
    var box = new PictureBox { Image = new HeadlessImage(30, 20), SizeMode = PictureBoxSizeMode.AutoSize, BorderStyle = BorderStyle.FixedSingle };
    var canvas = Realize(box);

    Assert.That(canvas.RaisePaint().Operations, Does.Contain("image 30x20 @1,1,30,20"));
  }

  [Test]
  public void Given_SizeMode_AutoSize_Then_a_loaded_image_sizes_the_control() {
    var path = this.WriteBmp(25, 11);
    var box = new PictureBox { SizeMode = PictureBoxSizeMode.AutoSize };

    box.Load(path);

    Assert.That(box.Size, Is.EqualTo(new Size(25, 11)));
  }

  [Test]
  public void SizeModeChanged_fires_only_on_a_change() {
    var box = new PictureBox();
    var count = 0;
    box.SizeModeChanged += (_, _) => ++count;

    box.SizeMode = PictureBoxSizeMode.Zoom;
    box.SizeMode = PictureBoxSizeMode.Zoom;
    box.SizeMode = PictureBoxSizeMode.Normal;

    Assert.That(count, Is.EqualTo(2));
  }

  [Test]
  public void The_loading_members_default_like_Windows_Forms() {
    var box = new PictureBox();

    Assert.Multiple(() => {
      Assert.That(box.ImageLocation, Is.Null);
      Assert.That(box.WaitOnLoad, Is.False);
      Assert.That(box.ErrorImage, Is.Null);
      Assert.That(box.InitialImage, Is.Null);
    });
  }

  /// <summary>
  /// A one-shot HTTP server on a loopback port: it sends the headers (with Content-Length) and then,
  /// when delayed, holds the body back until <see cref="Release"/> so a load can be observed in flight.
  /// </summary>
  private sealed class SlowServer : IDisposable {
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly ManualResetEventSlim _release = new();
    private readonly Task _serve;

    public SlowServer(byte[] body, bool delay = true) {
      _listener.Start();
      this.Url = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/image.bmp";
      if (!delay)
        _release.Set();

      _serve = Task.Run(async () => {
        try {
          using var client = await _listener.AcceptTcpClientAsync();
          using var stream = client.GetStream();
          var buffer = new byte[4096];
          var request = new StringBuilder();
          while (!request.ToString().Contains("\r\n\r\n", StringComparison.Ordinal)) {
            var read = await stream.ReadAsync(buffer);
            if (read == 0)
              return;

            request.Append(Encoding.ASCII.GetString(buffer, 0, read));
          }

          var header = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: image/bmp\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
          await stream.WriteAsync(header);
          await stream.FlushAsync();
          this.HeadersSent.Set();
          _release.Wait(Timeout);
          for (var offset = 0; offset < body.Length; offset += 64)
            await stream.WriteAsync(body.AsMemory(offset, Math.Min(64, body.Length - offset)));
        } catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException) {
          // The client went away (a cancelled load) — nothing left to serve.
        }
      });
    }

    public string Url { get; }

    public ManualResetEventSlim HeadersSent { get; } = new();

    public void Release() => _release.Set();

    public void Dispose() {
      _release.Set();
      _listener.Stop();
      _serve.Wait(Timeout);
    }
  }
}
