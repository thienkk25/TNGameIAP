#!/usr/bin/env python3
"""Static checks for the UPM package (no Unity needed).
(Kiểm tra tĩnh cho package UPM, không cần Unity.)

- package.json is valid, version is semver (package.json hợp lệ, version đúng semver)
- CHANGELOG.md has a section for the version (CHANGELOG có mục cho phiên bản)
- every .asmdef / .json is valid JSON (asmdef / json hợp lệ)
- every asset has a .meta file and no .meta is orphaned (mọi asset có .meta, không có .meta mồ côi)
- no duplicated GUIDs (không trùng GUID)
- optional: --tag vX.Y.Z must match package.json (tuỳ chọn: tag phải khớp version)
"""
import argparse
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SEMVER = re.compile(r"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$")
errors = []


def error(msg):
    errors.append(msg)
    print("::error::" + msg)


def ignored(rel_path):
    """Unity ignores hidden folders/files and folders ending with ~ (Unity bỏ qua thư mục ẩn và thư mục kết thúc bằng ~)."""
    for part in rel_path.split(os.sep):
        if part.startswith(".") or part.endswith("~") or part in ("cvs", "CVS"):
            return True
    return False


def check_package_json(tag):
    path = os.path.join(ROOT, "package.json")
    try:
        with open(path, encoding="utf-8") as f:
            pkg = json.load(f)
    except Exception as e:  # noqa: BLE001
        error("package.json is not valid JSON: %s" % e)
        return None

    for field in ("name", "version", "displayName", "unity"):
        if not pkg.get(field):
            error("package.json is missing '%s'" % field)

    version = pkg.get("version", "")
    if not SEMVER.match(version):
        error("package.json version '%s' is not semver" % version)

    if not re.match(r"^[a-z0-9-_]+(\.[a-z0-9-_]+)+$", pkg.get("name", "")):
        error("package.json name '%s' must be reverse-domain lowercase" % pkg.get("name"))

    for sample in pkg.get("samples", []):
        if not os.path.isdir(os.path.join(ROOT, sample.get("path", ""))):
            error("sample path '%s' does not exist" % sample.get("path"))

    if tag:
        expected = tag[1:] if tag.startswith("v") else tag
        if expected != version:
            error("tag '%s' does not match package.json version '%s'" % (tag, version))
    return version


def check_changelog(version):
    path = os.path.join(ROOT, "CHANGELOG.md")
    if not os.path.isfile(path):
        error("CHANGELOG.md is missing")
        return
    with open(path, encoding="utf-8") as f:
        text = f.read()
    if not re.search(r"^## \[%s\]" % re.escape(version), text, re.M):
        error("CHANGELOG.md has no '## [%s]' section" % version)


def check_json_files():
    for dirpath, dirnames, filenames in os.walk(ROOT):
        dirnames[:] = [d for d in dirnames if not d.startswith(".")]
        for name in filenames:
            if name.endswith((".asmdef", ".asmref")) or name == "package.json":
                path = os.path.join(dirpath, name)
                try:
                    with open(path, encoding="utf-8") as f:
                        json.load(f)
                except Exception as e:  # noqa: BLE001
                    error("%s is not valid JSON: %s" % (os.path.relpath(path, ROOT), e))


def check_meta_files():
    guids = {}
    for dirpath, dirnames, filenames in os.walk(ROOT):
        rel_dir = os.path.relpath(dirpath, ROOT)
        if rel_dir != "." and ignored(rel_dir):
            dirnames[:] = []
            continue

        entries = [(d, True) for d in dirnames] + [(f, False) for f in filenames]
        for name, is_dir in entries:
            rel = os.path.normpath(os.path.join(rel_dir, name))
            if ignored(rel):
                continue
            full = os.path.join(ROOT, rel)
            if name.endswith(".meta"):
                target = full[:-5]
                if not os.path.exists(target):
                    error("orphan meta file: %s" % rel)
                with open(full, encoding="utf-8") as f:
                    match = re.search(r"^guid: ([0-9a-f]{32})", f.read(), re.M)
                if not match:
                    error("meta file without guid: %s" % rel)
                elif match.group(1) in guids:
                    error("duplicate guid %s in %s and %s" % (match.group(1), rel, guids[match.group(1)]))
                else:
                    guids[match.group(1)] = rel
            elif not os.path.exists(full + ".meta"):
                error("missing meta file for %s%s (open the package in Unity to generate it)" % (rel, "/" if is_dir else ""))
    return len(guids)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--tag", help="release tag to compare with package.json, e.g. v1.1.0")
    args = parser.parse_args()

    version = check_package_json(args.tag)
    if version:
        check_changelog(version)
    check_json_files()
    metas = check_meta_files()

    if errors:
        print("\n%d problem(s) found. (Tìm thấy %d lỗi.)" % (len(errors), len(errors)))
        sys.exit(1)
    print("Package OK: version %s, %d meta files. (Package hợp lệ.)" % (version, metas))


if __name__ == "__main__":
    main()
