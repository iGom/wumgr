"""Build and verify the exact owner ZIP before CI uploads it. No executable is loaded."""
import argparse
import hashlib
import json
import os
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def write_json(path, data):
    path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")


def package(output, source, sdk, stage=7):
    profile, kit_name = {
        7: ('stage07-token-access', 'WuMgr-Stage07-token-fix-win-x64'),
        8: ('stage08-payloads', 'WuMgr-Stage08-win-x64'),
        9: ('stage09-policies', 'WuMgr-Stage09-win-x64'),
        10: ('stage10-ltsc-r2-20261210', 'WuMgr-Stage10-remediation-win-x64'),
    }[stage]
    kit, evidence = output / "kit", output / "evidence"
    manifest_file = kit / "build.json"
    if manifest_file.exists():
        raise ValueError("Kit already contains build.json")
    if stage == 10:
        cases = json.loads((kit / "scenarios.json").read_text("utf-8"))
        coverage = {tag for case in cases for tag in case["coverage"]}
        required = {f"F{i:02}" for i in range(1, 16)} | {f"N{i}" for i in range(1, 7)}
        if len(cases) != 42 or required - coverage or len(cases) != len({c["id"] for c in cases}):
            raise ValueError("Incomplete matrix or duplicate scenario")
        supplemental = json.loads((kit / "supplemental.json").read_text("utf-8"))
        ids = [row["id"] for row in cases + supplemental]
        if len(ids) != len(set(ids)):
            raise ValueError("Supplemental observations must use distinct IDs")
        special = {"13-r1-resource-metadata": "PORTABLE_REGRESSION", "10-legacy": "HISTORICAL_PASS"}
        for case in cases:
            if case["status"] != special.get(case["id"], "PENDING_MANUAL_VALIDATION") or not all(case.get(k) for k in
                    ("id", "source", "build", "context", "volume", "expected", "evidence", "phase")):
                raise ValueError("Incomplete scenario: " + str(case))
        for entry in json.loads((kit / "diagnostics/layout.json").read_text("utf-8")):
            if entry["from"] not in {"app", "diagnostics"} or not (kit / entry["from"] / entry["name"]).is_file():
                raise ValueError("Diagnostic host dependency absent from kit")
    hashes = {p.relative_to(kit).as_posix(): digest(p) for p in sorted(kit.rglob("*")) if p.is_file()}
    manifest = dict(stage=stage, source=source, sdk=sdk, rid="win-x64", validationProfile=profile,
                    runtimeValidation="PENDING_MANUAL_VALIDATION", files=hashes)
    write_json(manifest_file, manifest)
    write_json(evidence / manifest_file.name, manifest)
    expected = {**hashes, "build.json": digest(manifest_file)}
    archive = output / (kit_name + ".zip")
    with ZipFile(archive, "x", ZIP_DEFLATED, compresslevel=5) as writer:
        for name in expected:
            writer.write(kit / name, name)
    with ZipFile(archive) as reader:
        entries = reader.infolist()
        if len(entries) != len(expected) or set(reader.namelist()) != set(expected):
            raise ValueError("ZIP membership mismatch")
        for entry in entries:
            # Reading to EOF validates the central directory CRC and checks each payload against the manifest.
            with reader.open(entry) as stream:
                if hashlib.file_digest(stream, "sha256").hexdigest() != expected[entry.filename]:
                    raise ValueError("ZIP content mismatch: " + entry.filename)
    package_hash = digest(archive)
    sums = f"{package_hash}  {archive.name}\n"
    for folder in (output, evidence):
        (folder / "SHA256SUMS.txt").write_text(sums, encoding="ascii")
    units = (evidence / "unit-tests.txt").read_text(encoding="utf-8-sig").strip().splitlines()[-1]
    passed, total = units.removesuffix(" passed").split("/")
    if not units.endswith(" passed") or int(passed) == 0 or passed != total:
        raise ValueError("Missing successful unit test summary")
    pe = json.loads((evidence / "pe.json").read_text(encoding="utf-8-sig"))
    if len(pe) != (7 if stage == 10 else 4):
        raise ValueError("Incomplete static PE report")
    report = dict(source=source, package=archive.name, packageSha256=package_hash, packageBytes=archive.stat().st_size,
                  payloadFiles=len(hashes), zipEntriesVerified=len(entries), crc="PASS", manifestComparison="PASS",
                  staticPE=[p["file"] for p in pe], unitTests=units, sdk=sdk,
                  identityFilesSha256={name: hashes[name] for name in (("app/wumgr.exe", "app/wumgr.dll", "app/WuMgr.Core.dll", "app/WuMgr.Tui.dll") if stage >= 8 else ("app/wumgr.exe", "app/wumgr.dll", "app/WuMgr.Core.dll"))},
                  manual="PENDING_MANUAL_VALIDATION")
    write_json(evidence / "verification.json", report)
    print(json.dumps(report))
    if summary := os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(summary, "a", encoding="utf-8") as stream:
            stream.write(f"### {kit_name}\n\nSource `{source}`  \nPackage SHA-256 `{package_hash}`  \n"
                         f"{units}. Verified CRC and SHA-256 of {len(entries)} entries, inspected {len(pe)} PE images.\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("output", type=Path)
    parser.add_argument("source")
    parser.add_argument("sdk")
    parser.add_argument("--stage", type=int, choices=(7, 8, 9, 10), default=7)
    args = parser.parse_args()
    package(args.output, args.source, args.sdk, args.stage)
