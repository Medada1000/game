# -*- coding: utf-8 -*-
"""Inspect MSC: HUD layout + player camera chain."""
import io
import UnityPy
from UnityPy.enums import ClassIDType

REPORT = r"c:\Users\Admin\Desktop\UImod\tools\hud_report.txt"
DATA = r"D:\SteamLibrary\steamapps\common\My Summer Car\mysummercar_Data"

OUT = io.open(REPORT, "w", encoding="utf-8", newline="\n")


def p(*args):
    OUT.write(" ".join(str(a) for a in args) + "\n")


env = UnityPy.load(DATA + r"\level2")
OBJ = {o.path_id: o for o in env.objects}
TR = {}
GO = {}


def read(pid):
    o = OBJ.get(pid)
    if o is None:
        return None
    try:
        return o.read()
    except Exception:
        return None


def trans(pid):
    if pid not in TR:
        TR[pid] = read(pid)
    return TR[pid]


def go(pid):
    if pid not in GO:
        GO[pid] = read(pid)
    return GO[pid]


def tr_of(g):
    for cid, pptr in g.m_Component:
        if cid == 4:
            return trans(pptr.m_PathID)
    return None


def go_of_tr(t):
    return go(t.m_GameObject.m_PathID)


def cls_of(pptr):
    mb = read(pptr.m_PathID)
    if mb is None:
        return "?mb"
    sp = getattr(mb, "m_Script", None)
    if sp is None:
        return "?script"
    sc = read(sp.m_PathID)
    if sc is None:
        return "?so"
    return getattr(sc, "m_ClassName", None) or getattr(sc, "m_Name", "?name")


def components(g):
    res = []
    for cid, pptr in g.m_Component:
        if cid == 102:
            tm = read(pptr.m_PathID)
            res.append("TextMesh['" + str(getattr(tm, "m_Text", "")).strip()[:18] + "']")
        elif cid == 33:
            mf = read(pptr.m_PathID)
            nm = ""
            if mf and mf.m_Mesh and mf.m_Mesh.m_PathID:
                m = read(mf.m_Mesh.m_PathID)
                nm = "[" + getattr(m, "m_Name", "?") + "]"
            res.append("MeshFilter" + nm)
        elif cid == 114:
            res.append(cls_of(pptr))
        elif cid == 20:
            res.append("Camera")
        else:
            res.append(str(ClassIDType(cid)).split(".")[-1])
    return ", ".join(res)


def tpos(g):
    t = tr_of(g)
    if t is None:
        return "?"
    lp = t.m_LocalPosition
    return "(%.2f,%.2f,%.2f)" % (lp.x, lp.y, lp.z)


def walk(g, depth=0, maxd=6):
    if g is None or depth > maxd:
        return
    p("  " * depth + "%-16s layer=%-3s pos=%s | %s" % (g.m_Name, g.m_Layer, tpos(g), components(g)))
    t = tr_of(g)
    if t is None:
        return
    for c in t.m_Children or []:
        ct = trans(c.m_PathID)
        if ct is None:
            continue
        walk(go_of_tr(ct), depth + 1, maxd)


def find_root(name):
    for pid, o in list(OBJ.items()):
        if o.type.name != "GameObject":
            continue
        g = read(pid)
        if g.m_Name != name:
            continue
        t = tr_of(g)
        f = getattr(t, "m_Father", None) if t else None
        if f is None or not f.m_PathID:
            return g
    return None


p("=== PLAYER subtree ===")
walk(find_root("PLAYER"), 0, 4)

p("")
p("=== GUI/HUD subtree ===")
walk(find_root("GUI"), 0, 2)

OUT.close()
print("ok")
