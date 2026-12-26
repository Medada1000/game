# -*- coding: utf-8 -*-
"""Read MonoBehaviour components with check_read=False to resolve script classes."""
import io, traceback
import UnityPy

DATA = r"D:\SteamLibrary\steamapps\common\My Summer Car\mysummercar_Data"
OUT = io.open(r"c:\Users\Admin\Desktop\UImod\tools\mb_debug.txt", "w", encoding="utf-8", newline="\n")


def p(*a):
    OUT.write(" ".join(str(x) for x in a) + "\n")


env = UnityPy.load(DATA + r"\level2")
OBJ = {o.path_id: o for o in env.objects}

for target_name in ("FPSCamera", "AnimPivot", "Camera", "PLAYER"):
    found = 0
    for pid, o in OBJ.items():
        if o.type.name != "GameObject":
            continue
        g = o.read()
        if g.m_Name != target_name:
            continue
        found += 1
        p("=== %s (path_id=%s) ===" % (target_name, pid))
        for cid, pptr in g.m_Component:
            if cid != 114:
                continue
            so = OBJ.get(pptr.m_PathID)
            if so is None:
                continue
            try:
                mb = so.read(check_read=False)
            except Exception:
                p("   read fail")
                continue
            sp = getattr(mb, "m_Script", None)
            name = "?"
            if sp is not None:
                sc = OBJ.get(sp.m_PathID)
                if sc is not None:
                    try:
                        scd = sc.read(check_read=False)
                        name = getattr(scd, "m_ClassName", "?")
                    except Exception:
                        name = "?cls"
            p("   MB path=%s script=%s" % (pptr.m_PathID, name))
        if found > 2:
            break

OUT.close()
print("ok")
