# -*- coding: utf-8 -*-
"""Resolve MonoBehaviour script names via level2 externals."""
import io
import UnityPy

DATA = r"D:\SteamLibrary\steamapps\common\My Summer Car\mysummercar_Data"
OUT = io.open(r"c:\Users\Admin\Desktop\UImod\tools\mb_debug.txt", "w", encoding="utf-8", newline="\n")


def p(*a):
    OUT.write(" ".join(str(x) for x in a) + "\n")


env = UnityPy.load(DATA)

level2 = None
for f in env.files.values():
    nm = getattr(f, "name", "")
    p("file:", nm, type(f).__name__)
    if nm == "level2":
        level2 = f

p("")
p("=== level2 externals ===")
ext_names = []
for e in level2.externals:
    nm = getattr(e, "name", None) or getattr(e, "path", "?")
    ext_names.append(nm)
    p("  ext:", nm)

# index all objects by (assets_file_name, path_id)
index = {}
for o in env.objects:
    nm = getattr(o.assets_file, "name", "?")
    index[(nm, o.path_id)] = o

# try to find MonoScripts referenced from level2 MBs with fileID=1 (externals[0])
target_ext = ext_names[0] if ext_names else None
p("first external:", target_ext)


def get_ext_obj(file_id, path_id):
    idx = file_id - 1
    if 0 <= idx < len(ext_names):
        return index.get((ext_names[idx], path_id))
    return None


for (fn, pid), o in list(index.items()):
    if fn != "level2" or o.type.name != "GameObject":
        continue
    g = o.read()
    if g.m_Name != "FPSCamera":
        continue
    p("=== FPSCamera path=%s ===" % pid)
    for cid, pptr in g.m_Component:
        if cid != 114:
            continue
        mbobj = index.get(("level2", pptr.m_PathID))
        if mbobj is None:
            continue
        mb = mbobj.read(check_read=False)
        sp = getattr(mb, "m_Script", None)
        if sp is None:
            p("   no script ptr")
            continue
        so = get_ext_obj(sp.m_FileID, sp.m_PathID)
        cname = "?unresolved"
        if so is not None:
            try:
                scd = so.read(check_read=False)
                cname = getattr(scd, "m_ClassName", "?") + " @ " + str(getattr(scd, "m_AssemblyName", ""))
            except Exception as e:
                cname = "?err " + str(e)
        p("   MB %s -> %s" % (pptr.m_PathID, cname))
    break

OUT.close()
print("ok")

