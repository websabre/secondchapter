#!/usr/bin/env python3
"""Fails if test-mode copy is inside a built Android app (checkpoint 1, decision 9).

Usage: python3 tool/check_release_copy.py <app.apk or app.aab> [--expect-present]

Reads the compiled Dart code (lib/<abi>/libapp.so) from the APK or bundle and searches it for every test-mode
string in app_en.arb and app_te.arb: keys starting with "identityTest". Dart stores ASCII strings as one byte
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


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    expect_present = "--expect-present" in sys.argv
    if len(args) != 1:
        print(__doc__)
        return 2
    with zipfile.ZipFile(args[0]) as z:
        libs = [n for n in z.namelist() if n.endswith("/libapp.so")]
        if not libs:
            print(f"FAIL: no libapp.so in {args[0]}; is this a release build?")
            return 1
        blobs = {n: z.read(n) for n in libs}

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
        print(f"OK: test-mode copy {verdict} in {len(blobs)} libapp.so file(s); control string found")
    return status


if __name__ == "__main__":
    sys.exit(main())
