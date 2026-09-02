#!/usr/bin/env python3
"""
Addressables -> Firebase upload diff tool
==========================================
Batata hai ki current Addressables build me se konse files Firebase Storage pe
abhi tak NAHI hain -- yani sirf wahi upload karne hain. Baaki already padi hain.

Kaise kaam karta hai:
  - Sabse naya catalog_*.json padta hai (ya --catalog se diya hua)
  - Us catalog ke andar jo .bundle naam hain wahi "needed" maanta hai
    (purane/stale bundles jo catalog use nahi karta, woh ignore)
  - Firebase ki file-list (public read) fetch karke compare karta hai
  - Bundle filename me content-hash hota hai -> agar wahi naam Firebase pe hai
    to content same hai => SKIP. Nahi hai => UPLOAD.
  - catalog .json + .hash HAMESHA upload list me (same naam, par content har
    build me badalta hai -- yahi live game ko "naya update" batata hai)

Usage (repo root se chalao):
  python3 Tools/addr_firebase_diff.py            # sirf report
  python3 Tools/addr_firebase_diff.py --stage    # upload-wali files ek folder me copy bhi
  python3 Tools/addr_firebase_diff.py --catalog ServerData/Android/catalog_60.json
  python3 Tools/addr_firebase_diff.py --platform Android
"""
import os
import re
import sys
import json
import glob
import shutil
import argparse
from urllib.request import urlopen
from urllib.parse import quote

# ---- Config (aapke project se) ----
BUCKET = "icr---multiplayer-car-racing.firebasestorage.app"
DEFAULT_PLATFORM = "Android"
REMOTE_ROOT = "AddressableAssets"   # Firebase folder (production)
# -----------------------------------


def human(n):
    f = float(n)
    for unit in ["B", "KB", "MB", "GB"]:
        if f < 1024:
            return "%.1f %s" % (f, unit)
        f /= 1024
    return "%.1f TB" % f


def fetch_remote_names(remote_prefix):
    """Firebase Storage me maujood saare file-names (basename) ka set."""
    names = set()
    page = None
    base = "https://firebasestorage.googleapis.com/v0/b/%s/o" % BUCKET
    while True:
        url = base + "?prefix=" + quote(remote_prefix) + "&maxResults=1000"
        if page:
            url += "&pageToken=" + quote(page)
        with urlopen(url, timeout=60) as r:
            data = json.load(r)
        for it in data.get("items", []):
            names.add(os.path.basename(it["name"]))
        page = data.get("nextPageToken")
        if not page:
            break
    return names


def pick_catalog(arg, local_dir):
    if arg:
        return arg
    cats = glob.glob(os.path.join(local_dir, "catalog_*.json"))
    if not cats:
        sys.exit("ERROR: %s me koi catalog_*.json nahi mila. Pehle Addressables build karo." % local_dir)
    cats.sort(key=os.path.getmtime, reverse=True)
    return cats[0]


def referenced_bundles(catalog_path):
    with open(catalog_path, "r", encoding="utf-8", errors="ignore") as f:
        txt = f.read()
    return set(re.findall(r"[A-Za-z0-9_]+\.bundle", txt))


