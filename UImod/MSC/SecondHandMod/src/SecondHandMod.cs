// Second Hand 1.4
// Вторая рука: переносит предмет из правой руки в левый слот и обратно.
//
// Механика (проверено по сцене level2 и FSM):
//   PLAYER/Pivot/AnimPivot/Camera/FPSCamera/1Hand_Assemble/ItemPivot  <- сюда игра кладёт предмет
//   FSM подбора висит на 1Hand_Assemble/Hand (состояния PickUp / Item picked / PROCEED Drop)
//   ItemPivot в сцене пустой (без компонентов), поэтому ищем его по имени.
//
// Улучшения 1.4:
//   - Переназначаемая клавиша (по умолчанию Tab)
//   - Поддержка My Summer Car + My Winter Car
//   - Корректный сброс через PlayMaker "PROCEED Drop"
//   - Защита от исчезновения предмета в левой руке
//   - Более стабильный возврат в правую руку
//
// Политика: разрешено ВСЁ, кроме чёрного списка (тяжёлое, техника, трупы, двери, служебное).

using System;
using System.Collections.Generic;
using HutongGames.PlayMaker;
using MSCLoader;
using UnityEngine;

[assembly: System.Reflection.AssemblyTitle("SecondHandMod")]
[assembly: System.Reflection.AssemblyProduct("Second Hand")]
[assembly: System.Reflection.AssemblyCompany("Admin")]
[assembly: System.Reflection.AssemblyDescription("Second Hand - AI-generated code")]
[assembly: System.Reflection.AssemblyTrademark("AI-generated code")]

namespace SecondHandMod
{
    public class SecondHandMod : Mod
    {
        public override string ID { get { return "SecondHandMod"; } }
        public override string Name { get { return "Second Hand"; } }
        public override string Author { get { return "Admin"; } }
        public override string Version { get { return "1.4"; } }
        public override Game SupportedGames { get { return Game.MySummerCar_And_MyWinterCar; } }
        public override string Description
        {
            get
            {
                return "Tab (переназначается): предмет из правой руки → в левую и обратно. Чёрный список + настройки массы.";
            }
        }

        // ---- сцена ----
        private GameObject _fpsCam;
        private Transform _armSlot;      // 1Hand_Assemble
        private Transform _itemPivot;    // 1Hand_Assemble/ItemPivot
        private Transform _leftSlot;     // Mod_LeftHandSlot

        // ---- состояние левой руки ----
        private Rigidbody _itemInLeft;
        private string _itemName = "";
        private Vector3 _savedScale = Vector3.one;

        // ---- настройки ----
        private float _maxMass = 40f;
        private bool _blockVehicles = true;
        private bool _blockBodies = true;
        private bool _blockDoors = true;
        private bool _debug = false;

        private SettingsKeybind _toggle;
        private SettingsSlider _massSlider;
        private SettingsCheckBox _cbVehicles, _cbBodies, _cbDoors, _cbDebug;

        private bool _warned;

        public override void ModSetup()
        {
            SetupFunction(Setup.OnLoad, OnLoad);
            SetupFunction(Setup.Update, OnUpdate);
            SetupFunction(Setup.OnGUI, OnGui);
            SetupFunction(Setup.ModSettings, ModSettings);
        }

        // ============================== НАСТРОЙКИ ==============================
        private void ModSettings()
        {
            if (_toggle == null)
                _toggle = Keybind.Add("sh_toggle", "Вторая рука: перенос предмета", KeyCode.Tab);

            _massSlider = Settings.AddSlider("sh_maxmass", "Макс. масса предмета (кг)", 1f, 200f, _maxMass, OnMass, 0);
            _cbVehicles = Settings.AddCheckBox("sh_novehicles", "Не брать машины и технику", _blockVehicles, OnFlags);
            _cbBodies = Settings.AddCheckBox("sh_nobodies", "Не брать трупы и рэгдоллы", _blockBodies, OnFlags);
            _cbDoors = Settings.AddCheckBox("sh_nodoors", "Не брать двери/капоты/колёса", _blockDoors, OnFlags);
            _cbDebug = Settings.AddCheckBox("sh_debug", "Писать отладку в консоль", _debug, OnFlags);
            Settings.AddText("Переносит предмет из правой руки в левую (и обратно). Пока предмет в левой — правая свободна.", true);
        }

        private void OnMass()
        {
            if (_massSlider != null) _maxMass = _massSlider.GetValue();
        }

        private void OnFlags()
        {
            if (_cbVehicles != null) _blockVehicles = _cbVehicles.GetValue();
            if (_cbBodies != null) _blockBodies = _cbBodies.GetValue();
            if (_cbDoors != null) _blockDoors = _cbDoors.GetValue();
            if (_cbDebug != null) _debug = _cbDebug.GetValue();
        }

