// PhonePrank 1.5
// Надёжный рингтон, F снять/положить, субтитры.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HutongGames.PlayMaker;
using MSCLoader;
using UnityEngine;

[assembly: System.Reflection.AssemblyTitle("PhonePrank")]
[assembly: System.Reflection.AssemblyProduct("Phone Prank")]
[assembly: System.Reflection.AssemblyCompany("Admin")]
[assembly: System.Reflection.AssemblyDescription("PhonePrank - AI-generated code")]
[assembly: System.Reflection.AssemblyTrademark("AI-generated code")]

namespace PhonePrank
{
    public class PhonePrankMod : Mod
    {
        public override string ID { get { return "PhonePrank"; } }
        public override string Name { get { return "Phone Prank"; } }
        public override string Author { get { return "Admin"; } }
        public override string Version { get { return "1.5"; } }
        public override Game SupportedGames { get { return Game.MySummerCar_And_MyWinterCar; } }
        public override string Description
        {
            get { return "Случайные звонки. F — снять/положить. Mods\\Assets\\PhonePrank\\"; }
        }

        private float _minHours = 0.25f;
        private float _maxHours = 4f;
        private bool _debug = false;

        private SettingsSlider _slMin, _slMax;
        private SettingsCheckBox _cbDebug;

        private enum Phase { Idle, Ringing, WaitingSpeak, Speaking }
        private Phase _phase = Phase.Idle;

        private DateTime _nextCallUtc = DateTime.MinValue;
        private float _speakAt = -1f;
        private float _ringStartedAt = -1f;
        private bool _offHook;

        private Transform _phoneRoot;
        private Transform _handset;
        private Vector3 _handsetRestLocalPos;
        private bool _handsetRestSaved;
        private float _nextPhoneSearch;

        private AudioSource _ringSrc;
        private AudioSource _memeSrc;
        private GameObject _audioGo;
        private AudioClip _ringClip;

        private TextMesh _subtitles;
        private string _subBackup = "";
        private bool _subOwned;
        private string _hint = "";

        private readonly List<string> _allClips = new List<string>();
        private readonly List<string> _remaining = new List<string>();
        private string _savePath;
        private FsmGameObject _itemInHand;

        public override void ModSetup()
        {
            SetupFunction(Setup.OnLoad, OnLoad);
            SetupFunction(Setup.Update, OnUpdate);
            SetupFunction(Setup.OnGUI, OnGui);
            SetupFunction(Setup.ModSettings, ModSettings);
        }

        private void ModSettings()
        {
            _slMin = Settings.AddSlider("pp_minh", "Мин. часов до звонка", 0.1f, 2f, _minHours, OnSliders, 2);
            _slMax = Settings.AddSlider("pp_maxh", "Макс. часов до звонка (≤4)", 0.5f, 4f, _maxHours, OnSliders, 2);
            _cbDebug = Settings.AddCheckBox("pp_debug", "Отладка", _debug, OnFlags);
            Settings.AddText("F у телефона: снять / положить. Мемы: Mods\\Assets\\PhonePrank\\", true);
            Settings.AddButton("Позвонить сейчас (тест)", ForceCallNow);
            Settings.AddButton("Сбросить пул звуков", ResetPool, SettingsButton.ButtonIcon.Reset);
        }

        private void OnSliders()
        {
            if (_slMin != null) _minHours = _slMin.GetValue();
            if (_slMax != null) _maxHours = Mathf.Max(_minHours + 0.05f, _slMax.GetValue());
        }

        private void OnFlags()
        {
            if (_cbDebug != null) _debug = _cbDebug.GetValue();
        }

        private void LogAlways(string msg) { ModConsole.Print("[PhonePrank] " + msg); }
        private void Log(string msg) { if (_debug) LogAlways(msg); }

        private void OnLoad()
        {
            try
            {
                _savePath = Path.Combine(ModLoader.GetModSettingsFolder(this), "prank.cfg");
                LoadSchedule();
                ScanSounds();
                EnsureAudio();
                FindPhone();
                FindSubtitles();
                CacheItemInHand();
                _ringClip = BuildProperRingtone();

                if (_nextCallUtc == DateTime.MinValue || _nextCallUtc < DateTime.UtcNow.AddHours(-1))
                    ScheduleNext();

                LogAlways("v1.5 clips=" + _allClips.Count + " phone=" + (_phoneRoot != null));
            }
            catch (Exception e) { ModConsole.Error("[PhonePrank] OnLoad: " + e.Message); }
        }

