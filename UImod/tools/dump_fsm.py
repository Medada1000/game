# -*- coding: utf-8 -*-
"""Dump the PLAYER 'Update Cursor' PlayMaker FSM: states, events, actions."""
import io
import UnityPy
from UnityPy.enums import ClassIDType

DATA = r"D:\SteamLibrary\steamapps\common\My Summer Car\mysummercar_Data"
OUT = io.open(r"c:\Users\Admin\Desktop\UImod\tools\fsm_report.txt", "w", encoding="utf-8", newline="\n")


def p(*a):
    OUT.write(" ".join(str(x) for x in a) + "\n")


env = UnityPy.load(DATA)
level2 = None
for f in env.files.values():
    if getattr(f, "name", "") == "level2":
        level2 = f
        break
exts = [getattr(e, "name", "?") for e in level2.externals]

index = {}
for o in env.objects:
    index[(getattr(o.assets_file, "name", "?"), o.path_id)] = o


def ext_obj(file_id, path_id):
    if file_id == 0:
        return index.get(("level2", path_id))
    i = file_id - 1
    if 0 <= i < len(exts):
        return index.get((exts[i], path_id))
    return None


def script_name(so):
    try:
        d = so.read(check_read=False)
        return getattr(d, "m_ClassName", "?")
    except Exception:
        return "?"


count = 0
for (fn, pid), o in list(index.items()):
    if fn != "level2" or o.type.name != "MonoBehaviour":
        continue
    try:
        mb = o.read(check_read=False)
    except Exception:
        continue
    sp = getattr(mb, "m_Script", None)
    if sp is None:
        continue
    so = ext_obj(sp.m_FileID, sp.m_PathID)
    if so is None or script_name(so) != "PlayMakerFSM":
        continue
    # read the GameObject name
    try:
        g = mb.m_GameObject.read().m_Name
    except Exception:
        g = "?"
    # FSM name field
    fsmname = None
    for attr in ("FsmName", "fsmName", "m_FsmName"):
        if hasattr(mb, attr):
            fsmname = getattr(mb, attr)
            break
    if g != "PLAYER":
        continue
    p("FSM on %s : fsmName=%r" % (g, fsmname))
    # dump raw fields count
    d = mb.__dict__
    p("   fields:", ",".join(sorted(k for k in d if not k.startswith("_"))))
    count += 1

p("PLAYER FSMs:", count)
OUT.close()
print("ok")
