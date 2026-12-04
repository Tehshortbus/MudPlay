#!/usr/bin/env python3
"""The repo's written rules (CLAUDE.md) that a script can check, run on a pull request.

Usage: check_pr_standards.py <base-ref>

Checks the PR's own changes (base...HEAD), so code already on main is never re-judged:
  - the version history: <Version> bumped above the base's, CHANGELOG's top entry for it
    (bullets only), and README's current-version block mirroring that entry;
  - MudPlay.Tests/TEST_CHECKLIST.md has an entry for every test file, and none for a
    file that is gone;
  - added C# lines: no XML doc tags, Console.Write, .Wait() / GetResult(), #region,
    ...ForTests members, TODO(...) notes, async void outside event handlers, names of
    projects outside this repo or PR breadcrumbs in comments, and a #pragma warning
    disable only under a comment saying why;
  - no new top-level folder.
Each failure is printed as a GitHub annotation on the file and line; the exit code is
1 when any failed. Notices (the Help guide untouched by a change to the app) don't fail.
"""

import os
import re
import subprocess
import sys

ROOT_FOLDERS = {".github"}

errors = 0


def git(*args):
    return subprocess.run(["git", *args], check=True, capture_output=True, text=True).stdout


def error(message, path=None, line=None):
    global errors
    errors += 1
    where = ""
    if path:
        where = f" file={path}" + (f",line={line}" if line else "")
    print(f"::error{where}::{message}")


def notice(message):
    print(f"::notice::{message}")


def version_of(text):
    m = re.search(r"<Version>\s*([0-9]+(?:\.[0-9]+){2})\s*</Version>", text)
    return m.group(1) if m else None


def as_tuple(version):
    return tuple(int(p) for p in version.split("."))


def check_version_history(base):
    head_proj = open("MudPlay.csproj", encoding="utf-8").read()
    head_version = version_of(head_proj)
    if head_version is None:
        error("MudPlay.csproj has no <Version>x.y.z</Version>.", "MudPlay.csproj")
        return
    try:
        base_version = version_of(git("show", f"{base}:MudPlay.csproj"))
    except subprocess.CalledProcessError:
        base_version = None
    if base_version and as_tuple(head_version) <= as_tuple(base_version):
        error(f"<Version> is {head_version}, not above the base's {base_version}: every PR bumps it "
              "(CLAUDE.md, Versioning).", "MudPlay.csproj")

    changelog = open("CHANGELOG.md", encoding="utf-8").read().splitlines()
    heads = [i for i, l in enumerate(changelog) if l.startswith("## ")]
    if not heads:
        error("CHANGELOG.md has no '## <version>' entry.", "CHANGELOG.md")
        return
    top = heads[0]
    if changelog[top].strip() != f"## {head_version}":
        error(f"CHANGELOG.md's top entry is '{changelog[top].strip()}', not '## {head_version}'.",
              "CHANGELOG.md", top + 1)
    end = heads[1] if len(heads) > 1 else len(changelog)
    bullets = []
    for n in range(top + 1, end):
        line = changelog[n]
        if not line.strip():
            continue
        if line.startswith("- "):
            bullets.append(line)
        else:
            error("A CHANGELOG entry is a bullet list only: no summary paragraph or subheads.",
                  "CHANGELOG.md", n + 1)
    if not bullets:
        error("CHANGELOG.md's top entry has no bullets.", "CHANGELOG.md", top + 1)

    readme = open("README.md", encoding="utf-8").read()
    m = re.search(r"<!-- current-version:start -->\n(.*?)<!-- current-version:end -->", readme, re.S)
    if not m:
        error("README.md lacks the current-version:start / current-version:end markers.", "README.md")
        return
    expected = [f"> **Version {head_version}**", ">"] + [
        "> " + b for b in bullets if not b.startswith("- bug reports addressed:")]
    actual = [l for l in m.group(1).splitlines() if l.strip()]
    expected_nonblank = [l for l in expected if l.strip()]
    if actual != expected_nonblank:
        error("README.md's current-version block doesn't mirror CHANGELOG's top entry (a '> **Version x.y.z**' "
              "line, then the same bullets without the 'bug reports addressed' line).", "README.md")


def check_test_checklist():
    path = "MudPlay.Tests/TEST_CHECKLIST.md"
    listed = {}
    for n, line in enumerate(open(path, encoding="utf-8").read().splitlines(), 1):
        m = re.match(r"###\s+(\S+\.cs)\s*$", line)
        if m:
            listed[m.group(1)] = n
    files = set()
    for folder, dirs, names in os.walk("MudPlay.Tests"):
        dirs[:] = [d for d in dirs if d not in ("bin", "obj")]
        files.update(n for n in names if n.endswith(".cs"))
    for name in sorted(files - listed.keys()):
        error(f"{name} has no entry in TEST_CHECKLIST.md: add '### {name}' with what it covers, checks and why.",
              path)
    for name in sorted(listed.keys() - files):
        error(f"TEST_CHECKLIST.md lists {name}, which no longer exists.", path, listed[name])