        private void CacheItemInHand()
        {
            try { _itemInHand = FsmVariables.GlobalVariables.FindFsmGameObject("ItemInHand"); }
            catch { _itemInHand = null; }
        }

        private void EnsureAudio()
        {
            if (_audioGo != null) return;
            _audioGo = new GameObject("PhonePrank_Audio");
            UnityEngine.Object.DontDestroyOnLoad(_audioGo);

            _ringSrc = _audioGo.AddComponent<AudioSource>();
            _ringSrc.spatialBlend = 1f;
            _ringSrc.rolloffMode = AudioRolloffMode.Linear;
            _ringSrc.minDistance = 1.2f;
            _ringSrc.maxDistance = 22f;
            _ringSrc.loop = true;
            _ringSrc.playOnAwake = false;
            _ringSrc.volume = 0.9f;

            _memeSrc = _audioGo.AddComponent<AudioSource>();
            _memeSrc.spatialBlend = 0.65f;
            _memeSrc.rolloffMode = AudioRolloffMode.Linear;
            _memeSrc.minDistance = 0.4f;
            _memeSrc.maxDistance = 10f;
            _memeSrc.loop = false;
            _memeSrc.playOnAwake = false;
            _memeSrc.volume = 1f;
        }

        private AudioClip BuildProperRingtone()
        {
            AudioClip f = TryLoadRingFile();
            if (f != null) return f;
            AudioClip s = TryFindSceneRingClip();
            if (s != null) return s;
            LogAlways("рингтон: встроенный trr-trr");
            return GenerateClassicRing();
        }

        private string AssetsDir()
        {
            string dir = Path.Combine(ModLoader.GetModAssetsFolder(this), "PhonePrank");
            if (Directory.Exists(dir)) return dir;
            dir = Path.Combine(Application.dataPath, "..");
            dir = Path.Combine(dir, "Mods");
            dir = Path.Combine(dir, "Assets");
            dir = Path.Combine(dir, "PhonePrank");
            return Directory.Exists(dir) ? dir : null;
        }

        private AudioClip TryLoadRingFile()
        {
            try
            {
                string dir = AssetsDir();
                if (dir == null) return null;
                string[] names = { "ring.mp3", "ring.ogg", "ringtone.mp3", "ringtone.ogg", "ring.wav" };
                for (int i = 0; i < names.Length; i++)
                {
                    string p = Path.Combine(dir, names[i]);
                    if (!File.Exists(p)) continue;
                    AudioClip c = ModAudio.LoadAudioClipFromFile(p, false);
                    if (c != null) { LogAlways("ring file: " + names[i]); return c; }
                }
            }
            catch { }
            return null;
        }

