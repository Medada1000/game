// SwearExtra 1.4
// N — только твоя фраза: ванильный звук глушится, ванильные субтитры скрываются.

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
        public override string Version { get { return "1.4"; } }
        public override Game SupportedGames { get { return Game.MySummerCar_And_MyWinterCar; } }
        public override string Description
        {
            get { return "Фразы на N: свои звук+субтитры, ванильные скрыты. Mods\\Assets\\SwearExtra\\"; }
        }

        private KeyCode _swearKey = KeyCode.N;
        private bool _debug = false;
        private SettingsCheckBox _cbDebug;

        private readonly List<string> _all = new List<string>();
        private readonly List<string> _pool = new List<string>();
        private readonly Dictionary<string, string> _subs =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private AudioSource _src;
        private GameObject _go;
        private bool _loaded;

        private string _currentSub = "";
        private float _subUntil = -1f;
        private bool _playing;
        private int _muteFrames;

        // Ванильные субтитры (TextMesh / Canvas) — скрываем на время своей фразы
        private TextMesh _gameSubs;
        private readonly List<Renderer> _gameSubRenderers = new List<Renderer>();
        private readonly List<GameObject> _subHolders = new List<GameObject>();
        private int _lastSubLen = -1;

        public override void ModSetup()
        {
            SetupFunction(Setup.OnLoad, OnLoad);
            SetupFunction(Setup.Update, OnUpdate);
            SetupFunction(Setup.OnGUI, OnGui);
            SetupFunction(Setup.ModSettings, ModSettings);
        }

        private void ModSettings()
        {
            _cbDebug = Settings.AddCheckBox("se_debug", "Отладка", _debug, OnFlags);
            Settings.AddText("N — фраза + субтитр. Папка: Mods\\Assets\\SwearExtra\\", true);
            Settings.AddButton("Обновить список звуков", Rescan);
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
            Scan();
            _loaded = true;
            ModConsole.Print("[SwearExtra] v1.4 | звуков: " + _all.Count);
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
            _src.priority = 0;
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
                    dir = Path.Combine(Application.dataPath, "..");
                    dir = Path.Combine(dir, "Mods");
                    dir = Path.Combine(dir, "Assets");
                    dir = Path.Combine(dir, "SwearExtra");
                }
                if (!Directory.Exists(dir))
                {
                    ModConsole.Warning("[SwearExtra] Нет Mods\\Assets\\SwearExtra\\");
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
            }
            catch (Exception e) { ModConsole.Error("[SwearExtra] Scan: " + e.Message); }
        }

        private void Refill()
        {
            _pool.Clear();
            for (int i = 0; i < _all.Count; i++) _pool.Add(_all[i]);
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
            string key = Path.GetFileNameWithoutExtension(path).Trim();
            string text;
            if (_subs.TryGetValue(key, out text)) return text;
            foreach (KeyValuePair<string, string> kv in _subs)
            {
                if (key.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                    return kv.Value;
            }
            return key.ToUpperInvariant();
        }

        private void MuteVanillaVoices()
        {
            try
            {
                // Страховка: если ванильная озвучка идёт через PlayAudioOnPlayer / глобальный источник
                GameObject pao = GameObject.Find("PlayAudioOnPlayer");
                if (pao != null)
                    StopSources(pao.GetComponentsInChildren<AudioSource>(true));

                GameObject player = GameObject.Find("PLAYER");
                if (player != null)
                    StopSources(player.GetComponentsInChildren<AudioSource>(true));

                GameObject cam = GameObject.Find("PLAYER/Pivot/AnimPivot/Camera/FPSCamera");
                if (cam != null)
                    StopSources(cam.GetComponentsInChildren<AudioSource>(true));
            }
            catch { }
        }

        private void StopSources(AudioSource[] sources)
        {
            if (sources == null) return;
            for (int i = 0; i < sources.Length; i++)
            {
                AudioSource a = sources[i];
                if (a == null || a == _src || !a.isPlaying || a.loop) continue;
                if (a.clip != null && a.clip.length > 8f) continue;
                a.Stop();
            }
        }

        private void FindGameSubtitles()
        {
            _gameSubs = null;
            _gameSubRenderers.Clear();
            _subHolders.Clear();

            // 1) Ищем по известным путям (MSC / MWC)
            string[] paths =
            {
                "GUI/Indicators/Subtitles",
                "GUI/Subtitles",
                "Subtitles",
                "PLAYER/Pivot/AnimPivot/Camera/FPSCamera/Subtitles"
            };
            for (int i = 0; i < paths.Length; i++)
            {
                GameObject go = GameObject.Find(paths[i]);
                if (go == null) continue;
                TextMesh tm = go.GetComponent<TextMesh>();
                if (tm != null && _gameSubs == null) _gameSubs = tm;
                CacheSubRenderer(go);
            }

            // 2) Перебор всех TextMesh с именем subtitle
            TextMesh[] meshes = UnityEngine.Object.FindObjectsOfType<TextMesh>();
            for (int i = 0; i < meshes.Length; i++)
            {
                if (meshes[i] == null) continue;
                if (!meshes[i].gameObject.name.ToLower().Contains("subtitle")) continue;
                if (_gameSubs == null) _gameSubs = meshes[i];
                CacheSubRenderer(meshes[i].gameObject);
            }

            // 3) Любой UI-компонент (CanvasRenderer/TMP) на объекте с именем subtitle
            //    берём через базовые Component — без зависимости от TMPro
            try
            {
                Component[] comps = UnityEngine.Object.FindObjectsOfType<Component>();
                for (int i = 0; i < comps.Length; i++)
                {
                    if (comps[i] == null) continue;
                    GameObject go = comps[i].gameObject;
                    if (!go.name.ToLower().Contains("subtitle")) continue;
                    Type t = comps[i].GetType();
                    string tn = t.Name;
                    if (tn == "TextMeshProUGUI" || tn == "Text" || tn == "MeshTextCoUpdater")
                        CacheSubRenderer(go);
                }
            }
            catch { }

            Log("FindGameSubtitles: tm=" + (_gameSubs != null) + " holders=" + _subHolders.Count);
        }

        private void CacheSubRenderer(GameObject go)
        {
            if (go == null) return;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && !_gameSubRenderers.Contains(r)) _gameSubRenderers.Add(r);
            if (!_subHolders.Contains(go)) _subHolders.Add(go);
        }

        // Прячем ванильные субтитры на время своей фразы
        private void SuppressGameSubtitles()
        {
            try
            {
                if (_gameSubs == null && _subHolders.Count == 0)
                    FindGameSubtitles();

                if (_gameSubs != null && _gameSubs.text.Length > 0)
                {
                    _lastSubLen = _gameSubs.text.Length;
                    _gameSubs.text = "";
                }

                // Если игра пересоздала объект/включила его — глушим отображение целиком
                for (int i = 0; i < _subHolders.Count; i++)
                {
                    GameObject go = _subHolders[i];
                    if (go == null) continue;
                    if (go.activeSelf) go.SetActive(false);
                }
                for (int i = 0; i < _gameSubRenderers.Count; i++)
                {
                    Renderer r = _gameSubRenderers[i];
                    if (r != null && r.enabled) r.enabled = false;
                }
            }
            catch { }
        }

        private void RestoreGameSubtitles()
        {
            try
            {
                for (int i = 0; i < _subHolders.Count; i++)
                {
                    GameObject go = _subHolders[i];
                    if (go != null && !go.activeSelf) go.SetActive(true);
                }
                for (int i = 0; i < _gameSubRenderers.Count; i++)
                {
                    Renderer r = _gameSubRenderers[i];
                    if (r != null && !r.enabled) r.enabled = true;
                }
                _lastSubLen = -1;
            }
            catch { }
        }

        private void OnUpdate()
        {
            if (!_loaded) return;

            if (_playing)
            {
                if (_src != null && _src.isPlaying)
                {
                    MuteVanillaVoices();
                    SuppressGameSubtitles();
                }
                else if (Time.time >= _subUntil)
                    StopPhrase();
            }

            if (_muteFrames > 0)
            {
                _muteFrames--;
                MuteVanillaVoices();
                SuppressGameSubtitles();
            }

            if (!Input.GetKeyDown(_swearKey)) return;
            if (Time.timeScale <= 0.01f) return;

            if (_all.Count == 0)
            {
                Scan();
                if (_all.Count == 0) return;
            }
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
                    ModConsole.Warning("[SwearExtra] не загрузился: " + path);
                    return;
                }

                EnsureAudio();
                _muteFrames = 12;
                MuteVanillaVoices();
                FindGameSubtitles();
                SuppressGameSubtitles();

                if (_src.isPlaying) _src.Stop();
                _src.clip = clip;
                _src.Play();

                _currentSub = GetSubText(path);
                _subUntil = Time.time + Mathf.Max(clip.length + 0.4f, 1.5f);
                _playing = true;

                ModConsole.Print("[SwearExtra] " + Path.GetFileName(path) + " → " + _currentSub);
            }
            catch (Exception e)
            {
                ModConsole.Error("[SwearExtra] Play: " + e.Message);
            }
        }

        private void StopPhrase()
        {
            _playing = false;
            _currentSub = "";
            _subUntil = -1f;
            RestoreGameSubtitles();
        }

        private void OnGui()
        {
            if (!_playing || string.IsNullOrEmpty(_currentSub)) return;
            if (_src != null && !_src.isPlaying && Time.time > _subUntil) return;

            float w = Math.Min(900f, Screen.width - 40f);
            float h = 34f;
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height - 100f;

            GUIStyle st = new GUIStyle(GUI.skin.label);
            st.alignment = TextAnchor.MiddleCenter;
            st.fontSize = 20;
            st.fontStyle = FontStyle.Bold;
            st.normal.textColor = Color.white;
            st.wordWrap = true;

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(x + 2, y + 2, w, h), _currentSub, st);
            GUI.color = Color.white;
            GUI.Label(new Rect(x, y, w, h), _currentSub, st);
            GUI.color = old;
        }
    }
}
