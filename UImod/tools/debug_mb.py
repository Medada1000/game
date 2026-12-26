# -*- coding: utf-8 -*-
"""Debug MonoBehaviour resolution on FPSCamera."""
import io, traceback
import UnityPy

DATA = r"D:\SteamLibrary\steamapps\common\My Summer Car\mysummercar_Data"
OUT = io.open(r"c:\Users\Admin\Desktop\UImod\tools\mb_debug.txt", "w", encoding="utf-8", newline="\n")


def p(*a):
    OUT.write(" ".join(str(x) for x in a) + "\n")


env = UnityPy.load(DATA + r"\level2")
OBJ = {o.path_id: o for o in env.objects}
p("objects in level2:", len(OBJ))

target = None
for pid, o in OBJ.items():
    if o.type.name != "GameObject":
        continue
    g = o.read()
    if g.m_Name == "FPSCamera":
        target = g
        break

p("FPSCamera found:", target is not None)
for cid, pptr in target.m_Component:
    p("--- classID=%s fileID=%s pathID=%s" % (cid, pptr.m_FileID, pptr.m_PathID))
    o = OBJ.get(pptr.m_PathID) if pptr.m_FileID == 0 else None
    p("    obj in this file:", o.type.name if o else None)
    if o is not None:
        try:
            mb = o.read()
            p("    read ok:", type(mb).__name__)
            sp = getattr(mb, "m_Script", None)
            p("    m_Script:", sp)
            if sp is not None:
                so = OBJ.get(sp.m_PathID)
                p("    script obj:", so.type.name if so else None)
                if so is not None:
                    try:
                        sc = so.read()
                        p("    class name:", getattr(sc, "m_ClassName", "?"),
                          "| assembly:", getattr(sc, "m_AssemblyName", "?"))
                    except Exception:
                        p("    script read FAILED:")
                        p(traceback.format_exc())
        except Exception:
            p("    read FAILED:")
            p(traceback.format_exc())

OUT.close()
print("ok")
