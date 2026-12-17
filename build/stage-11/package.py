"""Assemble one win-x64 distribution from dotnet publish. Never load its binaries."""
import argparse
import hashlib
import json
import re
import shutil
import xml.etree.ElementTree as ET
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parents[2]
MODES = ("framework-dependent", "self-contained")
RUNTIME = ("coreclr.dll", "hostfxr.dll", "hostpolicy.dll", "System.Private.CoreLib.dll")
COMPONENTS = ("wumgr.exe", "wumgr-jobs.exe", "wumgr.dll", "WuMgr.Core.dll", "WuMgr.Tui.dll")


def sha256(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def validate_publish(app, mode):
    for name in (*COMPONENTS, "Terminal.Gui.dll", "Spectre.Console.dll", "Notices/Sluice-LICENSE.txt"):
        if not (app / name).is_file():
            raise ValueError(f"Missing publish file {name}")
    forbidden = ("wumgr.tests", "wumgr.unittests", "interop.wuapilib", "interop.taskscheduler",
                 "system.windows.forms", "microsoft.windowsdesktop.app")
    deps = read_json(app / "wumgr.deps.json")
    if not deps["runtimeTarget"]["name"].endswith("/win-x64"):
        raise ValueError("Wrong runtime target")
    if any(key.lower().startswith(forbidden) for key in deps["libraries"]):
        raise ValueError("Unexpected dependency")
    for item in app.rglob("*"):
        if item.is_file() and (item.name.lower().startswith(forbidden) or
                               item.suffix.lower() in (".ps1", ".pdb")):
            raise ValueError(f"Unexpected production file {item.name}")
    options = read_json(app / "wumgr.runtimeconfig.json")["runtimeOptions"]
    standalone = mode == "self-contained"
    if standalone:
        frameworks = options.get("includedFrameworks", [])
    else:
        frameworks = options.get("frameworks", [options.get("framework", {})])
    if not any(f.get("name") == "Microsoft.NETCore.App" and f.get("version", "").startswith("11.")
               for f in frameworks):
        raise ValueError(f"Wrong .NET 11 runtime configuration for {mode}")
    for name in RUNTIME:
        if (app / name).is_file() != standalone:
            raise ValueError(f"{name} inconsistent with {mode}")


def include_notices(kit, dotnet):
    destination = kit / "licenses"
    destination.mkdir()
    shutil.copyfile(ROOT / "LICENSE", kit / "LICENSE")
    shutil.copyfile(ROOT / "wumgr/res/icons8.txt", destination / "icons8.txt")
    for name in ("LICENSE.txt", "ThirdPartyNotices.txt"):
        shutil.copyfile(dotnet / name, destination / ("dotnet-" + name))

    assets = read_json(ROOT / "WuMgr.Cli/obj/project.assets.json")
    folders = [Path(f) for f in assets["packageFolders"]]
    notices = []
    for key, lib in sorted(assets["libraries"].items()):
        if lib["type"] != "package":
            continue
        package = next(f / lib["path"] for f in folders if (f / lib["path"]).is_dir())
        spec = ET.parse(next(package.glob("*.nuspec"))).find("{*}metadata")
        name, version = key.split("/")
        files = []
        declared = spec.findtext("{*}license", "").replace("\\", "/")
        for relative in lib["files"]:
            path = package / relative
            if relative != declared and not path.name.lower().startswith(
                    ("license", "licence", "notice", "thirdpartynotices", "copying", "copyright")):
                continue
            if not path.is_file() or path.suffix.lower() in (".dll", ".exe", ".xml", ".pdb"):
                continue
            if not path.resolve().is_relative_to(package.resolve()):
                raise ValueError("Invalid license path")
            target = destination / name / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(path, target)
            files.append(target.relative_to(kit).as_posix())
        notices.append(dict(package=name, version=version, license=declared, files=files,
                            authors=spec.findtext("{*}authors"), copyright=spec.findtext("{*}copyright"),
                            url=f"https://www.nuget.org/packages/{name}/{version}"))
    if not notices:
        raise ValueError("Missing dependency notices")
    (destination / "nuget.json").write_text(json.dumps(notices, indent=2), encoding="utf-8")


def verify_archive(path, manifest):
    expected = manifest["files"]
    with ZipFile(path) as archive:
        names = archive.namelist()
        if len(names) != len(set(n.casefold() for n in names)) or set(names) != set(expected) | {"build.json"}:
            raise ValueError("ZIP file set differs from manifest")
        if json.loads(archive.read("build.json")) != manifest:
            raise ValueError("Unexpected build manifest")
        for name, digest in expected.items():
            # Reading to EOF validates the ZIP CRC as well as the independent SHA-256.
            with archive.open(name) as stream:
                if hashlib.file_digest(stream, "sha256").hexdigest() != digest:
                    raise ValueError(f"SHA-256 mismatch for {name}")
    return len(names)


def make_archive(kit, archive_path, source, sdk, mode):
    paths = sorted(p for p in kit.rglob("*") if p.is_file())
    files = {p.relative_to(kit).as_posix(): sha256(p) for p in paths}
    manifest = dict(source=source, sourceUrl=f"https://github.com/iGom/wumgr/tree/{source}",
                    sdk=sdk, rid="win-x64", minimumWindows="10.0.26100.0", mode=mode, files=files)
    with ZipFile(archive_path, "x") as archive:
        for name in files:
            info = ZipInfo(name)
            info.compress_type = ZIP_DEFLATED
            with (kit / name).open("rb") as src, archive.open(info, "w") as dst:
                shutil.copyfileobj(src, dst)
        archive.writestr(ZipInfo("build.json"), json.dumps(manifest, indent=2).encode())
    count = verify_archive(archive_path, manifest)
    return manifest, dict(source=source, sdk=sdk, mode=mode, archive=archive_path.name,
                          sha256=sha256(archive_path), bytes=archive_path.stat().st_size,
                          entries=count, crc="PASS", manifest="PASS")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("output", type=Path)
    parser.add_argument("mode", choices=MODES)
    parser.add_argument("source")
    parser.add_argument("sdk")
    parser.add_argument("dotnet", type=Path)
    args = parser.parse_args()
    if not re.fullmatch("[0-9a-f]{40}", args.source) or not re.fullmatch(r"11\.0\.1\d\d", args.sdk):
        parser.error("Expected source SHA and stable .NET SDK 11.0.1xx")
    kit = args.output / "staging" / args.mode
    evidence = args.output / "evidence"
    distribution = args.output / "distribution"
    validate_publish(kit / "app", args.mode)
    include_notices(kit, args.dotnet)
    for doc in ("USER.md", "CLI.md"):
        shutil.copyfile(ROOT / "docs" / doc, kit / doc)
    pe = read_json(evidence / f"pe-{args.mode}.json")
    if {row["file"] for row in pe if row["machine"] == "Amd64"} != set(COMPONENTS):
        raise ValueError("Incomplete AMD64 inspection")
    path = distribution / f"WuMgr-win-x64-{args.mode}.zip"
    manifest, result = make_archive(kit, path, args.source, args.sdk, args.mode)
    result["amd64"] = len(COMPONENTS)
    result["owner"] = "PENDING_MANUAL_VALIDATION"
    for name, value in (("manifest", manifest), ("report", result)):
        (evidence / f"{name}-{args.mode}.json").write_text(json.dumps(value, indent=2), encoding="utf-8")
    with (distribution / "SHA256SUMS.txt").open("a", encoding="ascii", newline="\n") as sums:
        sums.write(f"{result['sha256']}  {path.name}\n")
    print("STAGE11_REPORT=" + json.dumps(result, separators=(",", ":")))


if __name__ == "__main__":
    main()
