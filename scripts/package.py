#!/usr/bin/env python3
"""Creates the plugin ZIP from artifacts/publish and, on release, adds it to manifest.json.

  package.py                        -> dist/LiveCam_<version>.zip
  package.py --release-url <url>    -> additionally records the version in manifest.json
"""
import argparse
import datetime
import hashlib
import json
import pathlib
import re
import zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent


def field(name):
    text = (ROOT / "build.yaml").read_text()
    return re.search(rf'^{name}: "([^"]*)"', text, re.M).group(1)


def block(name):
    text = (ROOT / "build.yaml").read_text()
    lines = re.search(rf"^{name}: >\n((?:  .*\n?)+)", text, re.M).group(1)
    return " ".join(line.strip() for line in lines.splitlines())


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--release-url", help="public download URL of the ZIP")
    args = parser.parse_args()

    version = field("version")
    now = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
    meta = {
        "guid": field("guid"), "name": field("name"), "version": version, "targetAbi": field("targetAbi"),
        "overview": field("overview"), "description": block("description"), "category": field("category"),
        "owner": field("owner"), "imagePath": "cover.png", "changelog": block("changelog"), "timestamp": now,
    }

    target = ROOT / "dist" / f"LiveCam_{version}.zip"
    target.parent.mkdir(exist_ok=True)
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as archive:
        archive.write(ROOT / "artifacts" / "publish" / "Jellyfin.Plugin.LiveCam.dll", "Jellyfin.Plugin.LiveCam.dll")
        archive.write(ROOT / "images" / "cover.png", "cover.png")
        archive.writestr("meta.json", json.dumps(meta, indent=2))
    checksum = hashlib.md5(target.read_bytes()).hexdigest()
    print(f"{target.relative_to(ROOT)}  md5 {checksum}")

    if args.release_url:
        path = ROOT / "manifest.json"
        manifest = json.loads(path.read_text())
        plugin = manifest[0]
        plugin["versions"] = [v for v in plugin["versions"] if v["version"] != version]
        plugin["versions"].insert(0, {
            "version": version, "changelog": meta["changelog"], "targetAbi": meta["targetAbi"],
            "sourceUrl": args.release_url, "checksum": checksum, "timestamp": now,
        })
        path.write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    main()
