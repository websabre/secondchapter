#!/usr/bin/env python3
"""Fails if test-mode copy is inside a built app (checkpoint 1, decision 9).

Usage: python3 tool/check_release_copy.py <app.apk, app.aab, app.ipa or Runner.xcarchive> [--expect-present]

Reads the compiled Dart code from the build and searches it for every test-mode
string in app_en.arb and app_te.arb: keys starting with "identityTest". The compiled code is lib/<abi>/libapp.so in
an Android APK or bundle, and App.framework/App in an iOS .ipa or .xcarchive (slice iOS-4). Dart stores ASCII strings as one byte
per character and other strings (Telugu) as UTF-16, so both encodings are searched.

To prove the search can see strings at all, it also requires one ordinary string ("submitButton") to be found.
--expect-present flips the check, for a staging build where test mode is meant to be there.
"""
import json
import pathlib
import sys
import zipfile

TEST_PREFIX = "identityTest"
CONTROL_KEY = "submitButton"
L10N = pathlib.Path(__file__).resolve().parent.parent / "lib" / "l10n"


def encodings(text):
    out = [text.encode("utf-8"), text.encode("utf-16-le")]
    try:
        out.append(text.encode("latin-1"))
    except UnicodeEncodeError:
        pass
    return out


def strings(prefix):
    found = {}
    for lang in ("en", "te"):
        arb = json.loads((L10N / f"app_{lang}.arb").read_text(encoding="utf-8"))
        for key, value in arb.items():
            if key.startswith(prefix) and not key.startswith("@"):
                found[f"{lang}:{key}"] = value
    return found


def compiled_dart(path):
    """The compiled Dart code in an Android or iOS build, by name."""
    if path.is_dir():  # Runner.xcarchive
        return {str(p.relative_to(path)): p.read_bytes() for p in path.glob("**/App.framework/App") if p.is_file()}
    with zipfile.ZipFile(path) as z:
        names = [n for n in z.namelist() if n.endswith("/libapp.so") or n.endswith("App.framework/App")]
        return {n: z.read(n) for n in names}


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    expect_present = "--expect-present" in sys.argv
    if len(args) != 1:
        print(__doc__)
        return 2
    blobs = compiled_dart(pathlib.Path(args[0]))
    if not blobs:
        print(f"FAIL: no compiled Dart code (libapp.so or App.framework/App) in {args[0]}; is this a release build?")
        return 1

    control = strings(CONTROL_KEY)
    test_copy = strings(TEST_PREFIX)
    if not test_copy:
        print(f"FAIL: no {TEST_PREFIX}* strings in the ARB files; update this check")
        return 1

    status = 0
    for lib, data in blobs.items():
        for name, value in control.items():
            if not any(e in data for e in encodings(value)):
                print(f"FAIL: {lib}: the control string {name} is missing, so this search can't be trusted")
                status = 1
        present = [name for name, value in test_copy.items() if any(e in data for e in encodings(value))]
        if expect_present:
            missing = sorted(set(test_copy) - set(present))
            if missing:
                print(f"FAIL: {lib}: expected test-mode copy, missing {missing}")
                status = 1
        elif present:
            print(f"FAIL: {lib}: test-mode copy found: {sorted(present)}")
            status = 1
    if status == 0:
        verdict = "present, as expected" if expect_present else "absent"
        print(f"OK: test-mode copy {verdict} in {len(blobs)} compiled Dart file(s); control string found")
    return status


if __name__ == "__main__":
    sys.exit(main())
