"""Verify the pinned input files, then migrate, build, open and render each sample."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time
from urllib.parse import quote
from urllib.request import urlopen


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]


def fetch(job):
    url, digest, cached, target = job
    data = cached.read_bytes() if cached.is_file() else b""
    if sha256(data).hexdigest() != digest:
        for attempt in range(4):
            try:
                with urlopen(url, timeout=30) as response:
                    data = response.read()
                break
            except OSError:
                if attempt == 3:
                    raise
                time.sleep(2 ** attempt)
        if sha256(data).hexdigest() != digest:
            raise ValueError(f"SHA-256 mismatch for {url}")
        cached.write_bytes(data)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(data)


def prepare(cache, folder):
    cache.mkdir(parents=True, exist_ok=True)
    jobs = []
    sources = json.loads((HERE / "sources.json").read_text(encoding="utf-8"))
    for repository, sample in sources.items():
        name = repository.split("/")[1]
        for path, digest in sample["files"].items():
            url = f'https://raw.githubusercontent.com/{repository}/{sample["commit"]}/{quote(path)}'
            jobs.append((url, digest, cache / digest, folder / "sources" / name / path))
    # Only verified manifest entries reach the build. Never build directly out of the cache.
    with ThreadPoolExecutor(max_workers=5) as pool:
        list(pool.map(fetch, jobs))
    shutil.copytree(HERE / "baselines", folder / "baselines")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", type=Path, default=Path(tempfile.gettempdir()) / "nf-import-cache")
    parser.add_argument("--output", type=Path, default=ROOT / "artifacts" / "import-corpus")
    parser.add_argument("--headless", action="store_true", help="Render with the managed bitmap only")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="nf-") as work:
        folder = Path(work)
        prepare(args.cache, folder)
        native = not args.headless and sys.platform != "darwin"
        env = dict(os.environ, NATIVEFORMS_CORPUS=work, NATIVEFORMS_NATIVE_SMOKE="1" if native else "0")
        # Restore the WinForms reference pack used by NativeForms.Design.Tests on non-Windows runners.
        subprocess.run(["dotnet", "restore", "NativeForms.sln"], cwd=ROOT, check=True)
        cmd = ["dotnet", "test", "NativeForms.Designer.Tests", "-c", "Release", "--no-restore",
               "--filter", "FullyQualifiedName~ImportCorpusTests"]
        if native and sys.platform == "linux":
            cmd = ["xvfb-run", "-a", *cmd]
        try:
            subprocess.run(cmd, cwd=ROOT, env=env, check=True)
        finally:
            if (folder / "artifacts").is_dir():
                shutil.copytree(folder / "artifacts", args.output, dirs_exist_ok=True)


if __name__ == "__main__":
    main()
