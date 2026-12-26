// HUD Mover - My Summer Car (MSCLoader 1.2 / Unity 5.0)
// Home -> показать курсор, камера фиксируется, ЛКМ тащит элементы HUD. Работает и на паузе.
//
// Устройство HUD в MSC (проверено по сцене level2):
//   (root)/GUI  -- слой 0
//     CAM       -- ортографическая камера (size=10), рендерит слой 14
//     HUD       -- контейнер; прямые дети: Mortal, Day, Hunger, Thrist, Stress, Urine,
//                  Fatigue, Dirty, Money, FPS, Jailtime, Clutch, Clutch 1, DRMpink
//     у каждой группы внутри: HUDLabel(TextMesh) + Pivot/HUDBar(Mesh mesh "puke02") + BarBG
//   Всё это 3D-объекты (MeshRenderer + TextMesh), а НЕ GUITexture.
//
// Курсор в игре: глобальная PlayMaker-переменная PlayerInMenu + FSM "Update Cursor" на PLAYER.
// Камера крутится PlayMaker-FSM-ами на PLAYER/.../FPSCamera. Поэтому в режиме редактирования
// мы отключаем эти FSM и держим курсор свободным, а при выходе возвращаем всё как было.

using System;
using System.Collections.Generic;
using System.Reflection;
using HutongGames.PlayMaker;
using MSCLoader;
using UnityEngine;

[assembly: AssemblyTitle("HudMover")]
[assembly: AssemblyProduct("HUD Mover")]
[assembly: AssemblyCompany("Admin")]
[assembly: AssemblyDescription("HUD Mover - AI-generated code")]
[assembly: AssemblyTrademark("AI-generated code")]

namespace HudMover
{
    public class HudMoverMod : Mod
    {
        public override string ID { get { return "HudMover"; } }
        public override string Name { get { return "HUD Mover"; } }
        public override string Author { get { return "Admin"; } }
        public override string Version { get { return "1.3"; } }
        public override Game SupportedGames { get { return Game.MySummerCar_And_MyWinterCar; } }
        public override string Description
        {
            get
            {
                return "Home: курсор + перетаскивание элементов HUD левой кнопкой. Работает и на паузе. Esc - выйти.";
            }
        }

        // ---- состояние ----
        private bool _active;
        private SettingsKeybind _toggle;
        private GameObject _hudRoot;
        private Camera _hudCam;
        private FsmBool _playerInMenu;
        private bool _playerInMenuPrev;

        // ---- сохранение раскладки ----
        private string _layoutPath;
        private readonly Dictionary<string, Vector2> _layout = new Dictionary<string, Vector2>();
        private readonly Dictionary<string, Vector3> _origins = new Dictionary<string, Vector3>();
        // раскладку надо применять несколько раз: FSM игры перезаписывают позиции HUD
        private int _pendingApply;

        // отключённые компоненты (для восстановления)
        private sealed class DisabledComp
        {
            public Behaviour Comp;
            public bool WasEnabled;
        }
        private readonly List<DisabledComp> _disabled = new List<DisabledComp>();

        // перетаскивание
        private Transform _drag;

        // наведение
        private Transform _hover;

        public override void ModSetup()
        {
            SetupFunction(Setup.OnLoad, Mod_OnLoad);
            SetupFunction(Setup.Update, Mod_Update);
            SetupFunction(Setup.OnGUI, Mod_OnGUI);
            SetupFunction(Setup.ModSettings, Mod_Settings);
        }

        private void Mod_Settings()
        {
            if (_toggle == null)
                _toggle = Keybind.Add("HudMoverToggle", "HUD Mover: вкл/выкл (курсор + перетаскивание)", KeyCode.Home);

            // кнопка сброса раскладки (удаляет layout.cfg и возвращает исходные позиции)
            Settings.AddButton("Сбросить раскладку HUD", ResetLayout, SettingsButton.ButtonIcon.Reset);
        }

        // ============================ ON LOAD ============================
        private void Mod_OnLoad()
        {
            ReacquireScene();
        }

