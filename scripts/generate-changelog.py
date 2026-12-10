#!/usr/bin/env python3
"""Writes the changelog the app shows, from git history only, so no entry is invented.

Each release tag (v1.0.N.A) becomes a version; the commits after the previous tag, up to and
including the tag, are its changes, with full SHAs, dates and a category read from the subject.
Commits after the newest tag form the version being built (given with --version).

Usage: python generate-changelog.py --out src/DownloadManager.App/changelog.json [--version 1.0.57.1]
"""
import argparse
import json
import re
import subprocess


def git(*args):
    return subprocess.run(["git", *args], check=True, capture_output=True, text=True).stdout


def category(subject):
    word = subject.split(" ", 1)[0].lower()
    if word in ("fix", "fixes", "fixed", "repair", "correct"):
        return "Fixed"
    if word in ("add", "adds", "added", "ship", "introduce", "load", "play", "keep", "count"):
        return "Added"
    if word in ("remove", "drop", "delete"):
        return "Removed"
    if word in ("update", "mark", "rename", "move", "change", "refresh", "open", "detect"):
        return "Changed"
    return "Changed"


def commits(range_spec):
    out = git("log", "--first-parent", "--format=%H%x1f%cI%x1f%s", range_spec)
    items = []
    for line in out.splitlines():
        sha, date, subject = line.split("\x1f", 2)
        items.append({"sha": sha, "date": date, "subject": subject, "category": category(subject)})
    return items


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", required=True)
    parser.add_argument("--version")
    parser.add_argument("--repository", default="Ding-Ding-Projects/download-manager")
    args = parser.parse_args()

    tags = [t for t in git("tag", "--list", "v*", "--sort=creatordate").split() if re.fullmatch(r"v\d+\.\d+\.\d+(\.\d+)?", t)]
    versions = []
    previous = None
    for tag in tags:
        spec = f"{previous}..{tag}" if previous else tag
        changes = commits(spec)
        if changes:
            versions.append({"version": tag[1:], "date": git("log", "-1", "--format=%cI", tag).strip(), "changes": changes})
        previous = tag
    pending = commits(f"{previous}..HEAD" if previous else "HEAD")
    if pending:
        versions.append({"version": args.version or "unreleased", "date": git("log", "-1", "--format=%cI", "HEAD").strip(), "changes": pending})
    versions.reverse()
    with open(args.out, "w", encoding="utf-8") as handle:
        json.dump({"repository": args.repository, "versions": versions}, handle, indent=1)
    print(f"{len(versions)} versions, {sum(len(v['changes']) for v in versions)} changes")


if __name__ == "__main__":
    main()
