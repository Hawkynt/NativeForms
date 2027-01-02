using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// The OS store of the CI leg it runs on: Credential Manager on Windows, the Keychain on macOS. Linux has its
/// own fixture, <see cref="LibSecretStoreTests"/>, which never touches the desktop's real keyring.
/// </summary>
[TestFixture]
public sealed class OsSecretStoreTests {
  [Test]
  public void Given_AKeyStored_Then_ANewStoreReadsItBackAndDeleteRemovesIt() {
    if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS())
      Assert.Ignore("Windows and macOS only; LibSecretStoreTests cover Linux on a private bus.");

    var id = SecretIds.New();
    const string key = "nf-test-key-0123456789-ünï";
    try {
      SecretStores.ForCurrentPlatform().Write(id, key);
      var restarted = SecretStores.ForCurrentPlatform();
      Assert.Multiple(() => {
        Assert.That(restarted.Read(id), Is.EqualTo(key));
        Assert.That(restarted.Read(SecretIds.New()), Is.Null);
      });
      restarted.Write(id, key + "-2");
      Assert.That(restarted.Read(id), Is.EqualTo(key + "-2"), "a second write replaces the first");
      Assert.That(restarted.Delete(id), Is.True);
      Assert.Multiple(() => {
        Assert.That(restarted.Read(id), Is.Null);
        Assert.That(restarted.Delete(id), Is.False);
      });
    } finally {
      try {
        SecretStores.ForCurrentPlatform().Delete(id);
      } catch (SecretStoreException) {
        // Already reported by the assertions.
      }
    }
  }
}

/// <summary>
/// libsecret against a private D-Bus session bus that this fixture starts with no service on it, so the
/// desktop's own keyring is never touched (the fixture checks the bus GUID before every test). First the
/// "no secret service" case, then GNOME Keyring is started on the same bus for the round trip; that half
/// needs <c>gnome-keyring-daemon</c> (on <c>PATH</c>, or <c>NATIVEFORMS_TEST_KEYRING_DAEMON</c>).
/// </summary>
[TestFixture]
[NonParallelizable]
[SupportedOSPlatform("linux")]
public sealed partial class LibSecretStoreTests {
  private string _root = null!;
  private string _home = null!;
  private Process? _bus;
  private Process? _keyring;
  private string _guid = null!;
  private string _address = null!;

  [OneTimeSetUp]
  public void StartPrivateBus() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("Linux only.");

    if (!NativeLibrary.TryLoad("libsecret-1.so.0", out _))
      Assert.Ignore("libsecret is not installed.");

    var daemon = Which("dbus-daemon");
    if (daemon is null)
      Assert.Ignore("dbus-daemon is not installed.");

    // Short: the bus socket's path must fit a sockaddr_un (108 bytes).
    _root = Path.Combine(Path.GetTempPath(), "nf-sec-" + Guid.NewGuid().ToString("N")[..8]);
    _home = Path.Combine(_root, "home");
    var sockets = Path.Combine(_root, "bus");
    Directory.CreateDirectory(_home);
    Directory.CreateDirectory(sockets);
    var config = Path.Combine(_root, "bus.conf");
    // A session bus with no service directories, so nothing can be activated on it.
    File.WriteAllText(config, $"""
      <!DOCTYPE busconfig PUBLIC "-//freedesktop//DTD D-Bus Bus Configuration 1.0//EN" "http://www.freedesktop.org/standards/dbus/1.0/busconfig.dtd">
      <busconfig>
        <type>session</type>
        <listen>unix:dir={sockets}</listen>
        <policy context="default">
          <allow send_destination="*" eavesdrop="true"/>
          <allow eavesdrop="true"/>
          <allow own="*"/>
        </policy>
      </busconfig>
      """);
    var start = new ProcessStartInfo(daemon, ["--config-file=" + config, "--nofork", "--print-address=1"]) {
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      UseShellExecute = false,
    };
    _bus = Process.Start(start)!;
    _address = _bus.StandardOutput.ReadLine() ?? throw new InvalidOperationException("dbus-daemon printed no address: " + _bus.StandardError.ReadToEnd());
    _guid = _address[(_address.IndexOf("guid=", StringComparison.Ordinal) + 5)..];