        private void ReacquireScene()
        {
            try
            {
                GameObject hudGo = GameObject.Find("GUI/HUD");
                GameObject camGo = GameObject.Find("GUI/CAM");

                // HUD может быть выключен (состояние HUDOFF) - ищем через Transform (находит и неактивные)
                if (hudGo == null)
                {
                    GameObject gui = GameObject.Find("GUI");
                    if (gui != null)
                    {
                        Transform h = gui.transform.Find("HUD");
                        if (h != null) hudGo = h.gameObject;
                    }
                }
                if (camGo == null)
                {
                    GameObject gui2 = GameObject.Find("GUI");
                    if (gui2 != null)
                    {
                        Transform c = gui2.transform.Find("CAM");
                        if (c != null) camGo = c.gameObject;
                    }
                }

                if (hudGo == null || camGo == null) return;

                Camera hudCam = camGo.GetComponent<Camera>();
                if (hudCam == null) return;

                bool changed = (_hudRoot != hudGo);
                _hudRoot = hudGo;
                _hudCam = hudCam;

                if (_playerInMenu == null)
                {
                    _playerInMenu = FsmVariables.GlobalVariables.FindFsmBool("PlayerInMenu");
                    if (_playerInMenu == null)
                        ModConsole.Warning("[HudMover] PlayMaker-переменная PlayerInMenu не найдена.");
                }

                if (!_announced || changed)
                {
                    _announced = true;
                    ModConsole.Print("[HudMover] HUD найден. Нажми <b>Home</b> в игре.");
                }

                // восстановить сохранённые позиции (один раз на объект HUD)
                if (changed)
                {
                    LoadLayout();
                    // игра может перезаписать позиции при инициализации сцены,
                    // поэтому повторяем применение в нескольких кадрах
                    _pendingApply = 90;
                }
            }
            catch (Exception e)
            {
                ModConsole.Error("[HudMover] ReacquireScene: " + e.Message);
            }
        }

        private bool _announced;

        // ============================ UPDATE ============================
        private void Mod_Update()
        {
            try
            {
                // объекты могли пересоздаться (загрузка сейва, выход из меню)
                if (_hudRoot == null || _hudCam == null) ReacquireScene();

                // дожать сохранённую раскладку: игровые FSM перезаписывают позиции HUD
                if (_pendingApply > 0 && !_active && _hudRoot != null)
                {
                    _pendingApply--;
                    ApplyLayout();
                }

                bool toggleDown = (_toggle != null && _toggle.GetKeybindDown())
                                  || (_toggle == null && Input.GetKeyDown(KeyCode.Home));
                if (toggleDown)
                {
                    if (_active) Deactivate(); else Activate();
                }

                if (!_active) return;

                // PLAYER исчез (выход в главное меню / смена сцены) — срочно вернуть
                // управление: иначе в новом сеансе камера останется замороженной
                if (GameObject.Find("PLAYER") == null)
                {
                    Deactivate();
                    return;
                }

                // игра (меню паузы) могла включить наши FSM обратно — выключаем снова
                ReassertDisabledFsms();

                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    Deactivate();
                    return;
                }

                // держим курсор свободным каждый кадр (другие FSM могут его запирать)
                if (_playerInMenu != null && !_playerInMenu.Value) _playerInMenu.Value = true;
                if (!Cursor.visible || Cursor.lockState != CursorLockMode.None)
                {
                    Cursor.visible = true;
                    Cursor.lockState = CursorLockMode.None;
                }
                PlayMakerGUI pg = UnityEngine.Object.FindObjectOfType<PlayMakerGUI>();
                if (pg != null && pg.controlMouseCursor) pg.controlMouseCursor = false;

                DragTick();
                HoverTick();
            }
            catch (Exception e)
            {
                ModConsole.Error("[HudMover] Update: " + e.Message);
                Deactivate();
            }
        }

        // ============================ ON GUI ============================
        private void Mod_OnGUI()
        {
            if (!_active) return;

            // подсветка наведённой группы
            Transform hl = _drag != null ? _drag : _hover;
            if (hl != null)
            {
                Rect r;
                if (TryGetScreenRect(hl, out r))
                {
                    Color old = GUI.color;
                    GUI.color = new Color(0.2f, 1f, 0.5f, 0.9f);
                    GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(r.x, r.yMax - 1f, r.width, 1f), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(r.x, r.y, 1f, r.height), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(r.xMax - 1f, r.y, 1f, r.height), Texture2D.whiteTexture);
                    GUI.color = old;
                }
            }

