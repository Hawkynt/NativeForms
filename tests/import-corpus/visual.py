"""Capture each converted WinForms corpus form and its original, both running on Windows (#477).

run.py --visual calls capture() after the corpus tests. They leave, per WinForms sample,
artifacts/<sample>/source.txt (the project they converted), the converted build under converted/<sample>
and, per form, <form>.bounds.txt (the original and converted type names and the components the original
designer code creates). This builds the original project as authored; then hosts/winforms opens the
original type from that build and hosts/nativeforms the converted type from its build on the Win32 backend.
Each writes <form>.original.* or <form>.converted.*: the client area as PNG, the control bounds, and notes
or an error. ImportVisualTests compares the pairs.
"""
import os
from pathlib import Path
import shutil
import subprocess
import zlib

HERE = Path(__file__).resolve().parent
BUILD_TIMEOUT = 900
FORM_TIMEOUT = 60
# A blinking caret changes a few pixels; a form with live content changes more than this share of them.
LIVE_SHARE = 0.005


def msbuild():
    """Visual Studio's MSBuild, for projects the .NET SDK cannot build (non-SDK projects with old imports)."""
    vswhere = Path(os.environ.get("ProgramFiles(x86)", r"C:\Program Files (x86)")) / "Microsoft Visual Studio" / "Installer" / "vswhere.exe"
    if not vswhere.is_file():
        return None
    found = subprocess.run([str(vswhere), "-latest", "-requires", "Microsoft.Component.MSBuild", "-find", r"MSBuild\**\Bin\MSBuild.exe"],
                           capture_output=True, text=True).stdout.splitlines()
    return found[0] if found else None


def build(project, log):
    """
    Builds a project or solution as authored: the .NET SDK first, then Visual Studio's MSBuild. When neither
    can, it retargets a .NET Framework project whose reference assemblies the runner lacks (4.5.2, say)
    to 4.8, the runtime it runs on anyway, and says so. A project template's target framework parameter
    (FrameworkParameter) gets the version its folder names and its implicit usings, as dotnet new fills
    them in by default. Returns None when nothing builds, else the retargeting ("" when built as
    authored).
    """
    template = project.read_text(encoding="utf-8-sig", errors="replace") if project.suffix == ".csproj" else ""
    dotnet = ["dotnet", "build", str(project), "-c", "Release", "-nologo", "-nodeReuse:false"]
    if "FrameworkParameter" in template:
        version = project.parent.name if project.parent.name.startswith("net") else "net10.0"
        project.write_text(template.replace("FrameworkParameter", version), encoding="utf-8")
        dotnet.append("-p:csharpFeature_ImplicitUsings=true")
    tool = msbuild()
    attempts = [("", dotnet)]
    if tool:
        # packages.config projects restore only on request.
        visual_studio = [tool, str(project), "-restore", "-p:RestorePackagesConfig=true", "-p:Configuration=Release",
                         "-nologo", "-nodeReuse:false", "-m"]
        # A Client Profile target (4.0 Client) retargets to the full framework: 4.8 has no profiles.
        attempts += [("", visual_studio), ("retargeted to .NET Framework 4.8",
                                           visual_studio + ["-p:TargetFrameworkVersion=v4.8", "-p:TargetFrameworkProfile="])]
    with open(log, "w", encoding="utf-8") as out:
        for retargeted, command in attempts:
            out.write("> " + " ".join(command) + "\n")
            out.flush()
            try:
                if subprocess.run(command, cwd=project.parent, stdout=out, stderr=subprocess.STDOUT, timeout=BUILD_TIMEOUT).returncode == 0:
                    return retargeted
            except subprocess.TimeoutExpired:
                out.write("timed out\n")
    return None


def assemblies(root, toolkit=True):
    """
    The build's outputs under root, executables first: the host searches its own assemblies for the form
    type and resolves dependencies from the rest. Without toolkit, the NativeForms assemblies are left to
    the NativeForms host's own copies.
    """
    found = {}
    for path in sorted(root.rglob("*")):
        parts = {p.lower() for p in path.parts}
        if path.suffix.lower() not in (".exe", ".dll") or "bin" not in parts or "obj" in parts:
            continue
        if not toolkit and path.name.lower().startswith("hawkynt."):
            continue
        found.setdefault(path.name.lower(), path)
    return sorted(found.values(), key=lambda p: (p.suffix.lower() != ".exe", str(p)))


def framework(path):
    """Whether an assembly was built for .NET Framework: it references mscorlib, a .NET build System.Runtime."""
    data = path.read_bytes()
    return b"mscorlib" in data and b"System.Runtime\x00" not in data


def hosts(work, packages, version):
    """
    Builds both hosts outside this tree, so the repository's build settings do not reach them; the
    NativeForms host restores the toolkit packed from this tree, as the converted projects do.
    """
    folder = work / "hosts"
    shutil.copytree(HERE / "hosts", folder, dirs_exist_ok=True)
    (folder / "nativeforms" / "NuGet.config").write_text(f"""<configuration>
  <config><add key="globalPackagesFolder" value="{packages / 'cache'}" /></config>
  <packageSources><clear /><add key="tree" value="{packages / 'feed'}" /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources>
  <packageSourceMapping>
    <packageSource key="tree"><package pattern="Hawkynt.NativeForms*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
""", encoding="utf-8")
    for name in ("winforms", "nativeforms"):
        subprocess.run(["dotnet", "build", str(folder / name), "-c", "Release", "-nologo", "-nodeReuse:false",
                        f"-p:NativeFormsVersion={version}"], check=True)
    return {"framework": folder / "winforms" / "bin" / "Release" / "net48" / "WinFormsHost.exe",
            "net": folder / "winforms" / "bin" / "Release" / "net10.0-windows" / "WinFormsHost.exe",
            "converted": folder / "nativeforms" / "bin" / "Release" / "net10.0" / "NativeFormsHost.exe"}


