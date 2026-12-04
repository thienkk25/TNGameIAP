#!/usr/bin/env python3
"""Prints the CHANGELOG.md section of a version, used as GitHub Release notes.
(In mục CHANGELOG.md của một phiên bản, dùng làm nội dung GitHub Release.)"""
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def main():
    if len(sys.argv) < 2:
        sys.exit("usage: changelog_section.py <version>")
    version = sys.argv[1].lstrip("v")
    with open(os.path.join(ROOT, "CHANGELOG.md"), encoding="utf-8") as f:
        text = f.read()

    match = re.search(r"^## \[%s\][^\n]*\n(.*?)(?=^## \[|\Z)" % re.escape(version), text, re.M | re.S)
    if not match:
        sys.exit("CHANGELOG.md has no section for %s" % version)
    print(match.group(1).strip())


if __name__ == "__main__":
    main()
