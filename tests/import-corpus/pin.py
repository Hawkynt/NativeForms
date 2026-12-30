"""Pin files of a public repository at one commit into sources.json, with their SHA-256 digests.

Example:
  python tests/import-corpus/pin.py dotnet/docs-desktop 542aa2c7... --license MIT --license-file LICENSE-CODE \
      --set wide dotnet-desktop-guide/winforms/printing/snippets/overview/csharp

Every blob below a given folder (or the named file) is pinned, except files matching --exclude and files
larger than --max-size. Set GH_TOKEN or GITHUB_TOKEN to lift the anonymous API rate limit.
"""
import argparse
from concurrent.futures import ThreadPoolExecutor
from fnmatch import fnmatch
from hashlib import sha256
import json
import os
from pathlib import Path
from urllib.parse import quote
from urllib.request import Request, urlopen


HERE = Path(__file__).resolve().parent


def api(url):
    request = Request(url, headers={"Accept": "application/vnd.github+json", "User-Agent": "import-corpus-pin"})
    token = os.environ.get("GH_TOKEN") or os.environ.get("GITHUB_TOKEN")
    if token:
        request.add_header("Authorization", f"Bearer {token}")
    with urlopen(request, timeout=60) as response:
        return json.load(response)


def digest(repository, commit, path):
    with urlopen(f"https://raw.githubusercontent.com/{repository}/{commit}/{quote(path)}", timeout=60) as response:
        return path, sha256(response.read()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("repository", help="owner/name on GitHub")
    parser.add_argument("commit", help="full commit hash")
    parser.add_argument("paths", nargs="+", help="folders or files to pin, relative to the repository root")
    parser.add_argument("--key", help="entry name in sources.json (default: the repository)")
    parser.add_argument("--license", required=True, help="SPDX identifier of the files' licence")
    parser.add_argument("--license-file", required=True, help="licence file to pin with them")
    parser.add_argument("--set", choices=["core", "wide"], default="core", help="corpus set the entry belongs to")
    parser.add_argument("--exclude", action="append", default=[], help="glob of paths to leave out (repeatable)")
    parser.add_argument("--max-size", type=int, default=512 * 1024, help="largest file to pin, in bytes")
    args = parser.parse_args()
    if len(args.commit) != 40:
        parser.error("pin a full 40-character commit hash, never a branch")

    tree = api(f"https://api.github.com/repos/{args.repository}/git/trees/{args.commit}?recursive=1")
    if tree.get("truncated"):
        raise SystemExit("The repository tree is too large to list in one request.")
    prefixes = [p.strip("/") for p in args.paths]
    selected = [args.license_file]
    for entry in tree["tree"]:
        path = entry["path"]
        if entry["type"] != "blob" or entry.get("size", 0) > args.max_size:
            continue
        if not any(path == p or path.startswith(p + "/") for p in prefixes):
            continue
        if any(fnmatch(path, pattern) for pattern in args.exclude):
            continue
        selected.append(path)

    with ThreadPoolExecutor(max_workers=5) as pool:
        files = dict(pool.map(lambda path: digest(args.repository, args.commit, path), sorted(set(selected))))

    manifest = HERE / "sources.json"
    sources = json.loads(manifest.read_text(encoding="utf-8"))
    key = args.key or args.repository
    entry = sources.get(key)
    if entry is not None and entry["commit"] != args.commit:
        raise SystemExit(f"{key} is pinned at {entry['commit']}; pin the new commit under another --key.")
    if entry is None:
        entry = sources[key] = {"commit": args.commit, "license": args.license, "files": {}}
        if key != args.repository:
            entry["repository"] = args.repository
        if args.set != "core":
            entry["set"] = args.set
    entry["files"] = dict(sorted({**entry["files"], **files}.items()))
    manifest.write_text(json.dumps(sources, indent=2) + "\n", encoding="utf-8")
    print(f"Pinned {len(files)} files of {args.repository} at {args.commit[:12]} under {key}.")


if __name__ == "__main__":
    main()
