#!/usr/bin/env python3
"""Generates a throw-away Unity project that references this package, for CI.
(Tạo project Unity tạm tham chiếu package này, dùng cho CI.)

The project also imports the samples (to make sure they compile) and a small test that checks
whether the RevenueCat adapter was compiled as expected.
(Project còn import sample để chắc chắn chúng biên dịch được, và một test kiểm tra adapter RevenueCat
có được biên dịch đúng như mong đợi không.)
"""
import argparse
import json
import os
import shutil

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))

ADAPTER_TEST = """using NUnit.Framework;

public class CIAdapterTests
{
    [Test]
    public void RevenueCatAdapter_CompiledAsExpected()
    {
        var type = System.Type.GetType("TNGame.IAP.RevenueCat.RevenueCatStoreProvider, TNGame.IAP.RevenueCat");
        Assert.AreEqual(%s, type != null, "RevenueCat adapter compiled: " + (type != null));
    }
}
"""

ADAPTER_ASMDEF = {
    "name": "CI.Tests",
    "references": ["TNGame.IAP", "UnityEngine.TestRunner", "UnityEditor.TestRunner"],
    "includePlatforms": ["Editor"],
    "overrideReferences": True,
    "precompiledReferences": ["nunit.framework.dll"],
    "autoReferenced": False,
    "defineConstraints": ["UNITY_INCLUDE_TESTS"],
}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", required=True, help="project folder, e.g. .ci/TestProject")
    parser.add_argument("--unity", required=True, help="Unity version, e.g. 6000.0.60f1")
    parser.add_argument("--test-framework", default="1.4.5")
    parser.add_argument("--revenuecat", default="none", help="RevenueCat SDK tag (e.g. 11.2.0) or 'none'")
    args = parser.parse_args()

    out = os.path.abspath(args.out)
    if os.path.isdir(out):
        shutil.rmtree(os.path.join(out, "Assets"), ignore_errors=True)
    os.makedirs(os.path.join(out, "Packages"), exist_ok=True)
    os.makedirs(os.path.join(out, "ProjectSettings"), exist_ok=True)
    os.makedirs(os.path.join(out, "Assets", "CITests"), exist_ok=True)

    package_path = os.path.relpath(ROOT, os.path.join(out, "Packages")).replace(os.sep, "/")
    with open(os.path.join(ROOT, "package.json"), encoding="utf-8") as f:
        package_name = json.load(f)["name"]

    deps = {
        package_name: "file:" + package_path,
        "com.unity.test-framework": args.test_framework,
        "com.unity.modules.androidjni": "1.0.0",
        "com.unity.modules.imgui": "1.0.0",
        "com.unity.modules.jsonserialize": "1.0.0",
        "com.unity.modules.unitywebrequest": "1.0.0",
    }
    with_rc = args.revenuecat.lower() != "none"
    if with_rc:
        deps["com.revenuecat.purchases-unity"] = (
            "https://github.com/RevenueCat/purchases-unity.git?path=RevenueCat#" + args.revenuecat)

    with open(os.path.join(out, "Packages", "manifest.json"), "w", encoding="utf-8") as f:
        json.dump({"dependencies": deps, "testables": [package_name]}, f, indent=2)

    with open(os.path.join(out, "ProjectSettings", "ProjectVersion.txt"), "w", encoding="utf-8") as f:
        f.write("m_EditorVersion: %s\n" % args.unity)

    samples = os.path.join(ROOT, "Samples~")
    if os.path.isdir(samples):
        shutil.copytree(samples, os.path.join(out, "Assets", "Samples"))

    with open(os.path.join(out, "Assets", "CITests", "CI.Tests.asmdef"), "w", encoding="utf-8") as f:
        json.dump(ADAPTER_ASMDEF, f, indent=2)
    with open(os.path.join(out, "Assets", "CITests", "CIAdapterTests.cs"), "w", encoding="utf-8") as f:
        f.write(ADAPTER_TEST % ("true" if with_rc else "false"))

    print("Test project ready at %s (package %s, RevenueCat %s)" % (out, package_path, args.revenuecat))


if __name__ == "__main__":
    main()