ADDED_RULES = [
    # (pattern, applies to tests too, message)
    (re.compile(r"^\s*///"), True,
     "XML doc comment: this app uses plain // prose (CLAUDE.md, Comment philosophy)."),
    (re.compile(r"\bConsole\.Write"), False,
     "Console.Write in app code: log through the Log event / LogService (CLAUDE.md, Definition of Done)."),
    (re.compile(r"\.Wait\(\s*\)|\.GetAwaiter\(\)\.GetResult\(\)"), False,
     "Blocking wait on a task: propagate await instead (CLAUDE.md, Threading & async)."),
    (re.compile(r"^\s*#\s*(end)?region\b"), True,
     "#region block: group with a one-line // ----- Section ----- comment instead (CLAUDE.md, Code style)."),
    (re.compile(r"\b\w+ForTests\b"), False,
     "A ...ForTests member in production: tests drive the real paths, or a named seam (CLAUDE.md, Tests)."),
    (re.compile(r"//.*\bTODO\s*\("), True,
     "TODO(...) note: rationale belongs in the commit or PR, not the source (CLAUDE.md, Comment philosophy)."),
    (re.compile(r"//.*(MMUD[ -]?Explorer|MudProxy)", re.I), True,
     "Comment names a project outside this repo (CLAUDE.md, Comment philosophy)."),
    (re.compile(r"//.*\bPR ?#?\d+\b"), True,
     "Comment cites a PR: rationale belongs in the commit or PR (CLAUDE.md, Comment philosophy)."),
]

ASYNC_VOID = re.compile(r"\basync\s+void\s+\w+\s*\(([^)]*)\)?")
PRAGMA = re.compile(r"^\s*#\s*pragma\s+warning\s+disable\b")


def added_cs_lines(base):
    diff = git("diff", "--unified=0", "--no-color", f"{base}...HEAD", "--", "*.cs")
    path, line = None, 0
    for raw in diff.splitlines():
        if raw.startswith("+++ "):
            path = raw[6:] if raw.startswith("+++ b/") else None
        elif raw.startswith("@@"):
            m = re.search(r"\+(\d+)", raw)
            line = int(m.group(1)) if m else 0
        elif raw.startswith("+") and path:
            yield path, line, raw[1:]
            line += 1


def check_added_code(base):
    files = {}
    for path, line, text in added_cs_lines(base):
        is_test = path.startswith("MudPlay.Tests/")
        for pattern, tests_too, message in ADDED_RULES:
            if (tests_too or not is_test) and pattern.search(text):
                error(message, path, line)
        m = ASYNC_VOID.search(text)
        if m and not is_test and "EventArgs" not in text and "sender" not in text:
            error("async void outside an event handler: return Task (CLAUDE.md, Threading & async).", path, line)
        if PRAGMA.search(text):
            if path not in files:
                files[path] = open(path, encoding="utf-8").read().splitlines()
            above = files[path][line - 2].strip() if line >= 2 else ""
            if not above.startswith("//"):
                error("#pragma warning disable needs a one-line // comment above it saying why "
                      "(CLAUDE.md, Build & run).", path, line)


def check_new_folders(base):
    added = git("diff", "--name-only", "--diff-filter=A", f"{base}...HEAD").splitlines()
    existing = set(git("ls-tree", "--name-only", base).splitlines())
    for path in added:
        if "/" not in path:
            continue
        top = path.split("/", 1)[0]
        if top not in existing and top not in ROOT_FOLDERS:
            error(f"New top-level folder '{top}/': new code goes in the folder whose name already fits "
                  "(CLAUDE.md, Scope discipline).", path)


def check_help_touched(base):
    changed = git("diff", "--name-only", f"{base}...HEAD").splitlines()
    app = [p for p in changed if p.endswith((".cs", ".axaml")) and not p.startswith("MudPlay.Tests/")]
    if app and "Assets/Help/guide.md" not in changed:
        notice("App code changed but Assets/Help/guide.md didn't: confirm nothing a user sees or sets changed "
               "(CLAUDE.md, Help-compendium audit).")


def main():
    if len(sys.argv) != 2:
        print("usage: check_pr_standards.py <base-ref>", file=sys.stderr)
        return 2
    base = git("merge-base", sys.argv[1], "HEAD").strip()
    check_version_history(base)
    check_test_checklist()
    check_added_code(base)
    check_new_folders(base)
    check_help_touched(base)
    print(f"{errors} standards error(s).")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