        private AudioClip TryFindSceneRingClip()
        {
            AudioSource[] all = UnityEngine.Object.FindObjectsOfType<AudioSource>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].clip == null) continue;
                string n = all[i].clip.name.ToLower();
                if (n.Contains("hang") || n.Contains("busy") || n.Contains("end")
                    || n.Contains("drop") || n.Contains("dial") || n.Contains("dtmf")
                    || n.Contains("disconnect") || n.Contains("howl"))
                    continue;
                if (n.Contains("ringtone") || n.Contains("ringing") || n == "ring"
                    || n.Contains("phone_ring") || n.Contains("ring_"))
                {
                    LogAlways("ring scene: " + all[i].clip.name);
                    return all[i].clip;
                }
            }
            return null;
        }

        private AudioClip GenerateClassicRing()
        {
            int sr = 22050;
            int n = (int)(sr * 2.0f);
            float[] data = new float[n];
            AddBurst(data, sr, 0.00f, 0.40f);
            AddBurst(data, sr, 0.50f, 0.40f);
            AudioClip clip = AudioClip.Create("ClassicPhoneRing", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void AddBurst(float[] data, int sr, float start, float len)
        {
            int i0 = (int)(start * sr);
            int i1 = Math.Min(data.Length, (int)((start + len) * sr));
            for (int i = i0; i < i1; i++)
            {
                float t = (float)(i - i0) / sr;
                float s = Mathf.Sin(2f * Mathf.PI * 440f * t) + Mathf.Sin(2f * Mathf.PI * 480f * t);
                float trem = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 25f * t);
                float env = 1f;
                if (t < 0.02f) env = t / 0.02f;
                else if (t > len - 0.03f) env = Math.Max(0f, (len - t) / 0.03f);
                data[i] = s * 0.22f * trem * env;
            }
        }

        private void FindPhone()
        {
            _phoneRoot = null;
            _handset = null;
            _handsetRestSaved = false;

            string[] roots = { "Telephone", "Phone", "PHONE", "HousePhone", "Puhelin" };
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject go = GameObject.Find(roots[i]);
                if (go != null) { _phoneRoot = go.transform; break; }
            }
            if (_phoneRoot == null)
            {
                GameObject[] all = UnityEngine.Object.FindObjectsOfType<GameObject>();
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] == null) continue;
                    string n = all[i].name.ToLower();
                    if ((n.Contains("phone") || n.Contains("telephone") || n.Contains("puhelin"))
                        && !n.Contains("mobile") && !n.Contains("cell") && !n.Contains("mokia"))
                    { _phoneRoot = all[i].transform; break; }
                }
            }
            if (_phoneRoot == null) return;

            string[] handNames = { "Handset", "handset", "Receiver", "receiver", "Tube", "tube", "Handle", "Hand" };
            for (int i = 0; i < handNames.Length; i++)
            {
                Transform t = FindChildRecursive(_phoneRoot, handNames[i]);
                if (t != null && t != _phoneRoot) { _handset = t; break; }
            }
            if (_handset != null)
            {
                _handsetRestLocalPos = _handset.localPosition;
                _handsetRestSaved = true;
            }
            _nextPhoneSearch = Time.time + 30f;
        }

        private void FindSubtitles()
        {
            _subtitles = null;
            string[] paths = { "GUI/Indicators/Subtitles", "GUI/Subtitles", "Subtitles" };
            for (int i = 0; i < paths.Length; i++)
            {
                GameObject go = GameObject.Find(paths[i]);
                if (go == null) continue;
                _subtitles = go.GetComponent<TextMesh>();
                if (_subtitles != null) return;
            }
            TextMesh[] meshes = UnityEngine.Object.FindObjectsOfType<TextMesh>();
            for (int i = 0; i < meshes.Length; i++)
            {
                if (meshes[i] == null) continue;
                if (meshes[i].gameObject.name.ToLower().Contains("subtitle"))
                { _subtitles = meshes[i]; return; }
            }
        }

        private void SetHint(string text)
        {
            _hint = text ?? "";
            if (_subtitles == null) FindSubtitles();
            if (_subtitles != null)
            {
                if (!_subOwned) { _subBackup = _subtitles.text; _subOwned = true; }
                _subtitles.text = _hint;
            }
        }

        private void ClearHint()
        {
            _hint = "";
            if (_subtitles != null && _subOwned)
            {
                _subtitles.text = _subBackup ?? "";
                _subOwned = false;
            }
        }

        private static Transform FindChildRecursive(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindChildRecursive(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        private bool PhysicalHandsetOffHook()
        {
            if (_handset != null && _handsetRestSaved)
            {
                if (Vector3.Distance(_handset.localPosition, _handsetRestLocalPos) > 0.03f)
                    return true;
                if (_phoneRoot != null && _handset.parent != null
                    && !_handset.IsChildOf(_phoneRoot) && _handset.parent != _phoneRoot)
                    return true;
            }
            if (_itemInHand != null && _itemInHand.Value != null)
            {
                string n = _itemInHand.Value.name.ToLower();
                if (n.Contains("phone") || n.Contains("handset") || n.Contains("receiver")
                    || n.Contains("tube") || n.Contains("telephone") || n.Contains("puhelin"))
                    return true;
            }
            return false;
        }

        private bool IsPlayerNearPhone(float dist)
        {
            GameObject player = GameObject.Find("PLAYER");
            if (player == null) return false;
            if (_phoneRoot == null) return true;
            return Vector3.Distance(player.transform.position, _phoneRoot.position) <= dist;
        }

        private void PlaceAudio()
        {
            if (_audioGo == null) return;
            if (_phoneRoot != null)
                _audioGo.transform.position = _phoneRoot.position;
            else
            {
                GameObject p = GameObject.Find("PLAYER");
                if (p != null) _audioGo.transform.position = p.transform.position;
            }
        }

        private void ScanSounds()
        {
            _allClips.Clear();
            try
            {
                string dir = AssetsDir();
                if (dir == null) { ModConsole.Warning("[PhonePrank] Нет Mods\\Assets\\PhonePrank\\"); return; }
                string[] files = Directory.GetFiles(dir);
                for (int i = 0; i < files.Length; i++)
                {
                    string ext = Path.GetExtension(files[i]).ToLower();
                    if (ext != ".mp3" && ext != ".ogg" && ext != ".wav") continue;
                    string name = Path.GetFileNameWithoutExtension(files[i]).ToLower();
                    if (name == "ring" || name == "ringtone") continue;
                    _allClips.Add(files[i]);
                }
                if (_remaining.Count == 0) RefillPool();
            }
            catch (Exception e) { ModConsole.Error("[PhonePrank] Scan: " + e.Message); }
        }

        private void RefillPool()
        {
            _remaining.Clear();
            for (int i = 0; i < _allClips.Count; i++) _remaining.Add(_allClips[i]);
            System.Random rng = new System.Random();
            int n = _remaining.Count;
            while (n > 1)
            {
                n--;
                int k = rng.Next(n + 1);
                string t = _remaining[k];
                _remaining[k] = _remaining[n];
                _remaining[n] = t;
            }
            SaveSchedule();
        }

        private void ResetPool() { RefillPool(); LogAlways("пул: " + _remaining.Count); }

        private string PickNextSound()
        {
            if (_remaining.Count == 0)
            {
                if (_allClips.Count == 0) return null;
                RefillPool();
            }
            if (_remaining.Count == 0) return null;
            string path = _remaining[0];
            _remaining.RemoveAt(0);
            SaveSchedule();
            return path;
        }

        private void ScheduleNext()
        {
            float hours = UnityEngine.Random.Range(_minHours, _maxHours);
            _nextCallUtc = DateTime.UtcNow.AddHours(hours);
            SaveSchedule();
        }

        private void ForceCallNow()
        {
            if (_phase != Phase.Idle)
            {
                StopRing(); StopMeme(); ClearHint();
                _offHook = false; _phase = Phase.Idle;
            }
            _nextCallUtc = DateTime.UtcNow.AddSeconds(-1);
            StartRinging();
        }

        private void LoadSchedule()
        {
            try
            {
                if (!File.Exists(_savePath)) return;
                string[] lines = File.ReadAllLines(_savePath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.StartsWith("next="))
                    {
                        long ticks;
                        if (long.TryParse(line.Substring(5), out ticks))
                            _nextCallUtc = new DateTime(ticks, DateTimeKind.Utc);
                    }
                    else if (line.StartsWith("pool="))
                    {
                        _remaining.Clear();
                        string[] parts = line.Substring(5).Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                        for (int p = 0; p < parts.Length; p++)
                            if (File.Exists(parts[p])) _remaining.Add(parts[p]);
                    }
                }
            }
            catch { }
        }

        private void SaveSchedule()
        {
            try
            {
                if (_savePath == null) return;
                StringBuilder sb = new StringBuilder();
                sb.Append("next=").Append(_nextCallUtc.Ticks).AppendLine();
                sb.Append("pool=");
                for (int i = 0; i < _remaining.Count; i++)
                {
                    if (i > 0) sb.Append('|');
                    sb.Append(_remaining[i]);
                }
                sb.AppendLine();
                File.WriteAllText(_savePath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private void OnUpdate()
        {
            try
            {
                if (_phoneRoot == null && Time.time >= _nextPhoneSearch)
                {
                    FindPhone();
                    _nextPhoneSearch = Time.time + 10f;
                }
                if (_audioGo == null) EnsureAudio();
                if (_ringClip == null) _ringClip = BuildProperRingtone();
                if (_itemInHand == null) CacheItemInHand();

                // держим подсказку
                if (_phase != Phase.Idle && !string.IsNullOrEmpty(_hint) && _subtitles != null)
                    _subtitles.text = _hint;

                bool near = IsPlayerNearPhone(3.2f);
                bool f = Input.GetKeyDown(KeyCode.F);

                switch (_phase)
                {
                    case Phase.Idle:
                        if (DateTime.UtcNow >= _nextCallUtc)
                            StartRinging();
                        break;

                    case Phase.Ringing:
                        if (Time.time - _ringStartedAt > 55f) { EndCall(false); break; }
                        if (near && f) { Answer(); break; }
                        if (PhysicalHandsetOffHook()) { _offHook = true; Answer(); }
                        break;

                    case Phase.WaitingSpeak:
                        if (f && near) { EndCall(true); break; }
                        if (!_offHook && !PhysicalHandsetOffHook() && !near) { EndCall(false); break; }
                        if (Time.time >= _speakAt) BeginSpeak();
                        break;

                    case Phase.Speaking:
                        if (f && near) { EndCall(true); break; }
                        if (_memeSrc != null && !_memeSrc.isPlaying) EndCall(false);
                        break;
                }
            }
            catch (Exception e)
            {
                ModConsole.Error("[PhonePrank] Update: " + e.Message);
                _phase = Phase.Idle;
                ClearHint();
            }
        }

        private void StartRinging()
        {
            if (_allClips.Count == 0) ScanSounds();
            EnsureAudio();
            if (_ringClip == null) _ringClip = BuildProperRingtone();
            PlaceAudio();

            _offHook = false;
            _ringSrc.clip = _ringClip;
            _ringSrc.loop = true;
            _ringSrc.Play();

            _phase = Phase.Ringing;
            _ringStartedAt = Time.time;
            SetHint("TELEPHONE  —  F TO ANSWER");
            LogAlways("ЗВОНИТ");
        }

        private void Answer()
        {
            StopRing();
            _offHook = true;
            _speakAt = Time.time + UnityEngine.Random.Range(0.8f, 1.5f);
            _phase = Phase.WaitingSpeak;
            SetHint("F TO HANG UP");
        }

        private void BeginSpeak()
        {
            if (_allClips.Count == 0) ScanSounds();
            string path = PickNextSound();
            if (path == null) { EndCall(false); return; }
            try
            {
                AudioClip clip = ModAudio.LoadAudioClipFromFile(path, false);
                if (clip == null) { EndCall(false); return; }
                PlaceAudio();
                if (_handset != null) _audioGo.transform.position = _handset.position;
                _memeSrc.clip = clip;
                _memeSrc.Play();
                _phase = Phase.Speaking;
                SetHint("F TO HANG UP");
                LogAlways("мем: " + Path.GetFileNameWithoutExtension(path));
            }
            catch (Exception e)
            {
                ModConsole.Error("[PhonePrank] Speak: " + e.Message);
                EndCall(false);
            }
        }

        private void EndCall(bool byPlayer)
        {
            StopRing();
            StopMeme();
            ClearHint();
            _offHook = false;
            _phase = Phase.Idle;
            ScheduleNext();
            if (byPlayer) Log("сброс F");
        }

        private void StopRing()
        {
            if (_ringSrc != null && _ringSrc.isPlaying) _ringSrc.Stop();
            if (_ringSrc != null) _ringSrc.loop = false;
        }

        private void StopMeme()
        {
            if (_memeSrc != null && _memeSrc.isPlaying) _memeSrc.Stop();
        }

        private void OnGui()
        {
            if (_phase == Phase.Idle || string.IsNullOrEmpty(_hint)) return;
            // всегда дублируем подсказку снизу — надёжнее TextMesh
            float w = 520f, h = 28f;
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height - 96f;
            GUIStyle st = new GUIStyle(GUI.skin.label);
            st.alignment = TextAnchor.MiddleCenter;
            st.fontSize = 18;
            st.fontStyle = FontStyle.Bold;
            st.normal.textColor = Color.white;
            GUI.color = new Color(0, 0, 0, 0.75f);
            GUI.Label(new Rect(x + 1, y + 1, w, h), _hint, st);
            GUI.color = Color.white;
            GUI.Label(new Rect(x, y, w, h), _hint, st);
        }
    }
}
