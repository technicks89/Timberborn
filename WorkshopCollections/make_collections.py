#!/usr/bin/env python3
"""Creates a private Steam Workshop collection for each Timberborn faction mod.

Uses the account signed in to the running Steam app. Without --create it only shows what it would do.
Running it again adds mods that are missing. It never removes mods or creates a second copy.
Edit collections.json to change the contents.

    ./make_collections.py [--only Emberpelts] [--create]

It needs libsteam_api.so next to it: Valve's Steamworks library for 64-bit Linux, SDK 1.64. Git ignores
that file. The steamworks-sys 0.13.0 package on crates.io has a copy, under redistributable_bin/linux64.
"""
import argparse, ctypes as C, json, os, sys, time
from pathlib import Path

APP = 1062090
HERE = Path(__file__).resolve().parent
CREATED = HERE / "created.json"
COLLECTION, PRIVATE = 2, 2
u32, u64, i32 = C.c_uint32, C.c_uint64, C.c_int32


class Packed(C.Structure):
    _pack_ = 4
    _layout_ = "ms"


class CreateResult(Packed):
    _pack_ = 4
    _layout_ = "ms"
    _fields_ = [("result", i32), ("id", u64), ("legal", C.c_bool)]


class SubmitResult(Packed):
    _pack_ = 4
    _layout_ = "ms"
    _fields_ = [("result", i32), ("legal", C.c_bool), ("id", u64)]


class AddResult(Packed):
    _pack_ = 4
    _layout_ = "ms"
    _fields_ = [("result", i32), ("parent", u64), ("child", u64)]


class QueryResult(Packed):
    _pack_ = 4
    _layout_ = "ms"
    _fields_ = [("handle", u64), ("result", i32), ("count", u32), ("total", u32), ("cached", C.c_bool),
                ("cursor", C.c_char * 256)]


class Details(Packed):
    _pack_ = 4
    _layout_ = "ms"
    _fields_ = [("id", u64), ("result", i32), ("type", i32), ("creator_app", u32), ("app", u32),
                ("title", C.c_char * 129), ("description", C.c_char * 8000), ("owner", u64), ("created", u32),
                ("updated", u32), ("added", u32), ("visibility", i32), ("banned", C.c_bool), ("accepted", C.c_bool),
                ("tags_cut", C.c_bool), ("tags", C.c_char * 1025), ("file", u64), ("preview", u64),
                ("filename", C.c_char * 260), ("size", i32), ("preview_size", i32), ("url", C.c_char * 256),
                ("up", u32), ("down", u32), ("score", C.c_float), ("children", u32), ("total_size", u64)]


class Steam:
    def __init__(self, lib):
        os.environ["SteamAppId"] = os.environ["SteamGameId"] = str(APP)
        self.lib = C.CDLL(str(lib))
        error = C.create_string_buffer(1024)
        if self._fn("SteamAPI_InitFlat", i32, C.c_char_p)(error):
            sys.exit("Could not connect to Steam. Is it running? " + error.value.decode(errors="replace"))
        self.ugc = self._fn("SteamAPI_SteamUGC_v021", C.c_void_p)()
        self.utils = self._fn("SteamAPI_SteamUtils_v010", C.c_void_p)()

    def _fn(self, name, result, *args):
        f = getattr(self.lib, name)
        f.restype, f.argtypes = result, args
        return f

    def _ugc(self, name, result, *args):
        f = self._fn("SteamAPI_ISteamUGC_" + name, result, C.c_void_p, *args)
        return lambda *a: f(self.ugc, *a)

    def close(self):
        self._fn("SteamAPI_Shutdown", None)()

    def _wait(self, call, kind, number, what):
        done = self._fn("SteamAPI_ISteamUtils_IsAPICallCompleted", C.c_bool, C.c_void_p, u64, C.POINTER(C.c_bool))
        get = self._fn("SteamAPI_ISteamUtils_GetAPICallResult", C.c_bool, C.c_void_p, u64, C.c_void_p, i32, i32,
                       C.POINTER(C.c_bool))
        failed, out, end = C.c_bool(), kind(), time.monotonic() + 30
        while not done(self.utils, call, C.byref(failed)):
            if time.monotonic() > end:
                raise RuntimeError(what + ": no answer from Steam in 30 seconds")
            time.sleep(0.05)
        if not get(self.utils, call, C.byref(out), C.sizeof(out), number, C.byref(failed)) or failed.value:
            raise RuntimeError(what + ": Steam call failed")
        if out.result != 1:
            raise RuntimeError(f"{what}: Steam error {out.result} (see EResult in the Steamworks docs)")
        return out

    def details(self, ids):
        """Title, type, visibility and contents of each item, as Steam reports them now."""
        handle = self._ugc("CreateQueryUGCDetailsRequest", u64, C.POINTER(u64), u32)((u64 * len(ids))(*ids), len(ids))
        self._ugc("SetReturnChildren", C.c_bool, u64, C.c_bool)(handle, True)
        self._ugc("SetAllowCachedResponse", C.c_bool, u64, u32)(handle, 0)
        try:
            call = self._ugc("SendQueryUGCRequest", u64, u64)(handle)
            found = self._wait(call, QueryResult, 3401, "reading items")
            items = {}
            for i in range(found.count):
                d = Details()
                if not self._ugc("GetQueryUGCResult", C.c_bool, u64, u32, C.POINTER(Details))(handle, i, C.byref(d)):
                    continue
                children = (u64 * max(1, d.children))()
                if d.children:
                    self._ugc("GetQueryUGCChildren", C.c_bool, u64, u32, C.POINTER(u64), u32)(
                        handle, i, children, d.children)
                items[d.id] = dict(ok=d.result == 1, title=d.title.decode(errors="replace"), type=d.type, app=d.app,
                                   visibility=d.visibility, children=list(children)[:d.children])
            return items
        finally:
            self._ugc("ReleaseQueryUGCRequest", C.c_bool, u64)(handle)

    def create(self):
        return self._wait(self._ugc("CreateItem", u64, u32, i32)(APP, COLLECTION), CreateResult, 3403,
                          "creating a collection")

    def describe(self, item, title, text):
        update = self._ugc("StartItemUpdate", u64, u32, u64)(APP, item)
        ok = (self._ugc("SetItemTitle", C.c_bool, u64, C.c_char_p)(update, title.encode())
              and self._ugc("SetItemDescription", C.c_bool, u64, C.c_char_p)(update, text.encode())
              and self._ugc("SetItemVisibility", C.c_bool, u64, i32)(update, PRIVATE))
        if not ok:
            raise RuntimeError("Steam refused the title, description or visibility")
        return self._wait(self._ugc("SubmitItemUpdate", u64, u64, C.c_char_p)(update, None), SubmitResult, 3404,
                          "naming the collection")

    def add(self, parent, child):
        self._wait(self._ugc("AddDependency", u64, u64, u64)(parent, child), AddResult, 3412, f"adding {child}")


