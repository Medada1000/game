// Second Hand 1.7 — финальная доработка
// Tab: правая ↔ левая. G: выбросить левый. Не поднимает выброшенное.

using System;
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
        public override string Version { get { return "1.7"; } }
        public override Game SupportedGames { get { return Game.MySummerCar_And_MyWinterCar; } }
        public override string Description
        {
            get { return "Tab: правая ↔ левая. G: выбросить из левой руки."; }
        }

        private GameObject _fpsCam;
        private Transform _armSlot;
        private Transform _itemPivot;
        private Transform _leftSlot;

        private Rigidbody _leftRb;
        private Transform _leftTf;
        private string _leftName = "";
        private Vector3 _leftScale = Vector3.one;
        private int _leftId; // instance id, чтобы не цеплять «старый» объект

        private float _maxMass = 40f;
        private bool _blockVehicles = true;
        private bool _blockBodies = true;
        private bool _blockDoors = true;
        private bool _debug = false;
        private float _cooldown;

        private SettingsKeybind _toggle;
        private SettingsKeybind _dropKey;
        private SettingsSlider _massSlider;
        private SettingsCheckBox _cbVehicles, _cbBodies, _cbDoors, _cbDebug;

        private FsmGameObject _fsmItemInHand;

        public override void ModSetup()
        {
            SetupFunction(Setup.OnLoad, OnLoad);
            SetupFunction(Setup.Update, OnUpdate);
            SetupFunction(Setup.OnGUI, OnGui);
            SetupFunction(Setup.ModSettings, ModSettings);
        }

        private void ModSettings()
        {
            if (_toggle == null)
                _toggle = Keybind.Add("sh_toggle", "Обмен правая ↔ левая", KeyCode.Tab);
            if (_dropKey == null)
                _dropKey = Keybind.Add("sh_drop", "Выбросить из левой руки", KeyCode.G);

            _massSlider = Settings.AddSlider("sh_maxmass", "Макс. масса (кг)", 1f, 200f, _maxMass, OnMass, 0);
            _cbVehicles = Settings.AddCheckBox("sh_novehicles", "Не брать машины/технику", _blockVehicles, OnFlags);
            _cbBodies = Settings.AddCheckBox("sh_nobodies", "Не брать трупы/рэгдоллы", _blockBodies, OnFlags);
            _cbDoors = Settings.AddCheckBox("sh_nodoors", "Не брать двери/капоты/колёса", _blockDoors, OnFlags);
            _cbDebug = Settings.AddCheckBox("sh_debug", "Отладка", _debug, OnFlags);
            Settings.AddText("Tab — обмен. G — выбросить левый на землю.", true);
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

        private void OnLoad()
        {
            _leftRb = null;
            _leftTf = null;
            _leftName = "";
            _leftId = 0;
            AcquireScene();
            try { _fsmItemInHand = FsmVariables.GlobalVariables.FindFsmGameObject("ItemInHand"); }
            catch { _fsmItemInHand = null; }
            ModConsole.Print("[SecondHand] v1.7");
        }

        private void AcquireScene()
        {
            try
            {
                _fpsCam = GameObject.Find("PLAYER/Pivot/AnimPivot/Camera/FPSCamera");
                if (_fpsCam == null) return;

                Transform assemble = _fpsCam.transform.Find("1Hand_Assemble");
                if (assemble == null) return;
                _armSlot = assemble;

                _itemPivot = assemble.Find("ItemPivot");
                if (_itemPivot == null)
                {
                    Transform[] all = assemble.GetComponentsInChildren<Transform>(true);
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i] != null && all[i].name == "ItemPivot" && all[i] != assemble)
                        { _itemPivot = all[i]; break; }
                    }
                }

                if (_leftSlot == null)
                {
                    GameObject slot = new GameObject("Mod_LeftHandSlot");
                    slot.transform.SetParent(_fpsCam.transform, false);
                    slot.transform.localPosition = new Vector3(-0.30f, -0.34f, 0.48f);
                    slot.transform.localRotation = Quaternion.Euler(8f, 165f, 12f);
                    _leftSlot = slot.transform;
                }
            }
            catch (Exception e)
            {
                ModConsole.Error("[SecondHand] Acquire: " + e.Message);
            }
        }

        private void OnUpdate()
        {
            if (_fpsCam == null || _leftSlot == null) AcquireScene();
            if (_fpsCam == null) return;

            if (_cooldown > 0f) _cooldown -= Time.deltaTime;

            ValidateLeft();
            HoldLeftInSlot();

            bool drop = (_dropKey != null && _dropKey.GetKeybindDown())
                        || (_dropKey == null && Input.GetKeyDown(KeyCode.G));
            if (drop) DropLeft();

            bool pressed = (_toggle != null && _toggle.GetKeybindDown())
                           || (_toggle == null && Input.GetKeyDown(KeyCode.Tab));
            if (pressed && _cooldown <= 0f)
            {
                _cooldown = 0.2f;
                HandleSwap();
            }
        }

        private void ValidateLeft()
        {
            if (_leftRb == null && _leftTf == null) return;
            if (_leftRb == null || _leftRb.gameObject == null || !_leftRb.gameObject.activeInHierarchy)
            {
                ClearLeftRef();
                return;
            }
            if (_leftId != 0 && _leftRb.GetInstanceID() != _leftId)
            {
                ClearLeftRef();
                return;
            }
            if (_leftTf != null && _leftSlot != null && !_leftTf.IsChildOf(_leftSlot))
            {
                Log("left left slot → clear");
                ClearLeftRef();
            }
        }

        private void HoldLeftInSlot()
        {
            if (_leftTf == null || _leftSlot == null || !_leftTf.IsChildOf(_leftSlot)) return;
            if (_leftTf.localPosition.sqrMagnitude > 0.0001f)
                _leftTf.localPosition = Vector3.zero;
            if (_leftRb != null)
            {
                _leftRb.isKinematic = true;
                _leftRb.detectCollisions = false;
                _leftRb.velocity = Vector3.zero;
                _leftRb.angularVelocity = Vector3.zero;
            }
        }

        private void ClearLeftRef()
        {
            _leftRb = null;
            _leftTf = null;
            _leftName = "";
            _leftId = 0;
        }

        private bool HasLeft()
        {
            return _leftRb != null && _leftTf != null && _leftSlot != null
                   && _leftTf.IsChildOf(_leftSlot)
                   && (_leftId == 0 || _leftRb.GetInstanceID() == _leftId);
        }

        // Только объекты, реально привязанные к ItemPivot
        private Rigidbody GetRightItem()
        {
            if (_armSlot == null) return null;
            if (_itemPivot == null) _itemPivot = _armSlot.Find("ItemPivot");

            if (_itemPivot != null)
            {
                for (int i = 0; i < _itemPivot.childCount; i++)
                {
                    Transform c = _itemPivot.GetChild(i);
                    if (c == null) continue;
                    if (HasLeft() && (c == _leftTf || c.IsChildOf(_leftTf) || _leftTf.IsChildOf(c)))
                        continue;
                    Rigidbody rb = c.GetComponentInChildren<Rigidbody>();
                    if (rb != null && rb != _leftRb)
                        return rb;
                }
            }

            if (_fsmItemInHand != null && _fsmItemInHand.Value != null)
            {
                Transform t = _fsmItemInHand.Value.transform;
                if (HasLeft() && (t == _leftTf || t.IsChildOf(_leftTf))) return null;
                // только если реально в руке
                if (_itemPivot != null && t.IsChildOf(_itemPivot))
                {
                    Rigidbody rb = t.GetComponentInChildren<Rigidbody>();
                    if (rb != null && rb != _leftRb) return rb;
                }
                if (_armSlot != null && t.IsChildOf(_armSlot) && (_itemPivot == null || !t.IsChildOf(_itemPivot)))
                {
                    Rigidbody rb = t.GetComponentInChildren<Rigidbody>();
                    if (rb != null && rb != _leftRb) return rb;
                }
            }
            return null;
        }

        private bool IsAllowed(Rigidbody rb)
        {
            if (rb == null) return false;
            if (rb.mass > _maxMass) return false;
            string nm = (rb.gameObject.name ?? "").ToLower();
            if (_blockVehicles && (rb.GetComponent("UnityCar") != null || rb.GetComponentInChildren<WheelCollider>() != null))
                return false;
            if (_blockBodies && (rb.GetComponentsInChildren<CharacterJoint>().Length > 6
                || nm.Contains("ragdoll") || nm.Contains("deadbody") || nm.Contains("corpse")))
                return false;
            if (_blockDoors)
            {
                string[] d = { "door", "hatch", "bootlid", "bonnet", "hood", "trunk", "wheel" };
                for (int i = 0; i < d.Length; i++)
                    if (nm.Contains(d[i])) return false;
            }
            string[] svc = { "trigger", "waypoint", "spawn", "camera", "player", "gui", "hud", "fsm", "mod_lefthandslot" };
            for (int i = 0; i < svc.Length; i++)
                if (nm.Contains(svc[i])) return false;
            return true;
        }

        private void HandleSwap()
        {
            try
            {
                ValidateLeft();
                Rigidbody right = GetRightItem();
                bool hasL = HasLeft();
                bool hasR = right != null;
                Log("swap L=" + hasL + " R=" + hasR);

                if (hasL && hasR)
                {
                    Rigidbody oldL = _leftRb;
                    Transform oldT = _leftTf;
                    Vector3 oldS = _leftScale;
                    ClearLeftRef();
                    try { PlayMakerFSM.BroadcastEvent("PROCEED Drop"); } catch { }
                    if (_fsmItemInHand != null) _fsmItemInHand.Value = null;
                    AttachToLeft(right);
                    AttachToRight(oldL, oldT, oldS);
                }
                else if (hasL && !hasR)
                {
                    MoveLeftToRight();
                }
                else if (!hasL && hasR)
                {
                    if (!IsAllowed(right)) { Log("blocked " + right.name); return; }
                    try { PlayMakerFSM.BroadcastEvent("PROCEED Drop"); } catch { }
                    if (_fsmItemInHand != null) _fsmItemInHand.Value = null;
                    AttachToLeft(right);
                }
            }
            catch (Exception e)
            {
                ModConsole.Error("[SecondHand] Swap: " + e.Message);
            }
        }

        private void MoveLeftToRight()
        {
            if (!HasLeft()) { ClearLeftRef(); return; }
            Rigidbody rb = _leftRb;
            Transform tf = _leftTf;
            Vector3 scale = _leftScale;
            ClearLeftRef();
            AttachToRight(rb, tf, scale);
        }

        private void DropLeft()
        {
            if (!HasLeft()) { ClearLeftRef(); return; }

            Rigidbody rb = _leftRb;
            Transform tf = _leftTf;
            ClearLeftRef();

            tf.SetParent(null, true);
            GameObject player = GameObject.Find("PLAYER");
            if (player != null)
            {
                tf.position = player.transform.position
                    + player.transform.forward * 0.7f
                    + Vector3.up * 0.95f;
            }

            rb.isKinematic = false;
            rb.detectCollisions = true;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            if (player != null)
                rb.velocity = player.transform.forward * 1.8f + Vector3.up * 0.6f;

            if (_fsmItemInHand != null && _fsmItemInHand.Value == rb.gameObject)
                _fsmItemInHand.Value = null;

            Log("drop " + CleanName(rb.name));
        }

        private void AttachToLeft(Rigidbody rb)
        {
            if (rb == null) return;
            Transform tf = rb.transform;
            _leftScale = tf.localScale;

            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            rb.detectCollisions = false;

            tf.SetParent(null, true);
            tf.SetParent(_leftSlot, false);
            tf.localPosition = Vector3.zero;
            tf.localRotation = Quaternion.identity;
            tf.localScale = _leftScale;

            _leftRb = rb;
            _leftTf = tf;
            _leftId = rb.GetInstanceID();
            _leftName = CleanName(rb.name);

            if (_fsmItemInHand != null && _fsmItemInHand.Value != null)
            {
                Transform ht = _fsmItemInHand.Value.transform;
                if (ht == tf || ht.IsChildOf(tf) || tf.IsChildOf(ht))
                    _fsmItemInHand.Value = null;
            }
        }

        private void AttachToRight(Rigidbody rb, Transform tf, Vector3 scale)
        {
            if (rb == null || tf == null) return;
            if (_itemPivot == null && _armSlot != null)
                _itemPivot = _armSlot.Find("ItemPivot");
            Transform anchor = _itemPivot != null ? _itemPivot : _armSlot;
            if (anchor == null) anchor = _fpsCam.transform;

            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            rb.detectCollisions = true;

            tf.SetParent(null, true);
            tf.SetParent(anchor, false);
            tf.localPosition = Vector3.zero;
            tf.localRotation = Quaternion.identity;
            tf.localScale = scale;

            if (_fsmItemInHand != null)
                _fsmItemInHand.Value = rb.gameObject;
        }

        private static string CleanName(string n)
        {
            if (string.IsNullOrEmpty(n)) return "";
            return n.Replace("(Clone)", "").Replace("(itemx)", "").Trim();
        }

        private void OnGui()
        {
            if (string.IsNullOrEmpty(_leftName) || !HasLeft()) return;
            float w = 280f, h = 52f, x = 20f, y = Screen.height - 110f;
            GUI.Box(new Rect(x, y, w, h), "");
            GUI.Label(new Rect(x + 10f, y + 6f, w - 20f, 18f), "ВТОРАЯ РУКА  [G — выбросить]");
            GUI.Label(new Rect(x + 10f, y + 26f, w - 20f, 20f), "<b>" + _leftName + "</b>");
        }
    }
}
