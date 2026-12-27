using System.Buffers.Binary;
using System.Drawing;
using System.Text;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The drop description on Win32 (#764, PRD §8): what a target sets through <see cref="DragEventArgs.DropImageType"/>,
/// <see cref="DragEventArgs.Message"/> and <see cref="DragEventArgs.MessageReplacementToken"/> reaches the OLE drag's
/// data object as <c>CFSTR_DROPDESCRIPTION</c>, which the shell's drag image draws, and is taken off again when the
/// drag leaves. The <c>DROPDESCRIPTION</c> layout is pure memory and runs everywhere; the drop target fed through its
/// vtable needs global memory and reports itself ignored off Windows.
/// </summary>
[TestFixture]
internal sealed unsafe class Win32DropDescriptionTests {
  private sealed class DropSurface : OwnerDrawnControl;

  private static void RequireWindows() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Global memory and OLE exist only on Windows.");
  }

  private static void* Slot(nint instance, int slot) => ((void**)*(void**)instance)[slot];

  [Test]
  public void Given_a_description_when_encoded_then_it_is_the_image_type_and_two_terminated_MAX_PATH_strings() {
    var bytes = Win32DropDescription.Encode(DropImageType.Link, "%1 (shellapi.h)", "DragAcceptFiles");

    Assert.Multiple(() => {
      Assert.That(bytes, Has.Length.EqualTo(4 + 2 * 260 * 2));
      Assert.That(BinaryPrimitives.ReadInt32LittleEndian(bytes), Is.EqualTo(4), "DROPIMAGE_LINK");
      Assert.That(Text(bytes, 4), Is.EqualTo("%1 (shellapi.h)"));
      Assert.That(Text(bytes, 4 + 520), Is.EqualTo("DragAcceptFiles"));
      Assert.That(BinaryPrimitives.ReadInt32LittleEndian(Win32DropDescription.Encode(DropImageType.Invalid, "", "")), Is.EqualTo(-1));
    });
  }

  [Test]
  public void Given_a_message_longer_than_MAX_PATH_when_encoded_then_it_is_cut_and_still_terminated() {
    var bytes = Win32DropDescription.Encode(DropImageType.Copy, new string('m', 400), new string('i', 300));

    Assert.Multiple(() => {
      Assert.That(Text(bytes, 4), Is.EqualTo(new string('m', 259)));
      Assert.That(Text(bytes, 4 + 520), Is.EqualTo(new string('i', 259)));
    });
  }

  [Test]
  public void Given_a_target_that_describes_the_drop_when_an_OLE_drag_enters_then_the_data_object_carries_the_description_until_it_leaves() {
    RequireWindows();
    var (window, target) = CreateScene();
    target.DragEnter += (_, e) => {
      e.Effect = DragDropEffects.Copy;
      e.DropImageType = DropImageType.Copy;
      e.Message = "Copy to %1";
      e.MessageReplacementToken = "Cats";
    };
    var data = Win32VirtualFileDataObject.Create([new VirtualFile("cat.txt", () => new MemoryStream([1]), 1)]);
    var dropTarget = Win32DropTarget.Create(window);
    try {
      var point = new NativeMethods.POINT { x = 10, y = 10 };
      uint effect = 1;
      ((delegate* unmanaged<nint, nint, uint, NativeMethods.POINT, uint*, int>)Slot(dropTarget, 3))(dropTarget, data, 1, point, &effect);
      var during = Stored(data, "DropDescription");
      var showingText = Stored(data, "IsShowingText");
      ((delegate* unmanaged<nint, int>)Slot(dropTarget, 5))(dropTarget);
      var after = Stored(data, "DropDescription");
      var answered = effect;

      Assert.Multiple(() => {
        Assert.That(answered, Is.EqualTo(1u));
        Assert.That(during, Is.Not.Null);
        Assert.That(BinaryPrimitives.ReadInt32LittleEndian(during!), Is.EqualTo(1), "DROPIMAGE_COPY");
        Assert.That(Text(during!, 4), Is.EqualTo("Copy to %1"));
        Assert.That(Text(during!, 4 + 520), Is.EqualTo("Cats"));
        Assert.That(BinaryPrimitives.ReadInt32LittleEndian(showingText!), Is.EqualTo(1));
        Assert.That(BinaryPrimitives.ReadInt32LittleEndian(after!), Is.EqualTo(-1), "leaving takes the description off (DROPIMAGE_INVALID)");
      });
    } finally {
      NativeMethods.Release(dropTarget);
      NativeMethods.Release(data);
    }
  }

  [Test]
  public void Given_a_target_without_a_description_when_an_OLE_drag_hovers_then_the_data_object_is_left_alone() {
    RequireWindows();
    var (window, target) = CreateScene();
    target.DragEnter += (_, e) => e.Effect = DragDropEffects.Copy;
    var data = Win32VirtualFileDataObject.Create([new VirtualFile("cat.txt", () => new MemoryStream([1]), 1)]);
    var dropTarget = Win32DropTarget.Create(window);
    try {
      var point = new NativeMethods.POINT { x = 10, y = 10 };
      uint effect = 1;
      ((delegate* unmanaged<nint, nint, uint, NativeMethods.POINT, uint*, int>)Slot(dropTarget, 3))(dropTarget, data, 1, point, &effect);
      ((delegate* unmanaged<nint, uint, NativeMethods.POINT, uint*, int>)Slot(dropTarget, 4))(dropTarget, 1, point, &effect);

      Assert.That(Stored(data, "DropDescription"), Is.Null);
    } finally {
      NativeMethods.Release(dropTarget);
      NativeMethods.Release(data);
    }
  }

  private static (Hawkynt.NativeForms.Backends.IWindowPeer Window, DropSurface Target) CreateScene() {
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    var target = new DropSurface { Bounds = new(0, 0, 300, 200), AllowDrop = true };
    form.Controls.Add(target);
    var window = form.RealizeWindow(new HeadlessBackend());
    ((HeadlessPeer)target.Peer!).ScreenOrigin = Point.Empty;
    return (window, target);
  }

  /// <summary>The bytes the data object holds under the registered <paramref name="format"/>, or <see langword="null"/>.</summary>
  private static byte[]? Stored(nint data, string format) {
    var formatEtc = new NativeMethods.FORMATETC {
      cfFormat = (ushort)NativeMethods.RegisterClipboardFormatW(format),
      dwAspect = NativeMethods.DVASPECT_CONTENT,
      lindex = -1,
      tymed = NativeMethods.TYMED_HGLOBAL,
    };
    NativeMethods.STGMEDIUM medium;
    if (NativeMethods.GetData(data, &formatEtc, &medium) != NativeMethods.S_OK)
      return null;

    try {
      var size = (int)NativeMethods.GlobalSize(medium.handle);
      var block = NativeMethods.GlobalLock(medium.handle);
      try {
        return new ReadOnlySpan<byte>((void*)block, size).ToArray();
      } finally {
        NativeMethods.GlobalUnlock(medium.handle);
      }
    } finally {
      NativeMethods.ReleaseStgMedium(&medium);
    }
  }

  private static string Text(byte[] bytes, int offset) {
    var chars = Encoding.Unicode.GetString(bytes, offset, 520);
    return chars[..chars.IndexOf('\0')];
  }
}