            string s = _drag != null
                ? "HUD Mover: тащим \"" + _drag.name + "\"   Esc - выйти"
                : "HUD Mover: ЛКМ - тащить элемент HUD   Esc - выйти";
            GUI.Label(new Rect(14f, 12f, 480f, 22f), s);
        }

        // экранный прямоугольник группы (объединение рендереров)
        private bool TryGetScreenRect(Transform group, out Rect result)
        {
            result = new Rect();
            bool any = false;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;

            if (_hudCam == null) return false;

            MeshRenderer[] rs = group.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                MeshRenderer r = rs[i];
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;

                // 8 углов AABB -> экран
                Vector3 c = b.center, e = b.extents;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = c + new Vector3(
                        ((k & 1) == 0 ? -e.x : e.x),
                        ((k & 2) == 0 ? -e.y : e.y),
                        ((k & 4) == 0 ? -e.z : e.z));
                    Vector3 sp = _hudCam.WorldToScreenPoint(p);
                    if (sp.x < xMin) xMin = sp.x;
                    if (sp.y < yMin) yMin = sp.y;
                    if (sp.x > xMax) xMax = sp.x;
                    if (sp.y > yMax) yMax = sp.y;
                    any = true;
                }
            }
            if (!any) return false;

            float x = xMin, y = Screen.height - yMax;
            result = new Rect(x, y, Mathf.Max(1f, xMax - xMin), Mathf.Max(1f, yMax - yMin));
            return true;
        }


        // ============================ ACTIVATE ============================
        private void Activate()
        {
            if (_active || _hudRoot == null) return;
            try
            {
                _active = true;

                // 1) сообщаем игре, что мы "в меню" (FSM "Update Cursor" отпустит курсор)
                _playerInMenuPrev = _playerInMenu != null && _playerInMenu.Value;
                if (_playerInMenu != null) _playerInMenu.Value = true;

                // 2) страховка: напрямую отпускаем курсор
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
                PlayMakerGUI pg = UnityEngine.Object.FindObjectOfType<PlayMakerGUI>();
                if (pg != null) pg.controlMouseCursor = false;

                // 3) гасим FSM камеры и ввода игрока (камера перестанет вращаться)
                DisablePlayerFsms();

                ModConsole.Print("[HudMover] включено: курсор свободен, ЛКМ тащит элементы HUD. Esc - выход.");
            }
            catch (Exception e)
            {
                ModConsole.Error("[HudMover] Activate: " + e.Message);
                Deactivate();
            }
        }

        private void Deactivate()
        {
            if (!_active) return;
            _active = false;
            try
            {
                // сначала возвращаем управление (это важнее всего),
                // файл сохраняем в самом конце — ошибка записи не должна ломать камеру
                EnablePlayerFsms();

                PlayMakerGUI pg = UnityEngine.Object.FindObjectOfType<PlayMakerGUI>();
                if (pg != null) pg.controlMouseCursor = true;

                if (_playerInMenu != null) _playerInMenu.Value = _playerInMenuPrev;

                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;

                _drag = null;
                _hover = null;
                ModConsole.Print("[HudMover] выключено.");
            }
            catch (Exception e)
            {
                ModConsole.Error("[HudMover] Deactivate: " + e.Message);
            }

            try { SaveLayout(); }
            catch (Exception e) { ModConsole.Error("[HudMover] SaveLayout: " + e.Message); }
        }

        // ============================ FSM FREEZE ============================
        private void DisablePlayerFsms()
        {
            _disabled.Clear();
            GameObject player = GameObject.Find("PLAYER");
            if (player == null) return;
            PlayMakerFSM[] fsms = player.GetComponentsInChildren<PlayMakerFSM>(true);
            for (int i = 0; i < fsms.Length; i++)
            {
                PlayMakerFSM f = fsms[i];
                if (f == null) continue;
                bool was = f.enabled;
                f.enabled = false;
                _disabled.Add(new DisabledComp { Comp = f, WasEnabled = was });
            }
        }

        private void EnablePlayerFsms()
        {
            for (int i = 0; i < _disabled.Count; i++)
            {
                if (_disabled[i].Comp != null)
                    _disabled[i].Comp.enabled = _disabled[i].WasEnabled;
            }
            _disabled.Clear();
        }

        // пока идёт редактирование: наши FSM должны оставаться выключенными,
        // даже если игровое меню паузы включило их обратно
        private void ReassertDisabledFsms()
        {
            for (int i = 0; i < _disabled.Count; i++)
            {
                if (_disabled[i].Comp != null && _disabled[i].WasEnabled)
                    _disabled[i].Comp.enabled = false;
            }
        }

        // ============================ LAYOUT SAVE/LOAD ============================
        private string LayoutPath()
        {
            if (_layoutPath != null) return _layoutPath;
            try
            {
                string dir = ModLoader.GetModSettingsFolder(this);
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                _layoutPath = System.IO.Path.Combine(dir, "layout.cfg");
            }
            catch (Exception e)
            {
                ModConsole.Error("[HudMover] LayoutPath: " + e.Message);
            }
            return _layoutPath;
        }

        private static string Sanitize(string name)
        {
            // имя группы не должно ломать формат файла
            return name.Replace(";", "_").Replace("\n", "").Replace("\r", "");
        }

        private void SaveLayout()
        {
            if (_hudRoot == null) return;
            string path = LayoutPath();
            if (path == null) return;

            try
            {
                _layout.Clear();
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("# HUD Mover layout: name;x;y");

                for (int i = 0; i < _hudRoot.transform.childCount; i++)
                {
                    Transform g = _hudRoot.transform.GetChild(i);
                    if (g == null) continue;
                    Vector3 p = g.localPosition;
                    _layout[g.name] = new Vector2(p.x, p.y);
                    sb.Append(Sanitize(g.name)).Append(';')
                      .Append(p.x.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(';')
                      .Append(p.y.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
                      .AppendLine();
                }

                System.IO.File.WriteAllText(path, sb.ToString(), System.Text.Encoding.UTF8);
            }
            catch (Exception e)
            {
                ModConsole.Error("[HudMover] SaveLayout: " + e.Message);
            }
        }

        private void LoadLayout()
        {
            if (_hudRoot == null) return;
            string path = LayoutPath();
            if (path == null || !System.IO.File.Exists(path)) return;

            try
            {
                _layout.Clear();
                string[] lines = System.IO.File.ReadAllLines(path, System.Text.Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] parts = line.Split(';');
                    if (parts.Length < 3) continue;

                    float x, y;
                    if (!float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x)) continue;
                    if (!float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y)) continue;

                    _layout[parts[0]] = new Vector2(x, y);
                }

                ModConsole.Print("[HudMover] Раскладка загружена (" + _layout.Count + " групп).");
            }
            catch (Exception e)
            {
                ModConsole.Error("[HudMover] LoadLayout: " + e.Message);
            }

            ApplyLayout();
        }

        // применение раскладки к текущим объектам HUD (можно вызывать многократно)
        private void ApplyLayout()
        {
            if (_hudRoot == null || _layout.Count == 0) return;
            try
            {
                for (int i = 0; i < _hudRoot.transform.childCount; i++)
                {
                    Transform g = _hudRoot.transform.GetChild(i);
                    if (g == null) continue;

                    // исходные позиции запоминаем один раз (нужны для сброса)
                    if (!_origins.ContainsKey(g.name)) _origins[g.name] = g.localPosition;

                    Vector2 pos;
                    if (_layout.TryGetValue(g.name, out pos))
                        g.localPosition = new Vector3(pos.x, pos.y, g.localPosition.z);
                }
            }
            catch (Exception e)
            {
                ModConsole.Error("[HudMover] ApplyLayout: " + e.Message);
            }
        }

        private void ResetLayout()
        {
            if (_hudRoot == null) return;
            for (int i = 0; i < _hudRoot.transform.childCount; i++)
            {
                Transform g = _hudRoot.transform.GetChild(i);
                if (g == null) continue;
                Vector3 orig;
                if (_origins.TryGetValue(g.name, out orig))
                    g.localPosition = orig;
            }
            _layout.Clear();
            string path = LayoutPath();
            if (path != null && System.IO.File.Exists(path))
            {
                try { System.IO.File.Delete(path); } catch (Exception) { }
            }
            ModConsole.Print("[HudMover] Раскладка сброшена к исходной.");
        }

        // ============================ DRAG ============================
        private Plane _hudPlane;
        private Vector3 _grabOffsetWorld;

        private void DragTick()
        {
            if (_hudCam == null || _hudRoot == null) return;

            // плоскость HUD в мире (нормаль = направление взгляда камеры HUD)
            _hudPlane = new Plane(-_hudCam.transform.forward, _hudRoot.transform.position);

            if (Input.GetMouseButtonDown(0))
            {
                Transform t = PickGroup(Input.mousePosition);
                if (t != null)
                {
                    _drag = t;
                    Vector3 hit;
                    if (RaycastHud(Input.mousePosition, out hit))
                        _grabOffsetWorld = _drag.position - hit;
                    else
                        _grabOffsetWorld = Vector3.zero;
                }
            }
            else if (Input.GetMouseButton(0) && _drag != null)
            {
                Vector3 hit;
                if (RaycastHud(Input.mousePosition, out hit))
                {
                    Vector3 target = hit + _grabOffsetWorld;
                    // двигаем только в плоскости HUD
                    _drag.position = new Vector3(
                        target.x,
                        target.y,
                        _drag.position.z);
                }
            }
            else if (Input.GetMouseButtonUp(0))
            {
                if (_drag != null) SaveLayout();
                _drag = null;
            }
        }

        private bool RaycastHud(Vector3 screen, out Vector3 hit)
        {
            hit = Vector3.zero;
            Ray ray = _hudCam.ScreenPointToRay(screen);
            float enter;
            if (!_hudPlane.Raycast(ray, out enter)) return false;
            hit = ray.GetPoint(enter);
            return true;
        }

        // ============================ HOVER / PICK ============================
        private void HoverTick()
        {
            if (Input.GetMouseButton(0)) return;
            _hover = PickGroup(Input.mousePosition);
        }

        private Transform PickGroup(Vector3 screen)
        {
            if (_hudCam == null || _hudRoot == null) return null;

            // ищем самый маленький рендерер HUD, чей экранный прямоугольник под курсором
            Vector2 mouse = new Vector2(screen.x, Screen.height - screen.y);

            Renderer best = null;
            float bestArea = float.MaxValue;

            MeshRenderer[] renderers = _hudRoot.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;

                Rect sr;
                if (!GetRendererScreenRect(r, out sr)) continue;
                if (!sr.Contains(mouse)) continue;

                float area = sr.width * sr.height;
                if (area < bestArea) { bestArea = area; best = r; }
            }

            if (best == null) return null;
            return GroupRootOf(best.transform);
        }

        // экранный прямоугольник одного рендерера (GUI-координаты: y сверху)
        private bool GetRendererScreenRect(Renderer r, out Rect result)
        {
            result = new Rect();
            if (_hudCam == null) return false;

            Bounds b = r.bounds;
            Vector3 c = b.center, e = b.extents;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;

            for (int k = 0; k < 8; k++)
            {
                Vector3 p = c + new Vector3(
                    ((k & 1) == 0 ? -e.x : e.x),
                    ((k & 2) == 0 ? -e.y : e.y),
                    ((k & 4) == 0 ? -e.z : e.z));
                Vector3 sp = _hudCam.WorldToScreenPoint(p);
                float gy = Screen.height - sp.y;
                if (sp.x < xMin) xMin = sp.x;
                if (sp.x > xMax) xMax = sp.x;
                if (gy < yMin) yMin = gy;
                if (gy > yMax) yMax = gy;
            }

            result = new Rect(xMin, yMin, Mathf.Max(1f, xMax - xMin), Mathf.Max(1f, yMax - yMin));
            return true;
        }

        private static Transform GroupRootOf(Transform t)
        {
            Transform cur = t;
            while (cur != null && cur.parent != null)
            {
                if (cur.parent.name == "HUD") return cur;
                cur = cur.parent;
            }
            return t;
        }
    }
}