    // GDBus reads the address once, at the first connection of the process. If anything connected to the
    // session bus before, this process stays on that bus, and the fixture must not run.
    setenv("DBUS_SESSION_BUS_ADDRESS", _address, 1);
    if (SessionBusGuid() != _guid)
      Assert.Ignore("This process already talks to another session bus; refusing to touch the desktop's keyring.");
  }

  [OneTimeTearDown]
  public void StopPrivateBus() {
    Stop(_keyring);
    Stop(_bus);
    if (_root is not null && Directory.Exists(_root))
      Directory.Delete(_root, recursive: true);
  }

  [Test, Order(1)]
  public void Given_NoSecretService_Then_SavingFailsWithAnActionableMessageAndNothingIsWritten() {
    this.AssertPrivateBus();
    var vault = new ApiKeyVault(new LibSecretStore(), new SecretRedactor());
    const string key = "sk-ant-api03-never-written-anywhere";
    var error = Assert.Throws<SecretStoreException>(() => vault.Save(key))!;
    Assert.Multiple(() => {
      Assert.That(error.Message, Does.Contain("no Secret Service is running"));
      Assert.That(error.Message, Does.Contain("gnome-keyring-daemon"));
      Assert.That(error.Message, Does.Contain("The key was not saved"));
      Assert.That(error.Message, Does.Not.Contain(key));
      Assert.That(Directory.EnumerateFileSystemEntries(_home, "*", SearchOption.AllDirectories), Is.Empty, "nothing written to disk");
    });
  }

  [Test, Order(2)]
  public void Given_AKeyStored_Then_ANewStoreReadsItBackAndDeleteRemovesIt() {
    this.AssertPrivateBus();
    this.StartKeyring();
    var id = SecretIds.New();
    const string key = "nf-test-key-0123456789-ünï";
    new LibSecretStore().Write(id, key);
    var restarted = new LibSecretStore();
    Assert.Multiple(() => {
      Assert.That(restarted.Read(id), Is.EqualTo(key));
      Assert.That(restarted.Read(SecretIds.New()), Is.Null);
    });
    restarted.Write(id, key + "-2");
    Assert.That(restarted.Read(id), Is.EqualTo(key + "-2"), "a second write replaces the first");
    Assert.That(restarted.Delete(id), Is.True);
    Assert.Multiple(() => {
      Assert.That(restarted.Read(id), Is.Null);
      Assert.That(restarted.Delete(id), Is.False);
    });
  }

  private void AssertPrivateBus() {
    if (SessionBusGuid() != _guid)
      Assert.Fail("The session bus changed under the fixture.");
  }

  private void StartKeyring() {
    if (_keyring is not null)
      return;

    var daemon = Environment.GetEnvironmentVariable("NATIVEFORMS_TEST_KEYRING_DAEMON") is { Length: > 0 } configured ? configured : Which("gnome-keyring-daemon");
    if (daemon is null)
      Assert.Ignore("gnome-keyring-daemon is not installed (set NATIVEFORMS_TEST_KEYRING_DAEMON to run this).");

    var runtime = Path.Combine(_root, "runtime");
    Directory.CreateDirectory(runtime);
    if (!OperatingSystem.IsWindows())
      File.SetUnixFileMode(runtime, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

    var start = new ProcessStartInfo(daemon, ["--foreground", "--unlock", "--components=secrets"]) {
      RedirectStandardInput = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      UseShellExecute = false,
    };
    start.Environment["DBUS_SESSION_BUS_ADDRESS"] = _address;
    start.Environment["HOME"] = _home;
    start.Environment["XDG_DATA_HOME"] = Path.Combine(_home, "data");
    start.Environment["XDG_CONFIG_HOME"] = Path.Combine(_home, "config");
    start.Environment["XDG_RUNTIME_DIR"] = runtime;
    start.Environment.Remove("DISPLAY");
    start.Environment.Remove("WAYLAND_DISPLAY");
    _keyring = Process.Start(start)!;
    _keyring.StandardInput.Write("test-keyring-password");
    _keyring.StandardInput.Close();
    _keyring.BeginOutputReadLine();
    _keyring.BeginErrorReadLine();

    // Wait until the daemon owns org.freedesktop.secrets on the bus.
    var probe = SecretIds.New();
    var deadline = DateTime.UtcNow.AddSeconds(20);
    while (true) {
      try {
        new LibSecretStore().Read(probe);
        return;
      } catch (SecretStoreException) when (DateTime.UtcNow < deadline && !_keyring.HasExited) {
        Thread.Sleep(200);
      }
    }
  }

  private static string? Which(string program) {
    foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)) {
      var candidate = Path.Combine(folder, program);
      if (File.Exists(candidate))
        return candidate;
    }

    return null;
  }

  private static void Stop(Process? process) {
    if (process is null)
      return;

    try {
      if (!process.HasExited) {
        process.Kill(entireProcessTree: true);
        process.WaitForExit(5000);
      }
    } catch (InvalidOperationException) {
      // Gone already.
    }

    process.Dispose();
  }

  private static unsafe string? SessionBusGuid() {
    nint error = 0;
    var connection = g_bus_get_sync(2 /* G_BUS_TYPE_SESSION */, 0, &error);
    if (connection == 0)
      return null;

    try {
      return Marshal.PtrToStringUTF8(g_dbus_connection_get_guid(connection));
    } finally {
      g_object_unref(connection);
    }
  }

  [LibraryImport("libc", StringMarshalling = StringMarshalling.Utf8)]
  private static partial int setenv(string name, string value, int overwrite);

  [LibraryImport("libgio-2.0.so.0")]
  private static unsafe partial nint g_bus_get_sync(int busType, nint cancellable, nint* error);

  [LibraryImport("libgio-2.0.so.0")]
  private static partial nint g_dbus_connection_get_guid(nint connection);

  [LibraryImport("libgobject-2.0.so.0")]
  private static partial void g_object_unref(nint instance);
}
