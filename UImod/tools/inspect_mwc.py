# -*- coding: utf-8 -*-
"""Inspect My Winter Car: HUD structure + cameras (adapt from MSC version)."""
import io
import UnityPy
from UnityPy.enums import ClassIDType

DATA = r"D:\SteamLibrary\steamapps\common\My Winter Car\mywintercar_Data"
OUT = io.open(r"c:\Users\Admin\Desktop\UImod\tools\mwc_report.txt", "w", encoding="utf-8", newline="\n")


def p(*a):
    OUT.write(" ".join(str(x) for x in a) + "\n")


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


def cls_of(pptr):
    mb = read(pptr.m_PathID)
    if mb is None:
        return "?"
    sp = getattr(mb, "m_Script", None)
    if sp is None:
        return "?noscript"
    sc = read(sp.m_PathID)
    if sc is None:
        return "?ext"
    return getattr(sc, "m_ClassName", None) or "?"


def components(g):
    res = []
    for cid, pptr in g.m_Component:
        if cid == 102:
            tm = read(pptr.m_PathID)
            res.append("TextMesh['" + str(getattr(tm, "m_Text", "")).strip()[:16] + "']")
        elif cid == 33:
            mf = read(pptr.m_PathID)
            nm = ""
            if mf and getattr(mf, "m_Mesh", None) and mf.m_Mesh.m_PathID:
                m = read(mf.m_Mesh.m_PathID)
                nm = "[" + str(getattr(m, "m_Name", "?")) + "]"
            res.append("MeshFilter" + nm)
        elif cid == 114:
            res.append(cls_of(pptr))
        elif cid == 20:
            res.append("Camera")
        else:
            res.append(str(ClassIDType(cid)).split(".")[-1])
    return ", ".join(res)


def walk(g, depth=0, maxd=2):
    if g is None or depth > maxd:
        return
    p("  " * depth + "%-20s layer=%-3s | %s" % (g.m_Name, g.m_Layer, components(g)))
    t = tr_of(g)
    if t is None:
        return
    for c in t.m_Children or []:
        ct = trans(c.m_PathID)
        if ct is None:
            continue
        walk(go(ct.m_GameObject.m_PathID), depth + 1, maxd)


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


p("=== CAMERAS ===")
for pid, o in list(OBJ.items()):
    if o.type.name != "Camera":
        continue
    cam = o.read()
    g = read(cam.m_GameObject.m_PathID)
    p("%-8s depth=%-4s ortho=%-5s | parent: %s" % (
        getattr(g, "m_Name", "?"), cam.m_Depth, getattr(cam, "orthographic", "?"),
        "?"))

p("")
p("=== GUI subtree ===")
walk(find_root("GUI"), 0, 2)

p("")
p("=== HUD subtree (if separate) ===")
walk(find_root("HUD"), 0, 2)

OUT.close()
print("ok")