        private void Log(string msg)
        {
            if (_debug) ModConsole.Print("[SecondHand] " + msg);
        }

        // ============================== ЗАГРУЗКА ==============================
        private void OnLoad()
        {
            AcquireScene();
        }

        private void AcquireScene()
        {
            try
            {
                _fpsCam = GameObject.Find("PLAYER/Pivot/AnimPivot/Camera/FPSCamera");
                if (_fpsCam == null) return;

                Transform assemble = _fpsCam.transform.Find("1Hand_Assemble");
                if (assemble == null)
                {
                    if (!_warned)
                    {
                        _warned = true;
                        Log("1Hand_Assemble не найден.");
                    }
                    return;
                }
                _armSlot = assemble;

                _itemPivot = assemble.Find("ItemPivot");
                if (_itemPivot == null)
                {
                    Transform[] all = assemble.GetComponentsInChildren<Transform>(true);
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i] != null && all[i] != assemble && all[i].name == "ItemPivot")
                        {
                            _itemPivot = all[i];
                            break;
                        }
                    }
                }

                if (_leftSlot == null)
                {
                    GameObject slot = new GameObject("Mod_LeftHandSlot");
                    slot.transform.SetParent(_fpsCam.transform, false);
                    // Слегка слева-внизу-вперёд от камеры (визуально «вторая рука»)
                    slot.transform.localPosition = new Vector3(-0.28f, -0.32f, 0.45f);
                    slot.transform.localRotation = Quaternion.Euler(5f, 170f, 15f);
                    _leftSlot = slot.transform;
                }
            }
            catch (Exception e)
            {
                ModConsole.Error("[SecondHand] AcquireScene: " + e.Message);
            }
        }

        // ============================== UPDATE ==============================
        private void OnUpdate()
        {
            if (_fpsCam == null || _leftSlot == null) AcquireScene();
            if (_fpsCam == null) return;

            // Предмет в левой руке мог исчезнуть (съеден, продан, уничтожен, утонул)
            if (_itemInLeft != null && (_itemInLeft.gameObject == null || !_itemInLeft.gameObject.activeInHierarchy))
            {
                Log("предмет в левой руке исчез → очистка");
                _itemInLeft = null;
                _itemName = "";
            }
            else if (_itemInLeft == null && _itemName.Length > 0)
            {
                _itemName = "";
            }

            bool pressed = (_toggle != null && _toggle.GetKeybindDown())
                           || (_toggle == null && Input.GetKeyDown(KeyCode.Tab));

            if (pressed) HandleSwap();
        }

        // ============================== ПРЕДМЕТ В ПРАВОЙ РУКЕ ==============================
        private Rigidbody GetHeldItem()
        {
            if (_armSlot == null) return null;
            ResolveItemPivot();

            // 1) Как в игре: ребёнок ItemPivot
            if (_itemPivot != null)
            {
                for (int i = 0; i < _itemPivot.childCount; i++)
                {
                    Transform c = _itemPivot.GetChild(i);
                    if (c == null || c == _leftSlot) continue;
                    Rigidbody rb = c.GetComponentInChildren<Rigidbody>();
                    if (rb != null && rb != _itemInLeft) return rb;
                }
            }

            // 2) Резерв: дети руки, кроме модели руки и ItemPivot
            for (int i = 0; i < _armSlot.childCount; i++)
            {
                Transform c = _armSlot.GetChild(i);
                if (c == null || c.name == "ItemPivot" || c.name == "Hand" || c == _leftSlot) continue;
                Rigidbody rb = c.GetComponentInChildren<Rigidbody>();
                if (rb != null && rb != _itemInLeft) return rb;
            }
            return null;
        }

        private void ResolveItemPivot()
        {
            if (_itemPivot != null || _armSlot == null) return;
            _itemPivot = _armSlot.Find("ItemPivot");
        }

        // ============================== ЧЁРНЫЙ СПИСОК ==============================
        private bool IsAllowed(Rigidbody rb)
        {
            if (rb == null) return false;
            GameObject obj = rb.gameObject;

            if (rb.mass > _maxMass)
            {
                Log("Блок: масса " + rb.mass.ToString("0.#") + " > " + _maxMass.ToString("0.#"));
                return false;
            }

            string nm = (obj.name ?? "").ToLower();

            if (_blockVehicles && IsVehicle(obj)) return false;
            if (_blockBodies && IsBody(rb, nm)) return false;
            if (_blockDoors && IsDoorPart(nm)) return false;
            if (IsServiceObject(nm)) return false;

            return true;
        }

        private bool IsVehicle(GameObject obj)
        {
            if (obj.GetComponent("UnityCar") != null) return true;
            if (obj.GetComponentInChildren<WheelCollider>() != null) return true;
            return false;
        }

        private bool IsBody(Rigidbody rb, string nm)
        {
            if (rb.GetComponentsInChildren<CharacterJoint>().Length > 6) return true;
            if (nm.Contains("ragdoll")) return true;
            if (nm.Contains("deadbody") || nm.Contains("corpse")) return true;
            return false;
        }

        private static readonly string[] DoorNames =
        {
            "door", "hatch", "bootlid", "bonnet", "hood", "trunk", "wheel"
        };

        private bool IsDoorPart(string nm)
        {
            for (int i = 0; i < DoorNames.Length; i++)
            {
                if (nm.Contains(DoorNames[i]))
                {
                    Log("Блок: кузовная деталь (" + DoorNames[i] + ")");
                    return true;
                }
            }
            return false;
        }

        private static readonly string[] ServiceNames =
        {
            "ragdoll", "trigger", "waypoint", "collider", "spawn", "navmesh",
            "camera", "light ", "lightsource", "particle", "terrain", "coll",
            "spawnpoint", "audio", "sound", "player", "gui", "hud", "fsm",
            "mod_lefthandslot"
        };

        private bool IsServiceObject(string nm)
        {
            for (int i = 0; i < ServiceNames.Length; i++)
            {
                if (nm.Contains(ServiceNames[i]))
                {
                    Log("Блок: служебный объект (" + ServiceNames[i] + ")");
                    return true;
                }
            }
            return false;
        }

        // ============================== ПЕРЕНОС ==============================
        private void HandleSwap()
        {
            try
            {
                // В левой руке что-то есть → вернуть в правую
                if (_itemInLeft != null)
                {
                    ReturnToHand();
                    return;
                }

                Rigidbody held = GetHeldItem();
                if (held == null)
                {
                    Log("рука пуста (armSlot=" + (_armSlot != null) + ", itemPivot=" + (_itemPivot != null) + ")");
                    return;
                }

                Log("в руке: " + held.name + " mass=" + held.mass.ToString("0.##"));

                if (!IsAllowed(held))
                {
                    Log("запрещён: " + held.name);
                    return;
                }

                TakeToLeft(held);
            }
            catch (Exception e)
            {
                ModConsole.Error("[SecondHand] HandleSwap: " + e.Message);
            }
        }

        private void TakeToLeft(Rigidbody item)
        {
            if (item == null) return;

            // Сообщаем игре, что предмет «сброшен» — FSM руки переходит в idle
            try
            {
                PlayMakerFSM.BroadcastEvent("PROCEED Drop");
            }
            catch (Exception e)
            {
                Log("BroadcastEvent failed: " + e.Message);
            }

            // Запоминаем масштаб (некоторые предметы имеют нестандартный scale)
            _savedScale = item.transform.localScale;

            item.velocity = Vector3.zero;
            item.angularVelocity = Vector3.zero;
            item.isKinematic = true;
            item.detectCollisions = false;

            item.transform.SetParent(_leftSlot, false);
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.identity;
            item.transform.localScale = _savedScale;

            _itemInLeft = item;
            _itemName = CleanName(item.name);
            Log("→ в левую руку: " + _itemName);
        }

        private void ReturnToHand()
        {
            Rigidbody item = _itemInLeft;
            _itemInLeft = null;
            _itemName = "";

            if (item == null || item.gameObject == null) return;

            ResolveItemPivot();
            Transform anchor = _itemPivot != null ? _itemPivot : _armSlot;
            if (anchor == null) anchor = _fpsCam.transform;

            // Отвязываем от левого слота
            item.transform.SetParent(null, true);

            // Кладём в ItemPivot так, как это делает игра
            item.transform.SetParent(anchor, false);
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.identity;
            item.transform.localScale = _savedScale;

            // В руке предмет держится кинематическим (позицией управляет FSM руки)
            item.isKinematic = true;
            item.detectCollisions = true;
            item.velocity = Vector3.zero;
            item.angularVelocity = Vector3.zero;

            Log("← обратно в руку: " + CleanName(item.name));
        }

        private static string CleanName(string n)
        {
            if (string.IsNullOrEmpty(n)) return "";
            return n.Replace("(Clone)", "")
                    .Replace("(itemx)", "")
                    .Replace("(Clone)", "")
                    .Trim();
        }

        // ============================== GUI ==============================
        private void OnGui()
        {
            if (string.IsNullOrEmpty(_itemName)) return;

            float w = 260f;
            float h = 54f;
            float x = 20f;
            float y = Screen.height - 110f;

            GUI.Box(new Rect(x, y, w, h), "");
            GUI.Label(new Rect(x + 10f, y + 6f, w - 20f, 20f), "ВТОРАЯ РУКА");
            GUI.Label(new Rect(x + 10f, y + 26f, w - 20f, 22f), "<b>" + _itemName + "</b>");
        }
    }
}