def header(bounds, key):
    for line in bounds.read_text(encoding="utf-8").splitlines():
        if line.startswith(key + " | "):
            return line[len(key) + 3:]
    return None


def run_host(executable, name, stem, side, candidates):
    """Runs one host; returns its exit code (3: no candidate has the type), writing the error file on a timeout."""
    error = Path(f"{stem}.{side}.error.txt")
    try:
        return subprocess.run([str(executable), name, stem, *map(str, candidates)], timeout=FORM_TIMEOUT,
                              capture_output=True, text=True).returncode
    except subprocess.TimeoutExpired:
        error.write_text(f"{name} did not finish opening within {FORM_TIMEOUT} s\n", encoding="utf-8")
        return 1


def pixels(png):
    """The RGB rows of a PNG the hosts wrote (Capture.WritePng: one IDAT, filter None): (width, bytes)."""
    width = int.from_bytes(png[16:20], "big")
    start = png.index(b"IDAT") + 4
    raw = zlib.decompress(png[start:start + int.from_bytes(png[start - 8:start - 4], "big")])
    stride = 1 + width * 3
    return width, b"".join(raw[row + 1:row + stride] for row in range(0, len(raw), stride))


def changed(first, second):
    """The share of the pixels two host captures differ in; 1 when their sizes differ."""
    (width, a), (other, b) = pixels(first), pixels(second)
    if width != other or len(a) != len(b):
        return 1.0
    count = sum(1 for i in range(0, len(a), 3) if a[i:i + 3] != b[i:i + 3])
    return count / max(1, len(a) // 3)


def capture(work, artifacts, packages, version):
    """Captures both sides of every converted form under artifacts; returns how many originals it captured."""
    executables = hosts(work, packages, version)
    captured = 0
    for sample in sorted(p for p in artifacts.iterdir() if (p / "source.txt").is_file()):
        forms = sorted(f for f in sample.glob("*.bounds.txt") if not f.name.endswith((".original.bounds.txt", ".converted.bounds.txt")))
        if not forms:
            continue
        project = work / "sources" / (sample / "source.txt").read_text(encoding="utf-8").strip()
        retargeted = build(project, sample / "original-build.log")
        built = retargeted is not None
        if retargeted:
            print(f"visual: {sample.name}: {retargeted}", flush=True)
        candidates = assemblies(project.parent) if built else []
        # The build's own assemblies decide the host; the framework and package ones only resolve.
        dependencies = [p for p in candidates if p.name.lower().startswith(("system.", "microsoft."))]
        own = [p for p in candidates if p not in dependencies]
        groups = {"framework": [p for p in own if framework(p)]}
        groups["net"] = [p for p in own if p not in groups["framework"]]
        converted_root = work / "converted" / sample.name
        converted = assemblies(converted_root, toolkit=False) if converted_root.is_dir() else []
        for bounds in forms:
            stem = str(bounds)[:-len(".bounds.txt")]
            error = Path(stem + ".original.error.txt")
            name = header(bounds, "type")
            result = None
            if not built:
                error.write_text("the original project did not build (original-build.log)\n", encoding="utf-8")
            elif not name:
                error.write_text("the converted form names no original type\n", encoding="utf-8")
            else:
                for flavor in ("framework", "net"):
                    if groups[flavor]:
                        result = run_host(executables[flavor], name, stem, "original", groups[flavor] + dependencies)
                        if result != 3:
                            break
                if result == 0:
                    captured += 1
                    error.unlink(missing_ok=True)
                    # Opened once more: a form that fills itself from Random or the clock looks different each time.
                    picture = Path(stem + ".original.png").read_bytes()
                    if run_host(executables[flavor], name, stem, "original", groups[flavor] + dependencies) != 0 \
                            or changed(picture, Path(stem + ".original.png").read_bytes()) > LIVE_SHARE:
                        Path(stem + ".original.live.txt").write_text("the original looks different each time it opens\n", encoding="utf-8")
                        Path(stem + ".original.png").write_bytes(picture)
                        error.unlink(missing_ok=True)
                    if retargeted:
                        note = Path(stem + ".original.note.txt")
                        previous = note.read_text(encoding="utf-8") if note.is_file() else ""
                        note.write_text(f"the original was {retargeted}\n" + previous, encoding="utf-8")
                elif result in (None, 3):
                    error.write_text(f"{name} is in none of the {len(own)} assemblies the build made\n", encoding="utf-8")
                elif result != 4 and not error.is_file():
                    error.write_text(f"{name}: the host exited with {result}\n", encoding="utf-8")
            if result == 4:
                skip = Path(stem + ".original.skip.txt").read_text(encoding="utf-8").strip()
                print(f"visual: {sample.name}/{Path(stem).name}: not compared, {skip}", flush=True)
                continue
            print(f"visual: {sample.name}/{Path(stem).name}: {'captured' if result == 0 else error.read_text(encoding='utf-8').splitlines()[0]}", flush=True)

            converted_name = header(bounds, "converted")
            if not converted:
                Path(stem + ".converted.error.txt").write_text("the conversion did not build\n", encoding="utf-8")
            elif converted_name and run_host(executables["converted"], converted_name, stem, "converted", converted) == 3:
                Path(stem + ".converted.error.txt").write_text(f"{converted_name} is in none of the converted assemblies\n", encoding="utf-8")
    return captured
