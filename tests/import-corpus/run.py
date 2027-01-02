"""Verify the pinned input files, then migrate, build, open and render each sample."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
import json
import os
from pathlib import Path
import random
import shutil
import subprocess
import sys
import tempfile
import time
from urllib.parse import quote
from urllib.error import HTTPError
from urllib.request import urlopen


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
# The converted samples build against the toolkit of this tree, so a member mapped here compiles before
# its package is released. A prerelease version below every release never matches a published package.
VERSION = "0.0.0-corpus"
PACKAGES = ["NativeForms.Core", "NativeForms.Backends.Windows", "NativeForms.Backends.Gtk",
            "NativeForms.Backends.MacOS", "NativeForms.WinForms", "NativeForms.Charting",
            "NativeForms.FastColoredTextBox"]


# A download that fails with a 5xx or a connection error is tried again, up to ATTEMPTS times in all, waiting
# 2, 4, 8, 16, 32 s (each stretched by up to half, so the parallel downloads do not return together). The raw
# host answers bursts with 503 "Backend.max_conn reached" for longer than the 7 s the old retry waited. A 4xx
# fails at once: the file is not there, and waiting does not change that.
ATTEMPTS = 6


def download(url, opener=urlopen, sleep=time.sleep):
    """The bytes at url, retried on a 5xx answer or a connection error; any other failure is raised at once."""
    for attempt in range(ATTEMPTS):
        try:
            with opener(url, timeout=30) as response:
                return response.read()
        except HTTPError as error:
            if error.code < 500 or attempt == ATTEMPTS - 1:
                raise
            reason = f"HTTP {error.code}"
        except OSError as error:
            if attempt == ATTEMPTS - 1:
                raise
            reason = str(error)
        delay = 2 ** (attempt + 1) * (1 + random.random() / 2)
        print(f"download: {url}: {reason}; retrying in {delay:.0f} s", flush=True)
        sleep(delay)


def fetch(job):
    url, digest, cached, target = job
    data = cached.read_bytes() if cached.is_file() else b""
    if sha256(data).hexdigest() != digest:
        data = download(url)
        if sha256(data).hexdigest() != digest:
            raise ValueError(f"SHA-256 mismatch for {url}")
        cached.write_bytes(data)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(data)


def replace(target, changes):
    """Turns a pinned file into the variant sources.json describes: each old text occurs once and becomes the new one."""
    text = target.read_text(encoding="utf-8")
    for old, new in changes:
        if text.count(old) != 1:
            raise ValueError(f"{target}: the text to replace occurs {text.count(old)} times: {old[:80]}")
        text = text.replace(old, new)
    target.write_text(text, encoding="utf-8")


def prepare(cache, folder, selected):
    cache.mkdir(parents=True, exist_ok=True)
    jobs = []
    sources = json.loads((HERE / "sources.json").read_text(encoding="utf-8"))
    for key, sample in sources.items():
        if selected != "all" and sample.get("set", "core") != selected:
            continue
        repository = sample.get("repository", key)
        # A variant of a repository's project gets a folder of its own.
        name = sample.get("folder", repository.split("/")[1])
        for path, digest in sample["files"].items():
            url = f'https://raw.githubusercontent.com/{repository}/{sample["commit"]}/{quote(path)}'
            jobs.append((url, digest, cache / digest, folder / "sources" / name / path))
    # Only verified manifest entries reach the build. Never build directly out of the cache.
    with ThreadPoolExecutor(max_workers=5) as pool:
        list(pool.map(fetch, jobs))
    for key, sample in sources.items():
        for path, changes in sample.get("replace", {}).items():
            target = folder / "sources" / sample.get("folder", key.split("/")[1]) / path
            if target.is_file():
                replace(target, changes)
    # Self-made samples for shapes the pinned projects lack (custom controls, visual inheritance).
    shutil.copytree(HERE / "local", folder / "sources" / "local")
    shutil.copytree(HERE / "baselines", folder / "baselines")
    shutil.copy(HERE / "visual.txt", folder / "visual.txt")


def pack(folder):
    """Pack every NativeForms package of this tree once per run into a fresh local feed."""
    feed = folder / "feed"
    if feed.exists():
        shutil.rmtree(feed)
    # The restore cache keeps other packages between runs. Drop the previous run's toolkit packages:
    # NuGet never re-extracts a version it already holds, so they would shadow the new ones.
    for cached in (folder / "cache").glob("hawkynt.nativeforms*"):
        shutil.rmtree(cached)
    for name in PACKAGES:
        project = ROOT / name / f"{name}.csproj"
        if project.is_file():
            subprocess.run(["dotnet", "pack", str(project), "-c", "Release", "--nologo", "-o", str(feed),
                            f"-p:PackageVersion={VERSION}"], cwd=ROOT, check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", type=Path, default=Path(tempfile.gettempdir()) / "nf-import-cache")
    parser.add_argument("--output", type=Path, default=ROOT / "artifacts" / "import-corpus")
    parser.add_argument("--packages", type=Path, default=ROOT / "artifacts" / "import-corpus-packages",
                        help="Folder for the packed feed and the restore cache of the converted projects")
    parser.add_argument("--headless", action="store_true", help="Render with the managed bitmap only")
    parser.add_argument("--set", choices=["core", "wide", "all"], default="core",
                        help="core runs on every change, wide on the weekly schedule")
    parser.add_argument("--sample", action="append", default=[],
                        help="run only this sample of the set, such as charts (repeatable)")
    parser.add_argument("--visual", action="store_true",
                        help="Windows: also build each original WinForms project and compare its forms with the conversions")
    parser.add_argument("--regenerate-visual", action="store_true",
                        help="with --visual, write the tightened scores back to tests/import-corpus/visual.txt")
    parser.add_argument("--regressions-only", action="store_true",
                        help="wide samples fail only on a worse build, fewer forms or a form that no longer opens; "
                             "every other difference is reported as drift. The core set stays exact")
    parser.add_argument("--write-baselines", action="store_true",
                        help="after a passing run, copy each sample's actual.txt over its baseline")
    args = parser.parse_args()
    if args.visual and (sys.platform != "win32" or args.headless):
        parser.error("--visual needs Windows and the native renderer: the originals are WinForms builds")
    with tempfile.TemporaryDirectory(prefix="nf-") as work:
        folder = Path(work)
        prepare(args.cache, folder, args.set)
        native = not args.headless and sys.platform != "darwin"
        packages = args.packages.resolve()
        env = dict(os.environ, NATIVEFORMS_CORPUS=work, NATIVEFORMS_NATIVE_SMOKE="1" if native else "0",
                   NATIVEFORMS_CORPUS_PACKAGES=str(packages), NATIVEFORMS_CORPUS_VERSION=VERSION,
                   NATIVEFORMS_KEEP_CONVERTED="1" if args.visual else "0",
                   NATIVEFORMS_CORPUS_REGRESSIONS_ONLY="1" if args.regressions_only else "0")
        # Restore the WinForms reference pack used by NativeForms.Design.Tests on non-Windows runners.
        subprocess.run(["dotnet", "restore", "NativeForms.sln"], cwd=ROOT, check=True)
        pack(packages)
        selection = {"core": "&TestCategory!=Wide", "wide": "&TestCategory=Wide", "all": ""}[args.set]
        if args.sample:
            # The test name is Pinned_project_builds_opens_and_renders(<sample>); the filter escapes parentheses.
            selection += "&(" + "|".join(f"Name~\\({name}\\)" for name in args.sample) + ")"
        cmd = ["dotnet", "test", "NativeForms.Designer.Tests", "-c", "Release", "--no-restore",
               "--filter", "FullyQualifiedName~ImportCorpusTests" + selection]
        if native and sys.platform == "linux":
            cmd = ["xvfb-run", "-a", *cmd]
        try:
            corpus = subprocess.run(cmd, cwd=ROOT, env=env)
            if args.visual:
                # The migration baselines are the corpus jobs' concern; this run reports how the forms look.
                if corpus.returncode:
                    print("visual: the corpus tests failed; comparing the forms they converted", flush=True)
                compare(folder, env, packages, args.regenerate_visual)
            elif corpus.returncode:
                raise subprocess.CalledProcessError(corpus.returncode, cmd)
            if args.write_baselines:
                write_baselines(folder / "artifacts")
        finally:
            if args.regressions_only:
                report_drift(folder / "artifacts")
            if (folder / "artifacts").is_dir():
                shutil.copytree(folder / "artifacts", args.output, dirs_exist_ok=True)


def write_baselines(artifacts):
    """Refreshes the committed baseline of every sample the run produced, after it passed."""
    written = 0
    for actual in sorted(artifacts.glob("*/actual.txt")):
        baseline = HERE / "baselines" / f"{actual.parent.name}.txt"
        if not baseline.is_file() or baseline.read_bytes() != actual.read_bytes():
            shutil.copyfile(actual, baseline)
            written += 1
    print(f"baselines: {written} refreshed", flush=True)


def report_drift(artifacts):
    """Lists the differences --regressions-only does not fail on, in the log and the job summary."""
    drifts = sorted(artifacts.glob("*/drift.txt")) if artifacts.is_dir() else []
    lines = ["## Import corpus: drift against the baselines (not gating)", ""]
    if not drifts:
        lines.append("Every sample matches its baseline.")
    for drift in drifts:
        rows = drift.read_text(encoding="utf-8").splitlines()
        # The summary holds 1 MiB a step; the artifact keeps every row.
        shown = rows[:200] + ([f"... {len(rows) - 200} more in artifacts/import-corpus/{drift.parent.name}/drift.txt"] if len(rows) > 200 else [])
        lines += [f"<details><summary><code>{drift.parent.name}</code>: {len(rows)} row(s)</summary>", "",
                  "```diff", *shown, "```", "", "</details>", ""]
    text = "\n".join(lines) + "\n"
    print(text, flush=True)
    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary:
        with open(summary, "a", encoding="utf-8") as out:
            out.write(text)


def compare(folder, env, packages, regenerate):
    """Captures both sides of each converted form, then compares the pairs and holds them to visual.txt."""
    import visual
    captured = visual.capture(folder, folder / "artifacts", packages, VERSION)
    print(f"visual: captured {captured} originals", flush=True)
    env = dict(env, NATIVEFORMS_VISUAL="1")
    if regenerate:
        env["NATIVEFORMS_VISUAL_BASELINE"] = str(HERE / "visual.txt")
    try:
        subprocess.run(["dotnet", "test", "NativeForms.Designer.Tests", "-c", "Release", "--no-build",
                        "--filter", "FullyQualifiedName~ImportVisualTests.Original_and_converted_forms_look_alike"],
                       cwd=ROOT, env=env, check=True)
    finally:
        summary = os.environ.get("GITHUB_STEP_SUMMARY")
        report = folder / "artifacts" / "visual.md"
        if summary and report.is_file():
            with open(summary, "a", encoding="utf-8") as out:
                out.write("## WinForms import: original against conversion\n\n" + report.read_text(encoding="utf-8"))


if __name__ == "__main__":
    main()