def main():
    ap = argparse.ArgumentParser(description="Addressables -> Firebase upload diff")
    ap.add_argument("--platform", default=DEFAULT_PLATFORM, help="Android / iOS / StandaloneWindows64 etc.")
    ap.add_argument("--catalog", help="kaunsa catalog use karna hai (default: newest)")
    ap.add_argument("--stage", action="store_true", help="upload-wali files _ToUpload folder me copy karo")
    args = ap.parse_args()

    local_dir = os.path.join("ServerData", args.platform)
    stage_dir = os.path.join("ServerData", "_ToUpload", args.platform)
    remote_prefix = "%s/%s/" % (REMOTE_ROOT, args.platform)

    if not os.path.isdir(local_dir):
        sys.exit("ERROR: %s nahi mila. Repo root se chalao." % local_dir)

    catalog = pick_catalog(args.catalog, local_dir)
    cat_base = os.path.basename(catalog)[:-5]  # e.g. catalog_60
    cat_json = cat_base + ".json"
    cat_hash = cat_base + ".hash"

    print("Catalog            : %s" % catalog)
    print("Local folder       : %s" % local_dir)
    print("Firebase folder    : gs://%s/%s" % (BUCKET, remote_prefix))
    print("-" * 70)

    bundles = referenced_bundles(catalog)
    needed = sorted(bundles) + [cat_json, cat_hash]

    print("Firebase file-list fetch ho rahi hai ...")
    remote = fetch_remote_names(remote_prefix)
    print("Firebase pe abhi %d files hain.\n" % len(remote))

    # Catalog jo bundles maangta hai unme se kuch LOCAL (app ke andar baked) hote
    # hain -- woh Library/com.unity.addressables/aa/ me build hote hain, ServerData
    # (remote) me nahi. Aise bundles APK ke saath ship hote hain => upload nahi karna.
    inapp_glob = glob.glob(os.path.join("Library", "com.unity.addressables", "aa", "**", "*.bundle"),
                           recursive=True)
    inapp_names = set(os.path.basename(p) for p in inapp_glob)

    to_upload = []
    skip = []
    inapp = []        # local/in-app bundles (ship in APK) -- no upload
    missing_local = []  # genuinely missing -> rebuild needed

    for name in needed:
        path = os.path.join(local_dir, name)
        is_catalog = name in (cat_json, cat_hash)
        if not os.path.exists(path):
            if name in inapp_names:
                inapp.append(name)
            else:
                missing_local.append(name)
            continue
        if is_catalog or name not in remote:
            to_upload.append(name)
        else:
            skip.append(name)

    total = 0
    print("==== UPLOAD KARNE HAIN  (%d files) ====" % len(to_upload))
    for name in to_upload:
        sz = os.path.getsize(os.path.join(local_dir, name))
        total += sz
        tag = "  <-- catalog (hamesha)" if name in (cat_json, cat_hash) else ""
        print("  +  %-68s %10s%s" % (name, human(sz), tag))
    print("  --> Total upload size: %s\n" % human(total))

    print("==== ALREADY FIREBASE PE HAIN -- CHHODO  (%d files) ====" % len(skip))
    for name in skip:
        print("  =  %s" % name)
    print()

    if inapp:
        print("==== APP KE ANDAR (LOCAL) -- UPLOAD MAT KARO  (%d files) ====" % len(inapp))
        for n in inapp:
            print("  *  %s  (APK ke saath ship hota hai)" % n)
        print()

    if missing_local:
        print("!!! WARNING: catalog yeh bundles maang raha hai par kahin nahi mile:")
        for n in missing_local:
            print("  ?  %s" % n)
        print("  (Clean build / rebuild chahiye)\n")

    all_local = set(os.path.basename(p) for p in glob.glob(os.path.join(local_dir, "*.bundle")))
    stale = sorted(all_local - bundles)
    if stale:
        print("(Info) %d purane bundle local me pade hain jo current catalog use NAHI karta." % len(stale))
        print("       Inhe upload MAT karna (purane builds ka kabaad).\n")

    if args.stage:
        if os.path.isdir(stage_dir):
            shutil.rmtree(stage_dir)
        os.makedirs(stage_dir)
        for name in to_upload:
            shutil.copy2(os.path.join(local_dir, name), os.path.join(stage_dir, name))
        print("--stage done: %d files yaha copy kar di:" % len(to_upload))
        print("   %s" % os.path.abspath(stage_dir))
        print("   Bas is folder ka content Firebase Console pe %s%s/ me drag-drop kar do."
              % (REMOTE_ROOT, "/" + args.platform))


if __name__ == "__main__":
    main()
