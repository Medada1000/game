// Radio Replacer - заменяет музыку в радио машины на свои .ogg файлы.
// Работает и в My Summer Car, и в My Winter Car.
//
// Файлы кладутся в: Mods/Assets/RadioReplace/*.ogg
// Загрузка не блокирует игру: WWW опрашивается в Update, пока не догрузится.

using System;
using System.Collections.Generic;
using System.IO;
using MSCLoader;
using UnityEngine;

[assembly: System.Reflection.AssemblyTitle("RadioReplacer")]
[assembly: System.Reflection.AssemblyDescription("Radio Replacer - AI-generated code")]
[assembly: System.Reflection.AssemblyTrademark("AI-generated code")]

namespace RadioReplacer
{
    public class RadioMod : Mod
    {
        public override string ID { get { return "RadioReplacer"; } }
        public override string Name { get { return "Radio Replacer"; } }
        public override string Author { get { return "Admin"; } }
        public override string Version { get { return "1.1"; } }
        public override Game SupportedGames { get { return Game.MySummerCar_And_MyWinterCar; } }

        private readonly List<AudioClip> _clips = new List<AudioClip>();
        private readonly List<WWW> _pending = new List<WWW>();
        private string[] _files;
        private int _fileIndex;

        private AudioSource _radio;
        private int _clipIndex;
        private float _nextSearch;
        private bool _reported;

        public override void ModSetup()
        {
            SetupFunction(Setup.OnLoad, OnLoad);
            SetupFunction(Setup.Update, OnUpdate);
        }

        // ============================== ЗАГРУЗКА ==============================
        private void OnLoad()
        {
            try
            {
                string dir = Path.Combine(ModLoader.GetModAssetsFolder(this), "RadioReplace");
                if (!Directory.Exists(dir))
                {
                    ModConsole.Print("[RadioReplacer] Нет папки " + dir + " - создаю.");
                    Directory.CreateDirectory(dir);
                    return;
                }

                _files = Directory.GetFiles(dir, "*.ogg");
                if (_files.Length == 0)
                {
                    ModConsole.Print("[RadioReplacer] Положи .ogg файлы в " + dir);
                    return;
                }

                ModConsole.Print("[RadioReplacer] Найдено файлов: " + _files.Length + ", загружаю...");
                _fileIndex = 0;
            }
            catch (Exception e)
            {
                ModConsole.Error("[RadioReplacer] OnLoad: " + e.Message);
            }
        }

        // один файл за кадр, без блокировки игры
        private void PumpLoading()
        {
            if (_files == null || _fileIndex >= _files.Length) return;

            string file = _files[_fileIndex];
            _fileIndex++;

            try
            {
                WWW www = new WWW("file:///" + file.Replace('\\', '/'));
                _pending.Add(www);
            }
            catch (Exception e)
            {
                ModConsole.Error("[RadioReplacer] " + Path.GetFileName(file) + ": " + e.Message);
            }
        }

        private void CollectLoaded()
        {
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                WWW www = _pending[i];
                if (!www.isDone) continue;

                if (string.IsNullOrEmpty(www.error))
                {
                    AudioClip clip = www.GetAudioClip(false, false);
                    if (clip != null)
                    {
                        clip.name = "custom_" + _clips.Count;
                        _clips.Add(clip);
                        ModConsole.Print("[RadioReplacer] Загружен трек #" + _clips.Count);
                    }
                }
                else
                {
                    ModConsole.Error("[RadioReplacer] Ошибка загрузки: " + www.error);
                }

                www.Dispose();
                _pending.RemoveAt(i);
            }
        }

        // ============================== ПОИСК РАДИО ==============================
        private void FindRadio()
        {
            // Радио в машине: объекты с AudioSource в поддереве Radio/radio.
            // GameObject.Find("Radio") может вернуть не тот объект, поэтому ищем шире.
            AudioSource[] sources = UnityEngine.Object.FindObjectsOfType<AudioSource>();
            for (int i = 0; i < sources.Length; i++)
            {
                AudioSource s = sources[i];
                if (s == null) continue;

                Transform t = s.transform;
                bool radioLike = false;
                for (int d = 0; d < 4 && t != null; d++)
                {
                    string n = t.name.ToLower();
                    if (n.Contains("radio") || n.Contains("speaker"))
                    {
                        radioLike = true;
                        break;
                    }
                    t = t.parent;
                }
                if (!radioLike) continue;

                _radio = s;
                ModConsole.Print("[RadioReplacer] Радио найдено: " + s.gameObject.name);
                return;
            }

            if (!_reported)
            {
                _reported = true;
                ModConsole.Print("[RadioReplacer] Радио пока не найдено (появится после сборки машины).");
            }
        }

        // ============================== UPDATE ==============================
        private void OnUpdate()
        {
            PumpLoading();
            CollectLoaded();

            // радио ищем периодически: машина появляется не сразу
            if (_radio == null && Time.unscaledTime >= _nextSearch)
            {
                _nextSearch = Time.unscaledTime + 3f;
                FindRadio();
            }

            if (_radio == null || _clips.Count == 0) return;

            // подменяем игровой трек своим
            if (_radio.isPlaying && _radio.clip != null)
            {
                if (!IsCustom(_radio.clip) && _radio.time > 0.5f)
                    PlayCurrent(true);
            }
            else if (!_radio.isPlaying)
            {
                // радио включено, но трек кончился -> следующий
                PlayNext();
            }
        }

        private bool IsCustom(AudioClip clip)
        {
            if (clip == null) return false;
            for (int i = 0; i < _clips.Count; i++)
            {
                if (_clips[i] == clip) return true;
            }
            return false;
        }

        private void PlayNext()
        {
            _clipIndex = (_clipIndex + 1) % _clips.Count;
            PlayCurrent(false);
        }

        private void PlayCurrent(bool keepPosition)
        {
            if (_radio == null || _clips.Count == 0) return;
            AudioClip clip = _clips[_clipIndex % _clips.Count];
            if (clip == null) return;

            _radio.clip = clip;
            _radio.loop = false;
            _radio.Play();
            ModConsole.Print("[RadioReplacer] Играет: трек #" + ((_clipIndex % _clips.Count) + 1));
        }
    }
}