def main():
    args = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    args.add_argument("--lib", type=Path, default=HERE / "libsteam_api.so")
    args.add_argument("--only", action="append", help="just this faction; can be repeated")
    args.add_argument("--create", action="store_true", help="really create or update the collections")
    args = args.parse_args()

    plan = json.loads((HERE / "collections.json").read_text())
    mods = plan["mods"]
    wanted = {k: v for k, v in plan["collections"].items() if not args.only or k in args.only}
    if not wanted:
        sys.exit("No such faction. Choose from: " + ", ".join(plan["collections"]))
    created = json.loads(CREATED.read_text()) if CREATED.exists() else {}

    steam = Steam(args.lib.resolve())
    try:
        ids = sorted({mods[m] for names in wanted.values() for m in names})
        live = steam.details(ids)
        bad = [m for m in mods if mods[m] in ids and not (
            live.get(mods[m], {}).get("ok") and live[mods[m]]["app"] == APP and live[mods[m]]["type"] == 0)]
        if bad:
            sys.exit("Not available as Timberborn mods on the Workshop: " + ", ".join(bad))

        for faction, names in wanted.items():
            title = f"Timberborn: {faction} + required mods"
            item = created.get(faction)
            current = steam.details([item]).get(item) if item else None
            if item and not (current and current["ok"]):
                sys.exit(f"{faction}: collection {item} is gone. Remove it from {CREATED} to make a new one.")
            missing = [m for m in names if not current or mods[m] not in current["children"]]
            print(f"\n{title}" + (f"  (exists: {item})" if item else "  (new)"))
            for m in names:
                print(f"  {'+' if m in missing else ' '} {live[mods[m]]['title']}  [{mods[m]}]")
            if not args.create:
                continue
            legal = False
            if not item:
                item = steam.create().id
                created[faction] = item
                CREATED.write_text(json.dumps(created, indent=2) + "\n")
            if not current or not current["title"]:
                text = "Everything needed to play this faction: the faction mod and its required mods."
                legal = steam.describe(item, title, text).legal
            for m in missing:
                steam.add(item, mods[m])
            now = steam.details([item])[item]
            lost = [m for m in names if mods[m] not in now["children"]]
            state = "private" if now["visibility"] == PRIVATE else f"VISIBILITY {now['visibility']}"
            print(f"  -> {now['title']!r}, {len(now['children'])} mods, {state}, type {now['type']}"
                  + (f", STILL MISSING {lost}" if lost else ""))
            print(f"  https://steamcommunity.com/sharedfiles/filedetails/?id={item}")
            if legal:
                print("  Steam wants you to accept https://steamcommunity.com/sharedfiles/workshoplegalagreement")
    except RuntimeError as e:
        sys.exit(f"Stopped: {e}")
    finally:
        steam.close()
    if not args.create:
        print("\nNothing was changed. Add --create to do it.")


main()
