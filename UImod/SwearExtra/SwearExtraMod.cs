// SwearExtra 1.1
// Доп. фразы на N + субтитры как в игре.

using System;
using System.Collections.Generic;
using System.IO;
using MSCLoader;
using UnityEngine;

[assembly: System.Reflection.AssemblyTitle("SwearExtra")]
[assembly: System.Reflection.AssemblyProduct("Swear Extra")]
[assembly: System.Reflection.AssemblyCompany("Admin")]
[assembly: System.Reflection.AssemblyDescription("SwearExtra - AI-generated code")]
[assembly: System.Reflection.AssemblyTrademark("AI-generated code")]

namespace SwearExtra
{
    public class SwearExtraMod : Mod
    {
        public override string ID { get { return "SwearExtra"; } }
        public override string Name { get { return "Swear Extra"; } }
        public override string Author { get { return "Admin"; } }
        public override string Version { get { return "1.1"; } }
        public override Game SupportedGames { get { return Game.MySummerCar_And_MyWinterCar; } }
        public override string Description
        {
            get { return "Доп. фразы на N с субтитрами. Mods\\Assets\\SwearExtra\\"; }
        }

        private KeyCode _swearKey = KeyCode.N;
        private bool _debug = false;
        private float _chance = 1.0f;

        private SettingsCheckBox _cbDebug;
        private SettingsSlider _slChance;

        private readonly List<string> _all = new List<string>();
        private readonly List<string> _pool = new List<string>();
        private readonly Dictionary<string, string> _subs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private AudioSource _src;
        private GameObject _go;
        private bool _loaded;
        private float _subUntil = -1f;
        private string _currentSub = "";

        private TextMesh _subtitles;
        private string _subBackup = "";
        private bool _subOwned;

        public override void ModSetup()
        {
            SetupFunction(Setup.OnLoad, OnLoad);
            SetupFunction(Setup.Update, OnUpdate);
            SetupFunction(Setup.OnGUI, OnGui);
            SetupFunction(Setup.ModSettings, ModSettings);
        }

        private void ModSettings()
        {
            _slChance = Settings.AddSlider("se_chance", "Шанс доп. фразы (1=всегда)", 0.1f, 1f, _chance, OnChance, 2);
            _cbDebug = Settings.AddCheckBox("se_debug", "Отладка", _debug, OnFlags);
            Settings.AddText("N — фраза + субтитр. Файлы: Mods\\Assets\\SwearExtra\\", true);
            Settings.AddButton("Обновить список звуков", Rescan);
        }

        private void OnChance()
        {
            if (_slChance != null) _chance = _slChance.GetValue();
        }

        private void OnFlags()
        {
            if (_cbDebug != null) _debug = _cbDebug.GetValue();
        }

        private void Log(string m)
        {
            if (_debug) ModConsole.Print("[SwearExtra] " + m);
        }

        private void OnLoad()
        {
            BuildSubtitleMap();
            EnsureAudio();
            FindSubtitles();
            Scan();
            _loaded = true;
            Log("loaded clips=" + _all.Count + " subs=" + (_subtitles != null));
        }

        private void BuildSubtitleMap()
        {
            _subs.Clear();
            _subs["zvuk1"] = "ПОШЛА НАХУЙ ГРЯЗНАЯ ШЛЮХА";
            _subs["zvuk2"] = "ПОЦЕЛУЙ МОИ РОЛЕКСЫ СУЧКА!";
            _subs["zvuk3"] = "НЕТ ИДИ НАХУЙ";
            _subs["zvuk4"] = "RAMPAGE";
            _subs["zvuk5"] = "ВАДИМ... ДОМОЙ";
            _subs["zvuk6"] = "А У МЕНЯ БАТИ НЕТ";
            _subs["zvuk7"] = "ИЗВИНИ НО НЕТ";
            _subs["zvuk8"] = "НЮХАЙ БЫСТРЕЕ";
            _subs["zvuk9"] = "УЗБЕКИ СПЯТ";
            _subs["zvuk10"] = "БААЙ";
        }

        private void EnsureAudio()
        {
            if (_go != null) return;
            _go = new GameObject("SwearExtra_Audio");
            UnityEngine.Object.DontDestroyOnLoad(_go);
            _src = _go.AddComponent<AudioSource>();
            _src.spatialBlend = 0f;
            _src.playOnAwake = false;
            _src.loop = false;
            _src.volume = 1f;
        }

        private void FindSubtitles()
        {
            _subtitles = null;
            GameObject go = GameObject.Find("GUI/Indicators/Subtitles");
            if (go != null) _subtitles = go.GetComponent<TextMesh>();
            if (_subtitles == null)
            {
                TextMesh[] meshes = UnityEngine.Object.FindObjectsOfType<TextMesh>();
                for (int i = 0; i < meshes.Length; i++)
                {
                    if (meshes[i] == null) continue;
                    if (meshes[i].gameObject.name.ToLower().Contains("subtitle"))
                    {
                        _subtitles = meshes[i];
                        break;
                    }
                }
            }
        }

        private void SetSubtitle(string text, float duration)
        {
            _currentSub = text ?? "";
            _subUntil = Time.time + Mathf.Max(1.2f, duration);

            if (_subtitles == null) FindSubtitles();
            if (_subtitles != null)
            {
                if (!_subOwned)
                {
                    _subBackup = _subtitles.text;
                    _subOwned = true;
                }
                _subtitles.text = _currentSub;
            }
        }

        private void ClearSubtitle()
        {
            _currentSub = "";
            _subUntil = -1f;
            if (_subtitles != null && _subOwned)
            {
                _subtitles.text = _subBackup ?? "";
                _subOwned = false;
            }
        }

        private void Rescan()
        {
            Scan();
            ModConsole.Print("[SwearExtra] Звуков: " + _all.Count);
        }

        private void Scan()
        {
            _all.Clear();
            _pool.Clear();
            try
            {
                string dir = Path.Combine(ModLoader.GetModAssetsFolder(this), "SwearExtra");
                if (!Directory.Exists(dir))
                {
                    string fb = Path.Combine(Application.dataPath, "..");
                    fb = Path.Combine(fb, "Mods");
                    fb = Path.Combine(fb, "Assets");
                    dir = Path.Combine(fb, "SwearExtra");
                }
                if (!Directory.Exists(dir))
                {
                    ModConsole.Warning("[SwearExtra] Создай Mods\\Assets\\SwearExtra\\");
                    return;
                }
                string[] files = Directory.GetFiles(dir);
                for (int i = 0; i < files.Length; i++)
                {
                    string ext = Path.GetExtension(files[i]).ToLower();
                    if (ext == ".mp3" || ext == ".ogg" || ext == ".wav")
                        _all.Add(files[i]);
                }
                Refill();
                Log("scan: " + _all.Count);
            }
            catch (Exception e)
            {
                ModConsole.Error("[SwearExtra] Scan: " + e.Message);
            }
        }

        private void Refill()
        {
            _pool.Clear();
            for (int i = 0; i < _all.Count; i++)
                _pool.Add(_all[i]);
            System.Random rng = new System.Random();
            int n = _pool.Count;
            while (n > 1)
            {
                n--;
                int k = rng.Next(n + 1);
                string t = _pool[k];
                _pool[k] = _pool[n];
                _pool[n] = t;
            }
        }

        private string GetSubText(string path)
        {
            string key = Path.GetFileNameWithoutExtension(path);
            if (_subs.ContainsKey(key))
                return _subs[key];
            return key.ToUpperInvariant();
        }

        private void OnUpdate()
        {
            if (!_loaded) return;

            // убрать субтитр после окончания
            if (_subUntil > 0f && Time.time >= _subUntil)
                ClearSubtitle();
            if (_src != null && _subOwned && !_src.isPlaying && _subUntil > 0f && Time.time > _subUntil - 0.05f)
                ClearSubtitle();

            if (!Input.GetKeyDown(_swearKey)) return;
            if (Time.timeScale <= 0.01f) return;

            if (_all.Count == 0)
            {
                Scan();
                if (_all.Count == 0) return;
            }

            if (UnityEngine.Random.value > _chance) return;
            PlayNext();
        }

        private void PlayNext()
        {
            try
            {
                if (_pool.Count == 0) Refill();
                if (_pool.Count == 0) return;

                string path = _pool[0];
                _pool.RemoveAt(0);

                AudioClip clip = ModAudio.LoadAudioClipFromFile(path, false);
                if (clip == null)
                {
                    Log("fail " + path);
                    return;
                }

                EnsureAudio();
                GameObject player = GameObject.Find("PLAYER");
                if (player != null)
                    _go.transform.position = player.transform.position;

                _src.clip = clip;
                _src.Play();

                string text = GetSubText(path);
                float dur = clip.length > 0.5f ? clip.length + 0.3f : 2.5f;
                SetSubtitle(text, dur);

                Log("play " + Path.GetFileName(path) + " → " + text);
            }
            catch (Exception e)
            {
                ModConsole.Error("[SwearExtra] Play: " + e.Message);
            }
        }

        private void OnGui()
        {
            // fallback если нет TextMesh субтитров
            if (_subtitles != null) return;
            if (string.IsNullOrEmpty(_currentSub) || Time.time > _subUntil) return;

            float w = 700f;
            float h = 30f;
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height - 96f;
            GUIStyle st = new GUIStyle(GUI.skin.label);
            st.alignment = TextAnchor.MiddleCenter;
            st.fontSize = 18;
            st.fontStyle = FontStyle.Bold;
            st.normal.textColor = Color.white;
            GUI.color = new Color(0, 0, 0, 0.75f);
            GUI.Label(new Rect(x + 1, y + 1, w, h), _currentSub, st);
            GUI.color = Color.white;
            GUI.Label(new Rect(x, y, w, h), _currentSub, st);
        }
    }
}
